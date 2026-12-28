using Game.Config;
using Game.Sim;
using Game.Sim.FromConfig;
using Newtonsoft.Json.Linq;
using StatusKind = Game.Sim.StatusKind;

namespace Game.Balance.Tests;

/// <summary>Does the tool itself count right, and does it say no when it must? With values made by hand wherever that is possible.</summary>
public sealed class ReportTests
{
    private const string Id = "fire_giant_advanced";
    private static readonly Stage Giant = Kit.Config.Tables.StageTable.FindById(Id);

    // ---- When it says no

    /// <summary>One line of the table: so many of 100 fights won, each in 83 s, with nothing wrong.</summary>
    private static StageReport Line(Style style, int won, int level = 70, Action<FightLog>? change = null)
    {
        var shares = new Report(Kit.Config, Party.Shipped, []).SkillsOf(Giant).ToList();
        return new(Giant, style, level, 83, [.. Enumerable.Range(0, 100).Select(i =>
        {
            // 990 to 1,010 per hundred, so that an average has an interval.
            var log = new FightLog { WaveTicks = [240, 450, 1_800], Won = i < won, Ticks = 2_490 + i % 3 - 1, UnitTicks = 1_000, GeneratorMilli = 3_500_000, BossTicks = 500, BossStunnedTicks = 100, MostWork = 8_600 };
            foreach (var (_, skill, _) in shares) log.Taken[(skill.Id, 0)] = new() { ShareBp = 2 * skill.HealthShareBp!.Value, Count = 2 };
            change?.Invoke(log);
            return log;
        })]);
    }

    private static List<string> Problems(StageReport? auto = null, StageReport? well = null, StageReport? lower = null) =>
        [.. new Report(Kit.Config, Party.Shipped, [auto ?? Line(Style.NewUnits, 90), well ?? Line(Style.Careful, 98), lower ?? Line(Style.NewUnits, 60, 60), Line(Style.Auto, 0)]).Problems()];

    /// <summary>
    /// Limits: auto at least 70%, by hand at least 95%, ten levels lower at most 70%. 100 fights leave about 9% to each side, 4% at 95%,
    /// and inside of that the seeds decide, not the game.
    /// </summary>
    [Fact]
    public void WinsAreJudgedByTheWholeInterval()
    {
        Assert.Empty(Problems());
        Assert.Empty(Problems(auto: Line(Style.NewUnits, 65), well: Line(Style.Careful, 92), lower: Line(Style.NewUnits, 75, 60)));

        string One(StageReport? auto = null, StageReport? well = null, StageReport? lower = null) => Assert.Single(Problems(auto, well, lower));
        Assert.Contains("wins 55% of the fights, and 70% is the least", One(auto: Line(Style.NewUnits, 55)));
        Assert.Contains("plays well: wins 87% of the fights, and 95% is the least", One(well: Line(Style.Careful, 87)));
        Assert.Contains("10 levels lower: wins 85% of the fights, and 70% is the most", One(lower: Line(Style.NewUnits, 85, 60)));
        Assert.Contains("Playing must be worth it", string.Join('\n', Problems(auto: Line(Style.NewUnits, 100), well: Line(Style.Careful, 85))));
    }

