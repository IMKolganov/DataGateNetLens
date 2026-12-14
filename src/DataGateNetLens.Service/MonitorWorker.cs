using DataGateNetLens.Core;

namespace DataGateNetLens.Service;

public sealed class MonitorWorker(
    ITrafficMonitor monitor,
    IResourceSampler resources,
    TrafficCollector collector,
    NetLensStore store,
    DeviceScanService scanner,
    PlanWatcher plan,
    PipeServer server,
    SystemWatchService system,
    ILogger<MonitorWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        monitor.Traffic += OnTraffic;
        monitor.Start();
        logger.LogInformation("{Status}", monitor.Status);
        store.AddEvent(DateTimeOffset.Now, LogKind.Monitoring, "NetLens", monitor.Status, null, false);

        var accept = server.RunAsync(stoppingToken);
        var autoScan = scanner.RunAutoScanAsync(stoppingToken);
        var watch = system.RunAsync(stoppingToken);
        var pruned = DateTimeOffset.MinValue;
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            var now = DateTimeOffset.Now;
            if (now - pruned > TimeSpan.FromHours(1))
            {
                store.Prune(now - TimeSpan.FromDays(store.KeptDays));
                pruned = now;
            }

            var state = collector.Tick(now, monitor.Status, resources.Sample());
            var events = state.NewEvents.Concat(scanner.TakeNewEvents()).Concat(system.TakeNewEvents()).ToList();
            var (used, limit, warning) = plan.Check(now);
            if (warning is not null)
                events.Add(warning);
            server.Broadcast(new ServerMessage(Live: state with { NewEvents = events, PlanUsed = used, PlanLimit = limit }));

            if (accept.IsFaulted)
                await accept;
            if (autoScan.IsFaulted)
                await autoScan;
            if (watch.IsFaulted)
                await watch;
        }
    }

    private void OnTraffic(TrafficEvent e) => collector.Add(e);
}
