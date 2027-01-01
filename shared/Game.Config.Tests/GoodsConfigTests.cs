using System.Globalization;
using Game.Config.Validator;
using Newtonsoft.Json.Linq;

namespace Game.Config.Tests;

/// <summary>Luck, banners, shops and events: what the shipped rows say, and one sentence for each mistake.</summary>
public class GoodsConfigTests
{
    private static List<ConfigProblem> Check(ConfigFiles files) => [.. new ConfigValidator().Check(files)];

    private static GameConfig Shipped { get; } = ConfigLoader.Load(Sample.Shipped);

    private sealed record Case(string File, string Id, string Reason, params (string File, Action<JObject> Change)[] Changes)
    {
        public ConfigFiles Files { get; init; } = Sample.Shipped;
    }

    private static JToken Of(JToken list, string id) => list.Single(row => (string?)row["id"] == id);

    private static Case Luck(string reason, Action<JToken> change) => new("drops", "rules.luck", reason, ("drops", r => change(r["rules"]!["luck"]!)));

    private static Case Unit(string id, string reason, Action<JToken> change) => new("units", id, reason, ("units", r => change(Of(r["units"]!, id))));

    private static Case Farmed(string id, string reason) => Unit(id, reason, r => r["farmed"] = true) with { Files = Sample.Full };

    private static Case Banner(string reason, Action<JToken> change) => new("banners", "ba_equipment_01", reason, ("banners", r => change(Of(r["banners"]!, "ba_equipment_01"))));

    private static Case Limited(string reason, Action<JToken> change) => new("banners", "banner_launch_limited", reason, ("banners", r => change(r["banners"]![0]!))) { Files = Sample.Full };

    private static Case Shop(string shop, string id, string reason, Action<JToken> change) => new("shop", id, reason, ("shop", r => change(Of(r["shops"]!, shop))));

    private static Case Line(string shop, string line, string reason, Action<JToken> change) => Shop(shop, line, reason, s => change(Of(s["lines"]!, line)));

    private static Case Event(string reason, Action<JToken> change) => new("events", "ev_market_01", reason, ("events", r => change(Of(r["events"]!, "ev_market_01"))));

    /// <summary>The shipped event as one of the other form, with stages that are there.</summary>
    private static Case UnitEvent(string reason, Action<JToken> change) => Event(reason, e =>
    {
        ((JObject)e).Remove("currencyPerEnergy");
        (e["template"], e["unit"]) = ("unit", "u01");
        e["stages"] = new JArray(new[] { "s1_1", "s1_2", "s1_3", "s1_4", "fire_giant_advanced" }.Select(id => new JObject { ["stage"] = id, ["currency"] = 5, ["coopBoss"] = id == "fire_giant_advanced" }));
        change(e);
    });

    private static void Drop(JToken row, string key) => Assert.True(((JObject)row).Remove(key), key);

