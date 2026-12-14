using System.ComponentModel;
using System.Diagnostics;
using Microsoft.Win32;

namespace DataGateNetLens.App.Services;

public static class ServiceControl
{
    private const string Name = "DataGateNetLens";

    public static bool IsInstalled()
    {
        if (!OperatingSystem.IsWindows())
            return false;

        using var key = Registry.LocalMachine.OpenSubKey($@"SYSTEM\CurrentControlSet\Services\{Name}");
        return key is not null;
    }

    /// <summary>Starting a service needs administrator rights, so Windows asks for them.</summary>
    public static void Start()
    {
        try
        {
            Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "sc.exe"), $"start {Name}")
            {
                UseShellExecute = true,
                Verb = "runas",
                WindowStyle = ProcessWindowStyle.Hidden,
            });
        }
        catch (Win32Exception)
        {
            // the user declined the request for rights
        }
    }
}
