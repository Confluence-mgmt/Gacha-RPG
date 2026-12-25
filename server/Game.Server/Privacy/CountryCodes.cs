using System.Collections.Frozen;
using System.Globalization;

namespace Game.Server.Privacy;

/// <summary>From the codes of the stores to the two letters of regions.json. The list is the one of .NET (ICU).</summary>
public static class CountryCodes
{
    private static readonly FrozenDictionary<string, string> Known = Load();

    /// <summary>All of them, with two and with three letters.</summary>
    public static int Count => Known.Count;

    /// <summary>Null for everything that is no country: nothing, "XX", "ZZ", "EU", "T1". A country that .NET does not know is unknown too.</summary>
    public static string? Read(string? code) => code is { Length: 2 or 3 } ? Known.GetValueOrDefault(code.ToUpperInvariant()) : null;

    private static FrozenDictionary<string, string> Load()
    {
        var all = CultureInfo.GetCultures(CultureTypes.SpecificCultures).Select(culture => new RegionInfo(culture.Name))
            .Where(region => region is { TwoLetterISORegionName.Length: 2, ThreeLetterISORegionName.Length: 3 }
                && region.TwoLetterISORegionName.All(char.IsAsciiLetterUpper) && region.ThreeLetterISORegionName.All(char.IsAsciiLetterUpper))
            .DistinctBy(region => region.TwoLetterISORegionName).ToArray();
        return all.Select(region => (Code: region.TwoLetterISORegionName, region.TwoLetterISORegionName))
            .Concat(all.Select(region => (Code: region.ThreeLetterISORegionName, region.TwoLetterISORegionName)))
            .ToFrozenDictionary(pair => pair.Code, pair => pair.TwoLetterISORegionName);
    }
}