    private static readonly Dictionary<string, Func<Case>> Cases = new()
    {
        ["luck steps that do not rise"] = () => Luck("the step at 100 Luck with 3 slots is not above the one before it", r => r["steps"]![1]!["luck"] = 100),
        ["luck steps without more slots"] = () => Luck("the step at 120 Luck with 2 slots is not above the one before it", r => r["steps"]![1]!["slots"] = 2),
        ["more than sure before the first step"] = () => Luck("more than 100% before the first step at 100", r => r["chancePerLuckBp"] = 102),
        ["sure after the first step"] = () => Luck("sureFrom 100 is not below the first step at 100", r => r["sureFrom"] = 100),
        ["a guest above the host"] = () => Luck("301 Luck of a guest counts, more than the 300 of the host", r => r["guestCounts"] = 301),
        ["a step that nobody reaches"] = () => Luck("nobody reaches the step at 300", r => r["hostCounts"] = 299),
        ["a room smaller than the last step"] = () => Luck("the last step gives 9 slots, and a room has only 8", r => r["roomSlots"] = 8),
        ["no cap for some stars"] = () => Luck("has 0 caps for 4 stars", r => r["caps"]![1]!.Remove()),
        ["two caps for the same stars"] = () => Luck("has 2 caps for 3 stars", r => r["caps"]![1]!["stars"] = 3),
        ["farmed above summoned"] = () => Luck("a farmed unit with 5 stars gets more Luck", r => r["caps"]![2]!["farmed"] = 301),
        ["a start that falls"] = () => Luck("starts with 6 to 5 Luck", r => r["startLowest"] = 6),
        ["a start above a cap"] = () => Luck("starts with 1 to 61 Luck", r => r["startHighest"] = 61),

        ["a bought unit above a cap"] = () => new("shop", "rules.unitLuck", "starts with 61 Luck, which is above a cap", ("shop", r => r["rules"]!["unitLuck"] = 61)),
        ["a Luck table that is the one of the main item"] = () => new("stages", "fire_giant_advanced", "is one of its drops too", ("stages", r => Of(r["stages"]!, "fire_giant_advanced")["luckTable"] = Of(r["stages"]!, "fire_giant_advanced")["drops"]!.Last!.DeepClone())),
        ["a unit that is only sold"] = () => new("units", "u06", "so it is farmed", ("units", r => Drop(Of(r["units"]!, "u06"), "unearnable")),
            ("shop", r => Of(Of(r["shops"]!, "sh_tokens")["lines"]!, "tokens_break_stone")["gives"] = JArray.Parse("""[{ "kind": "unit", "id": "u06", "count": 1 }]"""))),
        ["a farmed starter"] = () => Farmed("u_other", "is farmed and a starter") with { Changes = [("units", r => (Of(r["units"]!, "u_other")["farmed"], Of(r["units"]!, "u_other")["starter"]) = (true, true))] },
        ["a farmed unit in a pool"] = () => Farmed("u_other", "but the banner banner_launch_limited has it"),
        ["a farmed unit as the featured one"] = () => Farmed("u_fire_attacker_01", "but the banner banner_launch_limited has it"),
        ["a farmed unit from the free summon"] = () => Unit("FREE", "the free summon gives it", r => r["farmed"] = true),

        ["a start that is no date"] = () => Banner("startsAt 2027-02-30T04:00:00Z is no date", r => r["startsAt"] = "2027-02-30T04:00:00Z"),
        ["an end before the start"] = () => Banner("endsAt 2027-01-01T04:00:00Z is not after startsAt 2027-01-02T04:00:00Z", r => (r["startsAt"], r["endsAt"]) = ("2027-01-02T04:00:00Z", "2027-01-01T04:00:00Z")),
        ["an end at the start"] = () => Banner("endsAt 2027-01-02T04:00:00Z is not after startsAt 2027-01-02T04:00:00Z", r => (r["startsAt"], r["endsAt"]) = ("2027-01-02T04:00:00Z", "2027-01-02T04:00:00Z")),
        ["a featured one of fewer stars"] = () => Banner("features eq_polished_mending_chime, which is Star4 and not of the best tier, Star5", r =>
        {
            r["pool"]!.Single(id => (string?)id == "eq_polished_mending_chime").Remove();
            r["featured"] = "eq_polished_mending_chime";
        }),
        ["others that can never come"] = () => Banner("gives only the featured one of the tier Star5", r => r["featuredShareBp"] = 10_000),
        ["one counter for two best tiers"] = () => new("banners", "ba_z", "with a banner of another best tier", ("banners", r =>
        {
            var other = (JObject)Of(r["banners"]!, "ba_equipment_01").DeepClone();
            (other["id"], other["featuredShareBp"], other["ratesBp"]!["star5"], other["ratesBp"]!["star4"]) = ("ba_z", 0, 0, 2_300);
            Drop(other, "featured");
            foreach (var best in other["pool"]!.Take(5).ToArray()) best.Remove();
            ((JArray)r["banners"]!).Add(other);
        }
        )),
        ["a rise that never begins"] = () => Banner("needs", r => r["softFrom"] = 0) with { Reason = "the chance rises only with both" },
        ["a rise of nothing"] = () => Banner("the chance rises only with both", r => r["softStepBp"] = 0),
        ["no guarantee"] = () => Banner("has no hardAt", r => Drop(r, "hardAt")),
        ["the featured one in the pool too"] = () => Banner("has eq_clapper_spear as the featured one and in the pool", r => ((JArray)r["pool"]!).Add("eq_clapper_spear")),
        ["featured without a share"] = () => Banner("needs both or none of featured and featuredShareBp", r => r["featuredShareBp"] = 0),
        ["a share without a featured one"] = () => Banner("needs both or none of featured and featuredShareBp", r => Drop(r, "featured")),
        ["a floor without a chance"] = () => Banner("promises Ascended, which has no chance", r => r["multiFloor"] = "ascended"),
        ["a pool row without a chance"] = () => Banner("eq_worn_storm_glass is in the pool, but its stars have no chance", r => (r["ratesBp"]!["star4"], r["ratesBp"]!["star3"]) = (9700, 0)),
        ["a chance for nothing"] = () => Banner("Star3 has a chance of 7700, but nothing in the pool", r => r["pool"] = new JArray(r["pool"]!.Where(id => !((string)id!).Contains("worn")))),
        ["the best stars only as the featured one"] = () => Banner("Star5 has a chance of 300, but nothing in the pool", r => r["pool"] = new JArray(r["pool"]!.Skip(5))),
        ["a limited banner without an end"] = () => Limited("a limited banner needs endsAt", r => Drop(r, "endsAt")),
        ["a limited banner with 4-star units only"] = () => Limited("needs other Ascended units in the pool", r => r["pool"] = new JArray("u_four")),
        ["a farmed unit that joins the standard banner"] = () => Unit("u01", "has a standardFrom, and then a banner has it", r => (r["farmed"], r["standardFrom"]) = (true, "2027-04-01T04:00:00Z")),
        ["a limited banner without other Ascended"] = () => Limited("needs other Ascended units in the pool", r => r["pool"]![0]!.Remove()),

        ["a limit that nobody reads"] = () => new("shop", "market_bell", "nobody reads the limit", ("shop", r => Of(r["currencies"]!, "market_bell")["limit"] = 9)),
        ["a line twice"] = () => Shop("sh_guild", "shops", "arena_soul", s => s["lines"]![0]!["id"] = "arena_soul"),
        ["a shop that closes before it opens"] = () => Shop("sh_arena", "sh_arena", "closesAt 2027-01-01T04:00:00Z is not after opensAt 2027-01-02T04:00:00Z", s => (s["opensAt"], s["closesAt"]) = ("2027-01-02T04:00:00Z", "2027-01-01T04:00:00Z")),
        ["an event shop with times of its own"] = () => Shop("sh_market", "sh_market", "the event says when it is open", s => s["opensAt"] = "2027-01-02T04:00:00Z"),
        ["a line that gives what it costs"] = () => Line("sh_tokens", "tokens_break_stone", "gives dupe_token and costs it", l => l["gives"]![0]!.Replace(JObject.Parse("""{ "kind": "currency", "id": "dupe_token", "count": 60 }"""))),
        ["a price of something unknown"] = () => Line("sh_tokens", "tokens_break_stone", "currency \"silver\"", l => l["price"]![0]!["id"] = "silver"),
        ["a gift of something unknown"] = () => Line("sh_tokens", "tokens_break_stone", "material \"gone\"", l => l["gives"]![0]!["id"] = "gone"),
        ["more than anybody can hold"] = () => Line("sh_tokens", "tokens_break_stone", "gives 1000000 break_stone, and nobody can hold more than 999999", l => l["gives"]![0]!["count"] = 1_000_000),
        ["an item that sells for its price"] = () => Line("sh_supplies", "supplies_item_places", "gold, and what is in it sells for", l =>
            (l["price"], l["gives"]) = (JArray.Parse("""[{ "kind": "currency", "id": "gold", "count": 1 }]"""), JArray.Parse("""[{ "kind": "equipment", "id": "eq_worn_mending_chime", "count": 1 }]"""))),
        ["places with an id"] = () => Line("sh_supplies", "supplies_item_places", "places in the box have no id", l => l["gives"]![0]!["id"] = "gold"),
        ["more places than anybody can buy"] = () => Line("sh_supplies", "supplies_unit_places", "gives 1001 places, and nobody can buy more than 1000", l => l["gives"]![0]!["count"] = 1001),
        ["a stock for no event"] = () => Line("sh_guild", "guild_soul", "its shop belongs to no event", l => l["stock"]!["per"] = "event"),
        ["event currency in another shop"] = () => Line("sh_guild", "guild_soul", "market_bell is the currency of an event", l => l["price"]![0]!["id"] = "market_bell"),
        ["event currency sold in another shop"] = () => Line("sh_guild", "guild_soul", "market_bell is the currency of an event", l => l["gives"]![0]!["id"] = "market_bell"),

        ["an event better than the story"] = () => new("events", "rules.goldWorthPerEnergy", "gold of s1_1 for 5 energy", ("events", r => r["rules"]!["goldWorthPerEnergy"] = 145)),
        ["an event without a form"] = () => Event("template is missing", e => Drop(e, "template")),
        ["an event without a start"] = () => Event("startsAt is missing", e => Drop(e, "startsAt")),
        ["an event without an end"] = () => Event("endsAt is missing", e => Drop(e, "endsAt")),
        ["an event without a shop"] = () => Event("shop is missing", e => Drop(e, "shop")),
        ["an event without a currency"] = () => Event("currency is missing", e => Drop(e, "currency")),
        ["an event that forgets the rest"] = () => Event("leftoverGold is missing", e => Drop(e, "leftoverGold")),
        ["an event that ends before it starts"] = () => Event("endsAt 2027-02-15T04:00:00Z is not after startsAt", e => e["endsAt"] = "2027-02-15T04:00:00Z"),
        ["an event that ends when it starts"] = () => Event("is not after startsAt", e => e["endsAt"] = e["startsAt"]),
        ["an event that outlives the calendar"] = () => Event("endsAt 9999-12-31T04:00:00Z is too late", e => e["endsAt"] = "9999-12-31T04:00:00Z"),
        ["a closed event with a shop for every day"] = () => Waiting("sh_guild", "is closed and names sh_guild, a shop for every day"),
        ["a closed event with the shop of another"] = () => Waiting("sh_market", "has the shop sh_market, and so has ev_market_01. A closed event closes its shop"),
        ["an event with a shop that is not there"] = () => Event("shop \"gone\"", e => e["shop"] = "gone"),
        ["an event with money of all"] = () => Event("must be Event", e => e["currency"] = "gold"),
        ["a collection with nothing per energy"] = () => Event("needs currencyPerEnergy", e => Drop(e, "currencyPerEnergy")),
        ["a collection with a unit"] = () => Event("has no unit and no stages", e => e["unit"] = "u01"),
        ["a collection with stages"] = () => Event("has no unit and no stages", e => e["stages"] = JArray.Parse("""[{ "stage": "s1_1" }]""")),
        ["a last line that ends"] = () => Line("sh_market", "market_gold", "", l => l["stock"] = JObject.Parse("""{ "count": 9, "per": "event" }""")) with { File = "events", Id = "ev_market_01", Reason = "must be gold without end" },
        ["a last line that is not gold"] = () => Shop("sh_market", "", "", s => s["lines"]!.Last!.Remove()) with { File = "events", Id = "ev_market_01", Reason = "must be gold without end" },
        ["two events with one shop"] = () => Second("has the shop sh_market, and so has ev_market_01"),
        ["two events with one currency"] = () => Second("has the currency market_bell, and so has ev_market_01"),
        ["a unit event without a unit"] = () => UnitEvent("a unit event needs a unit", e => Drop(e, "unit")),
        ["a unit event with a unit that is not there"] = () => UnitEvent("unit \"gone\"", e => e["unit"] = "gone"),
        ["a unit event that gives everywhere"] = () => UnitEvent("currencyPerEnergy is for collection events", e => e["currencyPerEnergy"] = 1),
        ["a unit event with a stage that gives nothing"] = () => UnitEvent("each of its stages needs the currency", e => Drop(e["stages"]![0]!, "currency")),
        ["a unit event with too few levels"] = () => UnitEvent("has 3 levels and 1 co-op bosses, the rules say 4 and 1", e => e["stages"]![0]!.Remove()),
        ["a unit event without a boss"] = () => UnitEvent("has 5 levels and 0 co-op bosses", e => e["stages"]![4]!["coopBoss"] = false),
        ["a unit event with two bosses"] = () => UnitEvent("has 4 levels and 2 co-op bosses, the rules say 4 and 1", e => ((JArray)e["stages"]!).Add(JObject.Parse("""{ "stage": "s1_5", "currency": 5, "coopBoss": true }"""))),
        ["a stage twice"] = () => UnitEvent("s1_2", e => e["stages"]![0]!["stage"] = "s1_2"),
        ["a stage that is not there"] = () => UnitEvent("stage \"gone\"", e => e["stages"]![0]!["stage"] = "gone"),
    };

