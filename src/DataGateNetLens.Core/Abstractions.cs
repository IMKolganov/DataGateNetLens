namespace DataGateNetLens.Core;

/// <summary>Source of per-process traffic. Windows: ETW. Linux: eBPF.</summary>
public interface ITrafficMonitor : IDisposable
{
    event Action<TrafficEvent>? Traffic;

    /// <summary>Human readable state, including the reason a start failed.</summary>
    string Status { get; }

    void Start();
}

public interface IProcessResolver
{
    AppIdentity Resolve(int processId);

    /// <summary>Called when the platform sees a process start, before it can send anything.</summary>
    void Started(int processId, string imageName) { }
}

/// <summary>Turns a remote address into the name the application asked for.</summary>
public interface IHostNameResolver
{
    /// <summary>Returns the known name, or the address itself while the name is unknown.</summary>
    string Resolve(string address);
}

public interface IResourceSampler
{
    ResourceSample? Sample();
}

public sealed record ScannedDevice(string Mac, string Ip, string Name, string Type, string System);

public interface INetworkScanner
{
    string NetworkName { get; }
    Task<IReadOnlyList<ScannedDevice>> ScanAsync(CancellationToken token);
}
