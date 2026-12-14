using System.Runtime.Versioning;
using Microsoft.Win32;

namespace DataGateNetLens.App.Services;

/// <summary>
/// The installer starts the program for every user. A user without administrator rights cannot
/// remove that entry, so turning it off is remembered and the started copy leaves at once.
/// </summary>
public static class Autostart
{
    private const string RunKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
    private const string Name = "DataGateNetLens";

    public static bool Supported => OperatingSystem.IsWindows();

    public static bool IsEnabled(UserSettings settings) =>
        OperatingSystem.IsWindows() && !settings.AutostartOff && (Has(Registry.CurrentUser) || Has(Registry.LocalMachine));

    public static void Set(UserSettings settings, bool enabled)
    {
        if (!OperatingSystem.IsWindows())
            return;

        settings.AutostartOff = !enabled;
        settings.Save();
        using var run = Registry.CurrentUser.CreateSubKey(RunKey);
        // A second entry next to the installer's one would only start the program twice.
        if (enabled && !Has(Registry.LocalMachine))
            run.SetValue(Name, $"\"{Environment.ProcessPath}\" {Program.TrayArgument}");
        else
            run.DeleteValue(Name, throwOnMissingValue: false);
    }

    [SupportedOSPlatform("windows")]
    private static bool Has(RegistryKey root)
    {
        using var run = root.OpenSubKey(RunKey);
        return run?.GetValue(Name) is not null;
    }
}