    private static Case Second(string reason) => new("events", "ev_z", reason, ("events", r =>
    {
        var other = Of(r["events"]!, "ev_market_01").DeepClone();
        other["id"] = "ev_z";
        ((JArray)r["events"]!).Add(other);
    }
    ));

    private static Case Waiting(string shop, string reason) => new("events", "ev_wait", reason,
        ("events", r => ((JArray)r["events"]!).Add(new JObject { ["id"] = "ev_wait", ["closed"] = "a test", ["shop"] = shop, ["stages"] = new JArray() })));

    public static TheoryData<string> CaseNames => [.. Cases.Keys];

    [Theory]
    [MemberData(nameof(CaseNames))]
    public void SaysWhatIsWrong(string name)
    {
        var made = Cases[name]();
        var free = Shipped.Story!.FirstSession.FreeSummon.Pool[0];
        if (made.Id == "FREE") made = Unit(free, made.Reason, r => r["farmed"] = true);
        var files = made.Changes.Aggregate(made.Files, (all, change) => Sample.Change(all, change.File, change.Change));
        Assert.Contains(Check(files), p => p.File == made.File && p.Id == made.Id && p.Reason.Contains(made.Reason, StringComparison.Ordinal));
    }

    [Fact]
    public void WhatIsShippedIsRight() => Assert.Empty(Check(Sample.Shipped));

