using Game.Config;
using Game.Server.Drops;
using Game.Server.Progress;
using Game.Server.Tests.Progress;
using Game.Server.WeeklyRaid;
using Game.Sim;
using Game.Sim.FromConfig;
using Battle = Game.Sim.Battle;
using EffectKind = Game.Sim.EffectKind;
using EffectTarget = Game.Sim.EffectTarget;
using static Game.Server.Tests.WeeklyRaid.RaidSamples;

namespace Game.Server.Tests.WeeklyRaid;

public sealed class RaidWeekTests
{
    private static readonly RaidBook Book = RaidSamples.Book();
    private static readonly TimeSpan Moment = TimeSpan.FromTicks(1);
    private static readonly Guid Ann = Guid.NewGuid(), Bob = Guid.NewGuid();

    /// <summary>One and the same book, so without a start of the server.</summary>
    [Fact]
    public void Change()
    {
        for (var week = 0; week < 60; week++)
        {
            var (begins, day) = (Start.AddDays(7 * week), Monday.AddDays(7 * week));
            var boss = week % 2 == 0 ? "wyrm" : "kraken";
            foreach (var now in new[] { begins, begins.AddDays(3), begins.AddDays(7) - Moment, new DateTimeOffset(begins.DateTime, TimeSpan.Zero).ToOffset(TimeSpan.FromHours(-9)) })
            {
                var there = Did(Book.WeekOf(now));
                Assert.Equal((day, begins.AddDays(7), boss), (there.Week, there.EndsAt, there.Boss));
                Assert.Equal(5, there.Levels.Count);
                Assert.Equal(day, Did(Begin(boss + "_1", now)).Week);
            }
        }

        // Another hour and another day in the config: Thursday, 21:00.
        var odd = RaidSamples.Book(Odd);
        var thursday = new DateTimeOffset(2027, 3, 11, 21, 0, 0, TimeSpan.Zero);
        Assert.Equal(new(2027, 3, 4), Did(odd.WeekOf(thursday - Moment)).Week);
        Assert.Equal(new(2027, 3, 11), Did(odd.WeekOf(thursday)).Week);
    }

    /// <summary>It began in the last moment of a week. Its reward changes that week and not the new one.</summary>
    [Fact]
    public void AFightKeepsItsWeek()
    {
        var entry = Did(Begin("wyrm_5", Start.AddDays(7) - Moment)).Entries.Single();
        Assert.Equal(Monday, entry.Week);
        var old = RaidState.New(Ann, Monday) with { Wins = 2, Crystals = 6 };
        var end = Did(Book.End(old, entry, Won(), NoDice));
        Assert.Equal((Monday, 3, 7L), (end.After.Week, end.After.Wins, end.After.Crystals));
        Assert.Throws<ArgumentException>(() => Book.End(RaidState.New(Ann, Monday.AddDays(7)), entry, Won(), NoDice));

        // The room stays together over the change: the old boss is gone.
        Refused(RaidRefusal.OtherWeek, Begin("wyrm_5", Start.AddDays(7)));
        Refused(RaidRefusal.OtherWeek, Begin("kraken_1", Start));
        Refused(RaidRefusal.UnknownRaid, Begin("calm", Start));
        Refused(RaidRefusal.UnknownRaid, Begin("", Start));
    }

    [Fact]
    public void TheListCanChangeLater()
    {
        Refused(RaidRefusal.NoRaidNow, Book.WeekOf(Start - Moment));
        Refused(RaidRefusal.NoRaidNow, Begin("wyrm_1", Start - Moment));

        var third = Monday.AddDays(14);
        var book = RaidSamples.Book(Spec with { Weeks = [.. Spec.Weeks, new(third, [new("kraken"), new("kraken", ["wild", "cold", "deep"]), new("wyrm")])] });
        Assert.Equal(
            ["wyrm", "kraken", "kraken", "kraken", "wyrm", "kraken", "kraken", "wyrm"],
            Enumerable.Range(0, 8).Select(week => Did(book.WeekOf(Start.AddDays(7 * week))).Boss));
        Assert.Equal(["cold", "deep", "quick"], RulesIn(2));
        Assert.Equal(["wild", "cold", "deep"], RulesIn(3));

        IEnumerable<string> RulesIn(int week) => Did(book.WeekOf(Start.AddDays(7 * week))).Rules.Select(rule => rule.Id);
    }

