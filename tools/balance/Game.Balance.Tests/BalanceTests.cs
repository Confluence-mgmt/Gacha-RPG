using Game.Config;
using Newtonsoft.Json.Linq;

namespace Game.Balance.Tests;

/// <summary>All fights of the Giant Boss, played once for all tests. The story and the daily stages: StoryBalanceTests.</summary>
public sealed class ShippedReport
{
    public Report Report { get; } = Report.Play(Kit.Config, Party.Shipped, Kit.Fights, Kit.Sure, Kit.Giant);
}

internal static class Kit
{
    /// <summary>
    /// Fewer than the tool plays, so the limits here are wider: a right game breaks one of them less than once in 10,000 sets of seeds.
    /// For the three limits of wins ATestIsNotAGameOfDice works that out exactly, for a game that lies on the limit itself. All other
    /// numbers lie at least 13 standard deviations of 200 fights from their limit (200 drawn 200 times out of 1,000 played fights, 2026-12-25).
    /// </summary>
    public const int Fights = 200;
    public const double Sure = 4.5;

    public static bool Giant(Stage stage) => stage.Id == "fire_giant_advanced";

    public static ConfigFiles Shipped { get; } = ConfigFiles.FromFolder(Path.Combine(AppContext.BaseDirectory, "config"));
    public static GameConfig Config { get; } = ConfigLoader.Load(Shipped);

    public static ConfigFiles Changed(string file, Action<JObject> change)
    {
        var root = ConfigLoader.Parse(Shipped, file);
        change(root);
        return Shipped.With(file, root.ToString());
    }

    public static JToken Row(JObject root, string file, string id) => root[file]!.Single(r => (string?)r["id"] == id);
}

public sealed class BalanceTests(ShippedReport shipped) : IClassFixture<ShippedReport>
{
    private const string Stage = "fire_giant_advanced";

    private readonly Report _report = shipped.Report;

    [Fact]
    public void FireGiantExists()
    {
        var tables = Kit.Config.Tables;
        var stage = tables.StageTable.FindById(Stage);
        Assert.Equal(3, stage.Waves.Count);
        Assert.Equal(70, stage.Level);
        var spawn = Assert.Single(stage.Waves[2].Enemies);
        var boss = tables.BossTable.FindById(spawn.Boss!);
        var giant = tables.EnemyTable.FindById(boss.Enemy);
        Assert.Equal((EnemyKind.GiantBossAdvanced, 70, Element.Fire), (giant.Kind, giant.Level, giant.Element));
        Assert.True(boss.BreakBar > 0);
        Assert.Equal(4_500, tables.SkillTable.FindById(boss.BigAttack).HealthShareBp);
        Assert.Equal(AreaType.All, tables.SkillTable.FindById(boss.BigAttack).Area?.Type);
        // Areas reach from the middle of a body, so nothing may stand near somebody as wide as this.
        Assert.True(giant.HalfWidthMilli >= 2_500);

        var bench = new Bench(Kit.Config, Party.Shipped);
        Assert.Equal([3, 1, 1], stage.Waves.Select(w => w.Enemies.Count));
        Assert.Equal([EnemyKind.Mob, EnemyKind.Elite, EnemyKind.GiantBossAdvanced], stage.Waves.Select(w => bench.EnemiesOf(w).Select(e => e.Kind!.Value).Distinct().Single()));
        Assert.All(_report.Reports, r => Assert.Equal(Stage, r.Stage.Id));
    }

