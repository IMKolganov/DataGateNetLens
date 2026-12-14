using System.Collections.Concurrent;
using DataGateNetLens.Core;

namespace DataGateNetLens.Service;

/// <summary>Runs network scans on request or on a timer and logs devices that appear.</summary>
public sealed class DeviceScanService(
    INetworkScanner scanner, NetLensStore store, OuiDatabase vendors, ILogger<DeviceScanService> logger)
{
    private static readonly TimeSpan AutoScanInterval = TimeSpan.FromMinutes(5);

    private readonly ConcurrentQueue<LogEvent> _newEvents = new();
    private readonly SemaphoreSlim _scanning = new(1);
    private DateTimeOffset? _scannedAt;

    public bool AutoScan
    {
        get => store.AutoScan;
        set => store.AutoScan = value;
    }

    public DeviceList Current() => new(scanner.NetworkName, _scanning.CurrentCount == 0, AutoScan, _scannedAt,
        store.Devices(scanner.NetworkName, _scannedAt).Select(d => d with { Vendor = vendors.Lookup(d.Mac) }).ToList());

    public IEnumerable<LogEvent> TakeNewEvents()
    {
        while (_newEvents.TryDequeue(out var e))
            yield return e;
    }

    public async Task ScanAsync(CancellationToken token)
    {
        if (!await _scanning.WaitAsync(0, token))
            return;

        try
        {
            var network = scanner.NetworkName;
            var devices = await scanner.ScanAsync(token);
            var now = DateTimeOffset.FromUnixTimeSeconds(DateTimeOffset.Now.ToUnixTimeSeconds());

            var changes = store.SaveScan(network, devices, now);
            Report(LogKind.NewDevice, changes.New);
            Report(LogKind.DeviceLeft, changes.Left);
            Report(LogKind.DeviceBack, changes.Back);

            void Report(LogKind kind, IReadOnlyList<ScannedDevice> changed)
            {
                foreach (var d in changed)
                {
                    var vendor = vendors.Lookup(d.Mac);
                    var name = d.Name.Length > 0 ? d.Name
                        : vendor.Length > 0 && vendor != OuiDatabase.RandomAddress ? $"{vendor} ({d.Ip})" : d.Ip;
                    _newEvents.Enqueue(store.AddEvent(now, kind, name, $"{network}: {d.Ip}, {d.Mac}", null, true));
                }
            }

            _scannedAt = now;
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            logger.LogError(e, "Network scan failed");
        }
        finally
        {
            _scanning.Release();
        }
    }

    public async Task RunAutoScanAsync(CancellationToken token)
    {
        using var timer = new PeriodicTimer(AutoScanInterval);
        while (await timer.WaitForNextTickAsync(token))
        {
            if (AutoScan)
                await ScanAsync(token);
        }
    }
}
