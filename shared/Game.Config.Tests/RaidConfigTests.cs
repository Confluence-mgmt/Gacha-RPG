using Game.Config.Validator;
using Newtonsoft.Json.Linq;

namespace Game.Config.Tests;

/// <summary>raids.json: the shipped rows, and one sentence for each mistake.</summary>
public class RaidConfigTests
{
    private static readonly GameConfig Shipped = ConfigLoader.Load(Sample.Shipped);

    private static List<ConfigProblem> Check(ConfigFiles files) => [.. new ConfigValidator().Check(files)];

    private static JToken Of(JObject root, string list, string id) => root[list]!.Single(row => (string?)row["id"] == id);

    private static JArray Goods(string kind, string id) => JArray.Parse($$"""[{ "kind": "{{kind}}", "id": "{{id}}", "count": 1 }]""");

    private static readonly Dictionary<string, (string Id, string Reason, Action<JObject> Change)> Cases = new()
    {
        ["a raid without its stage"] = ("dawn_herald_1", "stage \"st_gone\", which does not exist", r => r["raids"]![0]!["stage"] = "st_gone"),
        ["two raids of one stage"] = ("dawn_herald_2", "its stage \"raid_dawn_herald_1\" is the one of \"dawn_herald_1\"", r => Of(r, "raids", "dawn_herald_2")["stage"] = "raid_dawn_herald_1"),
        ["rewards of an open raid"] = ("fire_giant_advanced", "gives only what its stage drops", r => Of(r, "raids", "fire_giant_advanced")["crystals"] = 1),
        ["a level that no boss has"] = ("dawn_herald_5", "is no level of a boss of the Weekly Raid", r => ((JArray)r["bosses"]![0]!["levels"]!).Last!.Remove()),
        ["a level too few"] = ("dawn_herald", "has 4 levels, not 5", r => ((JArray)r["bosses"]![0]!["levels"]!).Last!.Remove()),
        ["a level that is no raid"] = ("dawn_herald", "raid \"x\", which does not exist", r => r["bosses"]![0]!["levels"]![0] = "x"),
        ["a level of two bosses"] = ("bosses", "names \"dawn_herald_1\" 2 times", r => r["bosses"]![1]!["levels"]![0] = "dawn_herald_1"),
        ["a level without rewards"] = ("dawn_herald_1", "needs always, full and crystals", r => ((JObject)r["raids"]![0]!).Remove("full")),
        ["a level of another fight"] = ("dawn_herald_1", "its stage has no boss of the kind weekly_raid", r => r["raids"]![0]!["stage"] = "s1_1"),
        ["a reward that nobody knows"] = ("dawn_herald_1", "material \"golb\", which does not exist", r => r["raids"]![0]!["full"] = Goods("material", "golb")),
        ["one thing twice with every win"] = ("dawn_herald_1", "names \"gold\" 2 times", r => Twice(r["raids"]![0]!["always"]!)),
        ["one thing twice with a full win"] = ("dawn_herald_1", "names \"raid_core\" 2 times", r => Twice(r["raids"]![0]!["full"]!)),
        ["cores with every win"] = ("dawn_herald_1", "gives \"raid_core\" with every win", r => r["raids"]![0]!["always"] = Goods("material", "raid_core")),
        ["souls with every win"] = ("dawn_herald_1", "gives \"soul\" with every win", r => r["raids"]![0]!["always"] = Goods("currency", "soul")),
        ["crystals that nobody counts"] = ("dawn_herald_1", "\"crystals\" cannot stand in full", r => r["raids"]![0]!["full"] = Goods("currency", "crystals")),
        ["gold as a full reward"] = ("dawn_herald_1", "\"gold\" cannot stand in full", r => r["raids"]![0]!["full"] = Goods("currency", "gold")),
        ["too few crystals"] = ("dawn_herald_1", "3 full wins give 6 crystals, not the 7 of a week", r => r["raids"]![0]!["crystals"] = 2),
        ["fewer crystals for more"] = ("dawn_herald", "a harder level gives fewer crystals", r => r["raids"]![0]!["crystals"] = 4),
        ["no frame at the end"] = ("dawn_herald_5", "the last level has a frame, and no other", r => ((JObject)Of(r, "raids", "dawn_herald_5")).Remove("frame")),
        ["a frame before the end"] = ("dawn_herald_1", "the last level has a frame, and no other", r => r["raids"]![0]!["frame"] = "f"),
        ["a stage that drops cores"] = ("dawn_herald_1", "its stage drops \"xp_big\" with every win", r => r["raids"]![9]!["full"] = Goods("material", "xp_big")),
        ["a rule too few"] = ("dawn_herald", "has 2 rules, not 3", r => ((JArray)r["bosses"]![0]!["rules"]!).Last!.Remove()),
        ["a rule twice"] = ("dawn_herald", "names \"mirror_skin\" 2 times", r => r["bosses"]![0]!["rules"]![1] = "mirror_skin"),
        ["a rule that is not there"] = ("dawn_herald", "rule \"x\", which does not exist", r => r["bosses"]![0]!["rules"]![1] = "x"),
        ["a rule that does nothing"] = ("mirror_skin", "does nothing", r => ((JObject)r["bossRules"]![0]!).Remove("boss")),
        ["a rule of an effect that is not there"] = ("mirror_skin", "effect \"x\", which does not exist", r => r["bossRules"]![0]!["boss"]![0] = "x"),
        ["a rule that ends"] = ("mirror_skin", "\"u01_ember\" is no change of a stat from the start to the end", r => r["bossRules"]![0]!["boss"]![0] = "u01_ember"),
        ["a rule that is no change of a stat"] = ("mirror_skin", "\"en_burn\" is no change of a stat", r => r["bossRules"]![0]!["boss"]![0] = "en_burn"),
        ["a rule in the place of a passive"] = ("mirror_skin", "\"u01_edge\" does not stack", r => r["bossRules"]![0]!["boss"]![0] = "u01_edge"),
        ["an effect in two rules"] = ("bossRules", "\"wr_mirror_skin\" stands in 2 rules", r => r["bossRules"]![1]!["boss"]![0] = "wr_mirror_skin"),
        ["a rule that takes too much"] = ("mirror_skin", "\"wr_mirror_skin\" changes LightResistUp by 2000, more than the rules allow", r => r["rules"]!["mostCutBp"] = 1_999),
        ["a rule that gives too much"] = ("stone_hide", "\"wr_stone_hide\" changes DefenseUp by 3000, more than the rules allow", r => r["rules"]!["mostRiseBp"] = 2_999),
        ["no such day"] = ("weeks", "\"2027-02-29\" is no day", r => r["weeks"]![0]!["from"] = "2027-02-29"),
        ["a week from a Tuesday on"] = ("weeks", "2026-12-22 is a Tuesday, a week begins on Monday", r => r["weeks"]![0]!["from"] = "2026-12-22"),
        ["weeks out of order"] = ("weeks", "2026-12-21 is not after the line before it", r => ((JArray)r["weeks"]!).Add(r["weeks"]![0]!.DeepClone())),
        ["a week without its boss"] = ("weeks", "boss \"x\", which does not exist", r => r["weeks"]![0]!["turns"]![0]!["boss"] = "x"),
        ["a week with a rule too few"] = ("weeks", "has 1 rules, not 3", r => r["weeks"]![0]!["turns"]![0]!["rules"] = new JArray("cracks")),
        ["a boss that nobody meets"] = ("hollow_mountain", "stands in no week, so nobody ever fights it", r => ((JArray)r["weeks"]![0]!["turns"]!).Last!.Remove()),
        ["a boss whose turn never comes"] = ("hollow_mountain", "stands in no week, so nobody ever fights it", r =>
            ((JArray)r["weeks"]!).Add(JObject.Parse("""{ "from": "2026-12-28", "turns": [{ "boss": "dawn_herald" }] }"""))),
        ["a closed boss in a week"] = ("hollow_mountain", "is closed and stands in the week from 2026-12-21", r => r["bosses"]![1]!["closed"] = "a test"),
        ["bosses without numbers"] = ("rules", "are missing", r => r.Remove("rules")),
    };