    /// <summary>By hand from the row of level 70: 21,100 damage a second, measured (Rows). It was 26,500 while new units saved for True Arts (T-237).</summary>
    [Theory]
    [InlineData("en_ember_hound", 56_267)] // 8 s x 21,100, for three of them
    [InlineData("en_furnace_knight", 316_500)] // 15 s x 21,100
    [InlineData("en_fire_giant_advanced", 1_266_000)] // 60 s x 21,100
    [InlineData("en_fire_giant_first", 972_000)] // the one for the first awakening, level 60: 60 s x 16,200
    public void HealthFromTime(string id, int health)
    {
        var enemy = Kit.Config.Tables.EnemyTable.FindById(id);
        Assert.Equal((health, enemy.Level == 70 ? 2_346 : 2_069), (enemy.Stats.Hp, enemy.Stats.Atk));
        Assert.Empty(new Numbers(Kit.Config, Party.Shipped).Wrong());

        // It follows the time and the damage, and the tool writes it: nothing else in the file changes.
        var files = Kit.Changed("combat", r =>
        {
            foreach (var target in r["rules"]!["difficulty"]!["targets"]!) target["seconds"] = (int)target["seconds"]! * 2;
        });
        var written = Numbers.Written(files, Party.Shipped);
        // Of three in a wave each has a third, rounded: the double may be one off.
        Assert.InRange(ConfigLoader.Load(written).Tables.EnemyTable.FindById(id).Stats.Hp, (2 * health) - 1, 2 * health);
        Assert.Equal(files.Text("skills"), written.Text("skills"));
        Assert.Equal(files.Text("enemies"), Kit.Shipped.Text("enemies"));
        Assert.Equal(Kit.Shipped.Text("enemies")!.Split('\n').Length, written.Text("enemies")!.Split('\n').Length);
    }

    /// <summary>
    /// The power of the giant's fist by hand. The four have 6,500 health and 2,475 defense on average at level 90, and 80.9% of it at
    /// level 70: 5,258 and 2,002. 8% of that health is 420.7. An attack of 2,346 gives 700 x 2,346 / 5,846 = 280.9, and 5,000 / 7,002 of it
    /// comes through: 200.6. 420.7 / 200.6 = 209.7%.
    /// </summary>
    [Fact]
    public void PowerFromHealthShare()
    {
        var fist = Kit.Config.Tables.SkillTable.FindById("en_fire_giant_fist");
        Assert.Equal(800, fist.HealthShareBp);
        Assert.InRange(fist.PowerBp!.Value, 20_960, 20_980);

        var typed = Kit.Changed("skills", r => Kit.Row(r, "skills", "en_fire_giant_fist")["powerBp"] = 25_000);
        var wrong = Assert.Single(new Numbers(ConfigLoader.Load(typed), Party.Shipped).Wrong());
        Assert.Equal(("skills", "en_fire_giant_fist", "powerBp", 25_000L, (long)fist.PowerBp!), wrong);
        Assert.Equal(fist.PowerBp, ConfigLoader.Load(Numbers.Written(typed, Party.Shipped)).Tables.SkillTable.FindById("en_fire_giant_fist").PowerBp);
    }

    [Fact]
    public void WithinTwentyPercent()
    {
        var counted = _report.Reports.Where(Report.Counts).ToList();
        Assert.Equal([Style.NewUnits, Style.Careful], counted.Select(r => r.Style));
        foreach (var r in counted)
        {
            Assert.Equal((70, 8 + 15 + 60, Kit.Fights), (r.PartyLevel, r.TargetSeconds, r.Fights.Count));
            Assert.InRange(r.Ticks / 30 / r.TargetSeconds, 0.8, 1.2);
            Assert.Equal(r.Ticks, Enumerable.Range(0, 3).Sum(r.WaveTicks), 3);
        }

        // A weaker team wins less often. That who plays well does not win less often is one of the problems: 97.7% and 89.2% lie too near
        // to each other to compare the averages of 200 fights.
        double Wins(int level) => _report.Reports.Single(r => r.OnlyToLookAt == null && r.Style == Style.NewUnits && r.PartyLevel == level).WinBp;
        Assert.True(Wins(70) > Wins(60));
        Assert.Empty(_report.Problems());
    }

    /// <summary>
    /// Ruling R92: a fight takes as long as before, within a tenth, whatever becomes of the lengths of abilities. The times are of 28 December 2026 with
    /// 1,000 fights, with the kits of T-134 and all of auto play On for a new unit; before them they were 86 and 69 s (T-147). 200 fights are off by about 1 s.
    /// </summary>
    [Theory]
    [InlineData(Style.NewUnits, 69)]
    [InlineData(Style.Careful, 76)]
    public void PaceStays(Style style, int secondsBefore) =>
        Assert.InRange(_report.Reports.Single(r => r.Style == style && Report.Counts(r)).Ticks / 30 / secondsBefore, 0.9, 1.1);