    /// <summary>What waits is no source: the mark says why, and nobody is told that he can get it there.</summary>
    [Fact]
    public void ClosedGivesNothing()
    {
        string[] Unearned(ConfigFiles files) => [.. Check(files).Where(p => p.Reason.StartsWith("nobody can earn it", StringComparison.Ordinal)).Select(p => p.Id)];
        Assert.Contains("eq_polished_storm_glass", Unearned(Sample.Change(Sample.Shipped, "banners", r => Of(r["banners"]!, "ba_equipment_01")["closed"] = "a test")));
        var waits = Sample.Change(Sample.Shipped, "events", r => Of(r["events"]!, "ev_market_01")["closed"] = "a test");
        Assert.Contains("market_bell", Unearned(waits));
        // Its shop is closed with it, so nobody can spend them either.
        Assert.Contains(Check(waits), p => p.Id == "market_bell" && p.Reason.StartsWith("nobody can use it", StringComparison.Ordinal));
        // When nobody has medals, what costs medals does not count.
        var onlyThere = Sample.Change(Sample.Change(Sample.Shipped, "drops", r => Swap(r["drops"]!, "boost_hp_king")), "shop", r => r["shops"]!.SelectMany(shop => shop["lines"]!).Where(line => line["gives"]!.Any(gain => (string?)gain["id"] == "boost_hp_king") && (string?)line["id"] != "arena_boost_hp_king").ToList().ForEach(line => line.Remove()))
            .With("arena", Sample.Shipped.Text("arena")!.Replace("arena_medal", "gold", StringComparison.Ordinal));
        Assert.Contains("boost_hp_king", Unearned(onlyThere));
        Assert.DoesNotContain("boost_hp_king", Unearned(onlyThere
            .With("drops", Sample.Change(onlyThere, "drops", r => Of(r["drops"]!, "dr_l01_gold")["entries"]![0]!["reward"]!["id"] = "arena_medal").Text("drops"))));
    }

