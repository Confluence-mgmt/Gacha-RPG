using Game.Config.Validator;
using Newtonsoft.Json.Linq;

namespace Game.Config.Tests;

public class ConfigValidatorTests
{
    private static IReadOnlyList<ConfigProblem> Check(ConfigFiles files) => new ConfigValidator().Check(files);

    [Fact]
    public void ShippedConfigIsValid()
    {
        Assert.Equal(ConfigValidator.Names, Sample.Shipped.Present);
        foreach (var name in ConfigValidator.Names) Assert.Equal($"schemas/{name}.schema.json", (string?)ConfigLoader.Parse(Sample.Shipped, name)["$schema"]);
        Assert.Empty(Check(Sample.Shipped));
    }

    /// <summary>
    /// T-188: every kind of the schema has the numbers that say how much it is, or the check refuses it. A new kind is red here until somebody says what it needs, and one that needs nothing stands in the list.
    /// </summary>
    [Fact]
    public void NoEmptyAmount()
    {
        var without = new[] { "status", "cleanse", "cover", "taunt", "super_critical", "stance", "stance_up", "equipment_ready" }; // there or not, or its strength stands in status.json
        var others = new Dictionary<string, string[]>
        {
            ["gauge_gift"] = ["gauge"],
            ["gauge_per_second"] = ["gaugeMilliPerSecond"],
            ["cooldown_cut"] = ["cooldownMs"],
            ["break_damage"] = ["breakValue"],
            ["break_bar_cut"] = ["amountBp", "raidAmountBp"],
        };
        var kinds = JObject.Parse(File.ReadAllText(Path.Combine(Sample.Root, "config/schemas/effects.schema.json"))).SelectToken("properties.effects.items.properties.kind.enum")!.Select(k => (string)k!).ToArray();
        Assert.Empty(without.Concat(others.Keys).Except(kinds));
        foreach (var kind in kinds)
        {
            var reasons = Check(Sample.Changed("effects", r => ((JArray)r["effects"]!).Add(new JObject { ["id"] = "x_empty", ["kind"] = kind, ["stacks"] = false }))).Where(p => p.Id == "x_empty").Select(p => p.Reason).ToArray();
            foreach (var key in without.Contains(kind) ? [] : others.GetValueOrDefault(kind, ["amountBp"])) Assert.Contains(reasons, r => r.StartsWith(key + " is missing"));
            if (without.Contains(kind)) Assert.DoesNotContain(reasons, r => r.Contains("amountBp"));
        }
    }

    /// <summary>Section 7.4 of the spec: health, attack and defense at level 90.</summary>
    private static readonly Dictionary<Role, (int, int, int)> Budgets = new()
    {
        [Role.Attacker] = (6000, 3100, 2200),
        [Role.SubAttacker] = (6300, 2800, 2350),
        [Role.Supporter] = (6500, 2500, 2500),
        [Role.Healer] = (6800, 2400, 2600),
        [Role.Breaker] = (6700, 2700, 2600),
        [Role.Defender] = (7600, 2200, 3100),
    };

    /// <summary>T-143, done when 2.</summary>
    [Theory]
    [InlineData("awakened", true, "")]
    [InlineData("awakened", false, "an awakened unit needs trueArts and superArts")]
    [InlineData("star5", true, "only a unit that awakens may have superArts")]
    [InlineData("star5", false, "")]
    public void AwakenedNeedsSuperArts(string tier, bool has, string reason)
    {
        var problems = Check(Sample.Change(Sample.Full, "units", r =>
        {
            var unit = (JObject)r["units"]!.Single(row => (string?)row["id"] == "u_gen");
            unit["tier"] = tier;
            (unit["trueArts"], unit["superArts"]) = ("t_f01", "x_f01");
            if (!has) unit.Remove("superArts");
        }));
        Assert.Equal(reason.Length == 0 ? [] : [reason], problems.Where(p => p is { File: "units", Id: "u_gen" } && p.Reason.Contains("superArts", StringComparison.Ordinal)).Select(p => p.Reason));
    }

    /// <summary>T-143, done when 3: awakened, level 90 and 5 breaks is the end of everybody at the launch (R79), and the validator keeps it so.</summary>
    [Fact]
    public void NobodyAboveTheLaunch()
    {
        var config = ConfigLoader.Load(Sample.Shipped);
        var tables = config.Tables;
        Assert.All(tables.UnitTable.All, unit => Assert.InRange(unit.Tier, Tier.Star4, Tier.Awakened));
        foreach (var unit in tables.UnitTable.All)
        {
            var last = config.Growth!.Tiers.Single(tier => tier.Tier == config.Growth.Types.Single(type => type.Type == unit.Tier).Last);
            Assert.Equal((Tier.Awakened, 90, 5, 0), (last.Tier, last.LevelCap, last.MaxBreaks, last.StatBonusBp));
        }
        var free = config.Story!.FirstSession.FreeSummon;
        Assert.Equal((0, 10_000, Tier.Star5), (free.RatesBp.Ascended, free.RatesBp.Star5, free.MultiFloor));
        Assert.All(config.Arena!.House.SelectMany(team => team.Units), unit => Assert.True(unit is { Tier: <= Tier.Awakened, Level: <= 90, Breaks: <= 5 }));
        Assert.Contains(config.Arena.House[^1].Units, unit => unit is { Tier: Tier.Awakened, Level: 90, Breaks: 5 });
        Assert.DoesNotContain(tables.BannerTable.All, banner => banner is { Closed: null, RatesBp.Ascended: > 0 });
        // The team of the balance tool. What tier it has at a level is held there: BalanceTests.ThePartyGrowsLikeTheTable.
        Assert.DoesNotContain("scended", File.ReadAllText(Path.Combine(Sample.Root, "tools", "balance", "party.json")), StringComparison.Ordinal);

        Named("units", "u01", "is Ascended, but", "units", r => r["units"]![0]!["tier"] = "ascended");
        Named("growth", "rules.types", "Awakened ends at Ascended, but", "growth", r => r["rules"]!["types"]!.Single(line => (string?)line["type"] == "awakened")["last"] = "ascended");
        Named("arena", "house_21", "u01 is never Ascended", "arena", r => r["house"]![20]!["units"]![0]!["tier"] = "ascended");
        Named("stages", "rules.firstSession.freeSummon", "Ascended has a chance of 1, but no unit in the pool", "stages", r =>
            r["rules"]!["firstSession"]!["freeSummon"]!["ratesBp"] = JObject.Parse("""{ "ascended": 1, "star5": 9999, "star4": 0, "star3": 0 }"""));
        // Not even a banner that waits may speak of the tier.
        Named("banners", "ba_limited_01", "promises Ascended", "banners", r => r["banners"]![0]!["ratesBp"] = JObject.Parse("""{ "ascended": 160, "star5": 540, "star4": 9300 }"""));

        // What only the closed step costs is of no use.
        Named("growth", "raid_core", "nobody can use it", "growth", r => ((JObject)r["materials"]!.Single(row => (string?)row["id"] == "raid_core")).Remove("unspendable"));

        // And once the tier is open, no open banner may feature somebody of it.
        var other = Sample.Change(Sample.Ascension(Sample.Shipped), "banners", r => ((JArray)r["banners"]!).AddFirst(ConfigLoader.Parse(Sample.Shipped, "banners")["banners"]![0]!.DeepClone()));
        Assert.Contains(Check(other), p => p.Id == "ba_limited_01" && p.Reason.Contains("features u01, which is Ascended. The hero of a banner has 5 stars", StringComparison.Ordinal));

        // One without a line for its hero needs others of the best tier.
        foreach (var (pool, isMissing) in new[] { ("""["u04"]""", false), ("[]", true) })
        {
            var open = Check(Sample.Change(Sample.Shipped, "banners", r =>
            {
                var banner = (JObject)r["banners"]![0]!;
                (banner["pool"], banner["ratesBp"]) = (JArray.Parse(pool), JObject.Parse("""{ "star5": 10000 }"""));
            }));
            Assert.Equal(isMissing, open.Any(p => p.Id == "ba_limited_01" && p.Reason.Contains("a limited banner needs other Star5 units in the pool", StringComparison.Ordinal)));
        }

        // The day it opens: without that line, and with a unit that goes there, the config is valid.
        Assert.Empty(Check(Sample.Ascension(Sample.Shipped)));

        static void Named(string file, string id, string reason, string changed, Action<JObject> change)
        {
            var problems = Check(Sample.Change(Sample.Shipped, changed, change));
            Assert.True(problems.Any(p => p.File == file && p.Id == id && p.Reason.Contains(reason, StringComparison.Ordinal)), string.Join("\n", problems));
        }
    }

    /// <summary>The limited banner as it opens one day: 4-star heroes, an end, and the day on which its hero comes to the standard banner. 182 days lie between.</summary>
    /// <summary>All heroes but u01, whom the limited banner sells.</summary>
    private static readonly string[] Everybody = [.. ConfigLoader.Load(Sample.Shipped).Tables.UnitTable.All.Select(unit => unit.Id).Where(id => id != "u01")];

    private static ConfigFiles OpenLimited(Action<JObject>? banners = null, Action<JObject>? units = null)
    {
        var files = Sample.Change(Sample.Shipped, "banners", r =>
        {
            // The two that these tests are about stand first: the limited one, and the standard one with everybody but its hero.
            foreach (var later in r["banners"]!.Where(b => (string?)b["id"] is "ba_limited_02" or "ba_limited_03").ToList()) later.Remove();
            var (limited, standard) = ((JObject)r["banners"]![0]!, (JObject)r["banners"]![1]!);
            (limited["startsAt"], limited["endsAt"]) = ("2099-03-01T04:00:00Z", "2099-03-15T04:00:00Z");
            limited["promisedFrom"] = "2099-09-13T04:00:00Z";
            limited["pool"] = new JArray("u04", "u05", "u4x");
            limited["ratesBp"] = JObject.Parse("""{ "hero": 100, "star5": 600, "star4": 9300 }""");
            standard["ratesBp"] = JObject.Parse("""{ "star5": 700, "star4": 9300 }""");
            standard["pool"] = new JArray(Everybody.Append("u4x"));
            banners?.Invoke(r);
        });
        files = Sample.Change(files, "stages", r => r["rules"]!["firstSession"]!["freeSummon"]!["pool"] = new JArray(Everybody));
        return Sample.Change(files, "units", r =>
        {
            var four = (JObject)r["units"]!.Single(u => (string?)u["id"] == "u05").DeepClone();
            foreach (var key in new[] { "superArts", "fragment", "starter" }) four.Remove(key);
            (four["id"], four["stars"], four["tier"]) = ("u4x", 4, "star4");
            four["passives"] = new JArray(four["passives"]!.Take(2));
            ((JArray)r["units"]!).Add(four);
            foreach (var row in r["units"]!.Cast<JObject>()) foreach (var key in new[] { "standardFrom", "unearnable" }) row.Remove(key);
            r["units"]![0]!["standardFrom"] = "2099-09-13T04:00:00Z";
            units?.Invoke(r);
        });
    }

    /// <summary>T-144, done when 4: the hero of a banner is new, not stronger. He has 5 stars and awakens like all others (ruling R83).</summary>
    [Fact]
    public void NoBetterByBirth()
    {
        static JToken Limited(JObject r) => r["banners"]![0]!;
        static JToken Standard(JObject r) => r["banners"]![1]!;
        Assert.Empty(Check(OpenLimited()));

        // A stronger class is refused wherever it stands, on an open banner and on a closed one.
        Bad("promises Ascended", OpenLimited(r => (Limited(r)["ratesBp"]!["ascended"], Limited(r)["ratesBp"]!["star4"]) = (1, 9299)));
        Bad("promises Ascended", OpenLimited(r => Standard(r)["ratesBp"] = JObject.Parse("""{ "ascended": 1, "star5": 699, "star4": 9300 }""")), "ba_standard_01");
        foreach (var (tier, stars) in new[] { ("star5", 5), ("star4", 4) })
            Bad("The hero of a banner has 5 stars and awakens like all others", OpenLimited(units: r =>
            {
                (r["units"]![0]!["tier"], r["units"]![0]!["stars"]) = (tier, stars);
                foreach (var key in new[] { "superArts", "fragment" }) ((JObject)r["units"]![0]!).Remove(key);
            }));

        // Nobody gets "the wrong best one".
        Bad("needs ratesBp.hero", OpenLimited(r => (Limited(r)["ratesBp"], Limited(r)["featuredShareBp"]) = (JObject.Parse("""{ "star5": 700, "star4": 9300 }"""), 5000)));
        Bad("is its featured one and nobody else", OpenLimited(r => Limited(r)["featuredShareBp"] = 5000));
        Bad("is for a limited banner of units", OpenLimited(r => Standard(r)["ratesBp"] = JObject.Parse("""{ "hero": 100, "star5": 600, "star4": 9300 }""")), "ba_standard_01");
        Bad("add up to 10001, not 10000", OpenLimited(r => Limited(r)["ratesBp"]!["hero"] = 101));
        Bad("Star5 has a chance of 600, but nothing in the pool", OpenLimited(r => Limited(r)["pool"] = new JArray("u4x")));

        // When he comes to the standard banner is known before anybody pays: 182 days after the end at the latest, and not before it.
        Bad("has no standardFrom", OpenLimited(units: r => ((JObject)r["units"]![0]!).Remove("standardFrom")));
        Bad("later than 182 days after the end, 2099-09-13T04:00:00Z", OpenLimited(r => Limited(r)["promisedFrom"] = "2099-09-13T04:00:01Z", r => r["units"]![0]!["standardFrom"] = "2099-09-13T04:00:01Z"));
        Bad("while this one is still open", OpenLimited(units: r => r["units"]![0]!["standardFrom"] = "2099-03-15T03:59:59Z"));
        Bad("it has to say when", OpenLimited(r => r.Remove("rules")), "rules");
        Bad("is no date", OpenLimited(units: r => r["units"]![0]!["standardFrom"] = "2099-02-30T04:00:00Z"), "u01");
        Bad("but ba_standard_01 has it in its pool already", OpenLimited(r => ((JArray)Standard(r)["pool"]!).Add("u01")), "u01");
        // A banner that is made longer does not take the day back, and one that comes back has a hero of the standard banner.
        Assert.Empty(Check(OpenLimited(r => Limited(r)["endsAt"] = "2099-03-22T04:00:00Z")));
        Assert.Empty(Check(OpenLimited(r =>
        {
            ((JArray)Standard(r)["pool"]!).Add("u01");
            Limited(r)["promisedFrom"] = "2020-01-01T04:00:00Z";
        }, r => r["units"]![0]!["standardFrom"] = "2020-01-01T04:00:00Z")));

        // T-144, done when 8: the free draw has nobody whom only the limited banner sells.
        var free = Sample.Change(OpenLimited(), "stages", r => ((JArray)r["rules"]!["firstSession"]!["freeSummon"]!["pool"]!).Add("u01"));
        Bad("u01 is in the pool, but in no standard banner", free, "rules.firstSession.freeSummon");
    }

    private static void Bad(string reason, ConfigFiles files, string id = "ba_limited_01", string? at = null)
    {
        var problems = at == null ? Check(files) : CheckAt(at, files);
        Assert.True(problems.Any(p => p.Id == id && p.Reason.Contains(reason, StringComparison.Ordinal)), reason + "\n" + string.Join("\n", problems));
    }

    private static IReadOnlyList<ConfigProblem> CheckAt(string at, ConfigFiles files) => new ConfigValidator(clock: new ClockAt(Moment.Read(at))).Check(files);

