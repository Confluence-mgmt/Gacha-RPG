using Game.Config;
using Game.Server.Summon;
using Microsoft.Extensions.Logging.Abstractions;
using Newtonsoft.Json.Linq;

namespace Game.Server.Tests.Summon;

/// <summary>
/// The limited banner of /config with its own numbers, with made-up units and days, and with the chance for 4 stars: there are no 4-star heroes in /config yet.
/// The hero is uw, an awakened one. Every other number of it comes out of the file, none is typed here.
/// </summary>
internal static class HeroSamples
{
    public const string Id = "ba_limited_01", Hero = "uw";

    public static JObject Shipped { get; } = (JObject)ConfigLoader.Parse(TestConfig.Shipped, "banners")["banners"]!.Single(b => (string?)b["id"] == Id);

    /// <summary>In place of lim_a, with a group of its own.</summary>
    public static ConfigFiles Files(string standardFrom = "2027-09-13T04:00:00Z")
    {
        var files = SummonContent.Changed("lim_a", row =>
        {
            row.RemoveAll();
            foreach (var (key, value) in Shipped) row[key] = value!.DeepClone();
            // Of 100 who are no hero 93 have 4 stars, as section 10.2 has it. In /config they lie with the 5 stars until the first 4-star hero is there.
            row["ratesBp"] = JObject.Parse("""{ "hero": 100, "star5": 600, "star4": 9300 }""");
            (row["featured"], row["pool"], row["startsAt"], row["endsAt"], row["promisedFrom"]) = (Hero, new JArray("u5", "u4"), "2027-03-01T04:00:00Z", "2027-03-15T04:00:00Z", standardFrom);
        });
        var units = ConfigLoader.Parse(files, "units");
        units["units"]!.Single(u => (string?)u["id"] == Hero)["standardFrom"] = standardFrom;
        // It joins the standard banners on that day, so it is not in their pools before.
        var banners = ConfigLoader.Parse(files, "banners");
        foreach (var row in banners["banners"]!.Where(b => (string?)b["id"] == "std_a")) (row["pool"], row["choiceAfter"]) = (new JArray("u5", "u4"), 60);
        ((JObject)banners["banners"]!.Single(b => (string?)b["id"] == "std_b")).Remove();
        return files.With("units", units.ToString()).With("banners", banners.ToString());
    }

    public static SummonBook Book(ConfigFiles files)
    {
        var config = ConfigLoader.Load(files);
        return new(config, SummonTerms.From(config), NullLogger<SummonBook>.Instance);
    }

    /// <summary>A moment at which it is open.</summary>
    public static DateTimeOffset While { get; } = Moment.Read("2027-03-02T04:00:00Z");

    public static OpenBanner Banner { get; } = Book(Files()).Find(Id, While);
}