    /// <summary>The rules may change after an event is over, and it stays in the file for ever. Until its last moment they count.</summary>
    [Fact]
    public void WhatIsOverIsNotJudgedByTheRulesOfToday()
    {
        var made = UnitEvent("", e => e["stages"]![0]!.Remove());
        var files = made.Changes.Aggregate(made.Files, (all, change) => Sample.Change(all, change.File, change.Change));
        var end = Moment.Read(Shipped.Tables.GameEventTable.FindById("ev_market_01").EndsAt!);
        Assert.Contains(At(end.AddTicks(-1)), IsAboutLevels);
        Assert.DoesNotContain(At(end), IsAboutLevels);

        static bool IsAboutLevels(ConfigProblem problem) => problem.Reason.Contains("the rules say 4 and 1", StringComparison.Ordinal);
        IReadOnlyList<ConfigProblem> At(DateTimeOffset now) => new ConfigValidator(clock: new Clock(now)).Check(files);
    }

    private sealed class Clock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private static void Swap(JToken drops, string gone)
    {
        foreach (var reward in drops.SelectMany(drop => drop["entries"]!).Select(line => line["reward"]!).Where(reward => (string?)reward["id"] == gone)) reward["id"] = "boost_hp";
    }

    /// <summary>9.2 and 9.3, typed in from the spec.</summary>
    [Fact]
    public void LuckIsThatOfTheSpec()
    {
        var luck = Shipped.Drops!.Luck;
        Assert.Equal((100, null), (luck.ChancePerLuckBp, luck.SureFrom));
        Assert.Equal([(100, 2), (120, 3), (140, 4), (160, 5), (180, 6), (200, 7), (250, 8), (300, 9)], luck.Steps.Select(step => (step.Luck, step.Slots)));
        Assert.Equal((300, 100, 3, 15), (luck.HostCounts, luck.GuestCounts, luck.MostGuests, luck.RoomSlots));
        Assert.Equal([(3, 60, 60), (4, 80, 80), (5, 300, 120)], luck.Caps.Select(cap => (cap.Stars, cap.Summoned, cap.Farmed)));
        Assert.Equal((1, 5, 1), (luck.StartLowest, luck.StartHighest, luck.PerGem));
        Assert.Equal((20, 5000), (Shipped.Drops.MainAfterClears, Shipped.Drops.HalvedKeepsBp));
    }