    private static void Twice(JToken goods) => ((JArray)goods).Add(goods[0]!.DeepClone());

    public static IEnumerable<object[]> Names => Cases.Keys.Select(name => new object[] { name });

    [Theory]
    [MemberData(nameof(Names))]
    public void EachMistakeIsNamed(string name)
    {
        var (id, reason, change) = Cases[name];
        var problems = Check(Sample.Change(Sample.Shipped, "raids", change));
        Assert.True(problems.Exists(p => p.File == "raids" && p.Id == id && p.Reason.Contains(reason, StringComparison.Ordinal)), string.Join("\n", problems));
    }

    [Fact]
    public void AllRulesOfAWeekTogetherLeaveEnough()
    {
        var more = Sample.Change(Sample.Shipped, "effects", r => Of(r, "effects", "wr_bright_plate").Replace(JObject.Parse("""{ "id": "wr_bright_plate", "kind": "mitigation", "stacks": true, "amountBp": 3001 }""")));
        Assert.Contains(Check(more), p => p is { File: "raids", Id: "dawn_herald" } && p.Reason.Contains("together take 5001 away, more than mostCutBp 5000", StringComparison.Ordinal));
    }

    /// <summary>On the side of the team too, and what is taken from an attack like what a shield keeps.</summary>
    [Fact]
    public void AllRulesOfAWeekTogetherLeaveTheTeamEnough()
    {
        var weak = Sample.Change(Sample.Shipped, "effects", r =>
        {
            foreach (var (id, less) in new[] { ("wr_cracks", 2_600), ("wr_heavy_steps_team", 2_500) })
                Of(r, "effects", id).Replace(new JObject { ["id"] = id, ["kind"] = "atk_down", ["stacks"] = true, ["amountBp"] = less });
        });
        Assert.Contains(Check(weak), p => p is { File: "raids", Id: "hollow_mountain" } && p.Reason.Contains("together take 5100 away, more than mostCutBp 5000", StringComparison.Ordinal));
    }

