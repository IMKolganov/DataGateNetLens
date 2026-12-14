using Microsoft.Data.Sqlite;

namespace DataGateNetLens.Core;

public sealed record ScanChanges(
    IReadOnlyList<ScannedDevice> New, IReadOnlyList<ScannedDevice> Left, IReadOnlyList<ScannedDevice> Back);

/// <summary>One minute of traffic between an application and a remote address.</summary>
public readonly record struct TrafficKey(long Minute, string App, string Ip, string Type, string Country);

/// <summary>History, log and devices in SQLite. All members are safe to call from several threads.</summary>
public sealed class NetLensStore : IDisposable
{
    public const int ShortRows = 30;
    private const int MaxRows = 1000;
    private const int MaxExportRows = 100_000;
    private const int MaxPoints = 300;

    private readonly SqliteConnection _db;
    private readonly Lock _gate = new();

    public NetLensStore(string path)
    {
        _db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString());
        _db.Open();
        Execute("""
            PRAGMA journal_mode = WAL;
            CREATE TABLE IF NOT EXISTS traffic(
                minute INTEGER NOT NULL, app TEXT NOT NULL, ip TEXT NOT NULL, type TEXT NOT NULL,
                country TEXT NOT NULL, down INTEGER NOT NULL, up INTEGER NOT NULL,
                PRIMARY KEY(minute, app, ip, type));
            CREATE TABLE IF NOT EXISTS apps(
                key TEXT PRIMARY KEY, name TEXT NOT NULL, path TEXT, version TEXT, first_seen INTEGER NOT NULL);
            CREATE TABLE IF NOT EXISTS hosts(ip TEXT PRIMARY KEY, name TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS settings(name TEXT PRIMARY KEY, value TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS events(
                id INTEGER PRIMARY KEY, time INTEGER NOT NULL, kind INTEGER NOT NULL, subject TEXT NOT NULL,
                message TEXT NOT NULL, path TEXT, important INTEGER NOT NULL, read INTEGER NOT NULL DEFAULT 0);
            CREATE TABLE IF NOT EXISTS devices(
                network TEXT NOT NULL, mac TEXT NOT NULL, ip TEXT NOT NULL, name TEXT NOT NULL, type TEXT NOT NULL,
                system TEXT NOT NULL, first_seen INTEGER NOT NULL, last_seen INTEGER NOT NULL,
                PRIMARY KEY(network, mac));
            """);
        // Added after the first version: how many scans in a row missed a device, whether that was reported,
        // and the router it was last seen with, which tells the networks behind one adapter apart.
        if (Query("SELECT count(*) FROM pragma_table_info('devices') WHERE name = 'away'", r => r.GetInt32(0))[0] == 0)
        {
            Execute("""
                ALTER TABLE devices ADD COLUMN missed INTEGER NOT NULL DEFAULT 0;
                ALTER TABLE devices ADD COLUMN away INTEGER NOT NULL DEFAULT 0;
                ALTER TABLE devices ADD COLUMN router TEXT NOT NULL DEFAULT '';
                """);
        }