    /// <summary>10.2 and 10.3, typed in from the spec, the limited one from ruling R83.</summary>
    [Fact]
    public void TheBannersAreThoseOfTheSpec()
    {
        Banner Of(string id) => Shipped.Tables.BannerTable.FindById(id);
        var (limited, standard, equipment) = (Of("ba_limited_01"), Of("ba_standard_01"), Of("ba_equipment_01"));
        Assert.Equal((0, 100, 80, 600, 90), (limited.RatesBp.Ascended, limited.RatesBp.Hero, limited.SoftFrom, limited.SoftStepBp, limited.HardAt));
        Assert.Equal((null, 60), (standard.HardAt, standard.ChoiceAfter));
        // 93 of 100 are heroes with 4 stars. As long as there is none, nobody could give them, so the others with 5 stars come in their place (T-134). On the day of the first one this asks for the 93.
        var isThere = Shipped.Tables.UnitTable.All.Any(unit => unit.Stars == 4);
        Assert.Equal(isThere ? (600, 9300) : (9900, 0), (limited.RatesBp.Star5, limited.RatesBp.Star4));
        Assert.Equal(isThere ? (700, 9300) : (10_000, 0), (standard.RatesBp.Star5, standard.RatesBp.Star4));
        Assert.Equal((300, 2000, 7700, 33, 800, 40), (equipment.RatesBp.Star5, equipment.RatesBp.Star4, equipment.RatesBp.Star3, equipment.SoftFrom, equipment.SoftStepBp, equipment.HardAt));
        Assert.All([limited, standard, equipment], b => Assert.Equal((5, 50, 11), (b.CrystalsSingle, b.CrystalsMulti, b.MultiCount)));
        Assert.Equal((10_000, 0, 5000), (limited.FeaturedShareBp, standard.FeaturedShareBp, equipment.FeaturedShareBp));
        Assert.Equal(182, Shipped.Banners!.StandardAfterDays);
        Assert.All([limited, standard, equipment], b => Assert.Null(b.Closed));
        // 9.4: the strong one of the Giant Boss is not for sale.
        Assert.DoesNotContain("eq_yoke_hammer", equipment.Pool);
    }

    /// <summary>12.1: Bond Stones for 700 medals. 11.3: 30 crystals from each event. 12.2: 14 days, and the shop is open 7 days longer.</summary>
    [Fact]
    public void TheShopsAndTheEventAreThoseOfTheSpec()
    {
        ShopRowLine Line(string shop, string id) => Shipped.Tables.ShopRowTable.FindById(shop).Lines.Single(line => line.Id == id);
        Assert.Equal((700, null), (Line("sh_arena", "arena_break_stone").Price[0].Count, Line("sh_arena", "arena_break_stone").Stock));
        Assert.Equal(50, Line("sh_tokens", "tokens_break_stone").Price[0].Count);
        Assert.All(Shipped.Tables.GameEventTable.All, it =>
        {
            Assert.Equal(TimeSpan.FromDays(14), Moment.Read(it.EndsAt!) - Moment.Read(it.StartsAt!));
            Assert.Equal(30, Shipped.Tables.ShopRowTable.FindById(it.Shop!).Lines.Sum(line => line.Gives.Where(gain => gain.Id == "crystals").Sum(gain => (long)gain.Count * line.Stock!.Count)));
        });
        var rules = Shipped.Events!;
        Assert.Equal((7, 4, 1, 6), (rules.ShopDays, rules.UnitLevels, rules.UnitBosses, rules.UnitCopies));
        Assert.Equal((1, 1000, 1000), (Shipped.Shops!.UnitLuck, Shipped.Shops.MostUnitPlaces, Shipped.Shops.MostItemPlaces));
    }

