namespace DataGateNetLens.Core;

/// <summary>Turns raw packet events into live state, history rows and log entries.</summary>
public sealed class TrafficCollector(
    IProcessResolver processes,
    IHostNameResolver hosts,
    GeoIpDatabase geoIp,
    NetLensStore store)
{
    private const int SparkSeconds = 60;
    private const int RecentSeconds = 300;
    private const int MaxHostsPerApp = 20;

    private sealed class App(AppIdentity identity)
    {
        public AppIdentity Identity = identity;
        public long Down, Up, TotalDown, TotalUp;
        public List<string> Addresses { get; } = [];
        public Queue<long> Spark { get; } = new();
    }

    private readonly Lock _gate = new();
    private readonly Dictionary<string, App> _apps = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<(string App, string Ip, string Type), (long Down, long Up)> _pending = [];
    private readonly Queue<TrafficPoint> _recent = new();
    private readonly List<(string Key, AppIdentity Identity, string Address, int Port)> _seen = [];

    public void Add(in TrafficEvent e)
    {
        var identity = processes.Resolve(e.ProcessId);
        var key = identity.Key;
        var type = TrafficTypes.Describe(e.RemotePort, e.LocalPort);
        var (down, up) = e.Direction == TrafficDirection.Download ? (e.Bytes, 0) : (0, e.Bytes);

        lock (_gate)
        {
            if (!_apps.TryGetValue(key, out var app))
            {
                _apps[key] = app = new App(identity);
                _seen.Add((key, identity, e.RemoteAddress, e.RemotePort));
            }

            app.Down += down;
            app.Up += up;
            app.TotalDown += down;
            app.TotalUp += up;

            if (!app.Addresses.Contains(e.RemoteAddress))
            {
                app.Addresses.Insert(0, e.RemoteAddress);
                if (app.Addresses.Count > MaxHostsPerApp)
                    app.Addresses.RemoveAt(MaxHostsPerApp);
            }

            var pending = _pending.GetValueOrDefault((key, e.RemoteAddress, type));
            _pending[(key, e.RemoteAddress, type)] = (pending.Down + down, pending.Up + up);
        }
    }

    /// <summary>Call once per second.</summary>
    public LiveState Tick(DateTimeOffset now, string status, ResourceSample? resources)
    {
        List<LiveApp> apps;
        List<(string Key, AppIdentity Identity, string Address, int Port)> seen;
        Dictionary<(string App, string Ip, string Type), (long Down, long Up)> pending;
        long down = 0, up = 0;

        lock (_gate)
        {
            apps = [];
            foreach (var app in _apps.Values)
            {
                app.Spark.Enqueue(app.Down + app.Up);
                if (app.Spark.Count > SparkSeconds)
                    app.Spark.Dequeue();

                down += app.Down;
                up += app.Up;
                apps.Add(new LiveApp(app.Identity.Name, app.Identity.Path, app.Identity.Version,
                    app.Down, app.Up, app.TotalDown, app.TotalUp,
                    app.Addresses.Select(a => new HostRef(hosts.Resolve(a), geoIp.Lookup(a))).ToList(),
                    [.. app.Spark], app.Identity.Service));
                app.Down = app.Up = 0;
            }

            _recent.Enqueue(new TrafficPoint(now, down, up));
            if (_recent.Count > RecentSeconds)
                _recent.Dequeue();

            seen = [.. _seen];
            _seen.Clear();
            pending = new(_pending);
            _pending.Clear();
        }

        // Database work stays outside the lock so the capture thread never waits for the disk.
        // Applications go first because history rows are joined to them.
        var events = seen.Select(s => Register(s, now)).OfType<LogEvent>().ToList();
        Save(now, pending);

        return new LiveState(now, status, down, up,
            [.. apps.OrderByDescending(a => a.Down + a.Up).ThenByDescending(a => a.TotalDown + a.TotalUp)],
            resources, events, store.UnreadCount());
    }

    public TrafficReport Report(DateTimeOffset now, ReportQuery query)
    {
        var report = store.Report(now, query);
        if (query.RangeMinutes > RecentSeconds / 60 || !string.IsNullOrWhiteSpace(query.Search)
            || query.Filters is { Count: > 0 })
            return report;

        // Minute rows are too coarse for the shortest range, so it uses the per second history.
        lock (_gate)
        {
            var padding = Enumerable.Range(0, RecentSeconds - _recent.Count)
                .Select(i => new TrafficPoint(now.AddSeconds(i - RecentSeconds), 0, 0));
            TrafficPoint[] seconds = [.. padding, .. _recent];
            var start = now.AddSeconds(-RecentSeconds);
            return report with
            {
                OverviewFrom = start,
                Overview = seconds,
                From = query.From > start ? query.From.Value : start,
                To = query.To ?? now,
                Points = [.. seconds.Where(p => !(p.Time < query.From) && !(p.Time > query.To))],
            };
        }
    }

    private LogEvent? Register((string Key, AppIdentity Identity, string Address, int Port) s, DateTimeOffset now)
    {
        var (isNew, previousVersion) = store.SeeApp(s.Key, s.Identity, now);

        if (isNew)
            return store.AddEvent(now, LogKind.FirstActivity, s.Identity.Name,
                $"{hosts.Resolve(s.Address)}:{s.Port}", s.Identity.Path, true);

        return previousVersion is null
            ? null
            : store.AddEvent(now, LogKind.AppChanged, s.Identity.Name,
                $"{previousVersion} → {s.Identity.Version}", s.Identity.Path, true);
    }

    private void Save(DateTimeOffset now, Dictionary<(string App, string Ip, string Type), (long Down, long Up)> pending)
    {
        var minute = now.ToUnixTimeSeconds() / 60;
        var rows = new Dictionary<TrafficKey, (long Down, long Up)>();
        var names = new Dictionary<string, string>();

        foreach (var ((app, ip, type), value) in pending)
        {
            rows[new TrafficKey(minute, app, ip, type, geoIp.Lookup(ip))] = value;
            var name = hosts.Resolve(ip);
            if (name != ip)
                names[ip] = name;
        }

        store.AddTraffic(rows, names);
    }
}
