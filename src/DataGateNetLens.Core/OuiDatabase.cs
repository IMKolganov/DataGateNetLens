using System.Globalization;
using System.IO.Compression;

namespace DataGateNetLens.Core;

/// <summary>Maker of a network card by the first half of its address, from the public IEEE registry.</summary>
public sealed class OuiDatabase
{
    /// <summary>Phones and computers make up such an address themselves, so it names no maker.</summary>
    public const string RandomAddress = "random";

    private readonly Dictionary<int, string> _vendors;

    private OuiDatabase(Dictionary<int, string> vendors) => _vendors = vendors;

    public static OuiDatabase Empty { get; } = new([]);

    public int Count => _vendors.Count;

    public static OuiDatabase Load(string gzipPath)
    {
        if (!File.Exists(gzipPath))
            return Empty;

        using var reader = new StreamReader(new GZipStream(File.OpenRead(gzipPath), CompressionMode.Decompress));
        return Parse(reader);
    }

    /// <summary>Lines of six hexadecimal digits, a tab and the name.</summary>
    public static OuiDatabase Parse(TextReader reader)
    {
        var vendors = new Dictionary<int, string>(45_000);
        while (reader.ReadLine() is { } line)
        {
            if (line.Length > 7 && line[6] == '\t'
                && int.TryParse(line.AsSpan(0, 6), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var prefix))
                vendors[prefix] = line[7..];
        }

        return new OuiDatabase(vendors);
    }

    public string Lookup(string mac)
    {
        var digits = string.Concat(mac.Where(char.IsAsciiHexDigit));
        if (digits.Length < 6
            || !int.TryParse(digits.AsSpan(0, 6), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var prefix))
            return "";

        // The second bit of the first byte marks an address that was not assigned by the registry.
        return (prefix & 0x020000) != 0 ? RandomAddress : _vendors.GetValueOrDefault(prefix, "");
    }
}
