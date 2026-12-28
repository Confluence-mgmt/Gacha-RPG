using Game.Config;
using Game.Server.Hosting;
using Game.Server.Summon;
using Newtonsoft.Json.Linq;
using static Game.Server.Tests.Summon.HeroSamples;
using static Game.Server.Tests.Summon.SummonSamples;

namespace Game.Server.Tests.Summon;

/// <summary>T-144: the hero of a banner comes to the standard banner by a date in the unit.</summary>
public sealed class BannerTests
{
    [Fact]
    public void JoinsTheStandard()
    {
        var day = Moment.Read("2027-09-13T04:00:00Z");
        var book = Book(Files());
        book.Check();
        var (before, after) = (book.Find("std_a", day.AddTicks(-1)), book.Find("std_a", day));
        Assert.Equal(["u5", "u4"], before.Row.Pool);
        Assert.Equal(["u5", "u4", Hero], after.Row.Pool);
        // The page and the roller of that moment, and the page of a moment ago buys nothing any more.
        static string[] Best(OpenBanner banner) => [.. banner.Rules.Show().Rows[0].Each[0].Items.Select(i => $"{i.Id} {i.Percent}")];
        Assert.Equal(["u5 13.0000"], Best(before));
        Assert.Equal(["u5 6.5000", "uw 6.5000"], Best(after));
        Assert.Equal(["uw", "u5"], new[] { 0, 1 }.Select(which => after.Rules.Pull(SummonCounters.New, 1, InTurn(0, which)).Results[0].Id));
        Assert.NotEqual(before.Version, after.Version);
        Assert.Equal(after.Version, book.Find("std_a", day.AddYears(3)).Version);
        var ready = SummonCounters.New with { Pulls = 60 };
        Assert.Equal(PullTier.Star5, after.Rules.Choose(ready, false, Hero));
        Assert.Throws<ArgumentException>(() => before.Rules.Choose(ready, false, Hero));
        // The list says the same, and the other kinds stay as they are.
        Assert.Contains(Hero, book.Open(day).Single(b => b.Row.Id == "std_a").Row.Pool);
        Assert.Equal(["u5", "u4"], book.Find(Id, While).Row.Pool);

        // Named in the pool as well, once its day has come: still one of it.
        var both = JObject.Parse(Files().Text("banners")!);
        ((JArray)both["banners"]!.Single(b => (string?)b["id"] == "std_a")["pool"]!).Add(Hero);
        Assert.Equal(["u5", "u4", Hero], Book(Files().With("banners", both.ToString())).Find("std_a", day).Row.Pool);
    }

    /// <summary>What is wrong only from that day on stops the server today, not in half a year.</summary>
    [Fact]
    public void ADayThatWouldBreakABannerIsSeenAtTheStart()
    {
        var banners = JObject.Parse(Files().Text("banners")!);
        var standard = banners["banners"]!.Single(b => (string?)b["id"] == "std_a");
        (standard["ratesBp"], standard["pool"], standard["multiFloor"]) = (new JObject { ["star4"] = 10_000 }, new JArray("u4"), "star4");
        var book = Book(Files().With("banners", banners.ToString()));
        Assert.Equal("std_a", book.Find("std_a", While).Row.Id);
        Assert.Contains("can never come", Assert.Throws<ArgumentException>(book.Check).Message);
    }

    /// <summary>T-184: nor does somebody who comes one day help a banner that has nobody until then.</summary>
    [Fact]
    public void ABannerThatIsEmptyUntilThatDayIsSeenAtTheStart()
    {
        var banners = JObject.Parse(Files().Text("banners")!);
        banners["banners"]!.Single(b => (string?)b["id"] == "std_a")["pool"] = new JArray("u4");
        var book = Book(Files().With("banners", banners.ToString()));
        Assert.Equal(["u4", Hero], book.Find("std_a", Moment.Read("2027-09-13T04:00:00Z")).Row.Pool);
        Assert.Contains("a tier has no pool", Assert.Throws<ArgumentException>(book.Check).Message);
    }