    [Fact]
    public void EveryOtherLimit()
    {
        string One(Action<FightLog> change) => Assert.Single(Problems(auto: Line(Style.NewUnits, 90, 70, change)));
        void None(Action<FightLog> change) => Assert.Empty(Problems(auto: Line(Style.NewUnits, 90, 70, change)));

        // 83 s and 20%: 66.4 s to 99.6 s.
        None(log => log.Ticks += 480);
        None(log => log.Ticks -= 480);
        Assert.Contains("too weak for level 70", One(log => log.Ticks += 510));
        Assert.Contains("too strong for level 70", One(log => log.Ticks -= 510));
        // Generators, 3 to 4. What orbs and gifts give does not count.
        Assert.Contains("generators give a unit 2.9 gauge a second, and it should be 3.0 to 4.0", One(log => (log.GeneratorMilli, log.OrbMilli, log.GiftMilli) = (2_900_000, 90_000, 90_000)));
        Assert.Contains("generators give a unit 4.1 gauge a second", One(log => log.GeneratorMilli = 4_100_000));
        None(log => (log.OrbMilli, log.GiftMilli) = (900_000, 900_000));
        None(log => log.BossStunnedTicks = 199);
        Assert.Contains("stunned 40% of the time", One(log => log.BossStunnedTicks = 200));
        Assert.Contains("a tick costs 8601, and 8600 is the most", One(log => log.MostWork = 8_601));
        // The fist should take 8%, 2% more or less.
        None(log => log.Taken[("en_fire_giant_fist", 0)].ShareBp = 2 * 601);
        Assert.Contains("en_fire_giant_fist takes 5.9% of health, and it should take 8%", One(log => log.Taken[("en_fire_giant_fist", 0)].ShareBp = 2 * 590));
        Assert.Contains("en_fire_giant_fist takes 10.1% of health", One(log => log.Taken[("en_fire_giant_fist", 0)].ShareBp = 2 * 1_010));
        // Nobody was hit by it, neither on auto nor by hand.
        static void Remove(FightLog log) => log.Taken.Remove(("en_fire_giant_fist", 0));
        None(Remove);
        Assert.Contains("en_fire_giant_fist never hit", Assert.Single(Problems(Line(Style.NewUnits, 90, 70, Remove), Line(Style.Careful, 98, 70, Remove))));
    }

    [Fact]
    public void AStageWithoutALevelIsAProblem()
    {
        // The good one is there and in order, and the tool says no all the same.
        var second = ConfigLoader.Load(Kit.Changed("stages", r =>
        {
            var copy = (JObject)r["stages"]![0]!.DeepClone();
            copy["id"] = "no_level";
            copy.Remove("level");
            ((JArray)r["stages"]!).Add(copy);
        }));
        var problem = Assert.Single(new Report(second, Party.Shipped, [Line(Style.NewUnits, 90), Line(Style.Careful, 98)]).Problems());
        Assert.StartsWith("stages.json, no_level: give it a \"level\"", problem);

        // None can be played: two things to say.
        var alone = Report.Play(ConfigLoader.Load(Kit.Changed("stages", r => ((JObject)r["stages"]![0]!).Remove("level"))), Party.Shipped, 5, which: Kit.Giant);
        Assert.Empty(alone.Reports);
        Assert.Collection(alone.Problems(),
            p => Assert.StartsWith("stages.json, fire_giant_advanced: give it a \"level\"", p),
            p => Assert.StartsWith("No fight was played", p));
        Assert.Contains("No fight was played", Assert.Single(Report.Play(ConfigLoader.Load(Kit.Changed("stages", r => r["stages"] = new JArray())), Party.Shipped, 5).Problems()));

        // A level that the table of 6.10 does not have: nobody knows how much gauge it wants.
        var odd = ConfigLoader.Load(Kit.Changed("stages", r => r["stages"]![0]!["level"] = 71));
        Assert.Contains("level 71 has no row in combat.difficulty.points", Assert.Single(new Report(odd, Party.Shipped, [Line(Style.NewUnits, 90)]).Problems()));
    }

    /// <summary>Two ways to make the shipped fight too easy. The team ten levels lower must show it.</summary>
    [Fact]
    public void TooEasyIsRed()
    {
        void Red(ConfigFiles files)
        {
            var config = ConfigLoader.Load(files);
            var lower = new Bench(config, Party.Shipped).Play(config.Tables.StageTable.FindById(Id), Style.NewUnits, Kit.Fights, Report.Lower);
            Assert.Equal(60, lower.PartyLevel);
            Assert.Contains("The stage is too easy", Assert.Single(new Report(config, Party.Shipped, [lower], Kit.Sure).Problems(), p => p.Contains("levels lower")));
        }

        // The team ten levels lower is not awakened yet, and the giant has the health for one that is: healing alone brings it to 70% and no further.
        var rarely = Kit.Changed("bosses", r => r["bosses"]![0]!["orbMs"] = 2 * (int)r["bosses"]![0]!["orbMs"]!).Text("bosses")!;
        Red(Kit.Changed("effects", r =>
        {
            foreach (var heal in r["effects"]!.Where(e => (string?)e["kind"] == "heal")) heal["amountBp"] = 10_000;
        }).With("bosses", rarely));
        var slow = Kit.Changed("skills", r =>
        {
            foreach (var skill in r["skills"]!.Where(s => (string?)s["kind"] == "enemy"))
                foreach (var key in new[] { "durationTicks", "cooldownMs" })
                    if (skill[key] != null) skill[key] = 2 * (int)skill[key]!;
        });
        Red(slow.With("bosses", rarely));
        Assert.Equal(7_000, Kit.Config.Combat.Difficulty!.Limits.LowerWinBp);
    }

