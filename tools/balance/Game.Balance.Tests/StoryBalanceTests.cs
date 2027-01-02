using System.Collections.Concurrent;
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
    /// Whoever plays by hand is about as good as auto, with any first team at the boss of chapter 1. The tool's player kept the Arts of Dorrin and Pell for the moment of need, and won 53% where auto won 79%.
    /// </summary>
    [Fact]
    public void TheHandIsAsGoodAsAuto()
    {
        var pool = Kit.Config.Story!.FirstSession.FreeSummon.Pool;
        var (byHand, onAuto, teams) = (0.0, 0.0, 0);
        foreach (var starter in Kit.Config.Tables.UnitTable.All.Where(unit => unit.Starter).Select(unit => unit.Id))
        {
            var drawn = pool.Where(id => id != starter).ToList();
            foreach (var three in drawn.SelectMany((one, i) => drawn.Skip(i + 1).SelectMany((two, k) => drawn.Skip(i + k + 2).Select(three => new[] { one, two, three }))))
            {
                var bench = new Bench(Kit.Config, new Party(80, [.. three.Prepend(starter).Select(id => new Member(id, [null, null, null]))]));
                byHand += bench.Play(StageOf("s1_10"), Style.Careful, 20).WinBp / 100;
                onAuto += bench.Play(StageOf("s1_10"), Style.NewUnits, 20).WinBp / 100;
                teams++;
            }
        }
        Assert.True(byHand / teams >= (onAuto / teams) - 10, $"{teams} teams at 1-10: {byHand / teams:0}% by hand, {onAuto / teams:0}% on auto");
        Assert.True(byHand / teams >= 60, $"{byHand / teams:0}% by hand");
    }

    /// <summary>
    /// The bosses of the three chapters for whoever goes straight on: below the level of the stage, two worn items each, any first team, by hand. In the test of 28 December 13 of 13 new players
    /// stood before 1-10 like that and needed 8 to 20 fights. No team is without a chance, whether it has a healer or not.
    /// The later two were played at the guessed levels 28 and 50 until the robot measured 18 and 39 (T-237).
    /// </summary>
    [Theory]
    [InlineData("s1_10", 12, 90, 35)]
    [InlineData("s2_10", 18, 85, 35)]
    [InlineData("s3_10", 39, 75, 35)]
    public void WhoGoesStraightOnHasAChance(string stage, int level, int all, int each)
    {
        static string Worn(SlotType type) => type switch
        {
            SlotType.Physical => "eq_worn_clapper_spear",
            SlotType.Magic => "eq_worn_storm_glass",
            SlotType.Defense => "eq_worn_warding_bell",
            SlotType.Heal => "eq_worn_mending_chime",
            _ => "eq_worn_tuning_fork",
        };
        var pool = Kit.Config.Story!.FirstSession.FreeSummon.Pool;
        List<(string Team, double Wins)> teams = [];
        foreach (var starter in Kit.Config.Tables.UnitTable.All.Where(unit => unit.Starter).Select(unit => unit.Id))
        {
            var drawn = pool.Where(id => id != starter).ToList();
            foreach (var three in drawn.SelectMany((one, i) => drawn.Skip(i + 1).SelectMany((two, k) => drawn.Skip(i + k + 2).Select(three => new[] { one, two, three }))))
            {
                var ids = three.Prepend(starter).ToArray();
                var party = new Party(80, [.. ids.Select(id => new Member(id, [.. Kit.Config.Tables.UnitTable.FindById(id).Slots.Select((slot, place) => place < 2 ? Worn(slot.Type) : null)]))]);
                teams.Add((string.Join(" ", ids), new Bench(Kit.Config, party).Play(StageOf(stage), Style.Careful, 30, levelsLower: StageOf(stage).Level!.Value - level).WinBp / 100));
            }
        }
        Assert.True(teams.Average(team => team.Wins) >= all, $"{stage}: {teams.Average(team => team.Wins):0}% of all");
        Assert.All(teams, team => Assert.True(team.Wins >= each, $"{stage}, {team.Team}: {team.Wins:0}%"));
        Assert.All(teams.GroupBy(team => team.Team[..3]), starter => Assert.True(starter.Average(team => team.Wins) >= 60, $"{stage}, {starter.Key}"));
    }

    /// <summary>
    /// The ends of chapter 2 and 3 for whoever goes straight on (T-237). At the levels at which the robot came there (docs/playtest/first-week.md: 18 and 39, four players), with the two items of the
    /// first session and nothing else on, any first team, by hand and on auto. After every second defeat all are one level higher, which is what a yard and its books gave the robot.
    /// Half of the players of each team have won with the fourth try, and 19 of 20 with the eighth. In this model the robot's own fights at 2-10 come out: with a healer 60, 93 and 100% at level
    /// 26, 32 and 38 (it won 8, 12 and 12 of 12), without healer and shield 1, 26 and 75% (0, 0 and 8 of 12).
    /// </summary>
    [Theory]
    [InlineData("s2_10", 18)]
    [InlineData("s3_10", 39)]
    public void TheChapterEndsFitTheirLevels(string stage, int level)
    {
        foreach (var style in new[] { Style.NewUnits, Style.Careful })
        {
            var teams = FirstTeams().Select(team => Tries(team, stage, level, style)).ToList();
            var few = teams.Where(team => team.Middle > EnoughForTheMiddle || team.WithinEight < EnoughWithinEight).Select(team => $"{team.Team}: the middle needs {team.Middle}, {team.WithinEight:P0} within 8").ToList();
            Assert.True(few.Count == 0, $"{stage} from level {level}, {style}\n{string.Join("\n", few)}");
        }

        // A floor against too easy: whoever comes five levels too early loses a fair part. Measured on 29 December 2026: 34% of the fights at 2-10, 26% at 3-10. And nobody runs through it.
        var early = FirstTeams().Select(team => new Bench(Kit.Config, Dressed(team)).Play(StageOf(stage), Style.NewUnits, 20, levelsLower: StageOf(stage).Level!.Value - level + 5)).ToList();
        Assert.InRange(early.Average(fight => fight.WinBp / 100.0), 30, 80);
        Assert.True(early.Average(fight => fight.Ticks / 30.0) >= 60, "it is over soon");
    }

    /// <summary>Which heroes a summon brings is luck. So a team without a healer and without a shield gets past each end of a chapter in the same number of tries. Chapter 1 from level 16: the books that the glowing button gives after a defeat (T-235).</summary>
    [Theory]
    [InlineData("s1_10", 16)]
    [InlineData("s2_10", 18)]
    [InlineData("s3_10", 39)]
    public void NoChapterEndAsksForAHealer(string stage, int level)
    {
        var alone = FirstTeams().Where(team => !team.Contains("u05") && !team.Contains("u07")).ToList();
        Assert.True(alone.Count >= 5, "nobody plays without a healer and a shield");
        foreach (var style in new[] { Style.NewUnits, Style.Careful })
            Assert.All(alone.Select(team => Tries(team, stage, level, style)), team => Assert.True(team.Middle <= EnoughForTheMiddle && team.WithinEight >= EnoughWithinEight, $"{stage}, {style}, {team.Team}: the middle needs {team.Middle}, {team.WithinEight:P0} within 8"));
    }

    /// <summary>Any starter with any three of the free draw, each four once.</summary>
    private static List<string[]> FirstTeams()
    {
        var pool = Kit.Config.Story!.FirstSession.FreeSummon.Pool;
        var teams = from starter in Kit.Config.Tables.UnitTable.All.Where(unit => unit.Starter).Select(unit => unit.Id)
                    let drawn = pool.Where(id => id != starter).ToList()
                    from i in Enumerable.Range(0, drawn.Count)
                    from k in Enumerable.Range(i + 1, drawn.Count - i - 1)
                    from m in Enumerable.Range(k + 1, drawn.Count - k - 1)
                    select new[] { starter, drawn[i], drawn[k], drawn[m] };
        return [.. teams.DistinctBy(team => string.Join(" ", team.Order()))];
    }

    /// <summary>The spear and the glass of the first session, each on the first who can wear it.</summary>
    private static Party Dressed(string[] team)
    {
        var members = team.Select(id => new Member(id, new string?[Kit.Config.Tables.UnitTable.FindById(id).Slots.Count])).ToArray();
        foreach (var (type, item) in new[] { (SlotType.Physical, "eq_worn_clapper_spear"), (SlotType.Magic, "eq_worn_storm_glass") })
        {
            var free = members.SelectMany(one => Kit.Config.Tables.UnitTable.FindById(one.Unit).Slots.Select((slot, at) => (one, slot, at))).FirstOrDefault(place => place.slot.Type == type && place.one.Equipment[place.at] == null);
            if (free.one != null) free.one.Equipment[free.at] = item;
        }
        return new Party(80, members);
    }

    /// <summary>With which try half of them have won, and how many have with the eighth.</summary>
    private static (string Team, int Middle, double WithinEight) Tries(string[] team, string stage, int level, Style style) => Known.GetOrAdd((string.Join(" ", team), stage, level, style), _ => Play(team, stage, level, style));

    private const int EnoughForTheMiddle = 4;
    private const double EnoughWithinEight = 0.95;

    /// <summary>Two tests ask about the same teams at the same end, and the same seeds end the same way.</summary>
    private static readonly ConcurrentDictionary<(string Team, string Stage, int Level, Style Style), (string Team, int Middle, double WithinEight)> Known = new();

    private static (string Team, int Middle, double WithinEight) Play(string[] team, string stage, int level, Style style)
    {
        const int Most = 8, Fights = 40;
        var bench = new Bench(Kit.Config, Dressed(team));
        var (left, middle, chance) = (1.0, 99, 0.0);
        for (var one = 0; one < Most; one++)
        {
            if (one % 2 == 0) chance = bench.Play(StageOf(stage), style, Fights, levelsLower: StageOf(stage).Level!.Value - level - (one / 2)).WinBp / 10_000.0;
            left *= 1 - chance;
            if (middle == 99 && left <= 0.5) middle = one + 1;
            if (middle <= EnoughForTheMiddle && 1 - left >= EnoughWithinEight) break; // more tries only add to it
        }
        return (string.Join(" ", team), middle, 1 - left);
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
