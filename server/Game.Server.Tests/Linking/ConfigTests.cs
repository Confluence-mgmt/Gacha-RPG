using Game.Config;
using Game.Config.Validator;
using Game.Server.Daily;
using Game.Server.Privacy;
using Game.Server.Tests.Configs;
using Newtonsoft.Json.Linq;

namespace Game.Server.Tests.Linking;

public sealed class ConfigTests
{
    /// <summary>How long a login that was taken off opens its account stands in regions.json (ruling R81), and nonsense does not get in.</summary>
    [Fact]
    public void WayBackDays()
    {
        Assert.Equal(14, TermsWith(null).LinkWayBack!.Value.TotalDays);
        Assert.Equal(21, TermsWith(21).LinkWayBack!.Value.TotalDays);
        // The server starts with no config in which the validator finds something, and takes none live.
        Assert.Empty(new ConfigValidator().Check(FilesWith(1)));
        foreach (var wrong in new JToken[] { 0, -1, 91, 1.5, "14" }) Assert.Contains(new ConfigValidator().Check(FilesWith(wrong)), problem => problem.File == "regions");
        var root = ConfigLoader.Parse(TestConfig.Shipped, "regions");
        ((JObject)root["privacy"]!).Remove("linkWayBackDays");
        Assert.Contains(new ConfigValidator().Check(TestConfig.Shipped.With("regions", root.ToString())), problem => problem.File == "regions");
        // A version from before the value closes what needs it, and says so. No number of our own stands in its place.
        var terms = TermsWith(null) with { LinkWayBack = null };
        Assert.Contains(terms.Missing(), line => line.Contains("taken off", StringComparison.Ordinal));
        Assert.DoesNotContain(TermsWith(null).Missing(), line => line.Contains("taken off", StringComparison.Ordinal));
        Assert.Throws<ArgumentException>(() => new PrivacyRules(terms with { LinkWayBack = TimeSpan.Zero }));
    }

    private static PrivacyTerms TermsWith(JToken? days)
    {
        var config = ConfigLoader.Load(FilesWith(days));
        return PrivacyTerms.From(config, DailyRules.From(config));
    }

    private static ConfigFiles FilesWith(JToken? days)
    {
        var root = ConfigLoader.Parse(TestConfig.Shipped, "regions");
        if (days != null) root["privacy"]!["linkWayBackDays"] = days;
        return TestConfig.Shipped.With("regions", root.ToString());
    }
}