    /// <summary>
    /// The same for parties with u06, whom the shipped party lacks. This is what 1,000 fights gave on 29 December 2026 with Arts for a new unit (T-237; before, with True Arts: 57 s and 91%, 62 and 100, 85 and 74, 95 and 99), and no
    /// goal: whoever changes it on purpose writes the new numbers here. The same 1,000 fights are played each time, so 5 points and 5% leave room for a small
    /// change and none for luck: u06 with 20% less power needs 6 to 9% longer.
    /// </summary>
    [Theory]
    [InlineData("u04", Style.NewUnits, 52.4, 99.1)]
    [InlineData("u04", Style.Careful, 53.3, 100.0)]
    [InlineData("u02", Style.NewUnits, 68.6, 95.8)]
    [InlineData("u02", Style.Careful, 76.7, 99.6)]
    public void PaceStaysWithU06(string insteadOf, Style style, double seconds, double wins)
    {
        var u06 = new Member("u06", ["eq_yoke_hammer", "eq_tuning_fork", "eq_warding_bell"]);
        var others = Party.Shipped.Units.Where(m => m.Unit != insteadOf).ToArray();
        var party = Party.Shipped with { Units = [others[0], u06, .. others[1..]] };
        Assert.Equal(4, party.Units.Length);
        Assert.Empty(party.Problems(Kit.Config));
        var r = new Bench(Kit.Config, party).Play(Kit.Config.Tables.StageTable.All.Single(Kit.Giant), style, 1_000);
        Assert.InRange(r.Ticks / 30 / seconds, 0.95, 1.05);
        Assert.InRange(r.WinBp / 100, wins - 5, wins + 5);
    }

    /// <summary>
    /// Level 50 to 90 are measured (Rows) and not taken from the spec: the reference heroes, awakened as soon as a hero can be, against the usual boss of the ruler. From 50 on, because from there on fights
    /// stand without a contentBp of their own. Whoever changes a rule of the fight or freezes the heroes again writes what `--rows` says. 95 of 100 times 400 fights are off by less than 2%.
    /// </summary>
    [Fact]
    public void PaceOfTheAwakened()
    {
        var rows = new Rows(Kit.Shipped, Ruler.Shipped, Party.Shipped.GrowAwakenedFrom);
        Assert.Equal([50, 55, 60, 65, 70, 80, 90], rows.Points.Select(point => point.Level));
        Assert.Equal(50, Kit.Config.Tables.StageTable.All.Where(stage => stage.ContentBp is null or 10_000).Min(stage => stage.Level));
        var measured = rows.Points.Select(point => rows.Measure(point, 400, others: false)).ToList();
        Assert.Empty(Rows.Problems(measured));
        Assert.All(measured, row => Assert.InRange(row.WinBp, 9_500, 10_000));

        // Auto play does nearly the same with the same button. And T-134: no button is so much better that all others are for beginners. Before the ten kits Super Arts brought half as much again.
        var at70 = rows.Measure(rows.Points.Single(point => point.Level == 70), 100);
        Assert.InRange(at70.Auto / at70.Measured, 0.85, 1.05);
        // Super against True Arts, as before T-237, when auto play still saved for True Arts.
        var saves = new Rows(Kit.Changed("combat", r => r["rules"]!["auto"]!["newUnitArts"] = "true_arts"), Ruler.Shipped, Party.Shipped.GrowAwakenedFrom);
        var trueArts = saves.Measure(saves.Points.Single(point => point.Level == 70), 100, others: false).Measured;
        Assert.InRange(at70.SuperArts / trueArts, 0.85, 1.2);
        // A new unit gives its Arts at once, because for some heroes saving is worse (WakingMakesNobodyWeaker). These four gain about a quarter when the player lets them save.
        Assert.InRange(trueArts / at70.Measured, 1.1, 1.3);
        Assert.Equal([Tier.Star5, Tier.Awakened], new[] { 65, 70 }.Select(Party.Shipped.TierAt));
        var team = Sim.FromConfig.SetupFromConfig.Make(Kit.Config, Stage, Party.Shipped.Make(Kit.Config, 70, CarefulPlayer.Hands)).Players;
        Assert.All(team, player => Assert.NotNull(player.Unit.ActionIn(Sim.ActionSlot.SuperArts)));

        // The number of the spec was for a team that is not awakened, and 4% off is a problem already.
        Assert.Contains("partyDamagePerSecond is 9360", Assert.Single(Rows.Problems([measured[4] with { Written = 9_360 }])));
        foreach (var off in new[] { 0.96, 1.04 }) Assert.Single(Rows.Problems([measured[4] with { Written = (int)(measured[4].Measured * off) }]));
    }