    /// <summary>From the terms into the battle: the boss and the team have what the rules say, and the fight is another one.</summary>
    [Fact]
    public void Rules()
    {
        var week = Did(Book.WeekOf(Start));
        Assert.Equal(["hard_shell", "wild", "thin_air"], week.Rules.Select(rule => rule.Id));
        Assert.Same(Spec.Rules[0], week.Rules[0]);
        Assert.Equal(week.Rules, Did(Begin("wyrm_1", Start)).Rules);
        Assert.Equal(["cold", "deep", "quick"], Did(Begin("kraken_1", Start.AddDays(7))).Rules.Select(rule => rule.Id));

        var (rules, plain) = (RulesFromConfig.Make(Content), Setup());
        var with = RaidSetup.With(plain, week.Rules);
        var (own, now) = (Bosses(plain).Single(), Bosses(with).Single());
        Assert.Equal([.. own.Unit.Passives, .. Spec.Rules[0].Boss, .. Spec.Rules[1].Boss], now.Unit.Passives);
        foreach (var (before, after) in plain.Players.Zip(with.Players))
            Assert.Equal([.. before.Unit.Passives, .. Spec.Rules[1].Team, .. Spec.Rules[2].Team], after.Unit.Passives);
        // Whoever stands beside the boss has none of it.
        Assert.Equal(Others(plain), Others(with));
        Assert.Equal(BattleFingerprint.Of(rules, Setup(), 7), BattleFingerprint.Of(rules, plain, 7));
        Assert.NotEqual(BattleFingerprint.Of(rules, plain, 7), BattleFingerprint.Of(rules, with, 7));
        Assert.Throws<ArgumentException>(() => RaidSetup.With(plain with { Waves = plain.Waves[..1] }, week.Rules));

        // The sim plays them: a boss that takes almost nothing stands for longer.
        var shell = RaidSetup.With(plain, [Rule("shell", boss: [Buff(1, StatKind.PhysicalResistUp, 9_000), Buff(2, StatKind.MagicResistUp, 9_000)])]);
        Assert.True(BossHealthAfterAMinute(shell) > BossHealthAfterAMinute(plain));

        long BossHealthAfterAMinute(BattleSetup setup)
        {
            // Only the wave of the boss.
            var battle = Battle.Create(rules, setup with { Waves = [setup.Waves[^1]] }, 7);
            for (var tick = 0; tick < 60 * SimInfo.TicksPerSecond && battle.State.Outcome == BattleOutcome.Running; tick++) battle.Step([]);
            return battle.State.Units.Single(unit => unit.Config.IsBoss).Health;
        }

        static UnitSetup[] Bosses(BattleSetup setup) => [.. setup.Waves.SelectMany(wave => wave.Enemies).Where(enemy => enemy.Unit.IsBoss)];

        static UnitSetup[] Others(BattleSetup setup) => [.. setup.Waves.SelectMany(wave => wave.Enemies).Where(enemy => !enemy.Unit.IsBoss)];
    }

    /// <summary>Below the rank or without an awakened unit, host or guest. The table of the unlocks says it, with the row of the config.</summary>
    [Theory]
    [InlineData(19, true, false)]
    [InlineData(20, false, false)]
    [InlineData(1, false, false)]
    [InlineData(20, true, true)]
    [InlineData(99, true, true)]
    public void Gate(int rank, bool awakened, bool isOpen)
    {
        UnlockBook unlocks = new([.. ProgressSamples.SpecUnlocks.Where(row => row.Feature != Feature.WeeklyRaid), Spec.Gate], new(ProgressSamples.SpecStages));
        var (state, facts) = (ProgressState.New, new PlayerFacts(rank, awakened));
        Assert.Equal(isOpen, RaidBook.IsUnlocked(unlocks, state, facts));
        RaidSeat asked = new(Ann, RaidBook.IsUnlocked(unlocks, state, facts), null), fine = new(Bob, true, null);
        foreach (var seats in new RaidSeat[][] { [asked], [asked, fine], [fine, asked] })
        {
            var answer = Book.Begin(Guid.NewGuid(), "wyrm_1", seats, Start);
            if (isOpen) Assert.Equal(seats.Select(seat => seat.Player), Did(answer).Entries.Select(entry => entry.Player));
            else Refused(RaidRefusal.Locked, answer, who: Ann);
        }
        // What was open once stays open, as everywhere (T-058).
        Assert.True(RaidBook.IsUnlocked(unlocks, state with { Features = [Feature.WeeklyRaid] }, facts));
    }

