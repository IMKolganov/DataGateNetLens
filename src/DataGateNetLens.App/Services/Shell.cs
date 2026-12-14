using System.ComponentModel;
using System.Diagnostics;

namespace DataGateNetLens.App.Services;

public static class Shell
{
    public static void OpenFolder(string folder) => Run(folder);

    /// <summary>Opens the folder of a file with the file selected.</summary>
    public static void Reveal(string file)
    {
        if (OperatingSystem.IsWindows())
            Run("explorer.exe", $"/select,\"{file}\"");
        else
            Run(Path.GetDirectoryName(file)!);
    }

    private static void Run(string target, string arguments = "")
    {
        try
        {
            Process.Start(new ProcessStartInfo(target, arguments) { UseShellExecute = true });
        }
        catch (Exception e) when (e is Win32Exception or FileNotFoundException)
        {
            // nothing to show if it is gone
        }
    }
}