    // ---- How sure it is

    [Fact]
    public void IntervalsByHand()
    {
        // 8 of 10, z = 1.96. z² / n = 0.38416; middle = (0.8 + 0.19208) / 1.38416 = 0.71674; half = 1.96 / 1.38416 x root(0.016 + 0.009604) = 0.22658.
        var wins = Interval.OfWins(8, 10, 1.96);
        Assert.Equal((4_902, 9_433), ((int)Math.Round(wins.Low), (int)Math.Round(wins.High)));
        // All of 10: between 1 / 1.38416 and 1.
        Assert.Equal(7_225, Math.Round(Interval.OfWins(10, 10, 1.96).Low));
        Assert.Equal(10_000, Interval.OfWins(10, 10, 1.96).High, 6);
        // 1 to 5: average 3, spread root(10 / 4) = 1.58114, by root(5): 0.70711, twice that is 1.41421.
        var average = Interval.OfAverage([1, 2, 3, 4, 5], 2);
        Assert.Equal((1.58579, 4.41421), (Math.Round(average.Low, 5), Math.Round(average.High, 5)));
        Assert.True(double.IsInfinity(Interval.OfAverage([7], 2).High));
    }

    /// <summary>
    /// How often would the few fights of these tests refuse a right game? The worst right game lies on the limit itself. For it, the chance of
    /// every number of wins is added up exactly (binomial) wherever the test would say no, for all three limits together.
    /// </summary>
    [Fact]
    public void ATestIsNotAGameOfDice()
    {
        var limits = Kit.Config.Combat.Difficulty!.Limits;
        double Chance(int limitBp, Func<Interval, bool> isRefused)
        {
            double share = limitBp / 10_000.0, chance = Math.Pow(1 - share, Kit.Fights), sum = 0, all = 0;
            for (var wins = 0; wins <= Kit.Fights; wins++)
            {
                all += chance;
                if (isRefused(Interval.OfWins(wins, Kit.Fights, Kit.Sure))) sum += chance;
                chance *= (double)(Kit.Fights - wins) / (wins + 1) * share / (1 - share);
            }

            Assert.Equal(1, all, 9);
            return sum;
        }

        var refused = Chance(limits.AutoWinBp, i => i.High < limits.AutoWinBp) + Chance(limits.CarefulWinBp, i => i.High < limits.CarefulWinBp) + Chance(limits.LowerWinBp!.Value, i => i.Low > limits.LowerWinBp);
        Assert.InRange(refused, 0.00000001, 0.0001);
    }

    // ---- What it counts