    [Fact]
    public void BrokenCallers()
    {
        RaidSeat ann = new(Ann, true, null);
        Assert.Throws<ArgumentException>(() => Book.Begin(Guid.Empty, "wyrm_1", [ann], Start));
        Assert.Throws<ArgumentException>(() => Book.Begin(Guid.NewGuid(), "wyrm_1", [], Start));
        Assert.Throws<ArgumentException>(() => Book.Begin(Guid.NewGuid(), "wyrm_1", [ann, ann], Start));
        Assert.Throws<ArgumentException>(() => Book.Begin(Guid.NewGuid(), "wyrm_1", [new(Guid.Empty, true, null)], Start));
        Assert.Throws<ArgumentException>(() => Book.Begin(Guid.NewGuid(), "wyrm_1", [.. Enumerable.Range(0, 5).Select(_ => new RaidSeat(Guid.NewGuid(), true, null))], Start));
    }

    /// <summary>With the config of today everything is refused, and it says what is missing. So nothing here runs on made-up numbers.</summary>
    [Fact]
    public void ClosedWithoutTheConfig()
    {
        foreach (var config in new[] { ConfigLoader.Load(TestConfig.Shipped), Content })
        {
            var plan = RaidTerms.From(config);
            Assert.Null(plan.Terms);
            Assert.Equal(8, plan.Missing.Distinct().Count());
            var closed = new RaidBook(plan);
            Refused(RaidRefusal.Closed, closed.WeekOf(Start));
            Refused(RaidRefusal.Closed, closed.Begin(Guid.NewGuid(), "wyrm_1", [new(Ann, true, null)], Start));
            Refused(RaidRefusal.Closed, closed.End(RaidState.New(Ann, Monday), Did(Begin("wyrm_1", Start)).Entries[0], Won(), NoDice));
        }
    }

