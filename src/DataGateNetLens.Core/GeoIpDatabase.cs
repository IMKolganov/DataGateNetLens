using System.Globalization;
using System.IO.Compression;
using System.Net;
using System.Net.Sockets;

namespace DataGateNetLens.Core;

/// <summary>
/// Country by address from the DB-IP Lite CSV (CC BY 4.0, https://db-ip.com).
/// IPv4 is kept in IPv4-mapped form so both families share one sorted table.
/// </summary>
public sealed class GeoIpDatabase
{
    public const string LocalNetwork = "LAN";
    public const string Unknown = "ZZ";

    private readonly UInt128[] _starts;
    private readonly UInt128[] _ends;
    private readonly string[] _codes;

    private GeoIpDatabase(UInt128[] starts, UInt128[] ends, string[] codes) =>
        (_starts, _ends, _codes) = (starts, ends, codes);

    public static GeoIpDatabase Empty { get; } = new([], [], []);

    public static GeoIpDatabase Load(string gzipCsvPath)
    {
        if (!File.Exists(gzipCsvPath))
            return Empty;

        using var reader = new StreamReader(new GZipStream(File.OpenRead(gzipCsvPath), CompressionMode.Decompress));
        return Parse(reader);
    }

    public static GeoIpDatabase Parse(TextReader reader)
    {
        var rows = new List<(UInt128 Start, UInt128 End, string Code)>(700_000);
        var codes = new Dictionary<string, string>();

        while (reader.ReadLine() is { } line)
        {
            var parts = line.Split(',');
            if (parts.Length < 3 || !IPAddress.TryParse(parts[0], out var start) || !IPAddress.TryParse(parts[1], out var end))
                continue;

            if (!codes.TryGetValue(parts[2], out var code))
                codes[parts[2]] = code = parts[2];

            rows.Add((ToNumber(start), ToNumber(end), code));
        }

        rows.Sort((a, b) => a.Start.CompareTo(b.Start));
        return new GeoIpDatabase(
            [.. rows.Select(r => r.Start)], [.. rows.Select(r => r.End)], [.. rows.Select(r => r.Code)]);
    }

    public string Lookup(string address)
    {
        if (!IPAddress.TryParse(address, out var ip))
            return Unknown;
        if (Addresses.IsLocalNetwork(ip))
            return LocalNetwork;

        var value = ToNumber(ip);
        var index = Array.BinarySearch(_starts, value);
        if (index < 0)
            index = ~index - 1;

        return index >= 0 && value <= _ends[index] ? _codes[index] : Unknown;
    }

    /// <summary>English name of a country code.</summary>
    public static string CountryName(string code)
    {
        try
        {
            return new RegionInfo(code).EnglishName;
        }
        catch (ArgumentException)
        {
            return code;
        }
    }

    private static UInt128 ToNumber(IPAddress address)
    {
        if (address.AddressFamily == AddressFamily.InterNetwork)
            address = address.MapToIPv6();

        UInt128 value = 0;
        foreach (var b in address.GetAddressBytes())
            value = (value << 8) | b;
        return value;
    }
}
