using Game.Config;
using Game.Server.Daily;
using Game.Server.Drops;
using Game.Server.Progress;
using Game.Server.Rooms;
using Game.Server.Tests.Drops;
using Game.Server.Wallet;
using Game.Server.WeeklyRaid;
using Game.Sim;
using Game.Sim.FromConfig;
using Newtonsoft.Json.Linq;
using EffectKind = Game.Sim.EffectKind;
using EffectTarget = Game.Sim.EffectTarget;

namespace Game.Server.Tests.WeeklyRaid;

/// <summary>The numbers of the spec with raids of its own, others that share none with them, and a config that knows their raids and items.</summary>
internal static class RaidSamples
{
    /// <summary>A Monday, and the first moment of its week.</summary>
    public static readonly DateOnly Monday = new(2027, 3, 1);

    public static readonly DateTimeOffset Start = new(2027, 3, 1, 4, 0, 0, TimeSpan.Zero);

    /// <summary>Two bosses, five levels and three rules each, three full wins and seven crystals.</summary>
    public static RaidTerms Spec { get; } = new()
    {
        Calendar = new(4, DayOfWeek.Monday),
        Gate = new(Feature.WeeklyRaid, Rank: 20, Unit: UnitNeed.AwakenedUnit),
        Rooms = Rooms(3, 5_000),
        HalvedKeepsBp = 5_000,
        FullWinsPerWeek = 3,
        CrystalsPerWeek = 7,
        LevelsPerBoss = 5,
        RulesPerBoss = 3,
        MostRiseBp = 10_000,
        MostCutBp = 5_000,
        Rules =
        [
            Rule("hard_shell", boss: [Buff(901, StatKind.PhysicalResistUp, 3_000)]), Rule("wild", boss: [Buff(902, StatKind.AttackUp, 2_000)], team: [Buff(903, StatKind.GaugeGainUp, 1_500)]),
            Rule("thin_air", team: [Buff(904, StatKind.HealingUp, 500)]), Rule("cold", boss: [Buff(905, StatKind.FireResistDown, 2_500)]),
            Rule("deep", boss: [Buff(906, StatKind.MagicResistUp, 3_000)]), Rule("quick", boss: [Buff(907, StatKind.MoveSpeedUp, 1_000)]),
        ],
        Bosses = [Boss("wyrm", ["hard_shell", "wild", "thin_air"]), Boss("kraken", ["cold", "deep", "quick"])],
        Weeks = [new(Monday, [new("wyrm"), new("kraken")])],
    };

    /// <summary>Weeks from Thursday 21:00 on, one level with a frame, one without anything else in common.</summary>
    public static RaidTerms Odd { get; } = Spec with
    {
        Calendar = new(21, DayOfWeek.Thursday),
        Gate = new(Feature.WeeklyRaid, Rank: 2, Unit: UnitNeed.AwakenedUnit),
        Rooms = Rooms(1, 2_500),
        HalvedKeepsBp = 9_000,
        FullWinsPerWeek = 2,
        CrystalsPerWeek = 11,
        LevelsPerBoss = 2,
        RulesPerBoss = 1,
        MostRiseBp = 9_000,
        MostCutBp = 9_999,
        Bosses =
        [
            new("wyrm", [new("wyrm_1", [new("gold", 9)], [new("raid_core", 5)], 6, null), new("wyrm_2", [new("dust", 2)], [], 9, "wyrm_frame")], ["cold"]),
        ],
        Weeks = [new(new(2027, 3, 4), [new("wyrm")])],
    };

    /// <summary>The shipped config with the raids, stages and items of the terms above.</summary>
    public static GameConfig Content { get; } = MakeConfig();

    public static DropTerms OfDrops { get; } = DropTerms.From(Content);

    public static RaidBook Book(RaidTerms? terms = null)
    {
        (terms ?? Spec).Check(Content, OfDrops);
        return new(new(terms ?? Spec, []));
    }