    /// <summary>The luck of a stage rolls with every win too, like its other tables.</summary>
    [Fact]
    public void CoresInTheLuckOfAStageAreNamed()
    {
        var luck = Sample.Change(Sample.Shipped, "stages", r => Of(r, "stages", "raid_dawn_herald_1")["luckTable"] = "dr_l60_luck");
        luck = Sample.Change(luck, "drops", r => Of(r, "drops", "dr_l60_luck")["entries"]![0]!["reward"] = JObject.Parse("""{ "kind": "material", "id": "raid_core", "count": 1 }"""));
        Assert.Contains(Check(luck), p => p is { File: "raids", Id: "dawn_herald_1" } && p.Reason.Contains("its stage drops \"raid_core\" with every win", StringComparison.Ordinal));
    }

    /// <summary>Two weeks until the next line: the second turn of the first one comes.</summary>
    [Fact]
    public void ABossWithOneWeekIsMet() => Assert.Empty(Check(Sample.Change(Sample.Shipped, "raids", r =>
        ((JArray)r["weeks"]!).Add(JObject.Parse("""{ "from": "2027-01-04", "turns": [{ "boss": "dawn_herald" }] }""")))));

    /// <summary>A boss that is broken leaves the weeks and stays in the file, with the reason.</summary>
    [Fact]
    public void AClosedBossNeedsNoWeek() => Assert.DoesNotContain(Check(Sample.Change(Sample.Shipped, "raids", r =>
    {
        r["bosses"]![1]!["closed"] = "a test";
        ((JArray)r["weeks"]![0]!["turns"]!).Last!.Remove();
    })), p => p.Id == "hollow_mountain");

    /// <summary>What the code of the sim refuses is said here with the name of the rule, not when the first room starts.</summary>
    [Fact]
    public void ARuleThatTheSimCannotMakeIsNamed() =>
        Assert.Contains(Check(Sample.Change(Sample.Shipped, "effects", r => ((JObject)Of(r, "effects", "wr_cracks")).Remove("element"))),
            p => p is { File: "raids", Id: "cracks" } && p.Reason.Contains("it needs \"element\"", StringComparison.Ordinal));