    /// <summary>One fight, watched from outside with the events and with prices typed by hand.</summary>
    [Fact]
    public void StunAndWorkCountedASecondTime()
    {
        var rules = RulesFromConfig.Make(Kit.Config);
        var setup = SetupFromConfig.Make(Kit.Config, Id, Party.Shipped.Make(Kit.Config, 70, Fight.AutoOf(Style.Auto)));
        int stunned = 0, bossTicks = 0, active = 0, most = 0, mostTick = 0;
        var battle = Battle.Create(rules, setup, 3);
        while (battle.State.Outcome == BattleOutcome.Running)
        {
            battle.Step();
            var boss = battle.State.Units.FirstOrDefault(u => u.Config.IsBoss);
            for (var i = 0; i < battle.Events.Count; i++)
            {
                var e = battle.Events[i];
                if (boss == null || e.Target != boss.Index || (StatusKind)e.Kind is not (StatusKind.Paralysis or StatusKind.Freeze or StatusKind.Faint)) continue;
                if (e.Type == BattleEventType.StatusLanded) active++;
                if (e.Type == BattleEventType.StatusEnded) active--;
            }

            if (boss?.Targetable == true)
            {
                bossTicks++;
                if (active > 0) stunned++;
            }

            var there = battle.State.Units.Where(u => u.Present).ToList();
            var work = 206 + 190 * there.Count + 16 * there.Sum(u => u.Status.Running.Count + u.Gauge.Generators.Count) + 70 * battle.Events.Count;
            if (work > most) (most, mostTick) = (work, battle.State.Tick);
        }

        var log = Fight.Play(Kit.Config, rules, setup, 3, Style.Auto);
        Assert.Equal((bossTicks, stunned, most), (log.BossTicks, log.BossStunnedTicks, log.MostWork));
        Assert.True(stunned > 30, "no stun in this fight, so nothing is proved");
        // Not the first and not the last, or "the most of all ticks" would not be proved.
        Assert.InRange(mostTick, 2, log.Ticks - 1);
        // 206 + 190 x 5 + 16 x 7 + 70 x 3
        Assert.Equal(1_478, Work.Of(units: 5, effects: 7, events: 3));
    }

    [Fact]
    public void WhereGaugeComesFrom()
    {
        static BattleEvent Gauge(int source, int target, long milli) => new(BattleEventType.GaugeChanged, source, target) { Amount = milli };
        static BattleEvent Stopped(int source) => new(BattleEventType.ActionCancelled, source);
        static (long, long) Count(List<GaugeSources.Payment> payments, params BattleEvent[] events) => GaugeSources.Count(events, payments);

        Assert.Equal((10_000, 0), Count([], new BattleEvent(BattleEventType.EtherDropped, 5, 1) { Amount = 10_000 }));
        // It pays 100 and gets it back, because the action did not come to be: no gain.
        Assert.Equal((0, 0), Count([], Gauge(1, 1, -100_000), Gauge(1, 1, 100_000), Stopped(1)));
        // Somebody else was stopped, or somebody else gave it: gifts.
        Assert.Equal((0, 100_000), Count([], Gauge(1, 1, 100_000), Stopped(2)));
        Assert.Equal((0, 100_000), Count([], Gauge(2, 1, 100_000), Stopped(2)));
        // Unit 1 gives 2 to unit 0, and its generator pays 2.1 to 0 and to 3. The gauge of 3 was nearly full.
        Assert.Equal((0, 2_000), Count([new(1, 0, 2_100), new(1, 3, 2_100)], Gauge(1, 0, 2_000), Gauge(1, 0, 2_100), Gauge(1, 3, 700)));
    }

    /// <summary>The generators of the shipped team by hand: Maren 2 in A and Oriel 1.25 in Light, for all four.</summary>
    [Fact]
    public void WhatGeneratorsPay()
    {
        var setup = SetupFromConfig.Make(Kit.Config, Id, Party.Shipped.Make(Kit.Config, 70, Fight.AutoOf(Style.NewUnits)));
        var battle = Battle.Create(RulesFromConfig.Make(Kit.Config), setup, 1);
        var paid = new List<GaugeSources.Payment>();
        for (var tick = 0; tick < 60; tick++)
        {
            paid.AddRange(GaugeSources.PaymentsAfter(battle.State));
            battle.Step();
        }

        Assert.Equal(2 * 4 * (2_000 + 1_250), paid.Sum(p => p.Amount));
        Assert.Equal([1, 3], paid.Select(p => p.Source).Distinct().Order());
    }

    [Fact]
    public void AttackTypedByHand()
    {
        var typed = Kit.Changed("enemies", r => Kit.Row(r, "enemies", "en_slag_crab")["stats"]!["atk"] = 2_345);
        Assert.Equal(("enemies", "en_slag_crab", "atk", 2_345L, 2_346L), Assert.Single(new Numbers(ConfigLoader.Load(typed), Party.Shipped).Wrong()));
    }

