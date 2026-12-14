using Avalonia.Media.Imaging;

namespace DataGateNetLens.App.Services;

/// <summary>Flag pictures by two letter country code, null when there is none.</summary>
public static class Flags
{
    private static readonly Dictionary<string, Bitmap?> Cache = new(StringComparer.OrdinalIgnoreCase);

    public static Bitmap? Get(string code)
    {
        // Only two letters ever reach the file system, whatever the service sends.
        if (code.Length != 2 || !char.IsAsciiLetter(code[0]) || !char.IsAsciiLetter(code[1]))
            return null;

        if (!Cache.TryGetValue(code, out var flag))
        {
            var path = Path.Combine(AppContext.BaseDirectory, "data", "flags", code.ToLowerInvariant() + ".png");
            Cache[code] = flag = File.Exists(path) ? new Bitmap(path) : null;
        }

        return flag;
    }
}