    /// <summary>What we chose: a shop costs 5,200, and that of the market 6,000, so 370 to 430 energy a day for the 14 days empty it. At least 250 a day, and no more than a day gives.</summary>
    [Fact]
    public void AnEventIsAsLargeAsItsTime() => Assert.All(Shipped.Tables.GameEventTable.All, it =>
        Assert.InRange(Shipped.Tables.ShopRowTable.FindById(it.Shop!).Lines.Where(line => line.Stock != null).Sum(line => (long)line.Price[0].Count * line.Stock!.Count), 14 * 250, 14 * 480));

    /// <summary>There is always an event: the next one begins in the moment in which the last one ends. That is two a month, over the first 90 days and longer (T-095).</summary>
    [Fact]
    public void OneEventFollowsTheOther()
    {
        var times = Shipped.Tables.GameEventTable.All.Select(it => (Start: Moment.Read(it.StartsAt!), End: Moment.Read(it.EndsAt!))).OrderBy(it => it.Start).ToList();
        Assert.True(times.Count >= 6);
        Assert.Equal(times.Skip(1).Select(it => it.Start), times.SkipLast(1).Select(it => it.End));
        Assert.True(times[^1].End - times[0].Start >= TimeSpan.FromDays(90));
        // With the day of the game, and on a Monday, with which its week begins.
        Assert.All(times, it => Assert.Equal((DayOfWeek.Monday, Shipped.Daily!.Rules.DayStartsAtUtcHour), (it.Start.DayOfWeek, it.Start.Hour)));
    }

    /// <summary>9.4: a clear of the Giant Boss gives souls for sure, a fragment about half the time, and the strong item rarely.</summary>
    [Fact]
    public void TheGiantGivesWhatItIsFor()
    {
        var stage = Shipped.Tables.StageTable.FindById("fire_giant_advanced");
        var lines = stage.Drops.Select(id => Shipped.Tables.DropTable.FindById(id).Entries).ToList();
        int Chance(string id) => lines.Sum(line => line.Where(entry => entry.Reward.Id == id).Sum(entry => entry.ChanceBp));
        Assert.Equal(10000, Chance("soul"));
        Assert.InRange(Chance("giant_fire_fragment"), 4000, 6000);
        Assert.InRange(Chance("eq_yoke_hammer"), 1, 500);
        Assert.Equal("eq_yoke_hammer", stage.MainItem);
        Assert.NotNull(stage.LuckTable);
    }

    /// <summary>The spec says 30 to 40 s, and 25% for healing.</summary>
    [Fact]
    public void AbilitiesTakeAsLongAsTheSpecSays()
    {
        var tables = Shipped.Tables;
        foreach (var item in tables.EquipmentTable.All) Assert.InRange(tables.SkillTable.FindById(item.Skill!).CooldownMs, 30_000, 40_000);
        Assert.Equal(2500, tables.EffectTable.FindById("eq_mend").AmountBp);
    }

    [Theory]
    [InlineData("2027-03-01T04:00:00Z", true)]
    [InlineData("2027-03-01T04:00:00", false)]
    [InlineData("2027-03-01", false)]
    [InlineData("2027-02-30T04:00:00Z", false)]
    [InlineData("2027-03-01T04:00:00+02:00", false)]
    public void AMomentIsWrittenInOneWay(string text, bool right)
    {
        Assert.Equal(right, Moment.TryRead(text, out var moment));
        if (right) Assert.Equal(new DateTimeOffset(2027, 3, 1, 4, 0, 0, TimeSpan.Zero), moment);
        Assert.Equal(right, string.Equals(moment.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture), text, StringComparison.Ordinal));
    }
}