    // ---- What new units do

    /// <summary>
    /// Ruling R48, and since T-134 the time counts too: the first of the four settings that wins at least 70% at the level of the stage in the time of the stage. The first two surely do not win. The third
    /// keeps all Arts for the boss: with the gauge of an awakened team that means two waves with a full gauge that nobody uses, and twice the time.
    /// </summary>
    [Fact]
    public void ANewUnitHasTheFirstSettingThatWins()
    {
        const AutoMode On = AutoMode.On, Boss = AutoMode.BossOnly;
        AutoMode[] wanted = [On, On, On, On, On];
        Assert.All(SetupFromConfig.Make(Kit.Config, Id, Party.Shipped.Make(Kit.Config, 70, Fight.AutoOf(Style.NewUnits))).Players, p => Assert.Equal(wanted, p.Auto.Modes));
        Assert.Equal(wanted, Settings.All[3].Modes);

        var bench = new Bench(Kit.Config, Party.Shipped);
        StageReport Of(params AutoMode[] modes) => bench.Play(Giant, Style.Auto, Kit.Fights, 0, new AutoSetup { Modes = modes });
        Assert.True(Of(Boss, Boss, Boss, Boss, Boss).WinInterval(Kit.Sure).High < 7_000);
        Assert.True(Of(On, Boss, Boss, Boss, Boss).WinInterval(Kit.Sure).High < 7_000);
        var third = Of(On, Boss, On, On, On);
        Assert.True(third.TickInterval(Kit.Sure).Low / 30 > 1.2 * third.TargetSeconds, $"{third.Ticks / 30:0} s");
    }

    /// <summary>The boss of a week is never fought without its rules, so its numbers must not be found without them.</summary>
    [Fact]
    public void TheWeeklyRaidIsPlayedWithTheRulesOfItsBoss()
    {
        Assert.NotEqual(Ticks("""[{ "id": "dawn_herald_1", "stage": "raid_dawn_herald_1" }]"""), Ticks(null));

        int[] Ticks(string? onlyRaids)
        {
            var config = onlyRaids is null ? Kit.Config : ConfigLoader.Load(Kit.Shipped.With("raids", $$"""{ "raids": {{onlyRaids}} }"""));
            return [.. new Bench(config, Party.Shipped).Play(config.Tables.StageTable.FindById("raid_dawn_herald_1"), Style.Careful, 3).Fights.Select(fight => fight.Ticks)];
        }
    }

    /// <summary>Ten long fights that are nearly two: a fourth of the others is enough for each.</summary>
    [Fact]
    public void TheWeeklyRaidIsPlayedLessOften()
    {
        var played = Report.Play(Kit.Config, Party.Shipped, 8, which: stage => stage.Id is "raid_dawn_herald_1" or "fire_giant_advanced").Reports;
        // The lines that are only to look at have a fourth of those that count.
        Assert.Equal([("fire_giant_advanced", 2), ("fire_giant_advanced", 8), ("raid_dawn_herald_1", 2)], played.Select(r => (r.Stage.Id, r.Fights.Count)).Distinct().Order());
    }

    /// <summary>
    /// Whoever falls loses all effects in the same tick. A blow that killed somebody through his protection is still one through a protection: 30% less,
    /// and without this it stood in the table as an open one. The big attack has no chance in it, so all open blows on one unit are the same.
    /// </summary>
    [Fact]
    public void ABlowThatKillsThroughAProtectionIsNotAnOpenOne()
    {
        const string Big = "en_dawn_herald_l70_daybreak";
        var fights = new Bench(Kit.Config, Party.Shipped).Play(Kit.Config.Tables.StageTable.FindById("raid_dawn_herald_5"), Style.NewUnits, 60, Report.Lower).Fights;
        var units = fights.SelectMany(f => f.Taken).Where(t => t.Key.Skill == Big && t.Value.Count > 0).GroupBy(t => t.Key.Unit, t => t.Value).ToList();
        Assert.Equal(4, units.Count);
        Assert.All(units, unit => Assert.Single(unit.Select(t => t.ShareBp / t.Count).Distinct()));
    }
}
