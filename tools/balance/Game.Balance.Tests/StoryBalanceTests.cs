using Game.Config;

namespace Game.Balance.Tests;

/// <summary>
/// The stages of the story and the daily ones. The tool itself plays all of them, in the check. Here: that its limits hold for them, who
/// plays the first levels, and that a new player with one starter wins the first stage.
/// </summary>
public sealed class StoryBalanceTests
{
    private static Stage StageOf(string id) => Kit.Config.Tables.StageTable.FindById(id);

    private static StageReport Line(Style style, int won, double seconds, int stunned = 0) => new(StageOf("s1_1"), style, 1, 8, [.. Enumerable.Range(0, 20).Select(i => new FightLog
    {
        Taken = { [("en_ember_hound_l01_bite", 0)] = new() { ShareBp = 300, Count = 1 }, [("en_slag_crab_l01_claw", 0)] = new() { ShareBp = 500, Count = 1 }, [("en_cinder_moth_l01_dust", 0)] = new() { ShareBp = 400, Count = 1 } },
        Won = i < won, Ticks = (int)(seconds * 30), BossTicks = 100, BossStunnedTicks = stunned, WaveTicks = [(int)(seconds * 30)],
    })]);

    private static string[] Problems(params StageReport[] lines) => [.. new Report(Kit.Config, Party.Shipped, lines).Problems()];

    [Fact]
    public void TheLimits()
    {
        Assert.True(Report.IsEasy(StageOf("s1_1")) && Report.IsEasy(StageOf("d_xp_1")) && !Report.IsEasy(StageOf("fire_giant_advanced")));
        Assert.Empty(Problems(Line(Style.NewUnits, 20, 2.7), Line(Style.Careful, 20, 19.9)));
        Assert.Contains("takes 3 s, and it should take 8 s, a third of it to two and a half times as much. Give the stages of level 1 a lower contentBp", Assert.Single(Problems(Line(Style.NewUnits, 20, 2.6))));
        Assert.Contains("a higher contentBp", Assert.Single(Problems(Line(Style.NewUnits, 20, 21))));
        // To win counts as much as anywhere else.
        Assert.Contains("70% is the least", Assert.Single(Problems(Line(Style.NewUnits, 5, 8))));
        Assert.Contains("stunned 40% of the time", Assert.Single(Problems(Line(Style.NewUnits, 20, 8, stunned: 40))));
    }

    /// <summary>Two stages that are the same fight are played once, and nobody plays an easy one more often than it is worth.</summary>
    [Fact]
    public void PlaysEachFightOnce()
    {

        var played = Report.Play(Kit.Config, Party.Shipped, 1_000, which: stage => stage.Id is "s1_1" or "s1_4" or "s1_5").Reports;
        Assert.Equal(["s1_1", "s1_1", "s1_4", "s1_4"], played.Select(r => r.Stage.Id).Order());
        Assert.All(played, r => Assert.Equal(Report.EasyFights, r.Fights.Count));
    }

    /// <summary>At level 1 nobody has an item. Then the smaller ones, and up to level 15 a team without the best generators.</summary>
    [Fact]
    public void ANewTeamPlaysTheFirstLevels()
    {
        var teams = Party.Shipped.NewTeams!;
        Assert.Equal([1, 15], teams.Select(team => team.UpToLevel));
        Assert.Equal([teams[0].Units, teams[1].Units, teams[1].Units, Party.Shipped.Units], new[] { 1, 2, 15, 16 }.Select(Party.Shipped.UnitsAt));
        Assert.All(teams[0].Units, member => Assert.All(member.Equipment, Assert.Null));
        Assert.All(teams[1].Units, member => Assert.Equal(3, Kit.Config.Tables.EquipmentTable.FindById(Assert.Single(member.Equipment, item => item != null)!).Stars));
        var unknown = Party.Shipped with { NewTeams = [teams[0] with { Units = [teams[0].Units[0] with { Unit = "u99" }] }] };
        Assert.Contains("units.json has none", Assert.Single(unknown.Problems(Kit.Config)));
    }