    [Fact]
    public void BadTermsAreFound()
    {
        Spec.Check(Content, OfDrops);
        Odd.Check(Content, OfDrops);
        var (wyrm, kraken) = (Spec.Bosses[0], Spec.Bosses[1]);

        Bad("rank and an awakened", Spec with { Gate = new(Feature.WeeklyRaid, Rank: 20) });
        Bad("rank and an awakened", Spec with { Gate = new(Feature.WeeklyRaid, Unit: UnitNeed.AwakenedUnit) });
        Bad("rank and an awakened", Spec with { Gate = new(Feature.Arena, Rank: 20, Unit: UnitNeed.AwakenedUnit) });
        Bad("the share of", Spec with { Rooms = Spec.Rooms with { IdleShareBp = 10_001 } });
        Bad("as many units", Spec with { Rooms = Spec.Rooms with { Units = 5 } });
        Bad("chance of a halved", Spec with { HalvedKeepsBp = 10_001 });
        Bad("no win of a week", Spec with { FullWinsPerWeek = 0 });
        Bad("the share of", Spec with { Rooms = Spec.Rooms with { IdleShareBp = 0 } });
        Bad("nearly all are", Spec with { FullWinsPerWeek = 1_001 });
        Bad("too many to count", Spec with { CrystalsPerWeek = int.MaxValue + 1L });
        Bad("less than no crystals", Spec with { CrystalsPerWeek = -1 });
        Bad("without levels", Spec with { LevelsPerBoss = 0 });
        Bad("wyrm has 5 levels", Spec with { LevelsPerBoss = 4 });

        Bad("a rule without a name", Spec with { Rules = [.. Spec.Rules, Spec.Rules[0]] });
        Bad("does nothing", Spec with { Rules = [.. Spec.Rules, Rule("idle")] });
        foreach (var effect in new[]
        {
            Buff(1, StatKind.AttackUp, 0), Buff(0, StatKind.AttackUp, 1), Buff(1, StatKind.AttackUp, 1) with { DurationTicks = 30 }, Buff(1, StatKind.AttackUp, 1) with { ChanceBp = 9_999 },
            Buff(1, StatKind.AttackUp, 1) with { Target = EffectTarget.AllEnemies }, Buff(1, StatKind.AttackUp, 1) with { Kind = EffectKind.Heal },
        })
            Bad("no change of a stat", Spec with { Rules = [.. Spec.Rules, Rule("more", team: [effect])] });
        Bad("does not stack", Spec with { Rules = [.. Spec.Rules, Rule("more", boss: [Buff(1, StatKind.AttackUp, 1) with { CanStack = false }])] });
        Bad("have one number", Spec with { Rules = [Rule("hard_shell", boss: [Buff(902, StatKind.AttackUp, 5)]), .. Spec.Rules.Skip(1)] });
        Bad("have one number", Spec with { Rules = [.. Spec.Rules.Select(rule => rule.Id == "thin_air" ? rule with { Team = [Buff(903, StatKind.AttackUp, 5)] } : rule)] });
        Bad("the place of a passive", Spec with { Rules = [.. Spec.Rules, Rule("more", team: [Buff(1, StatKind.AttackUp, 1) with { StackGroup = 0 }])] });
        Bad("3 different rules", WithWyrm(wyrm with { Rules = ["wild", "cold"] }));
        Bad("3 different rules", WithWyrm(wyrm with { Rules = ["wild", "cold", "wild"] }));
        Bad("a rule none", WithWyrm(wyrm with { Rules = ["wild", "cold", "none"] }));

        Bad("no boss", Spec with { Bosses = [] });
        Bad("no boss", Spec with { Bosses = [wyrm, kraken, wyrm] });
        Bad("two with the same one", WithWyrm(wyrm with { Levels = kraken.Levels }));
        Bad("no raid with a stage", WithLevel(level => level with { Raid = "wyrm_9" }));
        Bad("has no boss", WithLevel(level => level with { Raid = "calm" }));
        Bad("broken reward", WithLevel(level => level with { Always = [new("dust", 0)] }));
        Bad("broken reward", WithLevel(level => level with { Full = [new("raid_cores", 1)] }));
        Bad("broken reward", WithLevel(level => level with { Full = [new("raid_core", 1), new("raid_core", 1)] }));
        Bad("more than gold and materials with", WithLevel(level => level with { Always = [new("crystals", 1)] }));
        Bad("more than gold and materials with", WithLevel(level => level with { Always = [new("guild_mark", 1)] }));
        Bad("more than gold and materials with", WithLevel(level => level with { Always = [new("raid_core", 1)] })); // others give it in full wins only
        Bad("nobody counts", WithLevel(level => level with { Full = [new("crystals", 1)] }));
        Bad("less than no crystals", WithLevel(level => level with { Crystals = -1 }));
        Bad("fewer crystals", WithLevel(level => level with { Crystals = 4 }));
        Bad("wyrm_1: nobody can get all", WithLevel(level => level with { Crystals = 2 })); // the others give enough
        Bad("nobody can get all", Spec with { CrystalsPerWeek = 10 });
        (Spec with { CrystalsPerWeek = 9 }).Check(Content, OfDrops);
        // Only the last level gives the core as a full reward, and the first one with every win.
        Bad("wyrm_1: more than gold and materials", WithWyrm(wyrm with
        {
            Levels =
            [
                wyrm.Levels[0] with { Always = [new("raid_core", 1)], Full = [] },
                .. wyrm.Levels.Skip(1).Select(level => level == wyrm.Levels[^1] ? level : level with { Full = [] }),
            ],
        }, kraken with { Levels = [.. kraken.Levels.Select(level => level with { Full = [] })] }));
        // Else one line of the answer would be there twice, and be halved in two parts.
        Bad("gold is no full reward", WithLevel(level => level with { Full = [new("gold", 5)] }));
        Bad("more than gold and materials", WithLevel(level => level with { Always = [new("dust", 1)], Full = [new("dust", 1)] }));
        Bad("the last level has a frame", WithLevel(level => level with { Frame = "early" }));
        Bad("the last level has a frame", WithWyrm(wyrm with { Levels = [.. wyrm.Levels.SkipLast(1), wyrm.Levels[^1] with { Frame = null }] }));

        Bad("list of the weeks is empty", Spec with { Weeks = [] });
        Bad("list of the weeks is empty", Spec with { Weeks = [new(Monday, [])] });
        Bad("does not begin with a week", Spec with { Weeks = [new(Monday.AddDays(1), [new("wyrm")])] });
        Bad("not in order", Spec with { Weeks = [new(Monday, [new("wyrm")]), new(Monday, [new("kraken")])] });
        Bad("no such boss", Spec with { Weeks = [new(Monday, [new("whale")])] });
        Bad("3 different rules", Spec with { Weeks = [new(Monday, [new("wyrm", ["wild"])])] });

        RaidTerms WithWyrm(RaidBoss boss, RaidBoss? other = null) => Spec with { Bosses = [boss, other ?? kraken] };

        RaidTerms WithLevel(Func<RaidLevel, RaidLevel> first) => WithWyrm(wyrm with { Levels = [first(wyrm.Levels[0]), .. wyrm.Levels.Skip(1)] });
    }