    /// <summary>The two lines "not awakened yet" are played without what comes with awakening, or they would only be the usual ones once more.</summary>
    [Fact]
    public void NotAwakenedYetIsNotAwakened()
    {
        bool Saw(StageReport line) => line.Fights.Any(fight => fight.Uses.Keys.Any(use => use.Slot == Sim.ActionSlot.TrueArts));
        var lines = _report.Reports.Where(line => line.OnlyToLookAt?.EndsWith("not awakened yet", StringComparison.Ordinal) == true).ToList();
        Assert.Equal([Style.NewUnits, Style.Careful], lines.Select(line => line.Style));
        Assert.All(lines, line => Assert.False(Saw(line)));
        Assert.All(_report.Reports.Where(Report.Counts), line => Assert.True(Saw(line)));
    }

    /// <summary>What the numbers of `--uses` are made of: nobody loses more hits than there were, and few uses of a boss fight bring nothing.</summary>
    [Fact]
    public void UsesAreCounted()
    {
        foreach (var r in _report.Reports.Where(Report.Counts))
        {
            var uses = r.Fights.SelectMany(f => f.Uses.Values).ToList();
            Assert.All(uses, u => Assert.InRange(u.LostHits, 0, u.Hits));
            Assert.All(uses, u => Assert.InRange(u.LostToFall + u.LostToStun + u.LostToNobody, 0, Math.Min(u.Begun, u.WithEffects)));
            Assert.True(uses.Sum(u => u.Hits) > uses.Sum(u => u.Begun));
            Assert.All(r.Fights, f => Assert.True(f.Damage.Sum() > 0 && f.Damage.Length == 4));
        }

        // Heroes fall in the middle of an ability now and then, but in fewer than one of ten. Both players together: by hand hardly anybody falls since T-134.
        var both = _report.Reports.Where(Report.Counts).SelectMany(r => r.Fights).SelectMany(f => f.Uses.Values).ToList();
        Assert.InRange((double)both.Sum(u => u.LostToFall + u.LostToStun + u.LostToNobody) / both.Sum(u => u.WithEffects), 0.0001, 0.1);
    }

    [Fact]
    public void HitShares()
    {
        // Section 6.10, typed by hand.
        var wanted = new Dictionary<EnemyKind, (int Min, int Max, int? Big)>
        {
            [EnemyKind.Mob] = (300, 500, null),
            [EnemyKind.Elite] = (600, 600, 2_000),
            [EnemyKind.GiantBossAdvanced] = (800, 800, 4_500),
        };
        var auto = _report.Reports.First(r => r.Style == Style.NewUnits && Report.Counts(r));
        var skills = _report.SkillsOf(auto.Stage).ToList();
        Assert.Equal(9, skills.Count);
        foreach (var (enemy, skill, isBig) in skills)
        {
            var (min, max, big) = wanted[enemy.Kind!.Value];
            var took = auto.ShareOf(skill.Id);
            Assert.True(took != null, skill.Id + " never hit anybody");
            Assert.InRange(took!.Value, (isBig ? big!.Value : min) - 200, (isBig ? big!.Value : max) + 200);
        }

        Assert.Equal(["en_furnace_knight_slam", "en_fire_giant_eruption"], skills.Where(s => s.IsBig).Select(s => s.Skill.Id));
    }