    /// <summary>T-184: 5 stars as the best one are not the hero as the best one, so the two never count together.</summary>
    [Fact]
    public void TheCountOfAHeroIsNotForAnyFiveStars()
    {
        var banners = JObject.Parse(Files().Text("banners")!);
        var other = (JObject)banners["banners"]!.Single(b => (string?)b["id"] == Id).DeepClone();
        (other["id"], other["ratesBp"], other["featuredShareBp"]) = ("ba_other", new JObject { ["star5"] = 700, ["star4"] = 9300 }, 5000);
        ((JArray)banners["banners"]!).Add(other);
        Assert.Contains("shares the group", Assert.Throws<ArgumentException>(Book(Files().With("banners", banners.ToString())).Check).Message);
        other["carryGroup"] = "another";
        Book(Files().With("banners", banners.ToString())).Check();
    }

    /// <summary>T-184: only a limited banner promises a day. What is kept is in one order, so the same config is never written twice.</summary>
    [Fact]
    public void WhatIsKept()
    {
        var config = ConfigLoader.Load(Files());
        var times = BannerTime.Of(config, SummonTerms.From(config));
        Assert.Equal(times.Select(time => time.Id).Order(StringComparer.Ordinal), times.Select(time => time.Id));
        Assert.Equal((Id, Hero, Moment.Read("2027-09-13T04:00:00Z")), Assert.Single(times, time => (time.Hero ?? (object?)time.Standard) != null) is var one ? (one.Id, one.Hero, one.Standard) : default);
        // A standard banner that shows somebody off says nothing about a day.
        var banners = JObject.Parse(Files().Text("banners")!);
        var standard = banners["banners"]!.Single(b => (string?)b["id"] == "std_a");
        (standard["featured"], standard["featuredShareBp"]) = (Hero, 5000);
        config = ConfigLoader.Load(Files().With("banners", banners.ToString()));
        Assert.Null(BannerTime.Of(config, SummonTerms.From(config)).Single(time => time.Id == "std_a").Standard);
        Assert.Null(new SummonBook(config, SummonTerms.From(config), Microsoft.Extensions.Logging.Abstractions.NullLogger<SummonBook>.Instance).Find("std_a", While).StandardFrom);
    }

    /// <summary>The day is on the page, so it is a part of what was seen.</summary>
    [Fact]
    public void TheDayIsShown()
    {
        var info = SummonReplies.Info(HeroSamples.Banner, new(new Dictionary<(BannerKind, string), SummonCounters>(), false));
        Assert.Equal(Moment.Read("2027-09-13T04:00:00Z").ToUnixTimeMilliseconds(), info.StandardFromMs);
        Assert.NotEqual(HeroSamples.Banner.Version, Book(Files("2027-09-12T04:00:00Z")).Find(Id, While).Version);
        Assert.Equal(0, SummonReplies.Info(Book(Files()).Find("std_a", While), new(new Dictionary<(BannerKind, string), SummonCounters>(), false)).StandardFromMs);
    }

    [Theory]
    [InlineData("2027-09-12T04:00:00Z", null)]
    [InlineData("2027-09-13T04:00:00Z", null)]
    [InlineData("2027-09-13T04:00:01Z", "may only move earlier")]
    [InlineData(null, "may only move earlier")]
    public void TheDayNeverMovesLaterWhileItIsOpen(string? next, string? problem)
    {
        static BannerTime[] Of(ConfigFiles files) => ConfigLoader.Load(files) is var config ? BannerTime.Of(config, SummonTerms.From(config)) : [];
        var units = JObject.Parse(Files().Text("units")!);
        ((JObject)units["units"]!.Single(u => (string?)u["id"] == Hero)).Property("standardFrom")!.Remove();
        if (next != null) units["units"]!.Single(u => (string?)u["id"] == Hero)["standardFrom"] = next;
        var (old, now) = (Of(Files()), Of(Files().With("units", units.ToString())));
        if (problem == null) BannerTime.CheckFollow(now, old, While);
        else Assert.Contains(problem, Assert.Throws<ArgumentException>(() => BannerTime.CheckFollow(now, old, While)).Message);
        // Rows of before the change have no such day, and that promised nothing.
        BannerTime.CheckFollow(now, old.Select(time => time with { Standard = null }), While);
        Assert.Null(System.Text.Json.JsonSerializer.Deserialize<BannerTime>("""{ "Id": "b", "Starts": null, "Ends": null }""")!.Standard);
    }
}