    /// <summary>A week that nobody can win must not begin. Each change alone, and those of a week together.</summary>
    [Fact]
    public void RulesHaveALimit()
    {
        Bad("not between", Spec with { MostRiseBp = 0 });
        Bad("not between", Spec with { MostCutBp = 0 });
        Bad("not between", Spec with { MostCutBp = 10_000 });

        // One change alone. 10,000 for what adds, 5,000 for what takes away.
        foreach (var (stat, most) in new[]
        {
            (StatKind.AttackUp, 10_000), (StatKind.DefenseUp, 10_000), (StatKind.MoveSpeedUp, 10_000), (StatKind.FreezeResist, 10_000), (StatKind.DefenseDown, 10_000), (StatKind.DamageTakenUp, 10_000),
            (StatKind.AttackDown, 5_000), (StatKind.DamageTakenDown, 5_000), (StatKind.PhysicalResistUp, 5_000), (StatKind.MagicResistUp, 5_000), (StatKind.NeutralResistUp, 5_000), (StatKind.DarkResistUp, 5_000),
        })
            foreach (var isBoss in new[] { true, false })
            {
                Alone(stat, most).Check(Content, OfDrops);
                Bad("too much", Alone(stat, most + 1));

                RaidTerms Alone(StatKind stat, int bp) => Spec with { Rules = [.. Spec.Rules, Rule("more", isBoss ? [Buff(1, stat, bp)] : [], isBoss ? [] : [Buff(1, stat, bp)])] };
            }

        // What meets in one hit counts together, over all rules of the week.
        Fine((StatKind.PhysicalResistUp, 2_000), (StatKind.FireResistUp, 2_000), (StatKind.DamageTakenDown, 1_000));
        TooMuch((StatKind.PhysicalResistUp, 2_000), (StatKind.FireResistUp, 2_000), (StatKind.DamageTakenDown, 1_001));
        TooMuch((StatKind.PhysicalResistUp, 2_501), (StatKind.PhysicalResistUp, 2_500), (StatKind.AttackUp, 1));
        TooMuch((StatKind.AttackDown, 2_501), (StatKind.AttackDown, 2_500), (StatKind.AttackUp, 1));
        // No hit is of two elements, or physical and magic.
        Fine((StatKind.PhysicalResistUp, 5_000), (StatKind.MagicResistUp, 5_000), (StatKind.AttackUp, 1));
        Fine((StatKind.FireResistUp, 5_000), (StatKind.WaterResistUp, 5_000), (StatKind.AttackUp, 1));

        static void Fine(params (StatKind Stat, int Bp)[] changes)
        {
            With(changes, true).Check(Content, OfDrops);
            With(changes, false).Check(Content, OfDrops);
        }

        static void TooMuch(params (StatKind Stat, int Bp)[] changes)
        {
            Bad("together", With(changes, true));
            Bad("together", With(changes, false));
        }

        // Only one week has them.
        static RaidTerms With((StatKind Stat, int Bp)[] changes, bool isBoss)
        {
            var rules = changes.Select((change, i) => new[] { Buff(i + 1, change.Stat, change.Bp) }).Select((effects, i) => Rule($"new_{i}", isBoss ? effects : [], isBoss ? [] : effects)).ToArray();
            return Spec with { Rules = [.. Spec.Rules, .. rules], Weeks = [new(Monday, [new("wyrm"), new("kraken", [.. rules.Select(rule => rule.Id)])])] };
        }
    }