    /// <summary>
    /// The first session of a new player: any starter with any three of the free draw, all at level 1, with nothing on and auto as it comes.
    /// Nobody may stand before a stage there that he cannot win. The seeds are always the same, so this is the same answer each time.
    /// </summary>
    [Theory]
    [InlineData("s1_1", 25)]
    [InlineData("s1_2", 25)]
    [InlineData("s1_3", 90)]
    public void EveryNewPlayerWinsTheFirstStages(string stage, int seconds)
    {
        var session = Kit.Config.Story!.FirstSession;
        Assert.Contains(stage, session.FirstStages.Concat(session.LaterStages));
        List<string> lost = [];
        foreach (var starter in Kit.Config.Tables.UnitTable.All.Where(unit => unit.Starter).Select(unit => unit.Id))
        {
            var drawn = session.FreeSummon.Pool.Where(id => id != starter).ToList();
            var threes = drawn.SelectMany((one, i) => drawn.Skip(i + 1).SelectMany((two, k) => drawn.Skip(i + k + 2).Select(three => new[] { one, two, three }))).ToList();
            Assert.Equal(drawn.Count * (drawn.Count - 1) * (drawn.Count - 2) / 6, threes.Count);
            Assert.True(threes.Count >= 4, "a draw with a choice");
            foreach (var three in threes)
            {
                var team = new Party(80, [.. three.Prepend(starter).Select(id => new Member(id, [null, null, null]))]);
                var report = new Bench(Kit.Config, team).Play(StageOf(stage), Style.NewUnits, 50);
                if (report.WinBp < 10_000 || report.Ticks / 30 >= seconds) lost.Add($"{starter} with {string.Join(" ", three)}: {report.WinBp / 100}%, {report.Ticks / 30:0} s");
            }
        }
        Assert.True(lost.Count == 0, $"{stage}\n{string.Join("\n", lost)}");
    }

    /// <summary>
    /// Whoever drew only two others and stops there has three units. On auto they win 1-1 and 1-2 as they come. 1-3 they may lose, so nobody stands there for
    /// ever only when both give enough to make them stronger: six wins, the first two among them, bring all three to level 5, and there every such team
    /// wins 1-3 as often as the tool asks of auto play. Nothing worn, and nobody plays by hand.
    /// </summary>
    [Fact]
    public void ThreeUnitsWinAfterALevelUp()
    {
        const int Level = 5, Wins = 6;
        var toLevel = Enumerable.Range(1, Level - 1).Sum(level => (int)(40 * Math.Pow(level, 1.6)));
        var each = Kit.Config.Growth!.Xp.Items.ToDictionary(item => item.Id, item => item.Xp);
        int Least(string stage) => StageOf(stage).Drops.Select(id => Kit.Config.Tables.DropTable.FindById(id).Entries.Min(line => each.GetValueOrDefault(line.Reward.Id ?? "") * line.Reward.Count)).Sum();
        Assert.InRange(3 * toLevel, 1, Wins * Math.Min(Least("s1_1"), Least("s1_2")));

        var free = Kit.Config.Story!.FirstSession.FreeSummon.Pool;
        List<string> lost = [];
        foreach (var starter in Kit.Config.Tables.UnitTable.All.Where(unit => unit.Starter).Select(unit => unit.Id))
        {
            var others = free.Where(id => id != starter).ToList();
            foreach (var (one, two) in others.SelectMany((one, i) => others.Skip(i + 1).Select(two => (one, two))))
            {
                var bench = new Bench(Kit.Config, new Party(80, [.. new[] { starter, one, two }.Select(id => new Member(id, [null, null, null]))]));
                foreach (var (stage, more, least) in new[] { ("s1_1", 0, 10_000), ("s1_2", 0, 10_000), ("s1_3", Level - 1, Kit.Config.Combat.Difficulty!.Limits.AutoWinBp) })
                {
                    var wins = bench.Play(StageOf(stage), Style.NewUnits, 50, levelsLower: -more).WinBp;
                    if (wins < least) lost.Add($"{stage}, {starter} with {one} and {two}, {more} levels up: {wins / 100}%");
                }
            }
        }
        Assert.True(lost.Count == 0, string.Join("\n", lost));
    }

    /// <summary>The goal "fast" is the target time of the tool: the seconds of section 6.10, one wave after the other.</summary>
    [Fact]
    public void TheGoalOfTimeIsTheTargetTime()
    {
        var bench = new Bench(Kit.Config, Party.Shipped);
        var story = Kit.Config.Tables.StageTable.All.Where(stage => stage.Story != null).ToList();
        Assert.Equal(60, story.Count);
        Assert.All(story, stage => Assert.Equal(stage.Waves.Sum(bench.SecondsOf) * 1_000, Assert.Single(stage.Story!.Goals, goal => goal.Count == BonusCount.TimeMs).Most));
    }

    /// <summary>One row has one power, so its stages must weaken it alike.</summary>
    [Fact]
    public void AnEnemyInStagesOfTwoStrengths()
    {
        var files = Kit.Changed("stages", r => Kit.Row(r, "stages", "s1_1")["contentBp"] = 5_000);
        Assert.Contains("stages with different contentBp", Assert.Throws<InvalidOperationException>(() => new Numbers(ConfigLoader.Load(files), Party.Shipped).Wrong().ToList()).Message);
    }
}
