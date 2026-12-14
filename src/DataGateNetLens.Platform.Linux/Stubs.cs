using DataGateNetLens.Core;

namespace DataGateNetLens.Platform.Linux;

/// <summary>Placeholder. Plan: eBPF probes on tcp/udp send and receive, per process.</summary>
public sealed class EbpfTrafficMonitor : ITrafficMonitor
{
    public event Action<TrafficEvent>? Traffic { add { } remove { } }

    public string Status => MonitorStatus.Unsupported;

    public void Start() { }

    public void Dispose() { }
}

public sealed class ProcfsProcessResolver : IProcessResolver
{
    public AppIdentity Resolve(int processId)
    {
        try
        {
            var path = new FileInfo($"/proc/{processId}/exe").LinkTarget;
            if (path is not null)
                return new AppIdentity(Path.GetFileName(path), path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }

        return new AppIdentity($"PID {processId}", null);
    }
}

/// <summary>Placeholders until procfs sampling and ARP scanning are written.</summary>
public sealed class NoResourceSampler : IResourceSampler
{
    public ResourceSample? Sample() => null;
}

public sealed class NoNetworkScanner : INetworkScanner
{
    public string NetworkName => "";

    public Task<IReadOnlyList<ScannedDevice>> ScanAsync(CancellationToken token) =>
        Task.FromResult<IReadOnlyList<ScannedDevice>>([]);
}

public sealed class NoSystemProbe : ISystemProbe
{
    public SystemState Read() => new(new Dictionary<string, string>(), new Dictionary<string, string>(), null, "", null, null, []);
}
