using System.IO;
using System.IO.Compression;

namespace DataGateNetLens.Installer;

/// <summary>File side of the installation, kept free of Windows APIs so that it can be tested.</summary>
internal static class Deployment
{
    public static readonly string[] Parts = ["App", "Service"];

    private static readonly string[] Markers = [@"App\DataGateNetLens.exe", @"Service\DataGateNetLens.Service.exe"];

    /// <summary>
    /// The service runs as SYSTEM, so it may live only where ordinary users cannot write,
    /// and uninstalling must never be able to delete somebody else's files.
    /// </summary>
    public static string ValidateTarget(string input, string programFiles)
    {
        if (string.IsNullOrWhiteSpace(input) || !Path.IsPathFullyQualified(input.Trim()))
            throw new InvalidOperationException(InstallerText.T("ErrorFullPath"));

        var target = Path.TrimEndingDirectorySeparator(Path.GetFullPath(input.Trim()));
        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(programFiles)) + Path.DirectorySeparatorChar;
        if (!target.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(InstallerText.T("ErrorOutside", programFiles));

        if (Directory.Exists(target) && Directory.EnumerateFileSystemEntries(target).Any() && !IsInstallation(target))
            throw new InvalidOperationException(InstallerText.T("ErrorForeign"));

        return target;
    }

    /// <summary>Whether installing would replace a newer version with an older one.</summary>
    public static bool IsDowngrade(string? installed, string setup) =>
        System.Version.TryParse(installed, out var old) && System.Version.TryParse(setup, out var fresh) && fresh < old;

    public static bool IsInstallation(string directory) =>
        Markers.Any(marker => File.Exists(Path.Combine(directory, marker.Replace('\\', Path.DirectorySeparatorChar))));

    public static void Unpack(Stream zip, string destination, IProgress<double>? progress = null)
    {
        var root = Path.GetFullPath(destination) + Path.DirectorySeparatorChar;
        DeleteDirectory(destination);
        using var archive = new ZipArchive(zip, ZipArchiveMode.Read);
        for (var i = 0; i < archive.Entries.Count; i++)
        {
            var entry = archive.Entries[i];
            var path = Path.GetFullPath(Path.Combine(destination, entry.FullName));
            if (!path.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException(InstallerText.T("ErrorPackagePath", entry.FullName));

            if (entry.Name.Length > 0)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                entry.ExtractToFile(path);
            }

            progress?.Report((i + 1) * 100.0 / archive.Entries.Count);
        }

        foreach (var part in Parts)
        {
            if (!Directory.Exists(Path.Combine(destination, part)))
                throw new InvalidDataException(InstallerText.T("ErrorPackagePart", part));
        }
    }

    /// <summary>
    /// Replaces the installed parts with the unpacked ones. The old files are kept aside until
    /// everything has moved and come back if anything fails.
    /// </summary>
    public static void Swap(string staged, string target)
    {
        var old = Path.Combine(target, ".old");
        DeleteDirectory(old);
        Directory.CreateDirectory(old);
        var moved = new List<(string From, string To)>();
        try
        {
            foreach (var part in Parts)
            {
                var current = Path.Combine(target, part);
                if (Directory.Exists(current))
                    Move(current, Path.Combine(old, part), moved);
                Move(Path.Combine(staged, part), current, moved);
            }
        }
        catch
        {
            foreach (var (from, to) in moved.AsEnumerable().Reverse())
                Directory.Move(to, from);
            throw;
        }

        DeleteDirectory(old);
        DeleteDirectory(staged);
    }

    public static void DeleteDirectory(string path)
    {
        if (Directory.Exists(path))
            Directory.Delete(path, recursive: true);
    }

    // An antivirus may hold a freshly written or just closed file for a moment.
    private static void Move(string from, string to, List<(string, string)> moved)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                Directory.Move(from, to);
                moved.Add((from, to));
                return;
            }
            catch (Exception ex) when (attempt < 10 && ex is IOException or UnauthorizedAccessException)
            {
                Thread.Sleep(300);
            }
        }
    }
}
