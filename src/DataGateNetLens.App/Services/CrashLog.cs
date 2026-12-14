using Avalonia.Threading;

namespace DataGateNetLens.App.Services;

/// <summary>Unexpected errors go to a file, otherwise a program without a console fails silently.</summary>
public static class CrashLog
{
    private const long MaxBytes = 1_000_000;

    public static void Attach()
    {
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Write(e.ExceptionObject);
        TaskScheduler.UnobservedTaskException += (_, e) => Write(e.Exception);
    }

    /// <summary>An error in one handler of the window should not take the tray icon with it.</summary>
    public static void AttachUi() => Dispatcher.UIThread.UnhandledException += (_, e) =>
    {
        Write(e.Exception);
        e.Handled = true;
    };

    private static void Write(object error)
    {
        try
        {
            var path = UserData.File("app.log");
            Directory.CreateDirectory(UserData.Folder);
            if (new FileInfo(path) is { Exists: true, Length: > MaxBytes })
                File.Delete(path);
            File.AppendAllText(path, $"{DateTimeOffset.Now:O} {error}{Environment.NewLine}");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // there is nowhere left to report it
        }
    }
}