    private sealed class ClockAt(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    /// <summary>T-184, done when 1: the hero comes to the standard banner, so there is one from the first moment on, and it has no end.</summary>
    [Fact]
    public void TheStandardIsOpen()
    {
        static JToken Standard(JObject r) => r["banners"]![1]!;
        const string Reason = "needs a standard banner that is open from its first day on and has no end";
        Assert.Empty(Check(OpenLimited()));
        Bad(Reason, OpenLimited(r => Standard(r)["closed"] = "not yet"));
        Bad(Reason, OpenLimited(r => Standard(r).Remove()));
        Bad(Reason, OpenLimited(r => Standard(r)["endsAt"] = "2100-01-01T04:00:00Z"));
        Bad(Reason, OpenLimited(r => Standard(r)["startsAt"] = "2099-03-01T04:00:01Z"));
        Assert.Empty(Check(OpenLimited(r => Standard(r)["startsAt"] = "2099-03-01T04:00:00Z")));
        // One that begins later in its place is enough for a banner that has begun, as soon as it has begun itself.
        Assert.Empty(CheckAt("2099-03-02T04:00:00Z", OpenLimited(r => Standard(r)["startsAt"] = "2099-03-02T04:00:00Z")));
        Bad(Reason, OpenLimited(r => Standard(r)["startsAt"] = "2099-03-02T04:00:01Z"), at: "2099-03-02T04:00:00Z");
        // Also when the limited one is over: its hero is still on the way.
        Bad(Reason, OpenLimited(r => Standard(r)["closed"] = "not any more"), at: "2099-05-01T04:00:00Z");
        // A limited banner that waits asks for none.
        Assert.Empty(Check(Sample.Shipped));
    }

    /// <summary>T-184, done when 2: the day that players were told stays in the row of the banner, also when it is over, and the hero comes on it at the latest.</summary>
    [Fact]
    public void APromiseStays()
    {
        static JToken Limited(JObject r) => r["banners"]![0]!;
        static JToken Hero(JObject r) => r["units"]![0]!;
        const string Open = "2099-03-02T04:00:00Z", End = "2099-03-15T04:00:00Z", Over = "2099-05-01T04:00:00Z", Joined = "2100-01-01T04:00:00Z";
        foreach (var at in new[] { Open, End, Over, Joined })
        {
            Assert.Empty(CheckAt(at, OpenLimited()));
            Bad("has no standardFrom", OpenLimited(units: r => ((JObject)Hero(r)).Remove("standardFrom")), at: at);
            Bad("has no promisedFrom", OpenLimited(r => ((JObject)Limited(r)).Remove("promisedFrom")), at: at);
            Bad("later than the 2099-09-13T04:00:00Z that players were told", OpenLimited(units: r => Hero(r)["standardFrom"] = "2099-09-13T04:00:01Z"), at: at);
            Bad("promisedFrom 2099-02-30T04:00:00Z is no date", OpenLimited(r => Limited(r)["promisedFrom"] = "2099-02-30T04:00:00Z"), at: at);
        }
        // Within the 182 days too: what counts is what was said, not what would have been allowed.
        Bad("later than the 2099-08-01T04:00:00Z that players were told", OpenLimited(r => Limited(r)["promisedFrom"] = "2099-08-01T04:00:00Z"), at: Over);

        // As long as it is open, the page says the day of the unit, so the row says the same. After that he may come earlier.
        var earlier = OpenLimited(units: r => Hero(r)["standardFrom"] = "2099-08-01T04:00:00Z");
        Bad("earlier than its promisedFrom", earlier, at: Open);
        Assert.Empty(CheckAt(End, earlier));

        // One that waited past its own end was never open. Only the server knows which it was (BannerPromiseTests), and it has to start again.
        Assert.Empty(CheckAt(Over, OpenLimited(r => Limited(r)["closed"] = "not yet")));
        // What the rules say later is not for a banner that is over.
        var shorter = OpenLimited(r => r["rules"]!["standardAfterDays"] = 100);
        Bad("later than 100 days after the end", shorter, at: Open);
        Assert.Empty(CheckAt(End, shorter));
    }

    /// <summary>T-184, done when 5: the edges of the day of joining. The end of the banner itself is early enough, and so is its beginning for one that comes back.</summary>
    [Theory]
    [InlineData("2099-02-28T04:00:00Z", true)]
    [InlineData("2099-03-01T04:00:00Z", true)]
    [InlineData("2099-03-01T04:00:01Z", false)]
    [InlineData("2099-03-15T03:59:59Z", false)]
    [InlineData("2099-03-15T04:00:00Z", true)]
    [InlineData("2099-09-13T04:00:00Z", true)]
    [InlineData("2099-09-13T04:00:01Z", false)]
    public void TheEdgesOfTheDay(string day, bool isGood) =>
        Assert.Equal(isGood, Check(OpenLimited(r => r["banners"]![0]!["promisedFrom"] = day, r => r["units"]![0]!["standardFrom"] = day)).Count == 0);

    /// <summary>T-184, done when 5: what the line of the hero asks of a banner, and what it does not.</summary>
    [Fact]
    public void WhatTheHeroNeeds()
    {
        static JToken Limited(JObject r) => r["banners"]![0]!;
        static JToken Unit(JObject r, string id) => r["units"]!.Single(u => (string?)u["id"] == id);
        // A banner that waits may lack its hero, but it may not promise another best one.
        Bad("needs ratesBp.hero", OpenLimited(r => (Limited(r)["closed"], Limited(r)["ratesBp"], Limited(r)["featuredShareBp"]) = ("not yet", JObject.Parse("""{ "star5": 700, "star4": 9300 }"""), 5000)));
        Assert.Empty(Check(OpenLimited(r => (Limited(r)["closed"], Limited(r)["featured"], Limited(r)["pool"]) = ("not yet", "u4x", new JArray("u04", "u05")))));
        // Only a limited banner has such a line, also where the rest of it fits, and its count is for nobody else.
        Bad("is for a limited banner of units", OpenLimited(r => (r["banners"]![1]!["featured"], r["banners"]![1]!["featuredShareBp"], r["banners"]![1]!["ratesBp"]) =
            ("u01", 10_000, JObject.Parse("""{ "hero": 100, "star5": 600, "star4": 9300 }"""))), "ba_standard_01");
        Bad("shares the group limited_units with a banner of another best tier", OpenLimited(r =>
        {
            var other = Limited(r).DeepClone();
            (other["id"], other["ratesBp"], other["featuredShareBp"]) = ("ba_limited_02", JObject.Parse("""{ "star5": 700, "star4": 9300 }"""), 5000);
            ((JArray)r["banners"]!).Add(other);
        }), "ba_limited_02");
        // And the standard banner to which its hero goes one day can give 5-star heroes at all.
        Bad("u01 is in the pool, but its stars have no chance", OpenLimited(r => (r["banners"]![1]!["ratesBp"], r["banners"]![1]!["pool"], r["banners"]![1]!["multiFloor"]) =
            (JObject.Parse("""{ "star4": 10000 }"""), new JArray("u4x"), "star4")), "ba_standard_01");
        // Without a chance for other 5-star heroes it needs none of them.
        Assert.Empty(Check(OpenLimited(r => (Limited(r)["ratesBp"], Limited(r)["pool"], Limited(r)["multiFloor"]) = (JObject.Parse("""{ "hero": 100, "star4": 9900 }"""), new JArray("u4x"), "star4"))));

        // Somebody who comes to the standard banner one day may be among the others of a limited one until then.
        const string Later = "2099-12-01T04:00:00Z";
        var u02 = OpenLimited(r =>
        {
            ((JArray)Limited(r)["pool"]!).Add("u02");
            r["banners"]![1]!["pool"]!.Single(id => (string?)id == "u02").Remove();
        }, r => Unit(r, "u02")["standardFrom"] = Later);
        var free = Sample.Change(u02, "stages", r => r["rules"]!["firstSession"]!["freeSummon"]!["pool"]!.Single(id => (string?)id == "u02").Remove());
        Assert.Empty(Check(free));
        // But the free draw does not have them before that day, and has them from its first moment on.
        const string Reason = "u02 is in the pool, but in no standard banner", At = "rules.firstSession.freeSummon";
        Bad(Reason, u02, At);
        Bad(Reason, u02, At, "2099-12-01T03:59:59Z");
        Assert.Empty(CheckAt(Later, u02));
        // Where there is no standard banner at all, that is said once and not about each of them.
        Assert.DoesNotContain(Check(Sample.Change(u02, "banners", r => r["banners"]![1]!.Remove())), p => p.Id == At);
    }

    /// <summary>T-184, done when 3: whoever comes one day is nobody whom the standard banner can give today.</summary>
    [Fact]
    public void APoolToday()
    {
        static JToken Standard(JObject r) => r["banners"]![1]!;
        const string Reason = "Star5 has a chance of 700, but nothing in the pool";
        var later = OpenLimited(r => Standard(r)["pool"] = new JArray("u4x"));
        Bad(Reason, later, "ba_standard_01");
        Bad(Reason, later, "ba_standard_01", "2099-09-13T03:59:59Z");
        // The server makes the banner without anybody who joins by a date, so one of its own is needed for ever.
        Bad(Reason, later, "ba_standard_01", "2099-09-13T04:00:00Z");
        Assert.DoesNotContain(Check(OpenLimited(r => Standard(r)["pool"] = new JArray("u02", "u4x"))), p => p.Id == "ba_standard_01");
    }

    /// <summary>T-146, done when 1: the limits of docs/POWER_PLAN.md, typed in from its part 2 by hand, and one whole line for every hero. More: PowerTests.</summary>
    [Fact]
    public void PowerFile()
    {
        var config = ConfigLoader.Load(Sample.Shipped);
        var budget = Assert.Single(config.Power!.Budgets);
        Assert.Equal((1, Tier.Awakened, 90, 105, 75, 85, 8_000), (budget.Version, budget.Era, budget.Sum.Min, budget.Sum.Max, budget.Star4Sum.Min, budget.Star4Sum.Max, budget.Star4ColumnBp));
        Assert.Equal((14, 1, 20, 3, 2, 300), (budget.KitEffects, budget.KitEffectsYear, budget.KitEffectsMost, budget.ButtonEffects, budget.Layers, budget.YearBp));
        Assert.Equal(new PowerTops { Arts = 2_500_000, TrueArts = 6_000_000, SuperArts = 15_000_000 }, budget.TopsBp);
        var other = budget.OtherColumns;
        Assert.Equal(12, other);
        // Damage, break, gauge, support, survival, price.
        Assert.Equal(
            [
                (PowerRole.Fighter, 90, 12, 12, 12, 12, 12), (PowerRole.Breaker, 45, 35, 12, 22, 12, 12), (PowerRole.Supporter, 50, 12, 32, 28, 12, 12),
                (PowerRole.Healer, 30, 25, 15, 12, 55, 12), (PowerRole.Tank, 30, 25, 15, 12, 55, 12), (PowerRole.Debuffer, 55, 12, 12, 32, 12, 12),
            ],
            budget.Roles.Select(r => (r.Role, r.Damage ?? other, r.Break ?? other, r.Gauge ?? other, r.Support ?? other, r.Survival ?? other, r.Price ?? other)));
        // 33% of attack a second at 3 gauge a second, 8 for wide area, 10 break a second, 0.45 for each percent.
        Assert.Equal((3_300, 3_000, 8, 10, 450), (config.Power.Count.DamagePointBp, config.Power.Count.GaugeMilliPerSecond, config.Power.Count.WidePoints, config.Power.Count.BreakPoint, config.Power.Count.BarCutPointMilli));

        Assert.Equal(config.Tables.UnitTable.All.Select(unit => unit.Id), config.Tables.HeroPowerTable.All.Select(hero => hero.Id));
        foreach (var key in new[] { "role", "points", "releaseEra", "budgetVersion", "best", "poor" })
            Assert.Contains(Check(Sample.Only(Sample.Shipped, "power", r => ((JObject)r["heroes"]![0]!).Remove(key))), p => p is { File: "power", Id: "u01" } && p.Reason.Contains($"{key}: is missing", StringComparison.Ordinal));
        foreach (var key in new[] { "damage", "break", "gauge", "support", "survival", "price" })
            Assert.Contains(Check(Sample.Only(Sample.Shipped, "power", r => ((JObject)r["heroes"]![0]!["points"]!).Remove(key))), p => p is { File: "power", Id: "u01" } && p.Reason.Contains($"{key}: is missing", StringComparison.Ordinal));
        // The three that not everybody has are read too.
        var line = ConfigLoader.Load(Sample.Only(Sample.Shipped, "power", r => (r["heroes"]![0]!["releasedAt"], r["heroes"]![0]!["raisedAt"], r["heroes"]![0]!["replaces"]) = ("a", "b", "c"))).Tables.HeroPowerTable.FindById("u01");
        Assert.Equal(("a", "b", "c"), (line.ReleasedAt, line.RaisedAt, line.Replaces));
    }

    /// <summary>Section 21 for who they are, and nothing of a kit is missing.</summary>
    [Theory]
    [InlineData("u01", Element.Fire, Race.Human, DamageType.Physical, Role.Attacker, GaugeCategory.Independent)]
    [InlineData("u02", Element.Water, Race.Spirit, DamageType.Magic, Role.Supporter, GaugeCategory.A)]
    [InlineData("u03", Element.Dark, Race.Demon, DamageType.Physical, Role.Attacker, GaugeCategory.Dark)]
    [InlineData("u04", Element.Earth, Race.Beast, DamageType.Physical, Role.Breaker, null)]
    [InlineData("u05", Element.Light, Race.God, DamageType.Magic, Role.Healer, GaugeCategory.Light)]
    [InlineData("u06", Element.Fire, Race.Beast, DamageType.Physical, Role.SubAttacker, GaugeCategory.Fire)]
    [InlineData("u07", Element.Earth, Race.Human, DamageType.Physical, Role.Defender, null)]
    [InlineData("u08", Element.Fire, Race.Spirit, DamageType.Magic, Role.SubAttacker, GaugeCategory.B)]
    [InlineData("u10", Element.Water, Race.Beast, DamageType.Physical, Role.Attacker, null)]
    [InlineData("u14", Element.Light, Race.God, DamageType.Magic, Role.Supporter, GaugeCategory.Skill)]
    [InlineData("u15", Element.Dark, Race.Demon, DamageType.Magic, Role.Supporter, GaugeCategory.B)]
    public void ShippedUnitsAreComplete(string id, Element element, Race race, DamageType type, Role role, GaugeCategory? gauge)
    {
        var tables = ConfigLoader.Load(Sample.Shipped).Tables;
        var unit = tables.UnitTable.FindById(id);
        Assert.Equal((5, Tier.Awakened, element, race, type, role, gauge), (unit.Stars, unit.Tier, unit.Element, unit.Race, unit.DamageType, unit.Role, unit.Gauge));
        // "A kit may move up to 8% between stats" (7.4): what one of them gains another one loses.
        var (hp, atk, def) = Budgets[role];
        double[] moved = [unit.Stats90.Hp / (double)hp, unit.Stats90.Atk / (double)atk, unit.Stats90.Def / (double)def];
        Assert.All(moved, share => Assert.InRange(share, 0.919, 1.081));
        Assert.InRange(moved.Sum(), 2.94, 3.005);
        Assert.Equal(3, unit.Passives.Count);
        Assert.Equal(3, unit.Slots.Count);
        // Ruling R92 in place of the frames of add-on 9.2 and spec 15.6: seconds, and the last hit half a second before the end, so the hero is free
        // again when the picture has shown it. An attack is shorter than that as a whole. No blow without a wind-up: never before tick 5, as an attack before.
        foreach (var (action, seconds, rest) in new[] { (unit.Basic, 0.5m, 6), (unit.Skill, 1.5m, 12), (unit.Arts, 80 / 30m, 15), (unit.TrueArts, 80 / 30m, 15), (unit.SuperArts, 5m, 15) })
        {
            var skill = tables.SkillTable.FindById(action!);
            Assert.Equal(seconds * 30, skill.DurationTicks);
            if (skill.Hits.Count == 0) continue;
            Assert.InRange(skill.Hits[0].AtTick, 5, skill.DurationTicks - rest);
            Assert.InRange(skill.Hits[^1].AtTick, skill.Hits[0].AtTick, skill.DurationTicks - rest);
        }
    }

    /// <summary>Ruling R33: u06 pays Fire units only.</summary>
    [Fact]
    public void OnlyElementOrRace()
    {
        var tables = ConfigLoader.Load(Sample.Shipped).Tables;
        var given = tables.UnitTable.FindById("u06").Passives.SelectMany(p => tables.SkillTable.FindById(p).Effects).Select(e => tables.EffectTable.FindById(e.Effect)).ToList();
        Assert.Contains(given, e => e is { Kind: EffectKind.GaugePerSecond, Category: GaugeCategory.Fire, OnlyElement: Element.Fire, OnlyRace: null });
        Assert.Contains(given, e => e is { OnlyElement: null, OnlyRace: Race.Beast });

        Assert.Empty(Check(Sample.Changed("effects", r => { r["effects"]![1]!["onlyElement"] = "dark"; r["effects"]![1]!["onlyRace"] = "god"; })));
        foreach (var (key, word) in new[] { ("onlyElement", "plasma"), ("onlyElement", "neutral"), ("onlyElement", "god"), ("onlyRace", "ghost"), ("onlyRace", "dark") })
        {
            var problem = Assert.Single(Check(Sample.Changed("effects", r => r["effects"]![1]![key] = word)));
            Assert.Equal(("effects", "ef_gauge", $"effects[1].{key}: is not one of the allowed values (is \"{word}\")"), (problem.File, problem.Id, problem.Reason));
        }
    }

    [Fact]
    public void RangedReach()
    {
        // u_gen is ranged and uses s_f01 and a_f01, en_01 is on foot and uses n_01, eq_01 can be worn by anybody.
        foreach (var (skill, file, id) in new[] { ("a_f01", "units", "u_gen"), ("s_f01", "units", "u_gen"), ("q_01", "equipment", "eq_01") })
        {
            ConfigFiles With(int reach) => Sample.Changed("skills", r => r["skills"]!.Single(s => (string?)s["id"] == skill)["reachMilli"] = reach);
            Assert.Empty(Check(With(8000)));
            var problem = Assert.Single(Check(With(7999)));
            Assert.Equal((file, id), (problem.File, problem.Id));
            Assert.Contains($"\"{skill}\" reaches only 7999", problem.Reason);
            Assert.Contains("reachMilli of 8000 or more", problem.Reason);
        }

        foreach (var style in new[] { "ranged", "float", "melee", "dash" })
        {
            var files = Sample.Change(Sample.Changed("skills", r => r["skills"]!.Last!["reachMilli"] = 4000), "enemies", r => r["enemies"]![0]!["movement"] = style);
            Assert.Equal(style is "ranged" or "float" ? ["en_01"] : [], Check(files).Select(p => p.Id));
        }
        // The rule follows the distance they keep, whatever it is.
        var near = Sample.Change(Sample.Changed("skills", r => r["skills"]!.Single(s => (string?)s["id"] == "a_f01")["reachMilli"] = 7000), "combat", r => r["rules"]!["movement"]!["rangedHoldMinMilli"] = 7000);
        Assert.Empty(Check(near));
    }

    [Fact]
    public void SpecExamplesLoad()
    {
        Assert.Empty(Check(Sample.Full));
        var tables = ConfigLoader.Load(Sample.Full).Tables;

        var unit = tables.UnitTable.FindById("u_fire_attacker_01");
        Assert.Equal((5, Tier.Ascended, Element.Fire, Race.Human, DamageType.Physical, Role.Attacker, Movement.Dash),
            (unit.Stars, unit.Tier, unit.Element, unit.Race, unit.DamageType, unit.Role, unit.Movement));
        Assert.Equal(new Stats { Hp = 6000, Atk = 3100, Def = 2200 }, unit.Stats90);
        Assert.Equal(new[] { (SlotType.Physical, 5, 5), (SlotType.Support, 3, 5), (SlotType.Defense, 2, 4) }, unit.Slots.Select(s => (s.Type, s.Start, s.Max)));
        Assert.Equal(("s_f01", "a_f01", "t_f01", "x_f01"), (unit.Skill, unit.Arts, unit.TrueArts, unit.SuperArts));
        Assert.Equal(new[] { "p_f01a", "p_f01b", "p_f01c" }, unit.Passives);
        Assert.Null(unit.Gauge);

        var banner = tables.BannerTable.FindById("banner_launch_limited");
        Assert.Equal(new TierRates { Ascended = 160, Star5 = 540, Star4 = 9300 }, banner.RatesBp);
        Assert.Equal((BannerKind.Limited, "u_fire_attacker_01", "limited_units", Tier.Star5), (banner.Kind, banner.Featured, banner.CarryGroup, banner.MultiFloor));
        Assert.Equal((60, 600, 70, 5000), (banner.SoftFrom, banner.SoftStepBp, banner.HardAt, banner.FeaturedShareBp));
        Assert.Equal((5, 50, 11), (banner.CrystalsSingle, banner.CrystalsMulti, banner.MultiCount));
    }

    private sealed record Broken(string File, string Id, string Reason, ConfigFiles Files)
    {
        /// <summary>The same with a second file changed.</summary>
        public Broken Also(string file, Action<JObject> change) => this with { Files = Sample.Change(Files, file, change) };
    }

    private static JToken Copy(JToken skill, string id, int? cooldownMs = null)
    {
        var copy = (JObject)skill.DeepClone();
        copy["id"] = id;
        if (cooldownMs is { } ms) copy["cooldownMs"] = ms;
        return copy;
    }

    private static Broken Case(string file, string id, string reason, Action<JObject> change) => new(file, id, reason, Sample.Changed(file, change));

    private static Broken Row(string file, string id, string reason, Action<JObject> change) =>
        Case(file, id, reason, root => change(root.Properties().Select(p => p.Value).OfType<JArray>().SelectMany(a => a.OfType<JObject>()).Single(r => (string?)r["id"] == id)));

    private static JObject Material(string id) => new() { ["id"] = id, ["kind"] = "evolution", ["limit"] = 9 };

    private static ConfigFiles LongerWard => Sample.Change(Sample.Shipped, "effects", r => r["effects"]!.Single(e => (string?)e["id"] == "eq_worn_ward")["durationMs"] = 99_000);

    private static void ByElement(JObject growth) => growth["steps"]![0]!["costs"] = JArray.Parse(
        """[{ "kind": "material", "count": 1, "byElement": { "fire": "small_fire", "water": "small_water", "earth": "small_earth", "light": "small_light", "dark": "small_dark" } }]""");

    /// <summary>Both forks do this now, the small one 70% of it.</summary>
    private static Broken SmallTune(string kind, string key, int big, int small) => new("equipment", "eq_worn_tuning_fork",
        $"its {key} of eq_worn_tune is {small}. With 3 stars it must be 6000 of 10000 of the {big}", Sample.Change(Sample.Shipped, "effects", r =>
    {
        foreach (var (id, value) in new[] { ("eq_tune", big), ("eq_worn_tune", small) })
        {
            var row = (JObject)r["effects"]!.Single(e => (string?)e["id"] == id);
            row.Remove("gauge");
            (row["kind"], row[key]) = (kind, value);
        }
    }));

    /// <summary>With eq_02, a copy of eq_01 with 3 stars that says it is a smaller one.</summary>
    private static Broken Small(string reason, Action<JToken> change) => Case("equipment", "eq_02", reason, r =>
    {
        var small = r["equipment"]![0]!.DeepClone();
        (small["id"], small["stars"], small["smallerOf"], small["stats"]!["atk"]) = ("eq_02", 3, "eq_01", 6);
        change(small);
        ((JArray)r["equipment"]!).Add(small);
    });

    /// <summary>Adds q_02, a changed copy of the ability of eq_01.</summary>
    private static Action<JObject> Ability(Action<JObject> change) => root =>
    {
        var copy = (JObject)Copy(root["skills"]!.Single(s => (string?)s["id"] == "q_01"), "q_02");
        change(copy);
        ((JArray)root["skills"]!).Add(copy);
    };

    private static readonly Dictionary<string, Func<Broken>> Cases = new()
    {
        // The four the ticket names.
        ["broken link"] = () => Row("units", "u_fire_attacker_01", "skill \"s_gone\", which does not exist", r => r["skill"] = "s_gone"),
        ["drop chances do not add up"] = () => Row("drops", "dr_01", "add up to 9999, not 10000", r => r["entries"]![0]!.Parent!.Last!["chanceBp"] = 6999),
        ["banner rates do not add up"] = () => Row("banners", "banner_launch_limited", "add up to 10001, not 10000", r => r["ratesBp"]!["star4"] = 9301),
        ["nobody can earn the item"] = () => Case("stages", "-", "", NoDrops).Also("equipment", r => r["recipes"] = new JArray()) with { File = "equipment", Id = "eq_01", Reason = "nobody can earn it" },
        ["nobody can earn the unit"] = () => Case("banners", "-", "", r => r["banners"] = new JArray()) with { File = "units", Id = "u_fire_attacker_01", Reason = "nobody can earn it" },
        ["action without art"] = () => Row("skills", "s_f01", "no art", r => r.Remove("art")),

        ["drop chances above the whole"] = () => Row("drops", "dr_01", "add up to 10001, not 10000", r => r["entries"]!.Last!["chanceBp"] = 7001),
        ["banner rates below the whole"] = () => Row("banners", "banner_launch_limited", "add up to 9999, not 10000", r => r["ratesBp"]!["star4"] = 9299),
        ["featured with a share of 0"] = () => Row("banners", "banner_launch_limited", "", r => r["featuredShareBp"] = 0) with { File = "units", Id = "u_fire_attacker_01", Reason = "nobody can earn it" },
        ["pool of a tier with rate 0"] = () => Row("banners", "ba_02", "", r => r["ratesBp"] = new JObject { ["star5"] = 0, ["star4"] = 10000 }).Also("banners", r => r["banners"]![0]!["pool"] = new JArray("u_other", "u_four")) with { File = "units", Id = "u_gen", Reason = "nobody can earn it" },
        ["nobody can earn the material"] = () => Case("growth", "ma_02", "nobody can earn it", r => ((JArray)r["materials"]!).Add(Material("ma_02"))),
        ["nobody can use the material"] = () => Case("growth", "ma_02", "nobody can use it", r => ((JArray)r["materials"]!).Add(Material("ma_02"))),
        ["a recipe that nobody can pay"] = () => Case("stages", "-", "", NoDrops).Also("shop", r => r["shops"] = new JArray()) with { File = "equipment", Id = "eq_01", Reason = "nobody can earn it" },
        ["nobody can earn the currency"] = () => Row("shop", "gold", "nobody can earn it", r => r.Remove("unearnable")),
        ["nobody can use the currency"] = () => Row("shop", "arena_medal", "nobody can use it", r => r.Remove("unspendable")),

        // What growing and items cost.
        ["no gold"] = () => Case("shop", "gold", "needs the currency \"gold\"", r => r["currencies"]![1]!.Remove()),
        ["no crystals"] = () => Case("shop", "crystals", "needs the currency \"crystals\"", r => r["currencies"]![0]!.Remove()),
        ["crystals of the wrong kind"] = () => Row("shop", "crystals", "it must be Crystals", r => r["kind"] = "event"),
        ["two kinds of gold"] = () => Row("shop", "soul", "one more currency of the kind Gold", r => r["kind"] = "gold"),
        ["XP items that do not divide"] = () => Case("growth", "rules.xp", "the 1000 XP of xp_big cannot be divided by the 300 of xp_small", r => r["rules"]!["xp"]!["items"]![0]!["xp"] = 300),
        ["no XP item for everybody"] = () => Case("growth", "rules.xp", "no item without an element", r => { foreach (var item in r["rules"]!["xp"]!["items"]!) item["element"] = "fire"; }),
        ["an XP item twice"] = () => Case("growth", "rules.xp", "names \"xp_small\" 2 times", r => r["rules"]!["xp"]!["items"]![1]!["id"] = "xp_small"),
        ["an XP item that is something else"] = () => Case("growth", "rules.xp", "\"ma_01\" is of the kind Evolution, it must be Xp", r => r["rules"]!["xp"]!["items"]![1]!["id"] = "ma_01"),
        ["a tier missing"] = () => Case("growth", "rules.tiers", "has 0 lines for Awakened", r => r["rules"]!["tiers"]![3]!.Remove()),
        ["a tier twice"] = () => Case("growth", "rules.tiers", "has 2 lines for Star4", r => r["rules"]!["tiers"]![0]!["tier"] = "star4"),
        ["levels that do not rise"] = () => Case("growth", "rules.tiers", "the levels of Star5 end at 60", r => r["rules"]!["tiers"]![2]!["levelCap"] = 60),
        ["a tier with fewer breaks"] = () => Case("growth", "rules.tiers", "Ascended is worse than Awakened", r => r["rules"]!["tiers"]![4]!["maxBreaks"] = 4),
        ["a tier with a smaller bonus"] = () => Case("growth", "rules.tiers", "Ascended is worse than Awakened", r => r["rules"]!["tiers"]![3]!["statBonusBp"] = 1001),
        ["units without a type"] = () => Case("growth", "rules.types", "no line for Ascended, and there are such units", r => r["rules"]!["types"]!.Last!.Remove()),
        ["a type twice"] = () => Case("growth", "rules.types", "has 2 lines for Star5", r => r["rules"]!["types"]![0]!["type"] = "star5"),
        ["a type that ends early"] = () => Case("growth", "rules.types", "Ascended ends before it begins", r => r["rules"]!["types"]!.Last!["last"] = "star5"),
        ["no step to the next tier"] = () => Case("growth", "steps", "0 steps from Star5", r => r["steps"]![2]!.Remove()),
        ["two steps from one tier"] = () => Row("growth", "gr_02", "2 steps from Star3", r => r["from"] = "star3"),
        ["a cost of nothing"] = () => Row("growth", "gr_01", "exactly one of id, byElement and ofUnit, it has 0", r => ((JObject)r["costs"]![0]!).Remove("id")),
        ["a cost of two things"] = () => Row("growth", "gr_01", "it has 2", r => r["costs"]![0]!["ofUnit"] = true),
        ["gold by element"] = () => Row("growth", "gr_01", "only materials differ", r => r["costs"]![0] = JToken.Parse("""{ "kind": "currency", "count": 1, "ofUnit": true }""")),
        ["another way to pay with nothing real"] = () => Row("growth", "gr_01", "material \"ma_gone\"", r => r["orCosts"] = JArray.Parse("""[[{ "kind": "material", "id": "ma_gone", "count": 1 }]]""")),
        ["a cost by element of nothing real"] = () => Row("growth", "gr_01", "material \"ma_gone\"", r => r["costs"]![0] = JToken.Parse(
            """{ "kind": "material", "count": 1, "byElement": { "fire": "ma_01", "water": "ma_01", "earth": "ma_01", "light": "ma_01", "dark": "ma_gone" } }""")),
        ["a unit without the fragment its step costs"] = () => Case("growth", "-", "", r => r["steps"]![2]!["costs"]![0] = JToken.Parse("""{ "kind": "material", "count": 5, "ofUnit": true }""")) with
        { File = "units", Id = "u_fire_attacker_01", Reason = "has no fragment, but the step \"gr_03\"" },
        ["a fragment that is something else"] = () => Row("units", "u_gen", "it must be Fragment", r => r["fragment"] = "ma_01"),
        ["no break stone"] = () => Case("growth", "rules.breakStone", "breakStone \"st_gone\"", r => r["rules"]!["breakStone"] = "st_gone"),
        ["duplicates that become gold"] = () => Case("growth", "rules.dupeToken", "it must be DupeToken", r => r["rules"]!["dupeToken"] = "gold"),
        ["a boost of nothing"] = () => Case("growth", "rules.boosts", "boost_hp adds nothing", r => r["rules"]!["boosts"]!["items"]![0]!["adds"]!["hp"] = 0),
        ["a boost that is something else"] = () => Case("growth", "rules.boosts", "\"ma_01\" is of the kind Evolution, it must be Boost", r => r["rules"]!["boosts"]!["items"]![0]!["id"] = "ma_01"),
        ["a boost twice"] = () => Case("growth", "rules.boosts", "2 times", r => r["rules"]!["boosts"]!["items"]![0]!["id"] = "boost_atk"),
        ["another number of slots"] = () => Case("equipment", "-", "", r => r["rules"]!["slots"] = 2) with { File = "units", Id = "u_gen", Reason = "has 3 slots, equipment.json says 2" },
        ["a slot that awakening makes worse"] = () => Row("units", "u_gen", "slot Heal gets worse", r => r["slots"]![1]!["startAwakened"] = 2),
        ["a slot that starts above its max once awakened"] = () => Row("units", "u_gen", "starts at 5 once awakened, above its max 4", r => r["slots"]![2]!["startAwakened"] = 5),
        ["one stone for two types"] = () => Case("equipment", "rules.breakStones", "names \"stone_magic\" 2 times", r => r["rules"]!["breakStones"]!["physical"] = "stone_magic"),
        ["a stone that is something else"] = () => Case("equipment", "rules.breakStones", "it must be EquipmentBreakStone", r => r["rules"]!["breakStones"]!["physical"] = "ma_01"),
        ["breaks that leave no cooldown"] = () => Case("equipment", "rules.cooldownPerBreakBp", "would leave no cooldown", r => r["rules"]!["cooldownPerBreakBp"] = 1000),
        ["the same stars twice"] = () => Case("equipment", "rules.stars", "2 lines for 4 stars", r => r["rules"]!["stars"]![0]!["stars"] = 4),
        ["an item without a line for its stars"] = () => Case("equipment", "eq_01", "no line for them", r => r["rules"]!["stars"]![2]!.Remove()),
        ["a first level that costs"] = () => Case("equipment", "rules.stars", "level 1 of 3 stars costs something", r => r["rules"]!["stars"]![0]!["levels"]![0]!["costs"] = r["rules"]!["stars"]![0]!["levels"]![1]!["costs"]!.DeepClone()),
        ["a level for nothing"] = () => Case("equipment", "rules.stars", "level 2 of 3 stars costs nothing", r => r["rules"]!["stars"]![0]!["levels"]![1]!["costs"] = new JArray()),
        ["a level that makes worse"] = () => Case("equipment", "rules.stars", "level 2 of 3 stars is worse", r => r["rules"]!["stars"]![0]!["levels"]![1]!["statBp"] = 1),
        ["a level that costs nothing real"] = () => Case("equipment", "rules.stars", "material \"ma_gone\"", r => r["rules"]!["stars"]![0]!["levels"]![1]!["costs"]![0]!["id"] = "ma_gone"),
        ["an item that sells for less with more stars"] = () => Case("equipment", "rules.stars", "one with 4 stars sells for 99 gold, less than the 100 for 3 stars", r => r["rules"]!["stars"]![1]!["sellGold"] = 99),
        ["an item that is made for gold and sold for as much"] = () => Row("equipment", "re_01", "costs 1000 gold, and what it makes sells for 1000",
            r => ((JArray)r["costs"]!).Add(JObject.Parse("""{ "kind": "currency", "id": "gold", "count": 1000 }"""))),
        ["items that are bought for gold and sold for as much"] = () => Case("shop", "sh_02", "costs 2000 gold, and what is in it sells for 2000",
            r => ((JArray)r["shops"]![0]!["lines"]!).Add(JObject.Parse("""{ "id": "sh_02", "gives": [{ "kind": "equipment", "id": "eq_01", "count": 2 }], "price": [{ "kind": "currency", "id": "gold", "count": 2000 }] }"""))),
        ["a recipe for nothing real"] = () => Row("equipment", "re_01", "equipment \"eq_gone\"", r => r["makes"] = "eq_gone"),
        ["a recipe of nothing real"] = () => Row("equipment", "re_01", "material \"ma_gone\"", r => r["costs"]![0]!["id"] = "ma_gone"),
        ["a recipe on a day that is none"] = () => Row("equipment", "re_01", "is no date", r => r["startsAt"] = "2027-02-30T00:00:00Z"),
        ["a small item that is too strong"] = () => Small("its atk is 7. With 3 stars it must be 6000 of 10000 of the 10 of eq_01", r => r["stats"]!["atk"] = 7),
        ["a small item with too much health"] = () => Small("its hp is 1", r => r["stats"]!["hp"] = 1),
        ["a small item with too much defense"] = () => Small("its def is 1", r => r["stats"]!["def"] = 1),
        ["a small item of another type"] = () => Small("is Magic, but eq_01 is Physical", r => r["type"] = "magic"),
        ["a small item of nothing"] = () => Small("smallerOf \"eq_gone\"", r => r["smallerOf"] = "eq_gone"),
        ["a small item of a small item"] = () => Small("from fewer stars to 5, not from 3 to 3", r => r["smallerOf"] = "eq_02"),
        ["a small item that lacks an effect"] = () => Small("its ability has 0 effects, that of eq_01 has 1", r => r["skill"] = "q_02").Also("skills", Ability(q => q.Remove("effects"))),
        ["a small item with another effect"] = () => Small("its effect ef_gauge is GaugePerSecond, but ef_barrier is Barrier", r => r["skill"] = "q_02").Also("skills", Ability(q => q["effects"]![0]!["effect"] = "ef_gauge")),
        ["a small item with too much power"] = () => Small("its powerBp is 1000", r => r["skill"] = "q_02").Also("skills", Ability(q => q["powerBp"] = 1000)),
        ["a small item with too much break"] = () => Small("its breakValue is 100", r => r["skill"] = "q_02").Also("skills", Ability(q => q["breakValue"] = 100)),
        ["a small item that gives too much gauge"] = () => new("equipment", "eq_worn_tuning_fork", "its gauge of eq_worn_tune is 7. With 3 stars it must be 6000 of 10000 of the 10",
            Sample.Change(Sample.Shipped, "effects", r => r["effects"]!.Single(e => (string?)e["id"] == "eq_worn_tune")["gauge"] = 7)),
        ["a small item that cuts too much cooldown"] = () => SmallTune("cooldown_cut", "cooldownMs", 1_000, 700),
        ["a small item that breaks too much"] = () => SmallTune("break_damage", "breakValue", 100, 70),
        ["a small item with the ability of the big one"] = () => Small("its amountBp of ef_barrier is 1500", _ => { }),

        ["a small item that is too weak"] = () => Small("its atk is 5. With 3 stars it must be 6000 of 10000 of the 10 of eq_01", r => r["stats"]!["atk"] = 5),
        ["a small item that is ready sooner"] = () => Small("its cooldownMs is 1000. It must be the 30000 of eq_01", r => r["skill"] = "q_02").Also("skills", Ability(q => q["cooldownMs"] = 1000)),
        ["a small item that more often works"] = () => Small("its chanceBp of ef_barrier is 5000. It must be the 10000 of eq_01", r => r["skill"] = "q_02").Also("skills", Ability(q => q["effects"]![0]!["chanceBp"] = 5000)),
        ["a small item for somebody else"] = () => Small("its effect ef_barrier goes to Self, that of eq_01 to Allies", r => r["skill"] = "q_02").Also("skills", Ability(q => q["effects"]![0]!["target"] = "self")),
        ["a small item that lasts longer"] = () => new("equipment", "eq_worn_warding_bell", "its durationMs of eq_worn_ward is 99000", LongerWard),
        ["an item with few stars and the whole power"] = () => Small("has 3 stars, but no smallerOf", r => ((JObject)r).Remove("smallerOf")),
        ["an item with a reason that it does not need"] = () => Small("ownPower is only for", r => r["ownPower"] = "because"),
        ["a big item with a reason that it does not need"] = () => Row("equipment", "eq_01", "ownPower is only for", r => r["ownPower"] = "because"),
        ["a level that makes weaker"] = () => Case("equipment", "rules.stars", "level 2 of 3 stars is worse", r => r["rules"]!["stars"]![0]!["levels"]![1]!["strengthBp"] = 7299),
        ["a level too few"] = () => Case("equipment", "rules.stars", "4 stars have 9 levels, section 8 says 10", r => r["rules"]!["stars"]![1]!["levels"]![4]!.Remove()),
        ["a last level with half the stats"] = () => Case("equipment", "rules.stars", "the last level of 5 stars gives 9999 and 10000", r => r["rules"]!["stars"]![2]!["levels"]![9]!["statBp"] = 9999),
        ["a last level with less strength"] = () => Case("equipment", "rules.stars", "the last level of 5 stars gives 10000 and 9999", r => r["rules"]!["stars"]![2]!["levels"]![9]!["strengthBp"] = 9999),
        ["a level that is cheaper"] = () => Case("equipment", "rules.stars", "level 3 of 3 stars costs 499 gold, less than the one before", r => r["rules"]!["stars"]![0]!["levels"]![2]!["costs"]![1]!["count"] = 499),
        ["a level without one of the goods"] = () => Case("equipment", "rules.stars", "level 8 of 3 stars costs 0 enhance_large", r => r["rules"]!["stars"]![0]!["levels"]![7]!["costs"]![1]!.Remove()),
        ["slots for more stars than there are"] = () => Row("units", "u_gen", "slot Heal goes to 5 stars, but rules.stars in equipment.json ends at 4", _ => { }).Also("equipment", r => r["rules"]!["stars"]![2]!.Remove()),
        ["the fragment of the wrong boss"] = () => Row("units", "u_gen", "takes the fragment of the Dark boss, but a unit of Water takes that of the Water boss", r => r["fragment"] = "giant_dark_fragment"),
        ["a fragment of its own for Earth"] = () => Row("units", "u_gen", "a unit of Earth takes that of the Water boss", r => (r["element"], r["fragment"]) = ("earth", "giant_fire_fragment")),
        ["a fragment of the wrong boss for Light"] = () => Row("units", "u_gen", "a unit of Light takes that of the Dark boss", r => (r["element"], r["fragment"]) = ("light", "giant_water_fragment")),
        ["a fragment without a boss"] = () => Row("growth", "giant_fire_fragment", "without the boss that drops it", r => r.Remove("boss")),
        ["a boss that drops something else"] = () => Row("growth", "ma_01", "only a fragment is dropped by one", r => r["boss"] = "fire"),
        ["two fragments of one boss"] = () => Row("growth", "giant_water_fragment", "one more fragment of the Fire boss", r => r["boss"] = "fire"),
        ["a fragment that no step costs"] = () => Row("growth", "giant_water_fragment", "nobody can use it", r => r.Remove("unspendable")).Also("units", r => r["units"]![1]!["fragment"] = "giant_water_fragment"),
        ["goods of an element that no unit has"] = () => Row("growth", "xp_dark", "nobody can use it", r => r.Remove("unspendable")),
        ["goods that a step costs only for an element that no unit has"] = () => Row("growth", "small_dark", "nobody can use it", r => r.Remove("unspendable")).Also("growth", ByElement),
        ["a recipe of which only one good can be earned"] = () => Case("stages", "-", "", NoDrops)
            .Also("equipment", r => ((JArray)r["recipes"]![0]!["costs"]!).Add(JToken.Parse("""{ "kind": "currency", "id": "gold", "count": 1 }"""))) with
        { File = "equipment", Id = "eq_01", Reason = "nobody can earn it" },

        // Every other kind of link.
        ["passive"] = () => Row("units", "u_fire_attacker_01", "passive \"p_gone\"", r => r["passives"]![0] = "p_gone"),
        ["skill of the wrong kind"] = () => Row("units", "u_fire_attacker_01", "it must be Skill", r => r["skill"] = "a_f01"),
        ["effect"] = () => Row("skills", "s_f01", "effect \"ef_gone\"", r => r["effects"]![0]!["effect"] = "ef_gone"),
        ["equipment skill"] = () => Row("equipment", "eq_01", "skill \"q_gone\"", r => r["skill"] = "q_gone"),
        ["enemy skill"] = () => Row("enemies", "en_01", "skill \"n_gone\"", r => r["skills"]![0] = "n_gone"),
        ["boss enemy"] = () => Row("bosses", "bo_01", "enemy \"en_gone\"", r => r["enemy"] = "en_gone"),
        ["boss big attack"] = () => Row("bosses", "bo_01", "bigAttack \"n_gone\"", r => r["bigAttack"] = "n_gone"),
        ["stage enemy"] = () => Row("stages", "st_01", "enemy \"en_gone\"", r => r["waves"]![0]!["enemies"]![0]!["enemy"] = "en_gone"),
        ["stage boss"] = () => Row("stages", "st_01", "boss \"bo_gone\"", r => r["waves"]![1]!["enemies"]![0]!["boss"] = "bo_gone"),
        ["stage drop"] = () => Row("stages", "st_01", "drop \"dr_gone\"", r => r["drops"] = new JArray("dr_01", "dr_gone")),
        ["banner featured"] = () => Row("banners", "banner_launch_limited", "unit \"u_gone\"", r => r["featured"] = "u_gone"),
        ["banner pool"] = () => Row("banners", "banner_launch_limited", "unit \"u_gone\"", r => r["pool"] = new JArray("u_gone")),
        ["drop reward"] = () => Row("drops", "dr_01", "equipment \"eq_gone\"", r => r["entries"]![0]!["reward"]!["id"] = "eq_gone"),
        ["growth cost"] = () => Row("growth", "gr_01", "material \"ma_gone\"", r => r["costs"]![0]!["id"] = "ma_gone"),
        ["shop price"] = () => Case("shop", "li_01", "currency \"silver\"", r => r["shops"]![0]!["lines"]![0]!["price"]![0]!["id"] = "silver"),
        ["shop reward"] = () => Case("shop", "li_01", "material \"ma_gone\"", r => r["shops"]![0]!["lines"]![0]!["gives"]![0]!["id"] = "ma_gone"),
        ["mission reward"] = () => Row("missions", "mi_01", "currency \"silver\"", r => r["rewards"]![0]!["id"] = "silver"),
        ["arena reward"] = () => Case("arena", "firstMaster", "currency \"silver\"", r => r["firstMaster"]![0]!["id"] = "silver"),
        ["event stage"] = () => Row("events", "ev_01", "stage \"st_gone\"", r => r["stages"]![0]!["stage"] = "st_gone"),
        ["raid stage"] = () => Row("raids", "ra_01", "stage \"st_gone\"", r => r["stage"] = "st_gone"),

        // Rows that do not make sense.
        ["hit shares"] = () => Row("skills", "s_f01", "add up to 9999", r => r["hits"]![0]!["shareBp"] = 3999),
        ["power outside its span"] = () => Row("skills", "s_f01", "powerBp 350001 is outside 180000 to 350000", r => r["powerBp"] = 350001),
        ["cooldown outside its span"] = () => Row("skills", "s_f01", "cooldownMs 9900", r => r["cooldownMs"] = 9900),
        ["break outside its span"] = () => Row("skills", "a_f01", "breakValue 3001", r => r["breakValue"] = 3001),
        ["ascended without its last action"] = () => Row("units", "u_fire_attacker_01", "needs trueArts and superArts", r => r.Remove("superArts")),
        ["awakened without superArts"] = () => Row("units", "u_fire_attacker_01", "an awakened unit needs trueArts and superArts", r => { r["tier"] = "awakened"; r.Remove("superArts"); }),
        ["awakened without trueArts"] = () => Row("units", "u_fire_attacker_01", "an awakened unit needs trueArts", r => { r["tier"] = "awakened"; r.Remove("trueArts"); }),
        ["stars against tier"] = () => Row("units", "u_fire_attacker_01", "do not fit the tier", r => r["stars"] = 4),
        ["generator without category"] = () => Row("effects", "ef_gauge", "category is missing", r => r.Remove("category")),
        ["enemy outside the field"] = () => Row("stages", "st_01", "outside the field", r => r["waves"]![0]!["enemies"]![0]!["xMilli"] = 20001),
        ["too many waves"] = () => Row("stages", "st_01", "has 6 waves", r => { while (((JArray)r["waves"]!).Count < 6) ((JArray)r["waves"]!).Add(r["waves"]![0]!.DeepClone()); }),
        ["min above max"] = () => Case("combat", "actions.skill.powerBp", "is above max", r => r["rules"]!["actions"]!["skill"]!["powerBp"]!["min"] = 350001),

        ["place with enemy and boss"] = () => Row("stages", "st_01", "either enemy or boss", r => r["waves"]![0]!["enemies"]![0]!["boss"] = "bo_01"),
        ["place with nobody"] = () => Row("stages", "st_01", "either enemy or boss", r => ((JObject)r["waves"]![0]!["enemies"]![0]!).Remove("enemy")),
        ["hits without element"] = () => Row("skills", "a_f01", "element is missing", r => r.Remove("element")),
        ["hits without damageType"] = () => Row("skills", "a_f01", "damageType is missing", r => r.Remove("damageType")),
        ["hits without powerBp"] = () => Row("skills", "a_f01", "powerBp is missing", r => r.Remove("powerBp")),
        ["power without hits"] = () => Row("skills", "s_f01", "power but no hits", r => r.Remove("hits")),
        ["hits without area"] = () => Row("skills", "s_f01", "hits but no area", r => r.Remove("area")),
        ["box without width"] = () => Row("skills", "s_f01", "needs widthMilli and depthMilli", r => r["area"] = new JObject { ["type"] = "box", ["depthMilli"] = 1 }),
        ["box without depth"] = () => Row("skills", "s_f01", "needs widthMilli and depthMilli", r => r["area"] = new JObject { ["type"] = "box", ["widthMilli"] = 1 }),
        ["action without duration"] = () => Row("skills", "q_01", "durationTicks is missing", r => r.Remove("durationTicks")),
        ["hit after the end"] = () => Row("skills", "s_f01", "after the action has ended", r => r["durationTicks"] = 14),
        ["passive that hits"] = () => Row("skills", "p_f01b", "a passive cannot hit", r => r["powerBp"] = 1),
        ["art with id and placeholder"] = () => Row("skills", "x_f01", "can only be one", r => r["art"]!["placeholder"] = true),
        ["barrier without amountBp"] = () => Row("effects", "ef_barrier", "amountBp is missing", r => r.Remove("amountBp")),
        ["buff without amountBp"] = () => Row("effects", "ef_burn", "amountBp is missing", r => { r["kind"] = "atk_up"; r.Remove("status"); }),
        ["bleed without level"] = () => Row("effects", "ef_burn", "level is missing", r => r["status"] = "bleed"),
        ["bleed above its levels"] = () => Row("effects", "ef_burn", "level 4 is above the 3 levels", r => { r["status"] = "bleed"; r["level"] = 4; }),
        ["soft start after the hard end"] = () => Row("banners", "banner_launch_limited", "softFrom 71 comes after hardAt 70", r => r["softFrom"] = 71),
        ["slot starts above its max"] = () => Row("units", "u_fire_attacker_01", "above its max 4", r => r["slots"]![0]!["max"] = 4),
        ["arts cost above the gauge"] = () => Case("combat", "actions.arts.gaugeCost", "above gauge.max", r => r["rules"]!["actions"]!["arts"]!["gaugeCost"] = 101),
        ["trueArts cost above the gauge"] = () => Case("combat", "actions.trueArts.gaugeCost", "above gauge.maxAwakened", r => r["rules"]!["actions"]!["trueArts"]!["gaugeCost"] = 301),
        ["superArts cost above the gauge"] = () => Case("combat", "actions.superArts.gaugeCost", "above gauge.maxAwakened", r => r["rules"]!["actions"]!["superArts"]!["gaugeCost"] = 301),
        ["superArts cost that only an ascended one could hold"] = () => Case("combat", "actions.superArts.gaugeCost", "above gauge.maxAwakened", r =>
        {
            r["rules"]!["gauge"]!["maxAscended"] = 400;
            r["rules"]!["actions"]!["superArts"]!["gaugeCost"] = 400;
        }),
        ["ascended with a smaller gauge"] = () => Case("combat", "gauge.maxAscended", "is below gauge.maxAwakened", r => r["rules"]!["gauge"]!["maxAscended"] = 299),
        ["gauge summary of another category"] = () => Row("units", "u_gen", "gauge says A, its effects say NoAilment", r => r["gauge"] = "a"),
        ["gauge summary missing"] = () => Row("units", "u_gen", "gauge says none, its effects say NoAilment", r => r.Remove("gauge")),
        ["gauge summary without an effect"] = () => Row("units", "u_fire_attacker_01", "gauge says Fire, its effects say none", r => r["gauge"] = "fire"),
        ["poison without maxHealthPerSecondBp"] = () => Row("status", "poison", "maxHealthPerSecondBp is missing", r => r.Remove("maxHealthPerSecondBp")),
        ["poison without bossCasterAttackPerSecondBp"] = () => Row("status", "poison", "bossCasterAttackPerSecondBp is missing", r => r.Remove("bossCasterAttackPerSecondBp")),
        ["burn without casterAttackPerSecondBp"] = () => Row("status", "burn", "casterAttackPerSecondBp is missing", r => r.Remove("casterAttackPerSecondBp")),
        ["blind without missBp"] = () => Row("status", "blind", "missBp is missing", r => r.Remove("missBp")),
        ["disease without healingReceivedBp"] = () => Row("status", "disease", "healingReceivedBp is missing", r => r.Remove("healingReceivedBp")),
        ["bleed without damageTakenByLevelBp"] = () => Row("status", "bleed", "damageTakenByLevelBp is missing", r => r.Remove("damageTakenByLevelBp")),
        ["paralysis that blocks nothing"] = () => Row("status", "paralysis", "must block Act", r => r.Remove("blocks")),
        ["freeze that blocks nothing"] = () => Row("status", "freeze", "must block Act", r => r.Remove("blocks")),
        ["faint that blocks nothing"] = () => Row("status", "faint", "must block Act", r => r.Remove("blocks")),
        ["seal that blocks nothing"] = () => Row("status", "seal", "must block Skill", r => r.Remove("blocks")),
        ["curse that blocks nothing"] = () => Row("status", "curse", "must block Equipment", r => r.Remove("blocks")),
        ["freeze for ever"] = () => Row("status", "freeze", "durationMs is missing", r => r["durationMs"] = null),

        ["killer against an element"] = () => Row("effects", "ef_barrier", "race is missing", r => { r["kind"] = "killer"; r["element"] = "dark"; }),
        ["killer against a race and an element"] = () => Row("effects", "ef_barrier", "never against an element", r => { r["kind"] = "killer"; r["race"] = "god"; r["element"] = "dark"; }),
        ["enemy with two skills without cooldown"] = () => Case("skills", "-", "", r => ((JArray)r["skills"]!).Add(Copy(r["skills"]!.Last!, "n_02")))
            .Also("enemies", r => r["enemies"]![0]!["skills"] = new JArray("n_01", "n_02")) with
        { File = "enemies", Id = "en_01", Reason = "2 skills without cooldownMs" },
        ["enemy with five skills with cooldown"] = () => Case("skills", "-", "", r => { for (var i = 2; i < 7; i++) ((JArray)r["skills"]!).Add(Copy(r["skills"]![9]!, "n_0" + i, 9000)); })
            .Also("enemies", r => r["enemies"]![0]!["skills"] = new JArray("n_01", "n_02", "n_03", "n_04", "n_05", "n_06")) with
        { File = "enemies", Id = "en_01", Reason = "5 skills with cooldownMs, 4 are the most" },
        ["enemy of a level without a row"] = () => Row("enemies", "en_01", "no row for level 71", r => r["level"] = 71),
        ["enemy of a kind without a row"] = () => Row("enemies", "en_01", "no row for Elite", r => r["kind"] = "elite")
            .Also("combat", r => ((JArray)r["rules"]!["difficulty"]!["targets"]!).RemoveAt(1)),
        ["enemy without a body"] = () => Row("enemies", "en_01", "halfWidthMilli: is missing", r => r.Remove("halfWidthMilli")),
        ["health share on a unit's action"] = () => Row("skills", "s_f01", "for the hits of enemies only", r => r["healthShareBp"] = 800),
        ["a passive that never works"] = () => Row("units", "u_gen", "has 3 passives, but only 2 work before awakening", r => r["passives"] = new JArray("p_gen", "p_f01a", "p_f01b")),
        ["no place for the last unit"] = () => Case("combat", "battle.partyPlaces", "has 3 places for 4 units", r => ((JArray)r["rules"]!["battle"]!["partyPlaces"]!).RemoveAt(0)),
        ["a place outside the field"] = () => Case("combat", "battle.partyPlaces", "outside the field, at 5000, 4001", r => r["rules"]!["battle"]!["partyPlaces"]![0]!["depthMilli"] = 4001),
        ["the same target twice"] = () => Case("combat", "difficulty.targets", "names Mob 2 times", r => r["rules"]!["difficulty"]!["targets"]![1]!["kind"] = "mob"),
        ["the same level twice"] = () => Case("combat", "difficulty.points", "names level 15 2 times", r => r["rules"]!["difficulty"]!["points"]![0]!["level"] = 15),
        ["hits that take less than they take"] = () => Case("combat", "difficulty.targets.Mob.hitBp", "is above max", r => r["rules"]!["difficulty"]!["targets"]![0]!["hitMinBp"] = 501),
        ["a place outside the field, across"] = () => Case("combat", "battle.partyPlaces", "outside the field, at 20001, 1500", r => r["rules"]!["battle"]!["partyPlaces"]![0]!["xMilli"] = 20001),
        ["health share without hits"] = () => Case("skills", "-", "", r => ((JArray)r["skills"]!).Add(JToken.Parse(
            """{ "id": "n_none", "kind": "enemy", "durationTicks": 10, "cooldownMs": 9000, "healthShareBp": 500, "art": { "placeholder": true } }"""))) with
        { Id = "n_none", Reason = "for the hits of enemies only" },
        ["a body wider than the field"] = () => Row("enemies", "en_01", "its body is 20002 wide, and the field only 20000", r => r["halfWidthMilli"] = 10001),
        ["a giant with company"] = () => Row("stages", "st_01", "en_01 has company in its wave", r => ((JArray)r["waves"]![1]!["enemies"]!).Add(JToken.Parse(
            """{ "enemy": "en_01", "xMilli": 19000, "depthMilli": 2000 }"""))).Also("enemies", r => r["enemies"]![0]!["kind"] = "weekly_raid"),
        ["a heal of nearly nothing"] = () => Row("effects", "ef_barrier", "a heal of 499 is outside 500 to 5000", r => { r["kind"] = "heal"; r["amountBp"] = 499; r.Remove("durationMs"); }),
        ["a heal of too much"] = () => Row("effects", "ef_barrier", "a heal of 5001 is outside 500 to 5000", r => { r["kind"] = "heal"; r["amountBp"] = 5001; r.Remove("durationMs"); }),
        ["a heal of too much each second"] = () => Row("effects", "ef_barrier", "a heal of 201 each second is outside 10 to 200", r => { r["kind"] = "heal"; r["amountBp"] = 201; }),
        ["a heal of nothing each second"] = () => Row("effects", "ef_barrier", "a heal of 9 each second is outside 10 to 200", r => { r["kind"] = "heal"; r["amountBp"] = 9; }),
        ["a heal that goes on too long"] = () => Row("effects", "ef_barrier", "a heal of 200 each second for 26000 ms is 5200 in all, more than the 5000", r => { r["kind"] = "heal"; r["amountBp"] = 200; r["durationMs"] = 26_000; }),
        ["heals each second the wrong way round"] = () => Case("combat", "actions.healPerSecondBp", "is above max", r => r["rules"]!["actions"]!["healPerSecondBp"]!["min"] = 201),
        ["a bonus beyond counting"] = () => Row("effects", "ef_barrier", "number too big", r => r["amountBp"] = 100_001),
        ["break beyond counting"] = () => Row("effects", "ef_barrier", "number too big", r => { r["kind"] = "break_damage"; r["breakValue"] = 100_001; }),
        ["break of a skill beyond counting"] = () => Row("skills", "s_f01", "number too big", r => r["breakValue"] = 100_001),
        ["break damage that lasts"] = () => Row("effects", "ef_barrier", "BreakDamage happens at once", r => r["kind"] = "break_damage"),
        ["a cut of the bar that lasts"] = () => Row("effects", "ef_barrier", "BreakBarCut happens at once", r => r["kind"] = "break_bar_cut"),
        // Since T-133 a price may last, but only for the one who pays it.
        ["a price that lasts"] = () => Row("effects", "ef_barrier", "a unit pays with its own health only", r => r["kind"] = "spend_health"),
        ["a price that is never paid"] = () => Row("effects", "ef_barrier", "for less than a second is never paid", r => { r["kind"] = "spend_health"; r["durationMs"] = 900; }),
        ["a barrier that grows"] = () => Row("effects", "ef_barrier", "\"mostAtHealthBp\" is for a bonus", r => r["mostAtHealthBp"] = 3000),
        ["a bonus that grows until death"] = () => Row("effects", "ef_barrier", "number too small", r => r["mostAtHealthBp"] = 0),
        ["a bonus that grows from the start"] = () => Row("effects", "ef_barrier", "number too big", r => r["mostAtHealthBp"] = 10_000),
        ["layers of what does not stack"] = () => Row("effects", "ef_barrier", "\"maxStacks\" needs \"stacks\": true", r => r["maxStacks"] = 2),
        ["one layer"] = () => Row("effects", "ef_barrier", "number too small", r => { r["stacks"] = true; r["maxStacks"] = 1; }),
        ["layers of an ailment"] = () => Row("effects", "ef_burn", "Status has no layers", r => { r["stacks"] = true; r["maxStacks"] = 2; }),
        ["a barrier for this action"] = () => Row("effects", "ef_barrier", "\"thisAction\" is for a bonus that makes hits stronger", r => { r["thisAction"] = true; r.Remove("durationMs"); }),
        ["more than all of the damage"] = () => Row("effects", "ef_barrier", "no more than all of the damage", r => { r["kind"] = "heal_by_damage"; r["amountBp"] = 10_001; }),
        ["damage that heals without a number"] = () => Row("effects", "ef_barrier", "amountBp is missing", r => { r["kind"] = "heal_by_damage"; r.Remove("amountBp"); }),
        ["damage that heals without a most"] = () => Case("combat", "actions.healByDamageMaxBp", "it is missing, and effect ef_barrier heals by damage", r => ((JObject)r["rules"]!["actions"]!).Remove("healByDamageMaxBp"))
            .Also("effects", r => r["effects"]!.Single(e => (string?)e["id"] == "ef_barrier")["kind"] = "heal_by_damage"),
        ["a small item with fewer layers"] = () => new("equipment", "eq_worn_warding_bell", "counts in another way than eq_ward", Sample.Change(Sample.Shipped, "effects", r =>
        {
            var row = r["effects"]!.Single(e => (string?)e["id"] == "eq_ward");
            (row["stacks"], row["maxStacks"]) = (true, 2);
        })),
        ["a cut of the cooldown that lasts"] = () => Row("effects", "ef_barrier", "CooldownCut happens at once", r => r["kind"] = "cooldown_cut"),
        ["a heal that ends too soon"] = () => Row("effects", "ef_barrier", "a heal for 900 ms ends before", r => { r["kind"] = "heal"; r["durationMs"] = 900; }),
        ["a revive of more than all"] = () => Row("effects", "ef_barrier", "more than all of it", r => { r["kind"] = "revive"; r["amountBp"] = 10001; }),
        ["a price of more than all"] = () => Row("effects", "ef_barrier", "more than all of it", r => { r["kind"] = "spend_health"; r["amountBp"] = 10001; }),
        ["a cut of more than all in a raid"] = () => Row("effects", "ef_barrier", "more than all of it", r => { r["kind"] = "break_bar_cut"; r["raidAmountBp"] = 10001; }),
        ["a cut without a share for raids"] = () => Row("effects", "ef_barrier", "raidAmountBp is missing", r => r["kind"] = "break_bar_cut"),
        ["cooldown_cut without a time"] = () => Row("effects", "ef_barrier", "cooldownMs is missing", r => r["kind"] = "cooldown_cut"),
        ["break_damage without a number"] = () => Row("effects", "ef_barrier", "breakValue is missing", r => r["kind"] = "break_damage"),
        ["a revive that lasts"] = () => Row("effects", "ef_barrier", "Revive happens at once", r => r["kind"] = "revive"),
        ["a barrier with a break number"] = () => Row("effects", "ef_barrier", "breakValue is for BreakDamage only", r => r["breakValue"] = 5),
        ["a barrier with a cooldown"] = () => Row("effects", "ef_barrier", "cooldownMs is for CooldownCut only", r => r["cooldownMs"] = 500),
        ["a barrier with a share for raids"] = () => Row("effects", "ef_barrier", "raidAmountBp is for BreakBarCut only", r => r["raidAmountBp"] = 5),
        ["items ready again for a time"] = () => Row("effects", "ef_barrier", "EquipmentReady happens at once", r => r["kind"] = "equipment_ready"),
        ["a barrier for one type of item"] = () => Row("effects", "ef_barrier", "equipmentType is for EquipmentSpeedUp only", r => r["equipmentType"] = "heal"),
        ["items faster without a number"] = () => Row("effects", "ef_barrier", "amountBp is missing", r => { r["kind"] = "equipment_speed_up"; r.Remove("amountBp"); }),
        ["items faster than the most"] = () => Row("effects", "ef_barrier", "amountBp 10001 is above 10000", r => { r["kind"] = "equipment_speed_up"; r["amountBp"] = 10001; }),
        ["items faster without a most"] = () => Row("effects", "ef_barrier", "equipmentSpeedUpMaxBp is missing", r => r["kind"] = "equipment_speed_up")
            .Also("combat", r => ((JObject)r["rules"]!["actions"]!).Remove("equipmentSpeedUpMaxBp")),
        ["a small item that makes others faster"] = () => new("equipment", "eq_worn_tuning_fork", "eq_worn_tune is for other items than eq_tune", Sample.Change(Sample.Shipped, "effects", r =>
        {
            foreach (var (id, bp, type) in new[] { ("eq_tune", 1_000, "heal"), ("eq_worn_tune", 600, "magic") })
            {
                var row = (JObject)r["effects"]!.Single(e => (string?)e["id"] == id);
                row.Remove("gauge");
                (row["kind"], row["amountBp"], row["durationMs"], row["equipmentType"]) = ("equipment_speed_up", bp, 20_000, type);
            }
        })),
        ["heals the wrong way round"] = () => Case("combat", "actions.healBp", "is above max", r => r["rules"]!["actions"]!["healBp"]!["min"] = 5001),

        // What only the code that makes the battle knows. Each through another door: a unit, an item, an enemy, the rules.
        ["a buff without an end"] = () => Row("effects", "ef_barrier", "no battle can be made with it: it needs \"durationMs\"", r => r.Remove("durationMs")),
        ["a debuff of an enemy without an end"] = () => Case("effects", "-", "", r => ((JArray)r["effects"]!).Add(JToken.Parse(
            """{ "id": "ef_weak", "kind": "atk_down", "stacks": false, "amountBp": 100 }"""))).Also("skills", r => r["skills"]!.Last!["effects"] = JArray.Parse(
            """[{ "effect": "ef_weak", "chanceBp": 10000, "target": "hit" }]""")) with
        { Id = "ef_weak", Reason = "it needs \"durationMs\"" },
        ["a passive for whoever is hit"] = () => Case("skills", "-", "", r => r["skills"]!.Single(s => (string?)s["id"] == "p_gen")["effects"]![0]!["target"] = "hit")
            with
        { File = "effects", Id = "ef_gauge", Reason = "a passive hits nobody" },
        ["a moment that nobody knows"] = () => Row("skills", "p_gen", "allowed values", r => r["when"] = "was_bored"),
        ["a moment that brings nothing"] = () => Row("skills", "p_f01a", "no battle can be made with it: its moment brings nothing", r => r["when"] = "was_hit"),
        ["a question that nobody knows"] = () => Row("skills", "p_gen", "allowed values", r => r["effects"]![0]!["onlyIf"] = new JObject { ["is"] = "enemy_sad" }),
        ["a question that a passive cannot ask"] = () => Row("skills", "p_gen", "only an action is critical or used", r => r["effects"]![0]!["onlyIf"] = new JObject { ["is"] = "first_use" }),
        ["a question about more than all health"] = () => Row("skills", "p_gen", "healthBp", r => r["effects"]![0]!["onlyIf"] = new JObject { ["is"] = "own_health_under", ["healthBp"] = 10_001 }),
        ["once without a moment"] = () => Row("skills", "p_gen", "\"oncePerFight\" needs \"when\"", r => r["oncePerFight"] = true),
        ["a push without a hit"] = () => Row("bosses", "bo_01", "pushMilli needs a big attack that hits", r => r["pushMilli"] = 100)
            .Also("bosses", r => r["bosses"]![0]!["bigAttack"] = "n_none").Also("skills", r => ((JArray)r["skills"]!).Add(JToken.Parse(
            """{ "id": "n_none", "kind": "enemy", "durationTicks": 10, "cooldownMs": 9000, "art": { "placeholder": true } }"""))),
        ["a status that blocks more than the sim knows"] = () => Case("status", "effects", "\"blocks\" says something else", r => r["effects"]![0]!["blocks"] = new JArray("act")),
        ["no damage at all"] = () => Case("combat", "-", "minimumDamage: number too small", r => r["rules"]!["damage"]!["minimumDamage"] = 0),

        // What the schema catches.
        ["critical chance under the old name"] = () => Row("units", "u_gen", "no such key", r => r["criticalBp"] = 1),
        ["same id twice"] = () => Case("drops", "dr_01", "stands 2 times", r => ((JArray)r["drops"]!).Add(r["drops"]![0]!.DeepClone())),
        ["missing key"] = () => Row("units", "u_fire_attacker_01", "stats90.atk: is missing", r => ((JObject)r["stats90"]!).Remove("atk")),
        ["missing combat number"] = () => Case("combat", "-", "criticalBp: is missing", r => ((JObject)r["rules"]!["damage"]!).Remove("criticalBp")),
        ["unknown key"] = () => Row("units", "u_fire_attacker_01", "no such key", r => r["atack"] = 1),
        ["half a number"] = () => Row("units", "u_fire_attacker_01", "whole number", r => r["stats90"]!["atk"] = 0.5),
        ["negative number"] = () => Row("drops", "dr_01", "too small", r => r["entries"]![0]!["chanceBp"] = -1),
        ["unknown word"] = () => Row("units", "u_fire_attacker_01", "allowed values (is \"plasma\")", r => r["element"] = "plasma"),
        ["number above int"] = () => Row("units", "u_fire_attacker_01", "units[0].stats90.atk: 3000000000 is too big", r => r["stats90"]!["atk"] = 3_000_000_000),
        ["number above long"] = () => Row("units", "u_fire_attacker_01", "units[0].stats90.atk: 99999999999999999999 is too big", r => r["stats90"]!["atk"] = new JValue((object)System.Numerics.BigInteger.Parse("99999999999999999999"))),
        ["a list of nothing"] = () => Case("units", "units[0]", "object expected", r => r["units"] = new JArray(JValue.CreateNull())),

        // Files as a whole.
        ["missing file"] = () => new("flags", "-", "missing", Sample.Full.With("flags", null)),
        ["unknown file"] = () => new("flagz", "-", "no such config file", Sample.Full.With("flagz", "{}")),
        ["not JSON"] = () => new("flags", "-", "not readable", Sample.Full.With("flags", "{ \"flags\": [")),
        ["empty file"] = () => new("flags", "-", "not readable", Sample.Full.With("flags", "")),
        ["leading zero"] = () => Text("combat", "\"unitsPerParty\": 4", "\"unitsPerParty\": 04"),
        ["hex"] = () => Text("combat", "\"unitsPerParty\": 4", "\"unitsPerParty\": 0x4"),
        ["single quotes"] = () => Text("combat", "\"unitsPerParty\"", "'unitsPerParty'"),
        ["comma at the end"] = () => Text("combat", "\"timeLimitMs\": 600000", "\"timeLimitMs\": 600000,"),
        ["broken letters"] = () => Text("shop", "crystals", "\ud800"),
        ["same key twice"] = () => new("flags", "-", "not readable", Sample.Full.With("flags", "{ \"flags\": [], \"flags\": [] }")),
        ["text after the end"] = () => new("flags", "-", "after", Sample.Full.With("flags", "{ \"flags\": [] } {}")),
    };

    /// <summary>Text that is not strict JSON, though many readers let it pass.</summary>
    private static Broken Text(string file, string from, string to)
    {
        var text = Sample.Full.Text(file)!;
        Assert.Contains(from, text);
        return new(file, "-", "not readable as JSON", Sample.Full.With(file, text.Replace(from, to)));
    }

    private static void NoDrops(JObject stages)
    {
        stages["stages"]![0]!["drops"] = new JArray();
        ((JObject)stages["stages"]![0]!).Remove("luckTable");
    }

    public static TheoryData<string> CaseNames => new(Cases.Keys);

    [Theory, MemberData(nameof(CaseNames))]
    public void RefusesEachBrokenCase(string name)
    {
        var broken = Cases[name]();
        var problems = Check(broken.Files);
        Assert.Contains(problems, p => p.File == broken.File && p.Id == broken.Id && p.Reason.Contains(broken.Reason));
        Assert.All(problems, p => Assert.NotEmpty(p.Reason));
    }

    /// <summary>The table of section 11.1, without energy (energy.json). Each event brings a currency of its own.</summary>
    [Fact]
    public void EverythingCountableIsListed()
    {
        var tables = ConfigLoader.Load(Sample.Shipped).Tables;
        Assert.Equal(["ArenaMedal arena_medal", "Crystals crystals", "DupeToken dupe_token", "Gold gold", "GuildMark guild_mark", "Soul soul"],
            tables.CurrencyTable.All.Where(c => c.Kind != CurrencyKind.Event).Select(c => $"{c.Kind} {c.Id}").Order(StringComparer.Ordinal));
        Assert.Equal(tables.GameEventTable.All.Select(e => e.Currency!).Order(StringComparer.Ordinal), tables.CurrencyTable.All.Where(c => c.Kind == CurrencyKind.Event).Select(c => c.Id).Order(StringComparer.Ordinal));
        Assert.Equal(["BreakStone 1", "Boost 6", "Enhance 2", "EquipmentBreakStone 5", "Evolution 15", "Fragment 3", "RaidCore 1", "Xp 7"],
            tables.MaterialTable.All.GroupBy(m => m.Kind).Select(g => $"{g.Key} {g.Count()}").OrderBy(line => line == "BreakStone 1" ? "" : line, StringComparer.Ordinal));
        Assert.All(tables.CurrencyTable.All.Where(c => c.Kind != CurrencyKind.Event).Select(c => c.Limit).Concat(tables.MaterialTable.All.Select(m => m.Limit)), limit => Assert.True(limit > 0));
        // Without them the schema says so.
        foreach (var key in new[] { "kind", "limit" })
            Assert.Contains(Check(Sample.Change(Sample.Shipped, "shop", r => ((JObject)r["currencies"]![1]!).Remove(key))), p => p is { File: "shop", Id: "gold" } && p.Reason.EndsWith($"{key}: is missing", StringComparison.Ordinal));
    }

    /// <summary>One sentence each: no source, no use, a price and a reward that name nothing. More of them stand in the cases above.</summary>
    [Fact]
    public void EarnedAndSpent()
    {
        void One(string id, string reason, ConfigFiles files) => Assert.Contains(Check(files), p => p.Id == id && p.Reason.StartsWith(reason, StringComparison.Ordinal));
        Assert.Empty(Check(Sample.Full));
        One("ma_02", "nobody can earn it: ", Cases["nobody can earn the material"]().Files);
        One("ma_02", "nobody can use it: ", Cases["nobody can use the material"]().Files);
        One("gr_01", "points at material \"ma_gone\", which does not exist", Cases["growth cost"]().Files);
        One("li_01", "points at material \"ma_gone\", which does not exist", Cases["shop reward"]().Files);
    }

    /// <summary>A recipe that somebody can pay gives its item, and copies of any unit that somebody can have give tokens.</summary>
    [Fact]
    public void RecipesAndCopiesAreSources()
    {
        string[] Unearned(ConfigFiles files) => [.. Check(files).Where(p => p.Reason.StartsWith("nobody can earn it", StringComparison.Ordinal)).Select(p => p.Id).Order(StringComparer.Ordinal)];
        var crafted = Sample.Changed("drops", r => r["drops"]![0]!["entries"]![0]!["reward"] = new JObject { ["kind"] = "material", ["id"] = "ma_01", ["count"] = 1 });
        Assert.Empty(Unearned(crafted));
        Assert.Equal(["eq_01"], Unearned(Sample.Change(crafted, "equipment", r => r["recipes"] = new JArray())));
        Assert.Equal(["eq_01", "ma_02"], Unearned(Sample.Change(Sample.Change(crafted, "growth", r => ((JArray)r["materials"]!).Add(Material("ma_02"))),
            "equipment", r => r["recipes"]![0]!["costs"]![0]!["id"] = "ma_02")));

        var token = Sample.Changed("shop", r => ((JObject)r["currencies"]!.Single(c => (string?)c["id"] == "dupe_token")).Remove("unearnable"));
        Assert.Empty(Unearned(token));
        var closed = Sample.Change(Sample.Change(token, "banners", r => r["banners"] = new JArray()), "units", r => { foreach (var u in r["units"]!) u["unearnable"] = "left the banners"; });
        Assert.Equal(["dupe_token"], Unearned(closed));
        Assert.Empty(Unearned(Sample.Change(closed, "units", r => r["units"]![0]!["starter"] = true)));
    }

    /// <summary>The code that makes the battle is asked about stages too, not only about units, items and enemies.</summary>
    [Fact]
    public void AStageThatCannotBePlayedIsNamed()
    {
        Assert.Empty(Game.Sim.FromConfig.SetupFromConfig.Refusals(ConfigLoader.Load(Sample.Full)));
        var refused = Assert.Single(Game.Sim.FromConfig.SetupFromConfig.Refusals(ConfigLoader.Load(Cases["too many waves"]().Files)));
        Assert.Equal(("stage st_01", "stage st_01"), (refused.Making, refused.Problem.Where));
        Assert.Contains("number of waves", refused.Problem.Reason);
        Assert.Single(Check(Cases["too many waves"]().Files), p => p is { File: "stages", Id: "st_01" });
    }

    [Fact]
    public void AUnitThatLeftTheBannersStaysWithAReason()
    {
        var files = Sample.Change(Sample.Changed("banners", r => r["banners"] = new JArray()), "units", r => { foreach (var u in r["units"]!) u["unearnable"] = "left the banners"; });
        Assert.Empty(Check(files));
        Assert.True(ConfigLoader.Load(files).Tables.UnitTable.TryFindById("u_fire_attacker_01", out _));
    }

    [Fact]
    public void FinalArtRefusesPlaceholders()
    {
        var problems = new ConfigValidator(finalArt: true).Check(Sample.Full);
        Assert.Equal(["a_f01", "n_01", "q_01", "s_f01", "t_f01"], problems.Select(p => p.Id));
        Assert.All(problems, p => Assert.Contains("placeholder", p.Reason));
    }

    /// <summary>T-128: a resistance is against an element, or against physical or magic hits, or against everything. Never against two of these.</summary>
    [Theory]
    [InlineData("resistance_up")]
    [InlineData("resistance_down")]
    public void ElementOrDamageType(string kind)
    {
        Assert.Empty(Problems(null, null));
        Assert.Empty(Problems("dark", null));
        Assert.Empty(Problems(null, "magic"));
        Assert.Contains(Problems("dark", "magic"), p => p is { File: "effects", Id: "ef_barrier" } && p.Reason.Contains("only one of them can hold", StringComparison.Ordinal));
        // Also one that no skill has, which no battle would ever stumble over.
        Assert.Contains(Check(Sample.Changed("effects", r => ((JArray)r["effects"]!).Add(new JObject
        {
            ["id"] = "ef_unused",
            ["kind"] = kind,
            ["stacks"] = false,
            ["amountBp"] = 1_000,
            ["durationMs"] = 5_000,
            ["element"] = "dark",
            ["damageType"] = "magic",
        }))), p => p is { File: "effects", Id: "ef_unused" } && p.Reason.Contains("only one of them can hold", StringComparison.Ordinal));
        kind = "damage_taken_up";
        Assert.Contains(Problems(null, "magic"), p => p is { File: "effects", Id: "ef_barrier" } && p.Reason.Contains("damageType is for a resistance only", StringComparison.Ordinal));

        IReadOnlyList<ConfigProblem> Problems(string? element, string? type) => Check(Sample.Changed("effects", r =>
        {
            var row = (JObject)r["effects"]!.Single(e => (string?)e["id"] == "ef_barrier");
            row["kind"] = kind;
            if (element != null) row["element"] = element;
            if (type != null) row["damageType"] = type;
        }));
    }

    /// <summary>A small share is right when it comes each second, and only then.</summary>
    [Fact]
    public void ASmallHealEachSecond()
    {
        Assert.Empty(Problems(20_000));
        Assert.Contains(Problems(null), p => p.Reason.Contains("a heal of 200 is outside 500 to 5000", StringComparison.Ordinal));

        static IReadOnlyList<ConfigProblem> Problems(int? time) => Check(Sample.Changed("effects", r =>
        {
            var row = (JObject)r["effects"]!.Single(e => (string?)e["id"] == "ef_barrier");
            (row["kind"], row["amountBp"]) = ("heal", 200);
            if (time == null) row.Remove("durationMs");
            else row["durationMs"] = time;
        }));
    }

    /// <summary>On a passive a heal without a time comes each second for as long as the passive holds, so it is never one at once.</summary>
    [Fact]
    public void AHealOfAPassiveComesEachSecond()
    {
        Assert.Empty(Problems(100, "passive"));
        Assert.Contains(Problems(5000, "passive"), p => p.Reason.Contains("a heal of 5000 each second is outside 10 to 200", StringComparison.Ordinal));
        Assert.Contains(Problems(100, "skill"), p => p.Reason.Contains("a heal of 100 is outside 500 to 5000", StringComparison.Ordinal));
        // The same row on both is measured twice.
        Assert.Contains(Problems(5000, "both"), p => p.Reason.Contains("each second is outside", StringComparison.Ordinal));
        Assert.Contains(Problems(100, "both"), p => p.Reason.Contains("is outside 500 to 5000", StringComparison.Ordinal));
        // T-130: one that comes with a moment is a heal at once.
        Assert.Empty(Problems(5000, "moment"));
        Assert.Contains(Problems(100, "moment"), p => p.Reason.Contains("a heal of 100 is outside 500 to 5000", StringComparison.Ordinal));

        static IReadOnlyList<ConfigProblem> Problems(int share, string where) => Check(Sample.Change(Sample.Change(Sample.Shipped, "effects", r => ((JArray)r["effects"]!).Add(new JObject
        {
            ["id"] = "ef_dew",
            ["kind"] = "heal",
            ["stacks"] = false,
            ["amountBp"] = share,
        })), "skills", r =>
        {
            foreach (var id in where switch { "passive" => ["u05_p1"], "moment" => ["u05_p2"], "skill" => ["u05_skill"], _ => new[] { "u05_p1", "u05_skill" } }) Give(r, id, "ef_dew", "self");
            if (where != "moment") return;
            var row = (JObject)r["skills"]!.Single(s => (string?)s["id"] == "u05_p2");
            (row["when"], row["effects"]) = ("was_hit", new JArray(row["effects"]!.Last!));
        }));
    }

    private static void Give(JObject skills, string id, string effect, string target)
    {
        var row = (JObject)skills["skills"]!.Single(s => (string?)s["id"] == id);
        if (row["effects"] == null) row["effects"] = new JArray();
        ((JArray)row["effects"]!).Add(new JObject { ["effect"] = effect, ["chanceBp"] = 10_000, ["target"] = target });
    }

    /// <summary>
    /// Whatever a team brings, a skill waits at least half of its cooldown. Four units; the shortest cooldown is the 13 s of u01 and that of u05 is 16 s, as this test makes them (Waits): it is
    /// about the rule and must not move with a hero.
    /// </summary>
    [Theory]
    // Four of u05 in a team, each gives it to all: 4 on the 16 s of its own skill. Three beside a u01 are 3 on 13 s, which is less.
    [InlineData("u05_skill", "allies", 16_000 / 8, "u05")]
    [InlineData("u05_skill", "ally", 16_000 / 8, "u05")]
    // Not for himself: three others.
    [InlineData("u05_skill", "other_allies", 13_000 / 6, "u01")]
    // Only its own, 16 s.
    [InlineData("u05_skill", "self", 16_000 / 2, "u05")]
    [InlineData("u05_arts", "allies", 16_000 / 8, "u05")]
    // Only one kind of Arts at a time, but beside the skill.
    [InlineData("u05_arts u05_true u05_super", "allies", 16_000 / 8, "u05")]
    [InlineData("u05_skill u05_arts", "allies", 16_000 / 16, "u05")]
    // Three items on each of four units.
    [InlineData("eq_tuning_fork_use", "allies", 13_000 / 24, "u01")]
    [InlineData("eq_tuning_fork_use", "self", 13_000 / 6, "u01")]
    public void NoTeamEmptiesACooldown(string skills, string target, int most, string unit)
    {
        most -= most % 100;
        // Another effect on the big fork is wrong for the small one too. That is another problem.
        Assert.DoesNotContain(Problems(most), IsCut);
        Assert.Contains(Problems(most + 100), p => IsCut(p) && p is { File: "units" } && p.Id == unit && skills.Split(' ').Any(id => p.Reason.Contains(id, StringComparison.Ordinal)));
        Assert.Contains(Problems(1_000_000), IsCut);

        static bool IsCut(ConfigProblem p) => p.Reason.Contains("come off the", StringComparison.Ordinal);
        IReadOnlyList<ConfigProblem> Problems(int cut) => Check(Sample.Change(Sample.Change(Sample.Shipped, "effects", r =>
        {
            NoFasterItems(r);
            ((JArray)r["effects"]!).Add(new JObject { ["id"] = "ef_cut", ["kind"] = "cooldown_cut", ["stacks"] = false, ["cooldownMs"] = cut });
        }), "skills", r =>
        {
            Waits(r);
            foreach (var id in skills.Split(' ')) Give(r, id, "ef_cut", target);
        }));
    }

    /// <summary>Heroes of today make items faster. In these tests nobody does but the row that they bring.</summary>
    private static void NoFasterItems(JObject effects)
    {
        foreach (var row in effects["effects"]!.Where(row => (string?)row["kind"] == "equipment_speed_up")) row["kind"] = "def_up";
    }

    private static void Waits(JObject skills)
    {
        foreach (var row in skills["skills"]!.Where(row => (string?)row["kind"] == "skill")) row["cooldownMs"] = (string?)row["id"] switch { "u01_skill" => 13_000, "u05_skill" => 16_000, _ => 14_000 };
    }

    /// <summary>
    /// T-132: an item can be used more often in the time of a skill as soon as anything makes items faster. With a wait of 40 s it still comes once at twice the speed in the
    /// 13 s of u01. With 20 s it comes twice, so half as much is allowed.
    /// </summary>
    [Theory]
    [InlineData(40_000, true, 13_000 / 24)]
    [InlineData(20_000, false, 13_000 / 24)]
    [InlineData(20_000, true, 13_000 / 48)]
    public void AFasterItemCutsMoreOften(int cooldown, bool faster, int most)
    {
        most -= most % 100;
        Assert.DoesNotContain(Problems(most), IsCut);
        Assert.Contains(Problems(most + 100), IsCut);

        static bool IsCut(ConfigProblem p) => p.Reason.Contains("come off the", StringComparison.Ordinal);
        IReadOnlyList<ConfigProblem> Problems(int cut) => Check(Sample.Change(Sample.Change(Sample.Shipped, "effects", r =>
        {
            var rows = (JArray)r["effects"]!;
            rows.Add(new JObject { ["id"] = "ef_cut", ["kind"] = "cooldown_cut", ["stacks"] = false, ["cooldownMs"] = cut });
            NoFasterItems(r);
            if (faster) rows.Add(new JObject { ["id"] = "ef_fast", ["kind"] = "equipment_speed_up", ["stacks"] = false, ["amountBp"] = 100, ["durationMs"] = 1_000 });
        }), "skills", r =>
        {
            Waits(r);
            foreach (var id in new[] { "eq_tuning_fork_use", "eq_worn_tuning_fork_use" })
                if (r["skills"]!.SingleOrDefault(s => (string?)s["id"] == id) is { } fork) fork["cooldownMs"] = cooldown;
            Give(r, "eq_tuning_fork_use", "ef_cut", "allies");
        }));
    }

    /// <summary>T-132: what the kits of docs/tickets/first-ten.md want passes: items faster with Arts, of all types or of one, and ready again.</summary>
    [Fact]
    public void FasterItemsAreValid() => Assert.Empty(Check(Sample.Change(Sample.Change(Sample.Shipped, "effects", r => ((JArray)r["effects"]!).Merge(JArray.Parse("""
        [{ "id": "ef_fast", "kind": "equipment_speed_up", "stacks": false, "amountBp": 3500, "durationMs": 30000 }, { "id": "ef_fast_heal", "kind": "equipment_speed_up", "stacks": false, "amountBp": 10000, "equipmentType": "heal" },
         { "id": "ef_items", "kind": "equipment_ready", "stacks": false }]
        """))), "skills", r =>
    {
        Give(r, "u05_true", "ef_fast", "allies");
        Give(r, "u05_true", "ef_items", "self");
        Give(r, "u05_p1", "ef_fast_heal", "self");
    })));

    /// <summary>These come so often, or from so many, that nobody could say what is too much.</summary>
    [Theory]
    [InlineData("u05_basic")]
    [InlineData("en_ember_hound_bite")]
    [InlineData("u05_p1")]
    public void NoCutWithABasicAttackOrFromAnEnemy(string skill) =>
        Assert.Contains(Check(Sample.Change(Sample.Change(Sample.Shipped, "effects", r => ((JArray)r["effects"]!).Add(new JObject
        {
            ["id"] = "ef_cut",
            ["kind"] = "cooldown_cut",
            ["stacks"] = false,
            ["cooldownMs"] = 100,
        })), "skills", r => Give(r, skill, "ef_cut", "self"))), p => p is { File: "skills" } && p.Id == skill && p.Reason.Contains("cooldown_cut", StringComparison.Ordinal));

    /// <summary>T-131: u01 as docs/tickets/first-ten.md wants her passes, and each slip in it is named.</summary>
    [Fact]
    public void AStateOfAUnit()
    {
        Assert.Empty(Check(Burning(_ => { }, _ => { })));
        Named("skills", "u01_true", "inStance \"u01_arts\" is of the kind Arts, it must be TrueArts", (r, _) => Row(r, "u01_true")["inStance"] = "u01_arts");
        Named("skills", "u01_true", "points at inStance \"u01_gone\"", (r, _) => Row(r, "u01_true")["inStance"] = "u01_gone");
        Named("units", "u01", "nothing brings it there", (r, _) => Row(r, "u01_true")["effects"]![0]!["effect"] = "u01_ember");
        Named("units", "u01", "nothing lifts it there", (r, _) => ((JArray)Row(r, "u01_arts")["effects"]!).Last!.Remove());
        Named("effects", "u01_ignite", "durationMs is missing", (_, r) => Effect(r, "u01_ignite").Remove("durationMs"));
        Named("effects", "u01_white", "StanceUp happens at once", (_, r) => Effect(r, "u01_white")["durationMs"] = 1_000);
        Named("skills", "u01_p2", "number too big", (r, _) => Row(r, "u01_p2")["effects"]![0]!["stage"] = 3);
        // Only what begins a state may do without a blow.
        Named("skills", "u01_lit", "it has no hits, and TrueArts always has", (r, _) => { var row = Row(r, "u01_lit"); row.Remove("hits"); row.Remove("powerBp"); });
        // What a unit has only in its state counts like the rest of it.
        Named("units", "u01", "gauge says none, its effects say A", (r, _) => ((JArray)Row(r, "u01_lit")["effects"]!).Add(JToken.Parse("""{ "effect": "u02_spring", "chanceBp": 10000, "target": "self" }""")));
        var most = 16_000 / 8;
        Assert.DoesNotContain(Check(Burning(r => Cuts(r), r => Cut(r, most / 4))), p => p.Reason.Contains("come off the", StringComparison.Ordinal));
        Assert.Contains(Check(Burning(r => Cuts(r), r => Cut(r, 4 * most))), p => p.Reason.Contains("come off the", StringComparison.Ordinal) && p.Reason.Contains("u01_lit", StringComparison.Ordinal));

        static JObject Row(JObject r, string id) => (JObject)r["skills"]!.Single(s => (string?)s["id"] == id);
        static JObject Effect(JObject r, string id) => (JObject)r["effects"]!.Single(s => (string?)s["id"] == id);
        static void Cuts(JObject r) => ((JArray)Row(r, "u01_lit")["effects"]!).Add(JToken.Parse("""{ "effect": "ef_cut", "chanceBp": 10000, "target": "allies" }"""));
        static void Cut(JObject r, int ms) => ((JArray)r["effects"]!).Add(new JObject { ["id"] = "ef_cut", ["kind"] = "cooldown_cut", ["stacks"] = false, ["cooldownMs"] = ms });
        static void Named(string file, string id, string reason, Action<JObject, JObject> change)
        {
            var burning = Burning(_ => { }, _ => { });
            var (skills, effects) = (ConfigLoader.Parse(burning, "skills"), ConfigLoader.Parse(burning, "effects"));
            change(skills, effects);
            var problems = Check(Sample.Before.With("skills", skills.ToString()).With("effects", effects.ToString()));
            Assert.True(problems.Any(p => p.File == file && p.Id == id && p.Reason.Contains(reason, StringComparison.Ordinal)), reason + "\n" + string.Join("\n", problems));
        }

        static ConfigFiles Burning(Action<JObject> skills, Action<JObject> effects) => Sample.Change(Sample.Change(Sample.Before, "effects", r =>
        {
            ((JArray)r["effects"]!).Merge(JArray.Parse("""
                [{ "id": "u01_ignite", "kind": "stance", "stacks": false, "durationMs": 180000 }, { "id": "u01_white", "kind": "stance_up", "stacks": false },
                 { "id": "u01_edge2", "kind": "atk_up", "stacks": false, "amountBp": 2500 }]
                """));
            effects(r);
        }), "skills", r =>
        {
            var lit = (JObject)Row(r, "u01_true").DeepClone();
            lit["id"] = "u01_lit";
            Row(r, "u01_true").Replace(JToken.Parse("""
                { "id": "u01_true", "kind": "true_arts", "durationTicks": 80, "inStance": "u01_lit", "effects": [{ "effect": "u01_ignite", "chanceBp": 10000, "target": "self" }], "art": { "placeholder": true } }
                """));
            ((JArray)r["skills"]!).Add(lit);
            ((JArray)Row(r, "u01_arts")["effects"]!).Add(JToken.Parse("""{ "effect": "u01_white", "chanceBp": 10000, "target": "self" }"""));
            Row(r, "u01_p2")["effects"] = JArray.Parse("""[{ "effect": "u01_edge2", "chanceBp": 10000, "target": "self", "stage": 1 }]""");
            Row(r, "u01_p3")["effects"]![0]!["stage"] = 2;
            skills(r);
        });
    }

    /// <summary>T-128: the span is that of the game, and a version from before it has none.</summary>
    [Fact]
    public void SuperArtsBreak()
    {
        Assert.Equal((2000, 6000), ConfigLoader.Load(Sample.Shipped).Combat.Actions.SuperArts.BreakValue is { } span ? (span.Min, span.Max) : default);
        Assert.Empty(With(2000));
        Assert.Empty(With(6000));
        foreach (var outside in new[] { 1999, 6001 })
            Assert.Contains(With(outside), p => p is { File: "skills", Id: "x_f01" } && p.Reason.Contains($"breakValue {outside} is outside 2000 to 6000", StringComparison.Ordinal));
        Assert.Empty(Check(Sample.Change(Changed(6001), "combat", r => ((JObject)r["rules"]!["actions"]!["superArts"]!).Remove("breakValue"))));

        static ConfigFiles Changed(int value) => Sample.Changed("skills", r => r["skills"]!.Single(s => (string?)s["id"] == "x_f01")["breakValue"] = value);
        static IReadOnlyList<ConfigProblem> With(int value) => Check(Changed(value));
    }

    [Fact]
    public void AHitMayStateThatItHasNoPower() =>
        Assert.Empty(Check(Sample.Changed("skills", r => { r["skills"]![0]!["powerBp"] = 0; r["skills"]![0]!["breakValue"] = 0; })));

    /// <summary>Typed in from the spec by hand. A changed number is changed here too, on purpose.</summary>
    private static readonly Dictionary<string, object?> SpecNumbers = new()
    {
        // 6.1
        ["combat.battle.unitsPerParty"] = 4,
        ["combat.battle.wavesUsual"] = 3,
        ["combat.battle.wavesMin"] = 1,
        ["combat.battle.wavesMax"] = 5,
        ["combat.battle.skillsReadyAtWaveStart"] = true,
        ["combat.battle.continueCostCrystals"] = 5,
        ["combat.battle.continueCostStepCrystals"] = 0,
        ["combat.battle.continueHealBp"] = 10000,
        ["combat.battle.continueFailsBonusGoals"] = true,
        // 6.2
        ["combat.movement.fieldWidthMilli"] = 20000,
        ["combat.movement.fieldDepthMilli"] = 4000,
        ["combat.movement.depthMatters"] = true,
        ["combat.movement.rangedHoldMinMilli"] = 8000,
        ["combat.movement.rangedHoldMaxMilli"] = 12000,
        ["combat.movement.lineAreaDepthMilli"] = 1000,
        ["combat.movement.floatIgnoresGroundAreas"] = true,
        ["combat.movement.pushRecoverMs"] = 1000,
        // 6.3, and the break values of 6.7
        ["combat.actions.basicPowerBp"] = 10000,
        ["combat.actions.skillCancelsBasic"] = true,
        ["combat.actions.skill.gaugeCost"] = 0,
        ["combat.actions.skill.cooldownMs.min"] = 10000,
        ["combat.actions.skill.cooldownMs.max"] = 18000,
        ["combat.actions.skill.powerBp.min"] = 180000,
        ["combat.actions.skill.powerBp.max"] = 350000,
        ["combat.actions.skill.breakValue.min"] = 600,
        ["combat.actions.skill.breakValue.max"] = 1800,
        ["combat.actions.arts.gaugeCost"] = 100,
        ["combat.actions.arts.powerBp.min"] = 1500000,
        ["combat.actions.arts.powerBp.max"] = 3000000,
        ["combat.actions.arts.breakValue.min"] = 1000,
        ["combat.actions.arts.breakValue.max"] = 3000,
        ["combat.actions.trueArts.gaugeCost"] = 200,
        ["combat.actions.trueArts.powerBp.min"] = 3000000,
        ["combat.actions.trueArts.powerBp.max"] = 10000000,
        ["combat.actions.trueArts.breakValue.min"] = 2000,
        ["combat.actions.trueArts.breakValue.max"] = 4000,
        ["combat.actions.superArts.gaugeCost"] = 300,
        ["combat.actions.superArts.powerBp.min"] = 10000000,
        ["combat.actions.superArts.powerBp.max"] = 18000000,
        ["combat.actions.equipment.gaugeCost"] = 0,
        ["combat.actions.equipment.cooldownMs.min"] = 20000,
        ["combat.actions.equipment.cooldownMs.max"] = 60000,
        ["combat.actions.equipment.breakValue.min"] = 0,
        ["combat.actions.equipment.breakValue.max"] = 1500,
        ["combat.cutIn.artsMs"] = 800,
        ["combat.cutIn.trueArtsMs"] = 1200,
        ["combat.cutIn.superArtsMs"] = 2000,
        ["combat.cutIn.pausesSolo"] = true,
        ["combat.cutIn.pausesCoop"] = false,
        ["combat.cutIn.coopOnlyCasterSeesFull"] = true,
        // 6.4
        ["combat.gauge.max"] = 100,
        ["combat.gauge.maxAwakened"] = 300, // R79: 200 in the spec, but the super_arts of 300 come with awakening now
        ["combat.gauge.maxAscended"] = 300,
        ["combat.gauge.hp50ThresholdBp"] = 5000,
        ["combat.gauge.targetMilliPerSecond.newTeam.min"] = 1000,
        ["combat.gauge.targetMilliPerSecond.newTeam.max"] = 2000,
        ["combat.gauge.targetMilliPerSecond.endOfStory.min"] = 3000,
        ["combat.gauge.targetMilliPerSecond.endOfStory.max"] = 4000,
        ["combat.gauge.targetMilliPerSecond.raidReady.min"] = 6000,
        ["combat.gauge.targetMilliPerSecond.raidReady.max"] = 8000,
        ["combat.ether.gaugePerOrb"] = 10,
        ["combat.ether.powerPerOrbBp"] = 66000,
        ["combat.ether.maxOrbsPerAction"] = 5,
        ["combat.ether.brokenTargetsDrop"] = false,
        // 6.5
        ["combat.damage.attackScale"] = 700,
        ["combat.damage.attackHalf"] = 3500,
        ["combat.damage.defenseHalf"] = 5000,
        ["combat.damage.minimumDamage"] = 1,
        ["combat.damage.criticalBp"] = 12500,
        ["combat.damage.superCriticalBp"] = 30000,
        ["combat.damage.criticalIgnoresDefense"] = true,
        ["combat.damage.criticalChanceMinBp"] = 0,
        ["combat.damage.criticalChanceMaxBp"] = 10000,
        ["combat.damage.criticalDamageUpAdds"] = true,
        ["combat.damage.killerBucket"] = "damage_dealt",
        ["combat.damage.brokenBp"] = 12500,
        ["combat.elements.advantageBp"] = 12000,
        ["combat.elements.disadvantageBp"] = 8000,
        ["combat.elements.neutralBp"] = 10000,
        // 6.6
        ["combat.elements.beats"] = "fire>earth earth>water water>fire light>dark dark>light",
        // 6.7
        ["bosses.brokenMs"] = 10000,
        ["bosses.orbsToCast"] = 5,
        ["bosses.orbMs"] = 5000,
        ["bosses.bigAttackWarningMs"] = 2000,
        ["bosses.castCancelledBy"] = "broken paralysis freeze faint",
        // 6.10
        // The damage of 50 to 90 is measured (T-147, with the kits of T-134, and 70 to 90 with Arts at once since T-237: tools/balance --rows). The spec has 7,570, 9,360, 11,200 and 13,700, from before heroes had super_arts.
        ["combat.difficulty.points"] = "1>435>960>460>new_team 15>823>1816>1850>new_team 30>1238>2733>3550>end_of_story 45>1654>3649>5500>end_of_story 60>2069>4566>16200>end_of_story 70>2346>5178>21100>end_of_story 80>2623>5789>22400>raid_ready 90>2900>6400>23600>raid_ready",
        // The spec has 8% for each blow of a story boss. Those of 2-10 and 3-10 take 3%, or nobody without a healer gets past them (T-237).
        ["combat.difficulty.targets"] = "mob>3>8>300>500 elite>1>15>600>600>2000 story_boss>1>45>300>800>3500 giant_boss_advanced>1>60>800>800>4500 "
            + "giant_boss_pro>1>90>1000>1000>6000 giant_boss_awakened>1>120>1200>1200>7500 weekly_raid>1>180>1200>1200>8500",
        ["combat.difficulty.limits.timeBp"] = 2000,
        // 7.1: 2 passives at first and 1 more when awakened
        ["combat.battle.passivesBeforeAwakening"] = 2,
        // Ruling R48
        ["combat.auto.newUnitSlots.skill"] = "on",
        ["combat.auto.newUnitSlots.arts"] = "on", // T-134: with Arts for the boss only two waves of the giant take half of the time
        ["combat.auto.newUnitSlots.equipment"] = "on",
        // Ruling R29
        ["combat.damage.criticalDamageUpOnSuper"] = true,
        ["combat.damage.artsDamageUpOn"] = "arts true_arts super_arts",
        // 6.8
        ["status.stuns"] = "paralysis freeze faint",
        ["status.bossSameStunResistBp"] = 5000,
        ["status.bossSameStunResistMs"] = 20000,
        ["status.poison.durationMs"] = 10000,
        ["status.poison.maxHealthPerSecondBp"] = 100,
        ["status.poison.bossCasterAttackPerSecondBp"] = 20000,
        ["status.burn.durationMs"] = 10000,
        ["status.burn.casterAttackPerSecondBp"] = 15000,
        ["status.paralysis.durationMs"] = 5000,
        ["status.paralysis.blocks"] = "act",
        ["status.freeze.durationMs"] = 5000,
        ["status.freeze.blocks"] = "act",
        ["status.faint.durationMs"] = 4000,
        ["status.faint.blocks"] = "act",
        ["status.seal.durationMs"] = 10000,
        ["status.seal.blocks"] = "skill",
        ["status.curse.durationMs"] = 10000,
        ["status.curse.blocks"] = "equipment",
        ["status.blind.durationMs"] = 10000,
        ["status.blind.missBp"] = 3000,
        ["status.disease.durationMs"] = 15000,
        ["status.disease.healingReceivedBp"] = 5000,
        ["status.bleed.durationMs"] = null,
        ["status.bleed.damageTakenByLevelBp"] = "300 600 900",
        ["status.poison.unitsCanResist"] = true,
        ["status.burn.unitsCanResist"] = true,
        ["status.paralysis.unitsCanResist"] = true,
        ["status.freeze.unitsCanResist"] = true,
        ["status.faint.unitsCanResist"] = false,
        ["status.seal.unitsCanResist"] = true,
        ["status.curse.unitsCanResist"] = true,
        ["status.blind.unitsCanResist"] = true,
        ["status.disease.unitsCanResist"] = true,
        ["status.bleed.unitsCanResist"] = true,
        // 6.9
        ["combat.auto.maxRulesPerUnit"] = 5,
        ["combat.auto.newUnitSetting"] = "boss_only",
        ["combat.auto.soloSpeeds"] = "1 2",
        ["combat.auto.coopSpeeds"] = "1",
        ["combat.auto.conditions"] = "enemy_broken orbs_at_least own_health_under any_ally_health_under own_gauge_at_least wave_number enemy_count"
            + " own_health_at_least enemy_has_status", // the last two are ours: T-129
    };

    /// <summary>Numbers that sections 6.1 to 6.9 do not give. config/README.md says why each is there.</summary>
    private static readonly string[] NotInThoseSections =
    [
        "combat.battle.timeLimitMs", "combat.battle.partyPlaces", "combat.damage.contentBp",
        "combat.difficulty.limits.shareBp", "combat.difficulty.limits.stunShareBp", "combat.difficulty.limits.workPerTick",
        "combat.difficulty.limits.autoWinBp", "combat.difficulty.limits.carefulWinBp", "combat.difficulty.limits.lowerWinBp",
        "combat.actions.equipmentSpeedUpMaxBp", "combat.actions.healByDamageMaxBp", "combat.actions.healBp.min", "combat.actions.healBp.max", "combat.actions.healPerSecondBp.min", "combat.actions.healPerSecondBp.max", "combat.actions.superArts.breakValue.min", "combat.actions.superArts.breakValue.max",
        "combat.actions.basic.durationTicks.min", "combat.actions.basic.durationTicks.max", "combat.actions.basic.hits.min", "combat.actions.basic.hits.max",
        "combat.actions.skill.durationTicks.min", "combat.actions.skill.durationTicks.max", "combat.actions.skill.hits.min", "combat.actions.skill.hits.max",
        "combat.actions.arts.durationTicks.min", "combat.actions.arts.durationTicks.max", "combat.actions.arts.hits.min", "combat.actions.arts.hits.max",
        "combat.actions.trueArts.durationTicks.min", "combat.actions.trueArts.durationTicks.max", "combat.actions.trueArts.hits.min", "combat.actions.trueArts.hits.max",
        "combat.actions.superArts.durationTicks.min", "combat.actions.superArts.durationTicks.max", "combat.actions.superArts.hits.min", "combat.actions.superArts.hits.max",
        "combat.actions.skill.effectsAtTick", "combat.actions.arts.effectsAtTick",
        "combat.auto.newUnitArts",
        "combat.movement.meleeReachMilli", "combat.movement.walkMilliPerSecond", "combat.movement.dashMilliPerSecond",
    ];

    [Fact]
    public void CombatNumbersMatchSpec()
    {
        var found = new Dictionary<string, object?>();
        Flatten("combat", ConfigLoader.Parse(Sample.Shipped, "combat")["rules"]!, found);
        Flatten("bosses", ConfigLoader.Parse(Sample.Shipped, "bosses")["rules"]!, found);
        var status = ConfigLoader.Parse(Sample.Shipped, "status");
        Flatten("status", status["rules"]!, found);
        foreach (var effect in status["effects"]!.Cast<JObject>())
        {
            var id = (string)effect["id"]!;
            effect.Remove("id");
            Flatten("status." + id, effect, found);
        }

        // Between the rows of the spec stand some of ours: LevelsBetweenThoseOfTheSpec.
        const string points = "combat.difficulty.points";
        var levels = ((string)SpecNumbers[points]!).Split(' ').Select(row => row.Split('>')[0]).ToHashSet();
        found[points] = string.Join(" ", ((string)found[points]!).Split(' ').Where(row => levels.Contains(row.Split('>')[0])));
        foreach (var (key, value) in SpecNumbers)
        {
            Assert.True(found.TryGetValue(key, out var actual), key + " is missing");
            Assert.True(Equals(value is int i ? (long)i : value, actual), $"{key} is {actual}, the spec says {value}");
        }
        // And nothing slipped in that no section explains.
        Assert.Equal(NotInThoseSections.Order(), found.Keys.Except(SpecNumbers.Keys).Order());
    }

    private static string Print(GameConfig c) =>
        Newtonsoft.Json.JsonConvert.SerializeObject(new object[] { c.Combat, c.Bosses, c.Status, c.Tables.StatusEffectTable.All, c.Tables.BossTable.All });

    private static void Flatten(string path, JToken token, Dictionary<string, object?> into)
    {
        switch (token)
        {
            case JObject o:
                foreach (var p in o.Properties()) Flatten(path + "." + p.Name, p.Value, into);
                break;
            case JArray a:
                into.Add(path, string.Join(" ", a.Select(e => e is JObject o ? string.Join(">", o.Properties().Select(p => p.Value)) : e.ToString())));
                break;
            default:
                into.Add(path, ((JValue)token).Value);
                break;
        }
    }

    /// <summary>A class of its own, because xUnit plays the tests of one class one after the other (PowerTests.OnTheClock).</summary>
    public sealed class InTheTables
    {
        /// <summary>Ruling R92: how long an ability lasts and how often it strikes. The first hero has the times of the recordings, tick by tick.</summary>
        [Fact]
        public void TimesOfAbilities()
        {
            var actions = ConfigLoader.Load(Sample.Shipped).Combat.Actions;
            var spans = new[] { actions.Basic!, actions.Skill, actions.Arts, actions.TrueArts, actions.SuperArts }
                .Select(a => (a.DurationTicks!.Min, a.DurationTicks.Max, a.Hits!.Min, a.Hits.Max, a.EffectsAtTick));
            Assert.Equal([(15, 15, 1, 1, null), (45, 45, 1, 3, 12), (80, 80, 3, 8, 19), (80, 80, 2, 6, null), (150, 150, 6, 12, null)], spans);

            // One tick or one hit too many or too few, for each kind.
            foreach (var (id, least, most) in new[] { ("u01_basic", 1, 1), ("u01_skill", 1, 3), ("u01_arts", 3, 8), ("u01_true", 2, 6), ("u01_super", 6, 12) })
            {
                string[] Says(Action<JObject> change) => [.. Check(Sample.Change(Sample.Shipped, "skills", r => change((JObject)r["skills"]!.Single(s => (string?)s["id"] == id)))).Select(p => $"{p.Id}: {p.Reason}")];
                foreach (var by in new[] { -1, 1 }) Assert.Contains("durationTicks", Assert.Single(Says(r => r["durationTicks"] = (int)r["durationTicks"]! + by)));
                Action<JObject> Hits(int count) => r => r["hits"] = new JArray(Enumerable.Range(0, count).Select(i => new JObject { ["atTick"] = i, ["shareBp"] = i == 0 ? 10_000 - count + 1 : 1 }));
                Assert.Empty(Says(Hits(least)).Concat(Says(Hits(most))));
                Assert.Contains($"the number of hits {most + 1} is outside {least} to {most}", Assert.Single(Says(Hits(most + 1))));
                if (least > 1) Assert.Contains($"the number of hits {least - 1} is outside", Assert.Single(Says(Hits(least - 1))));
                // In the order of their ticks, and never two in one.
                if (most > 1) Assert.Contains("in the order of their ticks", Assert.Single(Says(r => { Hits(most)(r); r["hits"]![1]!["atTick"] = 0; })));
            }

            // Without hits only a skill and Arts, and the effects come before the end.
            string[] Without(string id, Action<JObject> change) => [.. Check(Sample.Change(Sample.Shipped, "skills", r => change((JObject)r["skills"]!.Single(s => (string?)s["id"] == id)))).Select(p => p.Reason)];
            foreach (var id in new[] { "u05_basic", "u05_true", "u05_super" })
                Assert.Contains("always has", Assert.Single(Without(id, r => { r.Remove("hits"); r.Remove("powerBp"); })));
            var late = Check(Sample.Change(Sample.Shipped, "combat", r => r["rules"]!["actions"]!["arts"]!["effectsAtTick"] = 80));
            Assert.Equal(["u05_arts"], late.Where(p => p.Reason.Contains("ends before tick 80")).Select(p => p.Id));
            foreach (var kind in new[] { "basic", "skill", "arts", "trueArts", "superArts" })
                foreach (var key in new[] { "durationTicks", "hits" })
                    Assert.Contains(Check(Sample.Change(Sample.Shipped, "combat", r => r["rules"]!["actions"]![kind]![key]!["min"] = 1_000)), p => p.File == "combat");

            // The table of docs/MOTION.md: | skill | today | ... | 45 (1.5 s) | 9 (2090), 33 (7910) |
            var lines = File.ReadAllLines(Path.Combine(Sample.Root, "docs", "MOTION.md"));
            var skills = ConfigLoader.Load(Sample.Shipped).Tables.SkillTable;
            foreach (var (name, id) in new[] { ("basic", "u01_basic"), ("skill", "u01_skill"), ("arts", "u01_arts"), ("true_arts", "u01_true"), ("super_arts", "u01_super") })
            {
                var cells = lines.Single(l => l.StartsWith($"| {name} |", StringComparison.Ordinal) && l.Contains(" s)")).Split('|', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
                var skill = skills.FindById(id);
                Assert.Equal(skill.DurationTicks.ToString(), cells[^2].Split(' ')[0]);
                Assert.Equal(cells[^1], string.Join(", ", skill.Hits.Select(h => $"{h.AtTick} ({h.ShareBp})")));
            }

            // Every hero has a rhythm of its own, the heavy one the fewest hits and the fire supporter with light hands the most.
            var units = ConfigLoader.Load(Sample.Shipped).Tables.UnitTable.All;
            string Rhythm(string? id) => string.Join(" ", skills.FindById(id!).Hits.Select(h => $"{h.AtTick}:{h.ShareBp}"));
            int Count(string unit) => units.Where(u => u.Id == unit).Sum(u => new[] { u.TrueArts, u.SuperArts }.Sum(id => skills.FindById(id!).Hits.Count));
            foreach (Func<Unit, string?> of in new Func<Unit, string?>[] { u => u.TrueArts, u => u.SuperArts }) Assert.Equal(units.Count, units.Select(u => Rhythm(of(u))).Distinct().Count());
            Assert.All(units, u => Assert.InRange(Count(u.Id), Count("u04"), Count("u06")));
        }

        /// <summary>The numbers must also arrive in the typed records, not only stand in the file.</summary>
        [Fact]
        public void CombatNumbersArriveInTheTables()
        {
            var before = ConfigLoader.Load(Sample.Shipped);
            Assert.Equal(700, before.Combat.Damage.AttackScale);
            Assert.Equal(DamageBucket.DamageDealt, before.Combat.Damage.KillerBucket);
            Assert.Equal([1, 2], before.Combat.Auto.SoloSpeeds);
            Assert.Equal([300, 600, 900], before.Tables.StatusEffectTable.FindById(StatusKind.Bleed).DamageTakenByLevelBp!);
            Assert.Equal(CastCanceller.Broken, before.Bosses.CastCancelledBy[0]);

            // Each number, raised by one, must change what is loaded.
            foreach (var file in new[] { "combat", "bosses", "status" })
            {
                var root = ConfigLoader.Parse(Sample.Shipped, file);
                foreach (var number in root.DescendantsAndSelf().OfType<JValue>().Where(v => v.Type == JTokenType.Integer).ToList())
                {
                    var old = (long)number;
                    number.Value = old + 1;
                    var after = ConfigLoader.Load(Sample.Shipped.With(file, root.ToString()));
                    Assert.False(Print(before) == Print(after), $"{file}: {number.Path} is never loaded");
                    number.Value = old;
                }
            }
        }
    }
}