    /// <summary>Section 6.4: 3 to 4 at the end of the story, from generators alone (ruling R49). Orbs and gifts come on top.</summary>
    [Fact]
    public void GaugeTarget()
    {
        foreach (var r in _report.Reports.Where(Report.Counts))
        {
            Assert.InRange(r.FromGenerators, 3.0, 4.0);
            Assert.True(r.FromOrbs > 0 && r.FromGifts > 0);
        }

        Assert.All(Kit.Config.Combat.Difficulty!.Points, point =>
            Assert.Equal(point.Level < 30 ? GaugeStage.NewTeam : point.Level < 80 ? GaugeStage.EndOfStory : GaugeStage.RaidReady, point.Gauge));
    }

    /// <summary>
    /// T-134, done when 5 (section 6.4): whichever three heroes with a generator stand together, nobody of the team gets more than 8 a second from generators, minute for minute for four minutes, so
    /// nothing adds up with itself. And the three starters, as a player gets them, bring 1 to 2.
    /// </summary>
    [Fact]
    public void GaugeGoals()
    {
        var units = Kit.Config.Tables.UnitTable.All.ToList();
        var goals = Kit.Config.Combat.Gauge.TargetMilliPerSecond;
        Assert.Equal((1_000, 2_000, 8_000), (goals.NewTeam.Min, goals.NewTeam.Max, goals.RaidReady.Max));
        var generators = units.Where(unit => unit.Gauge != null).ToList();
        Assert.True(generators.Count >= 6);
        var threes = (from a in Enumerable.Range(0, generators.Count) from b in Enumerable.Range(a + 1, generators.Count - a - 1) from c in Enumerable.Range(b + 1, generators.Count - b - 1) select new[] { generators[a], generators[b], generators[c] }).ToList();
        // The fourth place is for somebody who takes and gives nothing.
        var best = (from three in threes from arts in new[] { Sim.AutoArts.Arts, Sim.AutoArts.TrueArts, Sim.AutoArts.SuperArts } select (three, arts)).AsParallel()
            .Select(one => (Who: string.Join(", ", one.three.Select(unit => unit.Id)), one.arts, Minutes: PerSecond([.. one.three, units.First(unit => unit.Gauge == null)], Tier.Awakened, one.arts, 4))).ToList();
        Assert.All(best, team => Assert.All(team.Minutes, milli => Assert.True(milli <= goals.RaidReady.Max, $"{team.Who} with {team.arts}: {string.Join(", ", team.Minutes.Select(m => m.ToString("0")))}")));
        // The best of them come near to what a raid asks for, or the goal would say nothing.
        Assert.True(best.Max(team => team.Minutes.Max()) >= 4_000);

        var starters = units.Where(unit => unit.Starter).ToArray();
        Assert.Equal(["u07", "u08", "u10"], starters.Select(unit => unit.Id));
        Assert.All(PerSecond(starters, Tier.Star5, Sim.AutoArts.Arts, 2), milli => Assert.InRange(milli, goals.NewTeam.Min, goals.NewTeam.Max));
    }

    /// <summary>What generators give a unit in each minute against a giant that never falls and hurts nobody, on average over the team.</summary>
    private static double[] PerSecond(Unit[] team, Tier tier, Sim.AutoArts arts, int minutes)
    {
        var party = team.Select((unit, i) => new Sim.FromConfig.PlayerUnit
        {
            UnitId = unit.Id,
            MaxHealth = 1_000_000_000,
            Attack = unit.Stats90.Atk,
            Defense = unit.Stats90.Def,
            UnitSlot = i,
            Tier = tier,
            Equipment = [null, null, null],
            Auto = Fight.AutoOf(Style.Auto) with { Arts = arts },
        }).ToArray();
        var setup = Sim.FromConfig.SetupFromConfig.Make(Kit.Config, Stage, party);
        var giant = setup.Waves[^1].Enemies[0];
        setup = setup with { Waves = [new() { Enemies = [giant with { Unit = giant.Unit with { MaxHealth = 1_000_000_000_000 } }] }] };
        var battle = Sim.Battle.Create(Sim.FromConfig.RulesFromConfig.Make(Kit.Config), setup, 1);
        var sums = new double[minutes];
        for (var i = 0; i < minutes * 60 * 30; i++)
        {
            battle.Step();
            for (var u = 0; u < team.Length; u++) sums[i / 1_800] += battle.State.Units[u].Gauge.PerSecondMilli;
        }

        Assert.Equal(Sim.BattleOutcome.Running, battle.State.Outcome);
        return [.. sums.Select(sum => sum / 1_800 / team.Length)];
    }