        Execute("""
            UPDATE traffic SET country = 'LAN' WHERE country = 'Локальная сеть';
            UPDATE OR REPLACE traffic SET type = 'Other' WHERE type = 'Другое';
            UPDATE OR REPLACE traffic SET type = 'Remote Desktop' WHERE type = 'Удалённый рабочий стол';
            UPDATE OR REPLACE traffic SET type = 'IPP (printing)' WHERE type = 'IPP (печать)';
            UPDATE devices SET type = CASE type WHEN 'Этот компьютер' THEN 'this-computer'
                WHEN 'Роутер' THEN 'router' WHEN 'Устройство' THEN 'device' ELSE type END;
            UPDATE events SET message = replace(replace(replace(message,
                'впервые вышло в сеть: ', ''), 'изменилась версия: ', ''), 'новое устройство в сети ', '')
                WHERE kind < 3;
            UPDATE events SET message = CASE message WHEN 'Мониторинг включён' THEN 'monitoring'
                WHEN 'Нет прав администратора: службу нужно запустить с повышенными правами' THEN 'needs-admin'
                ELSE message END
                WHERE kind = 3;
            """);
    }

    // ---------- traffic ----------

    public void AddTraffic(IReadOnlyDictionary<TrafficKey, (long Down, long Up)> rows,
        IReadOnlyDictionary<string, string> hostNames)
    {
        if (rows.Count == 0)
            return;

        lock (_gate)
        {
            using var transaction = _db.BeginTransaction();
            foreach (var (key, value) in rows)
            {
                Execute("""
                    INSERT INTO traffic VALUES($minute, $app, $ip, $type, $country, $down, $up)
                    ON CONFLICT(minute, app, ip, type) DO UPDATE SET down = down + $down, up = up + $up
                    """,
                    ("$minute", key.Minute), ("$app", key.App), ("$ip", key.Ip), ("$type", key.Type),
                    ("$country", key.Country), ("$down", value.Down), ("$up", value.Up));
            }

            foreach (var (ip, name) in hostNames)
                Execute("INSERT INTO hosts VALUES($ip, $name) ON CONFLICT(ip) DO UPDATE SET name = $name",
                    ("$ip", ip), ("$name", name));

            transaction.Commit();
        }
    }

    public TrafficReport Report(DateTimeOffset now, int rangeMinutes, string? search) =>
        Report(now, new ReportQuery(rangeMinutes, search));

    private sealed record Source(
        string Sql, (string, object)[] Parameters, long From, long To, long SelectedFrom, long SelectedTo);

    private static Source Select(DateTimeOffset now, ReportQuery query)
    {
        var to = now.ToUnixTimeSeconds() / 60;
        var from = to - query.RangeMinutes + 1;

        // A selection that has slid out of the range counts as no selection.
        var selectedFrom = Math.Max(from, query.From?.ToUnixTimeSeconds() / 60 ?? from);
        var selectedTo = Math.Min(to, query.To?.ToUnixTimeSeconds() / 60 ?? to);
        if (selectedTo < selectedFrom)
            (selectedFrom, selectedTo) = (from, to);

        var args = new List<(string, object)>
        {
            ("$from", from), ("$to", to), ("$selectedFrom", selectedFrom), ("$selectedTo", selectedTo),
            ("$search", query.Search?.Trim().ToLowerInvariant() ?? ""),
        };

        // The filters apply to every list and to both graphs, so they live in one shared source.
        var conditions = new List<string>
        {
            "($search = '' OR instr(lower(app_name), $search) > 0 OR instr(lower(host), $search) > 0 OR instr(ip, $search) > 0)",
        };
        foreach (var filter in (query.Filters ?? []).Take(8))
        {
            // Only these fixed column names get into the statement, the value stays a parameter.
            var column = filter.Kind switch
            {
                UsageKind.App => "app",
                UsageKind.Host => "host",
                UsageKind.Type => "type",
                _ => "country",
            };
            conditions.Add($"{column} = $filter{args.Count}");
            args.Add(($"$filter{args.Count}", filter.Value ?? ""));
        }

        var source = $"""
            WITH t AS (
                SELECT traffic.*, apps.name AS app_name, apps.path AS path, coalesce(hosts.name, traffic.ip) AS host
                FROM traffic
                JOIN apps ON apps.key = traffic.app
                LEFT JOIN hosts ON hosts.ip = traffic.ip
                WHERE traffic.minute BETWEEN $from AND $to)
            , f AS (SELECT * FROM t WHERE {string.Join(" AND ", conditions)})
            , s AS (SELECT * FROM f WHERE minute BETWEEN $selectedFrom AND $selectedTo)
            """;

        return new Source(source, [.. args], from, to, selectedFrom, selectedTo);
    }

    public TrafficReport Report(DateTimeOffset now, ReportQuery query)
    {
        var (source, parameters, from, to, selectedFrom, selectedTo) = Select(now, query);
        lock (_gate)
        {
            List<TrafficPoint> Graph(string table, long first, long last)
            {
                var length = (int)(last - first + 1);
                var bucket = Math.Max(1, (length + MaxPoints - 1) / MaxPoints);
                var sums = Query(
                        $"{source} SELECT (minute - {first}) / {bucket} AS slot, sum(down), sum(up) FROM {table} GROUP BY slot",
                        r => (Slot: r.GetInt32(0), Down: r.GetInt64(1), Up: r.GetInt64(2)), parameters)
                    .ToDictionary(p => p.Slot);

                return Enumerable.Range(0, (length + bucket - 1) / bucket)
                    .Select(i =>
                    {
                        sums.TryGetValue(i, out var p);
                        return new TrafficPoint(DateTimeOffset.FromUnixTimeSeconds((first + i * bucket) * 60), p.Down, p.Up);
                    })
                    .ToList();
            }

            // One pass over the selection, the lists are grouped here instead of by four more statements.
            var rows = Grouped(source, parameters);

            var apps = Group(rows, r => r.App);
            var hosts = Group(rows, r => r.Host);
            var types = Group(rows, r => r.Type);
            var countries = Group(rows, r => r.Country);

            int Limit(UsageKind kind) => query.Expanded?.Contains(kind) == true ? MaxRows : ShortRows;

            var lan = rows.Where(r => r.Country == GeoIpDatabase.LocalNetwork).ToList();
            var selectionStart = DateTimeOffset.FromUnixTimeSeconds(selectedFrom * 60);

            return new TrafficReport(query.RangeMinutes,
                DateTimeOffset.FromUnixTimeSeconds(from * 60), now, Graph("f", from, to),
                selectionStart,
                selectedTo == to ? now : DateTimeOffset.FromUnixTimeSeconds(selectedTo * 60),
                Graph("s", selectedFrom, selectedTo),
                [.. apps.Take(Limit(UsageKind.App)).Select(g =>
                    new UsageRow(g.Key, g.Top.AppName, g.Top.Path, g.Down, g.Up, g.Country))],
                // Several addresses can share a name, so hosts are grouped by name.
                // The icon and the tooltip show the application that exchanged the most with the host.
                [.. hosts.Take(Limit(UsageKind.Host)).Select(g =>
                    new UsageRow(g.Key, g.Key, g.Top.Path, g.Down, g.Up, g.Country, g.Top.AppName))],
                [.. types.Take(Limit(UsageKind.Type)).Select(g => new UsageRow(g.Key, g.Key, null, g.Down, g.Up, g.Country))],
                // The map needs every country, however short its list on screen is.
                [.. countries.Select(g => new UsageRow(g.Key, g.Key, null, g.Down, g.Up, g.Key))],
                rows.Sum(r => r.Down), rows.Sum(r => r.Up), lan.Sum(r => r.Down), lan.Sum(r => r.Up),
                apps.Count, hosts.Count, types.Count,
                Query("""
                    SELECT time, kind, subject, message FROM events
                    WHERE important AND time BETWEEN $first AND $last ORDER BY time DESC LIMIT 200
                    """,
                    r => new TimelineEvent(DateTimeOffset.FromUnixTimeSeconds(r.GetInt64(0)), (LogKind)r.GetInt32(1),
                        r.GetString(2), r.GetString(3)),
                    ("$first", from * 60), ("$last", now.ToUnixTimeSeconds())));
        }
    }

    private List<Traffic> Grouped(string source, (string, object)[] parameters) => Query(
        $"""
        {source}
        SELECT app, app_name, path, host, type, country, sum(down), sum(up) FROM s
        GROUP BY app, host, type, country
        """,
        r => new Traffic(r.GetString(0), r.GetString(1), r.IsDBNull(2) ? null : r.GetString(2), r.GetString(3),
            r.GetString(4), r.GetString(5), r.GetInt64(6), r.GetInt64(7)),
        parameters);

    /// <summary>The selected part of what the screen shows, biggest first.</summary>
    public List<ExportRow> Export(DateTimeOffset now, ReportQuery query)
    {
        var source = Select(now, query);
        lock (_gate)
        {
            return Grouped(source.Sql, source.Parameters)
                .OrderByDescending(r => r.Down + r.Up)
                .Take(MaxExportRows)
                .Select(r => new ExportRow(r.AppName, r.Path, r.Host, r.Type, r.Country, r.Down, r.Up))
                .ToList();
        }
    }

    private sealed record Traffic(
        string App, string AppName, string? Path, string Host, string Type, string Country, long Down, long Up);

    /// <param name="Top">A row of the application with the most traffic within the group.</param>
    private sealed record Usage(string Key, long Down, long Up, Traffic Top, string Country);

    private static List<Usage> Group(List<Traffic> rows, Func<Traffic, string> key) => rows
        .GroupBy(key)
        .Select(g => new Usage(
            g.Key,
            g.Sum(r => r.Down),
            g.Sum(r => r.Up),
            g.GroupBy(r => r.App).MaxBy(a => a.Sum(r => r.Down + r.Up))!.First(),
            g.GroupBy(r => r.Country).MaxBy(c => c.Sum(r => r.Down + r.Up))!.Key))
        .OrderByDescending(u => u.Down + u.Up)
        .ToList();

    public void Prune(DateTimeOffset olderThan)
    {
        lock (_gate)
            Execute("DELETE FROM traffic WHERE minute < $minute", ("$minute", olderThan.ToUnixTimeSeconds() / 60));
    }

    public const int DefaultRetentionDays = 31, MaxRetentionDays = 366;

    public int RetentionDays
    {
        get
        {
            lock (_gate)
            {
                var stored = Query("SELECT value FROM settings WHERE name = 'retention'", r => r.GetString(0));
                return stored.Count > 0 && int.TryParse(stored[0], out var days) ? days : DefaultRetentionDays;
            }
        }
        set
        {
            lock (_gate)
                Execute("INSERT INTO settings VALUES('retention', $value) ON CONFLICT(name) DO UPDATE SET value = $value",
                    ("$value", Math.Clamp(value, 1, MaxRetentionDays).ToString()));
        }
    }

    /// <summary>
    /// Forgets traffic, host names and the log. Known applications and devices stay,
    /// otherwise every one of them would be announced as new again.
    /// </summary>
    public void ClearHistory()
    {
        lock (_gate)
        {
            Execute("DELETE FROM traffic; DELETE FROM hosts; DELETE FROM events;");
            // Without this the deleted rows stay readable in the file.
            Execute("VACUUM;");
        }
    }

    // ---------- data plan ----------

    public DataPlan Plan
    {
        get
        {
            lock (_gate)
            {
                return Enum.TryParse<PlanPeriod>(Setting("plan.period"), out var period)
                    && long.TryParse(Setting("plan.bytes"), out var bytes)
                    && int.TryParse(Setting("plan.day"), out var day)
                    ? new DataPlan(period, bytes, day)
                    : DataPlan.None;
            }
        }
        set
        {
            lock (_gate)
            {
                Set("plan.period", value.Period.ToString());
                Set("plan.bytes", Math.Max(0, value.LimitBytes).ToString());
                Set("plan.day", Math.Clamp(value.ResetDay, 1, 28).ToString());
                // A new limit deserves new warnings.
                Set("plan.warned", "");
            }
        }
    }

    /// <summary>Start of the period that was warned about, and the level reached.</summary>
    public (long Period, int Level) Warned
    {
        get
        {
            lock (_gate)
            {
                var parts = (Setting("plan.warned") ?? "").Split(' ');
                return parts.Length == 2 && long.TryParse(parts[0], out var period) && int.TryParse(parts[1], out var level)
                    ? (period, level)
                    : default;
            }
        }
        set
        {
            lock (_gate)
                Set("plan.warned", $"{value.Period} {value.Level}");
        }
    }

    /// <summary>Traffic that left the local network since the given moment.</summary>
    public long InternetBytes(DateTimeOffset since)
    {
        lock (_gate)
        {
            return Query("SELECT coalesce(sum(down + up), 0) FROM traffic WHERE minute >= $minute AND country <> $lan",
                r => r.GetInt64(0),
                ("$minute", since.ToUnixTimeSeconds() / 60), ("$lan", GeoIpDatabase.LocalNetwork))[0];
        }
    }

    /// <summary>History shorter than the plan's period would make the plan count too little.</summary>
    public int KeptDays => Plan.LimitBytes > 0 ? Math.Max(RetentionDays, DefaultRetentionDays + 1) : RetentionDays;

    private string? Setting(string name) =>
        Query("SELECT value FROM settings WHERE name = $name", r => r.GetString(0), ("$name", name)).FirstOrDefault();

    private void Set(string name, string value) =>
        Execute("INSERT INTO settings VALUES($name, $value) ON CONFLICT(name) DO UPDATE SET value = $value",
            ("$name", name), ("$value", value));

    /// <summary>What the system watcher saw last, null before the first look.</summary>
    public string? Seen(string name)
    {
        lock (_gate)
            return Setting($"seen.{name}");
    }

    public void SetSeen(string name, string value)
    {
        lock (_gate)
            Set($"seen.{name}", value);
    }

    public bool AutoScan
    {
        get
        {
            lock (_gate)
                return Setting("autoscan") == "1";
        }
        set
        {
            lock (_gate)
                Set("autoscan", value ? "1" : "0");
        }
    }

    // ---------- applications ----------

    /// <summary>Remembers the application and tells whether it is new or has a different version.</summary>
    public (bool IsNew, string? PreviousVersion) SeeApp(string key, AppIdentity app, DateTimeOffset now)
    {
        lock (_gate)
        {
            var known = Query("SELECT version FROM apps WHERE key = $key",
                r => r.IsDBNull(0) ? null : r.GetString(0), ("$key", key));

            Execute("""
                INSERT INTO apps VALUES($key, $name, $path, $version, $time)
                ON CONFLICT(key) DO UPDATE SET name = $name, version = coalesce($version, version)
                """,
                ("$key", key), ("$name", app.Name), ("$path", (object?)app.Path ?? DBNull.Value),
                ("$version", (object?)app.Version ?? DBNull.Value), ("$time", now.ToUnixTimeSeconds()));

            if (known.Count == 0)
                return (true, null);

            var changed = known[0] is { } previous && app.Version is not null && previous != app.Version;
            return (false, changed ? known[0] : null);
        }
    }

    // ---------- log ----------

    public LogEvent AddEvent(DateTimeOffset time, LogKind kind, string subject, string message, string? path, bool important)
    {
        lock (_gate)
        {
            var id = Query("""
                INSERT INTO events(time, kind, subject, message, path, important)
                VALUES($time, $kind, $subject, $message, $path, $important) RETURNING id
                """,
                r => r.GetInt64(0),
                ("$time", time.ToUnixTimeSeconds()), ("$kind", (int)kind), ("$subject", subject),
                ("$message", message), ("$path", (object?)path ?? DBNull.Value), ("$important", important))[0];

            return new LogEvent(id, time, kind, subject, message, path, important, false);
        }
    }

    public List<LogEvent> Events(bool importantOnly, string? search)
    {
        lock (_gate)
        {
            return Query("""
                SELECT id, time, kind, subject, message, path, important, read FROM events
                WHERE (important OR NOT $important)
                  AND ($search = '' OR instr(lower(subject), $search) > 0 OR instr(lower(message), $search) > 0)
                ORDER BY id DESC LIMIT 500
                """,
                r => new LogEvent(r.GetInt64(0), DateTimeOffset.FromUnixTimeSeconds(r.GetInt64(1)), (LogKind)r.GetInt32(2),
                    r.GetString(3), r.GetString(4), r.IsDBNull(5) ? null : r.GetString(5), r.GetBoolean(6), r.GetBoolean(7)),
                ("$important", importantOnly), ("$search", search?.Trim().ToLowerInvariant() ?? ""));
        }
    }

    public int UnreadCount()
    {
        lock (_gate)
            return Query("SELECT count(*) FROM events WHERE important AND NOT read", r => r.GetInt32(0))[0];
    }

    public void MarkAllRead()
    {
        lock (_gate)
            Execute("UPDATE events SET read = 1 WHERE NOT read");
    }

    // ---------- devices ----------

    /// <summary>
    /// Stores a scan result and tells what changed. A device counts as gone after two scans without it,
    /// because a sleeping phone often misses one.
    /// </summary>
    public ScanChanges SaveScan(string network, IReadOnlyList<ScannedDevice> devices, DateTimeOffset now)
    {
        lock (_gate)
        {
            using var transaction = _db.BeginTransaction();
            var known = Query("SELECT mac, ip, name, type, system, away FROM devices WHERE network = $network",
                    r => (Device: new ScannedDevice(r.GetString(0), r.GetString(1), r.GetString(2), r.GetString(3),
                        r.GetString(4)), Away: r.GetBoolean(5)),
                    ("$network", network))
                .ToDictionary(d => d.Device.Mac);

            var router = devices.FirstOrDefault(d => d.Type == DeviceTypes.Router)?.Mac ?? "";
            foreach (var d in devices)
            {
                Execute("""
                    INSERT INTO devices(network, mac, ip, name, type, system, first_seen, last_seen, router)
                    VALUES($network, $mac, $ip, $name, $type, $system, $time, $time, $router)
                    ON CONFLICT(network, mac) DO UPDATE SET
                        ip = $ip, name = $name, type = $type, system = $system, last_seen = $time, missed = 0, away = 0,
                        router = $router
                    """,
                    ("$network", network), ("$mac", d.Mac), ("$ip", d.Ip), ("$name", d.Name), ("$type", d.Type),
                    ("$system", d.System), ("$time", now.ToUnixTimeSeconds()), ("$router", router));
            }

            var present = devices.Select(d => d.Mac).ToHashSet();
            var left = new List<ScannedDevice>();

            // Only devices of the router that answered can be missed: without it the scan looked elsewhere.
            if (router.Length > 0)
            {
                var here = Query("SELECT mac FROM devices WHERE network = $network AND router = $router",
                    r => r.GetString(0), ("$network", network), ("$router", router)).ToHashSet();
                foreach (var (mac, (device, away)) in known)
                {
                    if (present.Contains(mac) || away || !here.Contains(mac))
                        continue;

                    var missed = Query("""
                        UPDATE devices SET missed = missed + 1, away = (missed + 1 >= 2)
                        WHERE network = $network AND mac = $mac RETURNING missed
                        """,
                        r => r.GetInt32(0), ("$network", network), ("$mac", mac))[0];
                    if (missed == 2)
                        left.Add(device);
                }
            }

            transaction.Commit();

            // The very first scan of a network only records what is already there.
            return new ScanChanges(
                known.Count == 0 ? [] : devices.Where(d => !known.ContainsKey(d.Mac)).ToList(),
                left,
                devices.Where(d => known.TryGetValue(d.Mac, out var k) && k.Away).ToList());
        }
    }

    public List<NetworkDevice> Devices(string network, DateTimeOffset? scannedAt)
    {
        var scanned = scannedAt?.ToUnixTimeSeconds();
        lock (_gate)
        {
            return Query("""
                SELECT mac, ip, name, type, system, first_seen, last_seen FROM devices
                WHERE network = $network ORDER BY last_seen DESC, ip
                """,
                r => new NetworkDevice(r.GetString(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4),
                    DateTimeOffset.FromUnixTimeSeconds(r.GetInt64(5)), DateTimeOffset.FromUnixTimeSeconds(r.GetInt64(6)),
                    r.GetInt64(6) == scanned),
                ("$network", network));
        }
    }

    // ---------- helpers ----------

    private void Execute(string sql, params (string Name, object Value)[] args)
    {
        using var command = Command(sql, args);
        command.ExecuteNonQuery();
    }

    private List<T> Query<T>(string sql, Func<SqliteDataReader, T> map, params (string Name, object Value)[] args)
    {
        using var command = Command(sql, args);
        using var reader = command.ExecuteReader();
        var result = new List<T>();
        while (reader.Read())
            result.Add(map(reader));
        return result;
    }

    private SqliteCommand Command(string sql, (string Name, object Value)[] args)
    {
        var command = _db.CreateCommand();
        command.CommandText = sql;
        foreach (var (name, value) in args)
            command.Parameters.AddWithValue(name, value);
        return command;
    }

    public void Dispose() => _db.Dispose();
}
