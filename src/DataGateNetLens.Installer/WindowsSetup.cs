using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.ServiceProcess;
using Microsoft.Win32;

namespace DataGateNetLens.Installer;

internal sealed record InstallOptions(string Folder, bool StartMenu, bool Desktop, bool Autostart);

/// <summary>Everything that changes the system: service, registry, shortcuts and folder rights.</summary>
internal static class WindowsSetup
{
    private const string ServiceName = "DataGateNetLens";
    public const string ProductName = "DataGate NetLens";
    private const string Publisher = "DataGate";
    private const string SetupFileName = "DataGateNetLensSetup.exe";
    private const string UninstallKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\DataGateNetLens";
    private const string RunKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";

    public static string Version => typeof(WindowsSetup).Assembly.GetName().Version!.ToString(3);

    public static string ProgramFiles => Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);

    public static string DefaultFolder => Path.Combine(ProgramFiles, ProductName);

    private static string DataFolder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "DataGateNetLens");

    private static string StartMenuLink => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), ProductName + ".lnk");

    private static string DesktopLink => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory), ProductName + ".lnk");

    public static string? InstalledFolder()
    {
        using var key = Registry.LocalMachine.OpenSubKey(UninstallKey);
        return key?.GetValue("InstallLocation") as string;
    }

    public static string? InstalledVersion()
    {
        using var key = Registry.LocalMachine.OpenSubKey(UninstallKey);
        return key?.GetValue("DisplayVersion") as string;
    }

    // Settings of the user who runs the setup; other users of the computer keep theirs.
    private static string UserSettingsFolder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DataGateNetLens");

    public static string InstalledUi(string folder) => Path.Combine(folder, "App", "DataGateNetLens.exe");

    private static string LanguageFile(string folder) => Path.Combine(folder, "App", "language.txt");

    public static string? InstalledLanguage()
    {
        var folder = InstalledFolder();
        if (folder is null || !File.Exists(LanguageFile(folder)))
            return null;

        var text = File.ReadAllText(LanguageFile(folder)).Trim();
        return text is InstallerText.English or InstallerText.Russian ? text : null;
    }

    public static void Install(InstallOptions options, Action<string> log, IProgress<double> progress)
    {
        var target = Deployment.ValidateTarget(options.Folder, ProgramFiles);
        using var payload = Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.zip")
            ?? throw new InvalidOperationException(InstallerText.T("LogNoPayload"));

        log(InstallerText.T("LogFolder", target));
        log(InstallerText.T("LogUnpack"));
        Directory.CreateDirectory(target);
        var staged = Path.Combine(target, ".new");
        Deployment.Unpack(payload, staged, new Progress<double>(p => progress.Report(p * 0.7)));

        log(InstallerText.T("LogStopOld"));
        StopService();
        try
        {
            StopUi(target);
            log(InstallerText.T("LogReplace"));
            Deployment.Swap(staged, target);
        }
        catch
        {
            TryStartService();
            throw;
        }

        progress.Report(80);
        File.WriteAllText(LanguageFile(target), InstallerText.Language);
        var setup = Path.Combine(target, SetupFileName);
        if (!string.Equals(Environment.ProcessPath, setup, StringComparison.OrdinalIgnoreCase))
            File.Copy(Environment.ProcessPath!, setup, overwrite: true);

        log(InstallerText.T("LogSecureData"));
        SecureDataFolder();

        log(InstallerText.T("LogService"));
        RegisterService(Path.Combine(target, "Service", "DataGateNetLens.Service.exe"));
        progress.Report(90);

        log(InstallerText.T("LogShortcuts"));
        var ui = InstalledUi(target);
        SetShortcut(StartMenuLink, ui, options.StartMenu);
        SetShortcut(DesktopLink, ui, options.Desktop);
        using (var run = Registry.LocalMachine.CreateSubKey(RunKey))
        {
            if (options.Autostart)
                run.SetValue(ServiceName, $"\"{ui}\" --tray");
            else
                run.DeleteValue(ServiceName, throwOnMissingValue: false);
        }

        RegisterUninstallEntry(target, setup);
        progress.Report(100);
        log(InstallerText.T("LogDone"));
    }

    public static void Uninstall(bool removeData, Action<string> log)
    {
        var folder = InstalledFolder() ?? Path.GetDirectoryName(Environment.ProcessPath)!;
        var target = Deployment.ValidateTarget(folder, ProgramFiles);

        log(InstallerText.T("LogRemoveService"));
        StopService();
        if (FindService() is { } service)
        {
            service.Dispose();
            Run("sc.exe", "delete", ServiceName);
        }

        StopUi(target);

        log(InstallerText.T("LogRemoveEntries"));
        File.Delete(StartMenuLink);
        File.Delete(DesktopLink);
        // The program itself may have added autostart for this user.
        foreach (var root in new[] { Registry.LocalMachine, Registry.CurrentUser })
        {
            using var run = root.OpenSubKey(RunKey, writable: true);
            run?.DeleteValue(ServiceName, throwOnMissingValue: false);
        }

        Registry.LocalMachine.DeleteSubKeyTree(UninstallKey, throwOnMissingSubKey: false);

        log(InstallerText.T("LogRemoveFiles"));
        foreach (var part in Deployment.Parts.Concat([".new", ".old"]))
            Deployment.DeleteDirectory(Path.Combine(target, part));

        if (removeData && Directory.Exists(DataFolder))
        {
            Deployment.DeleteDirectory(DataFolder);
            log(InstallerText.T("LogDataRemoved"));
        }
        else
        {
            log(InstallerText.T("LogDataKept", DataFolder));
        }

        if (removeData)
            Deployment.DeleteDirectory(UserSettingsFolder);

        RemoveSetupItself(target);
        log(InstallerText.T("LogRemoved"));
    }

    private static ServiceController? FindService() =>
        ServiceController.GetServices().FirstOrDefault(s =>
            string.Equals(s.ServiceName, ServiceName, StringComparison.OrdinalIgnoreCase));

    private static void StopService()
    {
        using var service = FindService();
        if (service is null || service.Status == ServiceControllerStatus.Stopped)
            return;

        if (service.Status != ServiceControllerStatus.StopPending)
            service.Stop();
        service.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(30));
    }

    private static void TryStartService()
    {
        try
        {
            using var service = FindService();
            service?.Start();
        }
        catch (InvalidOperationException)
        {
            // The original failure is the one worth reporting.
        }
    }

    // Only the installed copy is closed, a copy started from the sources stays.
    private static void StopUi(string target)
    {
        var prefix = target + Path.DirectorySeparatorChar;
        foreach (var process in Process.GetProcessesByName("DataGateNetLens"))
        {
            using (process)
            {
                if (process.MainModule?.FileName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) != true)
                    continue;
                process.Kill();
                process.WaitForExit(10_000);
            }
        }
    }

    // The service runs as SYSTEM, so ordinary users must not be able to plant or change its database.
    private static void SecureDataFolder()
    {
        var folder = Directory.CreateDirectory(DataFolder);
        if (folder.Attributes.HasFlag(FileAttributes.ReparsePoint))
            throw new InvalidOperationException(InstallerText.T("ErrorLink", DataFolder));

        Run("icacls.exe", DataFolder, "/setowner", "*S-1-5-32-544", "/T", "/Q");
        Run("icacls.exe", DataFolder, "/inheritance:r", "/grant:r",
            "*S-1-5-18:(OI)(CI)F", "*S-1-5-32-544:(OI)(CI)F", "/Q");
    }

    private static void RegisterService(string executable)
    {
        var binary = $"\"{executable}\"";
        bool exists;
        using (var service = FindService())
            exists = service is not null;

        Run("sc.exe", exists ? "config" : "create", ServiceName, "binPath=", binary, "start=", "auto",
            "DisplayName=", ProductName);
        Run("sc.exe", "description", ServiceName, InstallerText.T("ServiceDescription"));
        Run("sc.exe", "failure", ServiceName, "reset=", "86400", "actions=", "restart/5000/restart/30000/restart/60000");

        using var installed = FindService()!;
        installed.Start();
        installed.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(30));
    }

    private static void RegisterUninstallEntry(string target, string setup)
    {
        using var key = Registry.LocalMachine.CreateSubKey(UninstallKey);
        key.SetValue("DisplayName", ProductName);
        key.SetValue("DisplayVersion", Version);
        key.SetValue("Publisher", Publisher);
        key.SetValue("InstallLocation", target);
        key.SetValue("DisplayIcon", InstalledUi(target));
        key.SetValue("UninstallString", $"\"{setup}\" --uninstall");
        key.SetValue("QuietUninstallString", $"\"{setup}\" --uninstall --quiet");
        key.SetValue("NoModify", 1, RegistryValueKind.DWord);
        key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
        var size = new DirectoryInfo(target).EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length);
        key.SetValue("EstimatedSize", (int)(size / 1024), RegistryValueKind.DWord);
    }

    private static void SetShortcut(string path, string executable, bool wanted)
    {
        if (!wanted)
        {
            File.Delete(path);
            return;
        }

        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!)!;
        dynamic shortcut = shell.CreateShortcut(path);
        shortcut.TargetPath = executable;
        shortcut.WorkingDirectory = Path.GetDirectoryName(executable);
        shortcut.Description = ProductName;
        shortcut.Save();
    }

    // A running exe cannot delete itself, so a hidden command does it after we have exited.
    // Plain rmdir removes the folder only if nothing else is left in it.
    private static void RemoveSetupItself(string target)
    {
        var setup = Path.Combine(target, SetupFileName);
        if (!File.Exists(setup))
        {
            if (Directory.Exists(target) && !Directory.EnumerateFileSystemEntries(target).Any())
                Directory.Delete(target);
            return;
        }

        var system = Environment.SystemDirectory;
        Process.Start(new ProcessStartInfo(Path.Combine(system, "cmd.exe"))
        {
            // Retries while the window is still open, for up to an hour.
            Arguments = $"/d /c \"for /l %i in (1,1,1800) do @if exist \"{setup}\" " +
                        $"(del /f /q \"{setup}\" >nul 2>&1 & \"{system}\\ping.exe\" -n 3 127.0.0.1 >nul) " +
                        $"else (rmdir \"{target}\" >nul 2>&1 & exit)\"",
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = system,
        });
    }

    private static void Run(string tool, params string[] arguments)
    {
        var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, tool))
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
        };
        foreach (var argument in arguments)
            start.ArgumentList.Add(argument);

        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        if (process.ExitCode != 0)
            throw new InvalidOperationException(InstallerText.T("ErrorTool", tool, process.ExitCode, output.Trim()));
    }
}
