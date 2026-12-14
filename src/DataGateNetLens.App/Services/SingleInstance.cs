namespace DataGateNetLens.App.Services;

/// <summary>
/// Keeps one copy per Windows session. A second start asks the first one to show its window,
/// which matters because the autostarted copy sits in the tray.
/// </summary>
public sealed class SingleInstance : IDisposable
{
    private static string Name => UserData.Demo ? @"Local\DataGateNetLens.Demo" : @"Local\DataGateNetLens.App";

    private readonly EventWaitHandle? _show;
    private RegisteredWaitHandle? _waiting;

    private SingleInstance(EventWaitHandle? show) => _show = show;

    /// <summary>Returns null when another copy is already running and has been told to show itself.</summary>
    public static SingleInstance? TryAcquire(bool askToShow = true)
    {
        // Named events do not exist on Linux, there every start opens its own copy.
        if (!OperatingSystem.IsWindows())
            return new SingleInstance(null);

        var show = new EventWaitHandle(false, EventResetMode.AutoReset, Name, out var first);
        if (first)
            return new SingleInstance(show);

        // A second start by autostart must not pop the window up.
        if (askToShow)
            show.Set();
        show.Dispose();
        return null;
    }

    /// <param name="show">Called on a pool thread.</param>
    public void OnShowRequested(Action show)
    {
        if (_show is not null)
            _waiting = ThreadPool.RegisterWaitForSingleObject(_show, (_, _) => show(), null, Timeout.Infinite, false);
    }

    public void Dispose()
    {
        _waiting?.Unregister(null);
        _show?.Dispose();
    }
}
