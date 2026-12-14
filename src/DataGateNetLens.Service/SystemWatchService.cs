using System.Collections.Concurrent;
using DataGateNetLens.Core;

namespace DataGateNetLens.Service;

/// <summary>Looks at the system every few seconds, apart from the loop that counts traffic.</summary>
public sealed class SystemWatchService(ISystemProbe probe, SystemWatcher watcher, ILogger<SystemWatchService> logger)
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(5);

    private readonly ConcurrentQueue<LogEvent> _newEvents = new();

    public IEnumerable<LogEvent> TakeNewEvents()
    {
        while (_newEvents.TryDequeue(out var e))
            yield return e;
    }

    public async Task RunAsync(CancellationToken token)
    {
        using var timer = new PeriodicTimer(Interval);
        var last = DateTimeOffset.Now;
        while (await timer.WaitForNextTickAsync(token))
        {
            // A tick this late means the computer was asleep.
            var now = DateTimeOffset.Now;
            if (now - last > TimeSpan.FromMinutes(1))
                watcher.Resumed();
            last = now;

            try
            {
                foreach (var e in watcher.Check(now, probe.Read()))
                    _newEvents.Enqueue(e);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                // One unreadable setting must not stop traffic monitoring.
                logger.LogError(e, "Failed to check the system");
            }
        }
    }
}
