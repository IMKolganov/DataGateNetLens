namespace DataGateNetLens.Core;

/// <summary>Fake traffic for UI work without administrator rights (service flag --demo).</summary>
public sealed class SimulatedTrafficMonitor : ITrafficMonitor, IProcessResolver, IHostNameResolver
{
    // Invented names, so that nobody takes the demo for what real programs do. The files only lend their icons.
    private static readonly (string Name, string File)[] Apps =
    [
        ("Demo Browser", "explorer.exe"), ("Demo Terminal", "System32/cmd.exe"),
        ("Demo Messenger", "System32/notepad.exe"), ("Demo Monitor", "System32/Taskmgr.exe"),
        ("Demo Remote", "System32/mstsc.exe"), ("Demo Updater", "regedit.exe"),
        ("Demo Backup", "System32/mmc.exe"),
    ];

    private static readonly (string Ip, string Name, int Port)[] Hosts =
    [
        ("8.8.8.8", "dns.google", 53),
        ("142.250.74.78", "video.example.com", 443),
        ("140.82.121.4", "git.example.com", 443),
        ("185.199.108.133", "cdn.example.net", 443),
        ("51.158.1.1", "vpn.example.fr", 1194),
        ("133.242.1.1", "game.example.jp", 27015),
        ("200.160.2.3", "mirror.example.br", 80),
        ("196.25.1.1", "backup.example.za", 443),
        ("192.168.1.1", "router.lan", 5353),
    ];

    private Timer? _timer;
    private int _ticks;

    public event Action<TrafficEvent>? Traffic;

    public string Status => MonitorStatus.Demo;

    public void Start() => _timer = new Timer(_ =>
    {
        // Applications join one by one so that "first activity" events keep appearing for a while.
        var count = Math.Min(Apps.Length, 3 + Interlocked.Increment(ref _ticks) / 100);
        var app = Random.Shared.Next(count);
        var host = Hosts[Random.Shared.Next(2) == 0 ? app % Hosts.Length : Random.Shared.Next(Hosts.Length)];
        // Now and then one of many small hosts, so that the host list is long enough to be cut.
        if (Random.Shared.Next(6) == 0)
            host = ($"203.0.113.{Random.Shared.Next(1, 60)}", "", 443);
        var direction = Random.Shared.Next(4) == 0 ? TrafficDirection.Upload : TrafficDirection.Download;
        var burst = Random.Shared.Next(40) == 0 ? 20 : 1;

        Traffic?.Invoke(new TrafficEvent(app, direction, Random.Shared.Next(500, 60_000) * burst,
            host.Ip, host.Port, 50_000));
    }, null, 0, 100);

    public AppIdentity Resolve(int processId) => new(Apps[processId].Name, Locate(Apps[processId].File), "1.0");

    internal IReadOnlyList<ProcessUsage> Usage(ResourceSample machine) => Apps
        .Select((app, i) =>
        {
            var share = (Apps.Length - i) / 40.0 * (0.8 + Random.Shared.NextDouble() * 0.4);
            return new ProcessUsage(app.Name, Locate(app.File), machine.CpuPercent * share,
                (long)(machine.MemoryUsed * share / 2), (long)(machine.DiskRead * share),
                (long)(machine.DiskWrite * share), machine.GpuPercent * share, (long)(machine.GpuMemory * share),
                1 + i % 3);
        })
        .ToList();

    private static string? Locate(string file)
    {
        var path = Path.GetFullPath(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), file));
        return OperatingSystem.IsWindows() && File.Exists(path) ? path : null;
    }

    public string Resolve(string address) =>
        Hosts.FirstOrDefault(h => h.Ip == address).Name ?? address;

    public void Dispose() => _timer?.Dispose();
}

/// <summary>The load of the real machine, divided between the invented programs of the demo.</summary>
public sealed class SimulatedResourceSampler(IResourceSampler machine, SimulatedTrafficMonitor programs) : IResourceSampler
{
    public ResourceSample? Sample() => machine.Sample() is { } sample
        ? sample with { Processes = programs.Usage(sample) }
        : null;
}

/// <summary>An invented system that changes its settings one after another, to show every kind of alert.</summary>
public sealed class SimulatedSystemProbe : ISystemProbe
{
    private int _reads;

    public SystemState Read()
    {
        var n = ++_reads;
        return new SystemState(
            new Dictionary<string, string> { ["Demo Ethernet"] = n < 4 ? "192.168.1.1" : "203.0.113.53" },
            new Dictionary<string, string> { ["demo"] = n < 6 ? "" : "proxy.example.com:8080" },
            n is < 8 or >= 11,
            "hosts",
            n < 9 ? "1" : "2",
            n < 12 ? ["Demo Network Adapter"] : ["Demo Network Adapter", "Demo VPN Adapter"],
            n < 7 ? [] : [new RemoteSession(2, "DEMO-LAPTOP", "demo")]);
    }
}

/// <summary>An invented home network, one of whose devices goes away and returns.</summary>
public sealed class SimulatedNetworkScanner : INetworkScanner
{
    private int _scans;

    public string NetworkName => "Demo Network";

    public Task<IReadOnlyList<ScannedDevice>> ScanAsync(CancellationToken token)
    {
        var n = ++_scans;
        List<ScannedDevice> devices =
        [
            new("28:6F:B9:00:00:01", "192.168.1.1", "router.lan", DeviceTypes.Router, ""),
            new("E8:0A:B9:00:00:02", "192.168.1.10", "demo-computer", DeviceTypes.ThisComputer, "Windows"),
            new("DA:A1:19:00:00:03", "192.168.1.23", "demo-phone", DeviceTypes.Device, ""),
        ];
        if (n is 1 or >= 4)
            devices.Add(new("38:E2:CA:00:00:04", "192.168.1.40", "demo-printer", DeviceTypes.Device, ""));
        if (n >= 2)
            devices.Add(new("78:46:5F:00:00:05", "192.168.1.51", "", DeviceTypes.Device, ""));
        return Task.FromResult<IReadOnlyList<ScannedDevice>>(devices);
    }
}