    /// <summary>A core that only another level gives in a full win. The first level gives none, so its own rewards say nothing about it.</summary>
    [Fact]
    public void DropsThatAnotherLevelGives()
    {
        var config = MakeConfig("""["dr"]""", """{ "drops": [{ "id": "dr", "entries": [{ "reward": { "kind": "material", "id": "raid_core", "count": 1 }, "chanceBp": 10000 }] }] }""");
        var drops = OfDrops with { Of = stage => new StageTerms(stage.Id == "st_wyrm_1" ? "dr" : null, null) };
        var bare = Spec.Bosses.Select(boss => boss with { Levels = [.. boss.Levels.Select(level => level with { Full = [] })] }).ToArray();
        (Spec with { Bosses = bare }).Check(config, drops); // nobody calls it special
        var last = bare[1] with { Levels = [.. bare[1].Levels.SkipLast(1), bare[1].Levels[^1] with { Full = [new("raid_core", 1)] }] };
        Assert.Contains("drops raid_core", Assert.Throws<ArgumentException>(() => (Spec with { Bosses = [bare[0], last] }).Check(config, drops)).Message, StringComparison.Ordinal);
    }

    /// <summary>The room rolls the drops of the stage with every win. So a core there would come back again and again.</summary>
    [Theory]
    [InlineData("material", "dust", true)]
    [InlineData("currency", "gold", true)]
    [InlineData("material", "raid_core", false)]
    [InlineData("currency", "crystals", false)]
    [InlineData("unit", "u01", false)]
    public void DropsOfTheStage(string kind, string id, bool isFine)
    {
        var tables = $$"""
            { "drops": [
              { "id": "asked", "entries": [{ "reward": { "kind": "{{kind}}", "id": "{{id}}", "count": 1 }, "chanceBp": 4000 }, { "reward": { "kind": "nothing", "count": 0 }, "chanceBp": 6000 }] },
              { "id": "calm", "entries": [{ "reward": { "kind": "material", "id": "dust", "count": 1 }, "chanceBp": 10000 }] }
            ] }
            """;
        Try("asked", "calm");
        Try("calm", "asked");

        void Try(string own, string luck)
        {
            var config = MakeConfig($"""["{own}"]""", tables);
            Assert.Equal([own], config.Tables.StageTable.FindById("st_wyrm_1").Drops);
            var drops = OfDrops with { Of = stage => new StageTerms(stage.Id == "st_wyrm_1" ? luck : null, null) };
            if (isFine) Spec.Check(config, drops);
            else Assert.Contains($"drops {id}", Assert.Throws<ArgumentException>(() => Spec.Check(config, drops)).Message, StringComparison.Ordinal);
        }
    }

    private static void Bad(string why, RaidTerms terms) =>
        Assert.Contains(why, Assert.Throws<ArgumentException>(() => terms.Check(Content, OfDrops)).Message, StringComparison.Ordinal);

    private static RaidAnswer<RaidBegin> Begin(string raid, DateTimeOffset now) => Book.Begin(Guid.NewGuid(), raid, [new(Ann, true, null)], now);

    private static BattleSetup Setup() => SetupFromConfig.Make(Content, "st_wyrm_1",
        [.. Content.Tables.UnitTable.All.Take(4).Select((unit, i) => new PlayerUnit
        {
            UnitId = unit.Id,
            // Strong enough to live for a minute, weak enough that the boss does too.
            MaxHealth = unit.Stats90.Hp * 1_000L,
            Attack = unit.Stats90.Atk,
            Defense = unit.Stats90.Def,
            PlayerSlot = i,
        })]);
}
