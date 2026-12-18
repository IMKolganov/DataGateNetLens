namespace DataGateNetLens.Core;

public enum TrafficDirection { Download, Upload }

/// <summary>One packet or segment attributed to a process by the platform monitor.</summary>
public readonly record struct TrafficEvent(
    int ProcessId,
    TrafficDirection Direction,
    int Bytes,
    string RemoteAddress,
    int RemotePort,
    int LocalPort);

/// <param name="Service">
/// Set for a host process that runs Windows services (svchost). Each set of services is its own
/// application, otherwise everything they do is shown as one program.
/// </param>
public sealed record AppIdentity(string Name, string? Path, string? Version = null, string? Service = null)
{
    /// <summary>What tells applications apart: the program, and the services it hosts.</summary>
    public string Key => Service is null ? Path ?? Name : $"{Path ?? Name}#{Service}";
}

// ---------- live data, pushed every second ----------

public sealed record LiveApp(
    string Name,
    string? Path,
    string? Version,
    long Down,
    long Up,
    long TotalDown,
    long TotalUp,
    IReadOnlyList<HostRef> Hosts,
    IReadOnlyList<long> Spark,
    string? Service = null);

public sealed record HostRef(string Name, string Country);

public sealed record ResourceSample(
    DateTimeOffset Time,
    double CpuPercent,
    long MemoryUsed,
    long MemoryTotal,
    long DiskRead,
    long DiskWrite,
    double GpuPercent,
    long GpuMemory,
    IReadOnlyList<ProcessUsage>? Processes = null);

/// <summary>All processes of one program together. Read and Write are bytes per second.</summary>
public sealed record ProcessUsage(
    string Name, string? Path, double Cpu, long Memory, long Read, long Write,
    double Gpu, long GpuMemory, int Processes);

public sealed record LiveState(
    DateTimeOffset Time,
    string Status,
    long Down,
    long Up,
    IReadOnlyList<LiveApp> Apps,
    ResourceSample? Resources,
    IReadOnlyList<LogEvent> NewEvents,
    int UnreadCount,
    long PlanUsed = 0,
    long PlanLimit = 0);

// ---------- history ----------

public sealed record TrafficPoint(DateTimeOffset Time, long Down, long Up);

/// <param name="Key">What a filter on this row matches.</param>
public sealed record UsageRow(string Key, string Name, string? Path, long Down, long Up, string Country, string? Detail = null)
{
    public long Total => Down + Up;
}

public enum UsageKind { App, Host, Type, Country }

public sealed record UsageFilter(UsageKind Kind, string Value);

/// <param name="From">Start of the selected part of the range, null for the start of the range.</param>
/// <param name="To">End of the selected part, null to follow the present.</param>
/// <param name="Expanded">Lists to return in full instead of their first rows.</param>
public sealed record ReportQuery(
    int RangeMinutes,
    string? Search = null,
    IReadOnlyList<UsageFilter>? Filters = null,
    DateTimeOffset? From = null,
    DateTimeOffset? To = null,
    IReadOnlyList<UsageKind>? Expanded = null);

/// <summary>
/// Overview covers the whole range for the timeline. Points, the lists and the totals cover the
/// selected part of it. The counts include the rows a list was cut by.
/// </summary>
public sealed record TrafficReport(
    int RangeMinutes,
    DateTimeOffset OverviewFrom,
    DateTimeOffset OverviewTo,
    IReadOnlyList<TrafficPoint> Overview,
    DateTimeOffset From,
    DateTimeOffset To,
    IReadOnlyList<TrafficPoint> Points,
    IReadOnlyList<UsageRow> Apps,
    IReadOnlyList<UsageRow> Hosts,
    IReadOnlyList<UsageRow> Types,
    IReadOnlyList<UsageRow> Countries,
    long Down,
    long Up,
    long LanDown,
    long LanUp,
    int AppCount,
    int HostCount,
    int TypeCount,
    IReadOnlyList<TimelineEvent>? Events = null);

/// <summary>An important event, shown as a mark on the timeline.</summary>
public sealed record TimelineEvent(DateTimeOffset Time, LogKind Kind, string Subject, string Message);

/// <summary>One line of an export: what one application exchanged with one host.</summary>
public sealed record ExportRow(
    string App, string? Path, string Host, string Type, string Country, long Down, long Up);

// ---------- data plan ----------

public enum PlanPeriod { Day, Month }

/// <param name="LimitBytes">0 means there is no limit.</param>
/// <param name="ResetDay">Day of the month on which a monthly period starts, 1 to 28.</param>
public sealed record DataPlan(PlanPeriod Period, long LimitBytes, int ResetDay)
{
    public static readonly DataPlan None = new(PlanPeriod.Month, 0, 1);

    /// <summary>Local midnight on which the period containing <paramref name="now"/> began.</summary>
    public DateTimeOffset PeriodStart(DateTimeOffset now)
    {
        var day = now.LocalDateTime.Date;
        if (Period == PlanPeriod.Month)
        {
            var reset = Math.Clamp(ResetDay, 1, 28);
            var month = new DateTime(day.Year, day.Month, 1);
            day = (day.Day >= reset ? month : month.AddMonths(-1)).AddDays(reset - 1);
        }

        return new DateTimeOffset(DateTime.SpecifyKind(day, DateTimeKind.Local));
    }
}

// ---------- log ----------

// Stored as numbers, so new kinds go to the end.
public enum LogKind
{
    FirstActivity, AppChanged, NewDevice, Monitoring, DataLimit,
    RemoteDesktop, DnsChanged, ProxyChanged, InternetChanged, HostsChanged, AdaptersChanged, DeviceLeft, DeviceBack,
}

public sealed record LogEvent(
    long Id,
    DateTimeOffset Time,
    LogKind Kind,
    string Subject,
    string Message,
    string? Path,
    bool Important,
    bool Read);

// ---------- network scanner ----------

public sealed record NetworkDevice(
    string Mac,
    string Ip,
    string Name,
    string Type,
    string System,
    DateTimeOffset FirstSeen,
    DateTimeOffset LastSeen,
    bool Online,
    string Vendor = "");

public sealed record DeviceList(
    string Network,
    bool Scanning,
    bool AutoScan,
    DateTimeOffset? ScannedAt,
    IReadOnlyList<NetworkDevice> Devices);