    /// <summary>Counted anew from the gauge of the units: what they have, and what they paid for Arts, is what they gained. Orbs above a full gauge are lost.</summary>
    [Fact]
    public void GaugeIsCountedRight()
    {
        var setup = Sim.FromConfig.SetupFromConfig.Make(Kit.Config, Stage, Party.Shipped.Make(Kit.Config, 70, Fight.AutoOf(Style.Auto)));
        var battle = Sim.Battle.Create(Sim.FromConfig.RulesFromConfig.Make(Kit.Config), setup, 1);
        long gained = 0;
        var before = new long[4];
        while (battle.State.Outcome == Sim.BattleOutcome.Running)
        {
            battle.Step();
            long paid = 0, back = 0;
            for (var i = 0; i < battle.Events.Count; i++)
            {
                var e = battle.Events[i];
                if (e.Type == Sim.BattleEventType.GaugeChanged && e.Amount < 0) paid -= e.Amount;
                if (e.Type == Sim.BattleEventType.ActionCancelled && e.Kind != 0 && i > 0 && battle.Events[i - 1] is { Type: Sim.BattleEventType.GaugeChanged, Amount: 100_000 }) back += 100_000;
            }

            for (var u = 0; u < 4; u++)
            {
                gained += battle.State.Units[u].Gauge.Milli - before[u];
                before[u] = battle.State.Units[u].Gauge.Milli;
            }

            gained += paid - back;
        }

        var log = Fight.Play(Kit.Config, Sim.FromConfig.RulesFromConfig.Make(Kit.Config), setup, 1, Style.Auto);
        Assert.Equal(battle.State.Tick, log.Ticks);
        Assert.InRange(log.GeneratorMilli / 30 + log.OrbMilli + log.GiftMilli, gained, gained * 1.15);
    }

    [Fact]
    public void TheSameTableEveryTime()
    {
        Report Again() => Report.Play(Kit.Config, Party.Shipped, 8, which: Kit.Giant);
        var first = Again().Tables();
        Assert.Equal(first, Again().Tables());
        Assert.DoesNotContain(first.Split('\n'), line => line.Length > 200);
    }

    /// <summary>The growth curve of the party gives the attack and health of every row of 6.10, within the rounding of the table.</summary>
    [Fact]
    public void ThePartyGrowsLikeTheTable()
    {
        foreach (var point in Kit.Config.Combat.Difficulty!.Points)
        {
            Assert.InRange(Party.AtLevel(2_900, point.Level), point.UnitAtk - 1, point.UnitAtk + 1);
            Assert.InRange(Party.AtLevel(6_400, point.Level), point.UnitHp - 1, point.UnitHp + 1);
        }

        var stats = Party.Shipped.Units.Select(m => Party.Shipped.StatsOf(Kit.Config, m, 90)).ToList();
        Assert.Equal(2_900, stats.Average(s => s.Atk));
        Assert.InRange(stats.Average(s => s.Hp), 6_400, 6_500);
        Assert.Empty(Party.Shipped.Problems(Kit.Config));
        Assert.Equal([Tier.Star5, Tier.Star5, Tier.Awakened, Tier.Awakened, Tier.Awakened, Tier.Awakened], new[] { 1, 69, 70, 80, 90, 120 }.Select(Party.Shipped.TierAt));
    }

