using Game.Config;
using Game.Server.Drops;
using Game.Server.Progress;
using Game.Server.Wallet;
using Game.Server.WeeklyRaid;
using Game.Sim;
using Game.Sim.FromConfig;
using Newtonsoft.Json.Linq;

namespace Game.Server.Tests.WeeklyRaid;

/// <summary>The Weekly Raid with the numbers of /config: they arrive where they belong, and nothing is missing.</summary>
public sealed class ShippedRaidTests
{
    /// <summary>Each key gets a value of its own, so that two swapped wires show.</summary>
    [Fact]
    public void EachValueGoesWhereItBelongs()
    {
        JObject Of(string file) => ConfigLoader.Parse(TestConfig.Shipped, file);
        var (stages, missions, rooms, drops) = (Of("stages"), Of("missions"), Of("rooms"), Of("drops"));
        stages["rules"]!["unlocks"]!.Single(row => (string?)row["feature"] == "weekly_raid")["rank"] = 77;
        (missions["rules"]!["dayStartsAtUtcHour"], missions["rules"]!["weekStartsOn"]) = (9, "thursday");
        rooms["rules"]!["idleShareBp"] = 1_234;
        drops["rules"]!["halvedKeepsBp"] = 4_321;
        var raids = JObject.Parse("""
            { "rules": { "fullWinsPerWeek": 11, "crystalsPerWeek": 12, "levelsPerBoss": 13, "rulesPerBoss": 14, "mostRiseBp": 15, "mostCutBp": 16 },
              "raids": [{ "id": "one", "stage": "s1_1", "always": [{ "kind": "currency", "id": "a", "count": 17 }], "full": [{ "kind": "material", "id": "b", "count": 18 }], "crystals": 19 },
                { "id": "two", "stage": "s1_2", "always": [], "full": [], "crystals": 20, "frame": "f" }],
              "bosses": [{ "id": "x", "levels": ["two", "one"], "rules": ["r"] }],
              "bossRules": [{ "id": "r", "boss": ["wr_mirror_skin"], "team": ["wr_cracks"] }],
              "weeks": [{ "from": "2027-01-07", "turns": [{ "boss": "x" }, { "boss": "y", "rules": ["q"] }] }] }
            """);
        var config = ConfigLoader.Load(TestConfig.Shipped.With("stages", stages.ToString()).With("missions", missions.ToString()).With("rooms", rooms.ToString()).With("drops", drops.ToString()).With("raids", raids.ToString()));
        var made = RaidTerms.From(config).Terms!;
        Assert.Equal((11, 12L, 13, 14, 15, 16), (made.FullWinsPerWeek, made.CrystalsPerWeek, made.LevelsPerBoss, made.RulesPerBoss, made.MostRiseBp, made.MostCutBp));
        Assert.Equal((new UnlockRow(Feature.WeeklyRaid, Rank: 77, Unit: UnitNeed.AwakenedUnit), 1_234, 4_321), (made.Gate, made.Rooms.IdleShareBp, made.HalvedKeepsBp));
        Assert.Equal(new DateTimeOffset(2027, 1, 7, 9, 0, 0, TimeSpan.Zero), made.Calendar.StartOf(made.Calendar.WeekOf(new(2027, 1, 14, 8, 0, 0, TimeSpan.Zero))));
        Assert.Equivalent(new RaidBoss("x", [new("two", [], [], 20, "f"), new("one", [new Amount("a", 17)], [new Amount("b", 18)], 19, null)], ["r"]), Assert.Single(made.Bosses), strict: true);
        Assert.Equivalent(new RaidPlanFrom(new(2027, 1, 7), [new("x"), new("y", ["q"])]), Assert.Single(made.Weeks), strict: true);
        var rule = Assert.Single(made.Rules);
        Assert.Equal(("r", StatKind.LightResistUp, 2_000L, StatKind.FireDamageUp, 1_000L), (rule.Id, rule.Boss.Single().StatKind, rule.Boss.Single().RateBp, rule.Team.Single().StatKind, rule.Team.Single().RateBp));
    }

    /// <summary>Each week has its boss, with three rules that the sim plays, and the server starts with it.</summary>
    [Fact]
    public void EveryWeekHasARaid()
    {
        var config = ConfigLoader.Load(TestConfig.Shipped);
        var plan = RaidTerms.From(config);
        Assert.Empty(plan.Missing);
        plan.Terms!.Check(config, DropTerms.From(config));
        var book = new RaidBook(plan);
        for (var (day, wanted) = (new DateTimeOffset(2026, 12, 21, 4, 0, 0, TimeSpan.Zero), 0); day.Year < 2029; day = day.AddDays(7), wanted ^= 1)
        {
            var week = book.WeekOf(day).Value!;
            Assert.Equal((plan.Terms.Bosses[wanted].Id, 5, 3), (week.Boss, week.Levels.Count, week.Rules.Count));
            Assert.Equal(week.Boss, book.WeekOf(day.AddDays(7).AddTicks(-1)).Value!.Boss);
        }
        var plain = SetupFromConfig.Make(config, "raid_dawn_herald_1", [new() { UnitId = "u01", MaxHealth = 1_000, Attack = 100, Defense = 100 }]);
        var with = RaidSetup.With(plain, book.WeekOf(new(2026, 12, 22, 4, 0, 0, TimeSpan.Zero)).Value!.Rules);
        var own = plain.Waves[^1].Enemies[0].Unit.Passives.Length;
        // Mirror Skin 1, Clear Sight 1, Bright Plate 2 (its defense and its magic). Clear Sight has one for the party too.
        Assert.Equal(4, with.Waves[^1].Enemies[0].Unit.Passives.Length - own);
        Assert.Equal(1, with.Players[0].Unit.Passives.Length - plain.Players[0].Unit.Passives.Length);
    }
}
