using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using Avalonia.Media.Imaging;

namespace DataGateNetLens.App.Services;

/// <summary>Icons taken from the executables themselves. Null means the UI shows a letter instead.</summary>
public static class AppIcons
{
    private static readonly Dictionary<string, Bitmap?> Cache = new(StringComparer.OrdinalIgnoreCase);

    public static Bitmap? Get(string? path)
    {
        if (path is null || !OperatingSystem.IsWindows())
            return null;

        if (!Cache.TryGetValue(path, out var icon))
            Cache[path] = icon = Load(path);
        return icon;
    }

    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    private static Bitmap? Load(string path)
    {
        try
        {
            if (!File.Exists(path))
                return null;

            using var icon = System.Drawing.Icon.ExtractAssociatedIcon(path);
            if (icon is null)
                return null;

            using var image = icon.ToBitmap();
            using var stream = new MemoryStream();
            image.Save(stream, ImageFormat.Png);
            stream.Position = 0;
            return new Bitmap(stream);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException
            or ExternalException)
        {
            return null;
        }
    }
}