    [Fact]
    public void APartyNobodyCouldHave()
    {
        var member = Party.Shipped.Units[0];
        string Problem(Member bad) => Assert.Single((Party.Shipped with { Units = [bad] }).Problems(Kit.Config));
        Assert.Contains("units.json has none", Problem(member with { Unit = "u99" }));
        Assert.Contains("equipment.json has none", Problem(member with { Equipment = ["eq_none"] }));
        Assert.Contains("whose slot takes Physical", Problem(member with { Equipment = ["eq_mending_chime"] }));
        Assert.Contains("4 items, and it has 3 slots", Problem(member with { Equipment = [null, null, null, null] }));
    }

    public static TheoryData<string, string, string> OutOfBalance => new()
    {
        { "combat", "rules.difficulty.limits.timeBp", "it should take 83 s" },
        { "combat", "rules.difficulty.limits.workPerTick", "Give the stage fewer enemies" },
        { "combat", "rules.difficulty.limits.stunShareBp", "Give the actions with a stun longer cooldowns" },
        { "combat", "rules.gauge.targetMilliPerSecond.endOfStory.max", "Change gaugeMilliPerSecond" },
        { "combat", "rules.difficulty.limits.shareBp", "Look at its element" },
    };

    /// <summary>With a limit of 1 nothing is good enough, and each sentence names the stage and what to change.</summary>
    [Theory]
    [MemberData(nameof(OutOfBalance))]
    public void SaysWhatToChange(string file, string path, string sentence)
    {
        var files = Kit.Changed(file, r => r.SelectToken(path)!.Replace(1));
        var problems = new Report(ConfigLoader.Load(files), Party.Shipped, _report.Reports).Problems().ToList();
        Assert.NotEmpty(problems);
        Assert.All(problems, p => Assert.StartsWith(Stage, p));
        Assert.Contains(problems, p => p.Contains(sentence));
    }

    [Fact]
    public void AStageNobodyCanWin()
    {
        var files = Kit.Changed("effects", r =>
        {
            foreach (var heal in r["effects"]!.Where(e => (string?)e["kind"] is "heal" or "mitigation")) heal["amountBp"] = 1;
        });
        files = files.With("skills", Kit.Shipped.Text("skills")!.Replace("\"cooldownMs\": 6000", "\"cooldownMs\": 100"));
        // His big attack takes all of them at once, and it comes four times as often.
        var skills = ConfigLoader.Parse(files, "skills");
        Kit.Row(skills, "skills", "en_fire_giant_eruption")["powerBp"] = 10_000_000;
        files = files.With("skills", skills.ToString()).With("bosses", Kit.Changed("bosses", r => Kit.Row(r, "bosses", Stage)["orbMs"] = (int)Kit.Row(r, "bosses", Stage)["orbMs"]! / 400 * 100).Text("bosses")!);
        var problems = Report.Play(ConfigLoader.Load(files), Party.Shipped, 20, which: Kit.Giant).Problems().ToList();
        Assert.Contains(problems, p => p.Contains("of the fights, and 70% is the least"));
    }

    [Fact]
    public void WhatAnAuthorForgets()
    {
        string Problem(string file, string id, Action<JToken> change) =>
            Assert.Single(new Numbers(ConfigLoader.Load(Kit.Changed(file, r => change(Kit.Row(r, file, id)))), Party.Shipped).Problems());
        Assert.Contains("give it a \"kind\" and a \"level\"", Problem("enemies", "en_slag_crab", r => ((JObject)r).Remove("kind")));
        Assert.Contains("give it a \"kind\" and a \"level\"", Problem("enemies", "en_slag_crab", r => r["level"] = 71));
        Assert.Contains("give it a \"healthShareBp\"", Problem("skills", "en_slag_crab_claw", r => ((JObject)r).Remove("healthShareBp")));
        Assert.Contains("must take 3% to 5% of health, and it says 5.1%", Problem("skills", "en_slag_crab_claw", r => r["healthShareBp"] = 510));
        Assert.Contains("must take 45% of health, and it says 60%", Problem("skills", "en_fire_giant_eruption", r => r["healthShareBp"] = 6_000));
        Assert.Contains("must take 20% of health, and it says 19%", Problem("skills", "en_furnace_knight_slam", r => r["healthShareBp"] = 1_900));
    }
}