    [Fact]
    public void ItsUnlockAndItsNumbersBelongTogether()
    {
        Assert.Contains(Check(Sample.Shipped.With("raids", """{ "raids": [] }""")), p => p.File == "raids" && p.Reason.Contains("has an unlock for the Weekly Raid", StringComparison.Ordinal));
        Assert.Contains(Check(Sample.Change(Sample.Shipped, "stages", r => ((JObject)r["rules"]!["unlocks"]!.Single(row => (string?)row["feature"] == "weekly_raid")).Remove("unit"))),
            p => p.File == "raids" && p.Reason.Contains("asks for a rank and an awakened unit", StringComparison.Ordinal));
        Assert.Null(ConfigLoader.Load(Sample.Shipped.With("raids", """{ "raids": [] }""")).WeeklyRaid);
    }

    /// <summary>13.3 and 21 of the spec, the ticket (the eight groups of WeeklyRaid/README.md) and ruling R55. The rest is ours: config/README.md.</summary>
    [Fact]
    public void RaidNumbers()
    {
        var raid = Shipped.WeeklyRaid!;
        Assert.Equal(new WeeklyRaidNumbers { FullWinsPerWeek = 3, CrystalsPerWeek = 7, LevelsPerBoss = 5, RulesPerBoss = 3, MostRiseBp = 10_000, MostCutBp = 5_000 }, raid.Rules);
        Assert.Equal([Element.Light, Element.Earth], raid.Bosses.Select(boss => FirstOf(boss).Element));
        Assert.Equal(["2026-12-21: dawn_herald, hollow_mountain"], raid.Weeks.Select(plan => $"{plan.From}: {string.Join(", ", plan.Turns.Select(turn => turn.Boss))}"));
        // Every boss is a table row of its own that a room can be opened for, and so is the one of the open raids.
        Assert.Equal(11, Shipped.Tables.RaidTable.Count);

        static Enemy FirstOf(WeeklyRaidBoss boss) => Shipped.Tables.EnemyTable.FindById(Shipped.Tables.BossTable.FindById(
            Shipped.Tables.StageTable.FindById(Shipped.Tables.RaidTable.FindById(boss.Levels[0]).Stage).Waves[^1].Enemies.Single().Boss!).Enemy);
    }

    /// <summary>A harder level never gives less, and costs the same.</summary>
    [Fact]
    public void HarderLevelsGiveMore()
    {
        foreach (var boss in Shipped.WeeklyRaid!.Bosses)
        {
            var levels = boss.Levels.Select(id => Shipped.Tables.RaidTable.FindById(id)).ToArray();
            foreach (var (easy, hard) in levels.Zip(levels.Skip(1)))
            {
                Assert.All(easy.Always!.Concat(easy.Full!), good => Assert.True(good.Count <= hard.Always!.Concat(hard.Full!).Single(more => more.Id == good.Id).Count, hard.Id));
                var (a, b) = (Shipped.Tables.StageTable.FindById(easy.Stage), Shipped.Tables.StageTable.FindById(hard.Stage));
                Assert.True(a.Level < b.Level && a.Energy == b.Energy, hard.Id);
            }
        }
    }

    /// <summary>Every raid of the week, each rule and each frame has a name, and no name is for something that is gone.</summary>
    [Fact]
    public void EachHasAName()
    {
        var names = JObject.Parse(File.ReadAllText(Path.Combine(Sample.Root, "strings", "names.en.json")));
        var raid = ConfigLoader.Load(Sample.Shipped);
        Assert.Equal(
            raid.WeeklyRaid!.Bosses.Select(boss => "raid." + boss.Id).Concat(raid.WeeklyRaid.BossRules.Select(rule => "rule." + rule.Id))
                .Concat(raid.Tables.RaidTable.All.Where(row => row.Frame != null).Select(row => "frame." + row.Frame)).Order(StringComparer.Ordinal),
            names.Properties().Select(name => name.Name).Where(name => name.StartsWith("raid.", StringComparison.Ordinal) || name.StartsWith("rule.", StringComparison.Ordinal) || name.StartsWith("frame.", StringComparison.Ordinal))
                .Order(StringComparer.Ordinal));
    }
}