    public static GameConfig MakeConfig(string stageDrops = "[]", string drops = """{ "drops": [] }""")
    {
        var shipped = TestConfig.Shipped;
        var growth = ConfigLoader.Parse(shipped, "growth");
        ((JArray)growth["materials"]!).Add(new JObject { ["id"] = "dust", ["kind"] = "evolution", ["limit"] = 999_999, ["unearnable"] = "only in tests" });
        var stages = ConfigLoader.Parse(shipped, "stages");
        var rows = (JArray)stages["stages"]!;
        foreach (var key in new[] { "drops", "luckTable", "mainItem" }) ((JObject)rows[0]).Remove(key); // what the tests bring takes their place
        var raids = new JArray { new JObject { ["id"] = "giant", ["stage"] = "st_giant" } };
        var giant = (JObject)rows[0].DeepClone();
        giant["id"] = "st_giant";
        // The boss of the first stage once more, as one of the weekly raid.
        var (enemies, bosses) = (ConfigLoader.Parse(shipped, "enemies"), ConfigLoader.Parse(shipped, "bosses"));
        var boss = (JObject)bosses["bosses"]!.Single(row => (string?)row["id"] == (string?)giant.SelectToken("waves[-1:].enemies[?(@.boss)].boss"));
        var enemy = (JObject)enemies["enemies"]!.Single(row => row["id"]!.Equals(boss["enemy"])).DeepClone();
        (enemy["id"], enemy["kind"]) = ("en_weekly", "weekly_raid");
        ((JArray)enemies["enemies"]!).Add(enemy);
        boss = (JObject)boss.DeepClone();
        (boss["id"], boss["enemy"]) = ("weekly", "en_weekly");
        ((JArray)bosses["bosses"]!).Add(boss);
        foreach (var id in new[] { "wyrm", "kraken" }.SelectMany(boss => Enumerable.Range(1, 5).Select(level => $"{boss}_{level}")))
        {
            var stage = (JObject)rows[0].DeepClone();
            stage["id"] = "st_" + id;
            foreach (var spawn in stage.SelectTokens("waves[*].enemies[?(@.boss)]")) spawn["boss"] = "weekly";
            if (id == "wyrm_1") stage["drops"] = JArray.Parse(stageDrops);
            rows.Add(stage);
            raids.Add(new JObject { ["id"] = id, ["stage"] = "st_" + id });
        }
        rows.Add(giant);
        var calm = (JObject)rows[0].DeepClone();
        calm["id"] = "st_calm";
        calm["waves"]!.Last!.Remove();
        rows.Add(calm);
        raids.Add(new JObject { ["id"] = "calm", ["stage"] = "st_calm" });
        return ConfigLoader.Load(shipped
            .With("stages", stages.ToString())
            .With("enemies", enemies.ToString())
            .With("bosses", bosses.ToString())
            .With("raids", new JObject { ["raids"] = raids }.ToString())
            .With("drops", $$"""{ "rules": {{ConfigLoader.Parse(shipped, "drops")["rules"]}}, {{drops.TrimStart()[1..]}}""")
            .With("growth", growth.ToString()));
    }

    public static RaidRule Rule(string id, EffectConfig[]? boss = null, EffectConfig[]? team = null) => new(id, boss ?? [], team ?? []);

    public static EffectConfig Buff(int id, StatKind stat, long bp) => new()
    {
        Id = id,
        Kind = EffectKind.StatBuff,
        StatKind = stat,
        RateBp = bp,
        Target = EffectTarget.Self,
        DurationTicks = SimInfo.Forever,
        CanStack = true,
        StackGroup = id,
    };

    public static RaidReport Won(bool left = false, bool acted = true, int idle = 0) => new(RaidOutcome.Won, left, acted, idle);

    /// <summary>For a reward that is not halved: then nobody may ask the dice.</summary>
    public static int NoDice(int limit) => throw new InvalidOperationException($"asked for one of {limit}");

    public static Func<int, int> Always(int number) => DropSamples.Always(number);

    /// <summary>What it gives, by name. Each item is there once.</summary>
    public static Dictionary<string, long> Of(RaidEnd end) => end.Gives.ToDictionary(line => line.Item, line => line.Count);

    public static T Did<T>(RaidAnswer<T> answer)
        where T : class
    {
        Assert.Null(answer.Refused);
        return Assert.IsType<T>(answer.Value);
    }

    public static void Refused<T>(RaidRefusal reason, RaidAnswer<T> answer)
        where T : class
    {
        Assert.Equal(reason, answer.Refused);
        Assert.Null(answer.Value);
    }

    private static RaidBoss Boss(string id, string[] rules) => new(id,
        [.. Enumerable.Range(1, 5).Select(level => new RaidLevel(
            $"{id}_{level}", [new(WalletItems.Gold, 1_001 * level), new("dust", 10 * level)], [new("raid_core", level), new("break_stone", 1)], 3, level == 5 ? $"{id}_frame" : null))],
        rules);

    private static RoomRules Rooms(int idleWinsInFull, int idleShareBp) => new()
    {
        Units = 4,
        CountdownMs = 3_000,
        HoldSeatMs = 60_000,
        IdleMs = 900_000,
        LeavesPerRoom = 2,
        AutoAfterMs = 3_000,
        MostLagMs = 1_000,
        InputsPerSecond = 5,
        InputsAtOnce = 10,
        Phrases = 18,
        PhraseEveryMs = 1_000,
        IdleWinsInFull = idleWinsInFull,
        IdleShareBp = idleShareBp,
    };
}
