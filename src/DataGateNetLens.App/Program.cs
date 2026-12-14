using Avalonia;
using DataGateNetLens.App.Services;

namespace DataGateNetLens.App;

internal static class Program
{
    /// <summary>Starts hidden in the tray, used by autostart.</summary>
    public const string TrayArgument = "--tray";

    public static SingleInstance? Instance { get; private set; }

    [STAThread]
    public static void Main(string[] args)
    {
        UserData.Demo = args.Contains("--demo");
        CrashLog.Attach();
        var tray = args.Contains(TrayArgument);
        if (tray && UserSettings.Load().AutostartOff)
            return;

        using var instance = SingleInstance.TryAcquire(askToShow: !tray);
        if (instance is null)
            return;

        Instance = instance;
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UsePlatformDetect().LogToTrace();
}
