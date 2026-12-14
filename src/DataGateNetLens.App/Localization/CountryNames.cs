using System.Text.Json;
using DataGateNetLens.Core;

namespace DataGateNetLens.App.Localization;

/// <summary>
/// Country names in the chosen language. Russian ones come from the map file, which has no very small
/// countries, those keep the English name.
/// </summary>
public static class CountryNames
{
    private static readonly Lazy<IReadOnlyDictionary<string, string>> Russian = new(Load);

    public static string Get(string code) => code switch
    {
        GeoIpDatabase.LocalNetwork => Strings.T("LocalNetwork"),
        GeoIpDatabase.Unknown or "" => Strings.T("UnknownCountry"),
        _ => Strings.Language == Strings.Russian && Russian.Value.TryGetValue(code, out var name)
            ? name
            : GeoIpDatabase.CountryName(code),
    };

    private static IReadOnlyDictionary<string, string> Load()
    {
        var names = new Dictionary<string, string>();
        var path = Path.Combine(AppContext.BaseDirectory, "data", "countries.geojson");
        if (!File.Exists(path))
            return names;

        using var document = JsonDocument.Parse(File.ReadAllBytes(path));
        foreach (var feature in document.RootElement.GetProperty("features").EnumerateArray())
        {
            var properties = feature.GetProperty("properties");
            if (properties.GetProperty("ISO_A2_EH").GetString() is { Length: 2 } code
                && properties.GetProperty("NAME_RU").GetString() is { Length: > 0 } name)
                names.TryAdd(code, name);
        }

        return names;
    }
}
