using System;
using System.Linq;
using Xunit;

namespace Game.Sim.Tests
{
    public class BreakTests
    {
        private static readonly UnitConfig Idle = Kit.Unit;

        /// <summary>Strikes once for 1,000 break damage, the whole bar of Kit.Boss, and then never again.</summary>
        private static readonly UnitConfig Breaker = Idle with { Actions = new[] { Strike(1_000, SimInfo.Forever) } };

        /// <summary>Strikes in every tick, without break damage.</summary>
        private static readonly UnitConfig Fighter = Idle with { Actions = new[] { Strike(0, 0) with { DurationTicks = 0 } } };

        private static ActionConfig Strike(int breakDamage, int cooldown) => Kit.Action(ActionSlot.Basic) with
        {
            CooldownTicks = cooldown,
            Hits = new[] { new HitConfig { RateBp = SimInfo.FullBp, BreakDamage = breakDamage } },
        };

        private static (BattleContext Ctx, UnitState Boss) Start(BreakSpec? spec = null)
        {
            BattleContext ctx = Kit.Context(
                Kit.Fakes(breaks: new BreakModule()), Kit.Setup(new[] { Idle }, Kit.Boss with { Break = spec ?? Kit.Boss.Break }));
            return (ctx, ctx.State.Units[1]);
        }

        private static void Hit(BattleContext ctx, long amount) =>
            ctx.Modules.Break.AddBreakDamage(ctx, ctx.State.Units[0], ctx.State.Units[1], amount);

        [Fact]
        public void BrokenTenSeconds()
        {
            UnitConfig boss = Kit.Boss with { MaxHealth = 1_000_000_000, Actions = new[] { Strike(0, 0) with { DurationTicks = 0 } } };
            // The real damage module says on each hit whether it counted the bonus for a Broken target.
            BattleModules modules = Kit.Fakes(breaks: new BreakModule(), damage: new DamageModule());
            Battle battle = Battle.Create(Kit.Config, Kit.Setup(new[] { Fighter with { MaxHealth = 1_000_000 }, Breaker }, boss), 1, modules);
            UnitState state = battle.State.Units[2];

            battle.Step();
            Assert.True(state.Break.IsBroken);
            Assert.Equal(0, state.Break.Bar);
            Assert.Equal(300, Assert.Single(battle.Events.All(BattleEventType.Broken)).Amount);

            for (int tick = 2; tick <= 301; tick++)
            {
                battle.Step();
                Assert.DoesNotContain(battle.Events.All(BattleEventType.ActionStarted), e => e.Source == state.Index);
                Assert.Contains(
                    battle.Events.All(BattleEventType.Hit), e => e.Source == 0 && (e.Flags & HitFlags.TargetBroken) != 0);
                Assert.Equal(tick < 301, state.Break.IsBroken);
                Assert.Equal(tick < 301 ? 0 : 1_000, state.Break.Bar);
                Assert.Equal(tick < 301 ? 0 : 1, battle.Events.All(BattleEventType.BreakRecovered).Length);
            }

            // It acts again at once, and the bonus is gone.
            battle.Step();
            Assert.Contains(battle.Events.All(BattleEventType.ActionStarted), e => e.Source == state.Index);
            Assert.DoesNotContain(battle.Events.All(BattleEventType.Hit), e => (e.Flags & HitFlags.TargetBroken) != 0);
        }

        [Fact]
        public void TwoInOneTick()
        {
            Battle battle = Battle.Create(
                Kit.Config, Kit.Setup(new[] { Breaker, Breaker }, Kit.Boss), 1, Kit.Fakes(breaks: new BreakModule()));
            battle.Step();
            Assert.Equal(2, battle.Events.All(BattleEventType.Hit).Length);
            BattleEvent broken = Assert.Single(battle.Events.All(BattleEventType.Broken));
            Assert.Equal((0, 2), (broken.Source, broken.Target));
            Assert.Single(battle.Events.All(BattleEventType.BreakDamaged));
            Assert.Equal(301, battle.State.Units[2].Break.BrokenUntil);
        }

        [Fact]
        public void BrokenIsNotMadeLonger()
        {
            (BattleContext ctx, UnitState boss) = Start();
            ctx.NextTick();
            Hit(ctx, 1_000);
            int until = boss.Break.BrokenUntil;
            Assert.Equal(301, until);
            ctx.NextTick();
            Hit(ctx, 1_000);
            Assert.Equal(until, boss.Break.BrokenUntil);
            Assert.Empty(ctx.Events.All());
        }

        [Fact]
        public void TakesFromTheBarWithTheBonus()
        {
            (BattleContext ctx, UnitState boss) = Start();
            ctx.NextTick();
            ctx.State.Units[0].Stats[StatKind.BreakDamageUp] = 2_500;
            Hit(ctx, 400);
            Assert.Equal(500, boss.Break.Bar);
            Assert.False(boss.Break.IsBroken);
            BattleEvent first = Assert.Single(ctx.Events.All());
            Assert.Equal((BattleEventType.BreakDamaged, 500L, 500L), (first.Type, first.Amount, first.Extra));

            // Never below 0, and the event says what was really taken.
            Hit(ctx, 1_000);
            Assert.Equal(0, boss.Break.Bar);
            Assert.Equal((500L, 0L), (ctx.Events[1].Amount, ctx.Events[1].Extra));
        }

        [Fact]
        public void TargetTakesMore()
        {
            (BattleContext ctx, UnitState boss) = Start();
            ctx.NextTick();
            boss.Stats[StatKind.BreakDamageTakenUp] = 2_000;
            Hit(ctx, 101);
            Assert.Equal(1_000 - 121, boss.Break.Bar);
            // Times the bonus of the attacker, rounded down after each: 101, 126, 151.
            ctx.State.Units[0].Stats[StatKind.BreakDamageUp] = 2_500;
            Hit(ctx, 101);
            Assert.Equal(1_000 - 121 - 151, boss.Break.Bar);
            // What the attacker himself takes more of does not count.
            boss.Stats[StatKind.BreakDamageTakenUp] = 0;
            ctx.State.Units[0].Stats[StatKind.BreakDamageTakenUp] = 9_000;
            Hit(ctx, 100);
            Assert.Equal(1_000 - 121 - 151 - 125, boss.Break.Bar);
        }

        /// <summary>The most that the schemas let through, a thousand times on both.</summary>
        [Fact]
        public void TheLargestNumbersFit()
        {
            (BattleContext ctx, UnitState boss) = Start();
            ctx.State.Units[0].Stats[StatKind.BreakDamageUp] = boss.Stats[StatKind.BreakDamageTakenUp] = 1_000L * 100_000;
            Hit(ctx, 100_000);
            Assert.True(boss.Break.IsBroken);
        }

        /// <summary>The hash says how much, not only that there is something.</summary>
        [Fact]
        public void TheHashKnowsHowMuchMoreATargetTakes()
        {
            ulong[] hashes = new[] { 0, 1_000, 2_000 }.Select(bp =>
            {
                var sheet = new StatSheet(new[] { new StatValue(StatKind.BreakDamageTakenUp, bp) });
                var hash = new StateHasher();
                sheet.AddTo(ref hash);
                return hash.Value;
            }).ToArray();
            Assert.Equal(3, hashes.Distinct().Count());
        }

        /// <summary>T-176: which bonus it is, for the first ones and for those that came later, and that a bar was cut already.</summary>
        [Fact]
        public void TheHashKnowsWhichBonusAndWhichCut()
        {
            ulong none = Of(new StatSheet(Array.Empty<StatValue>()));
            ulong[] sheets = new[] { StatKind.AttackUp, StatKind.DefenseUp, StatKind.BreakDamageUp, StatKind.BreakDamageTakenUp, StatKind.HealingUp, StatKind.ItemSpeedUp, StatKind.HealItemSpeedUp }
                .Select(kind => Of(new StatSheet(new[] { new StatValue(kind, 1_000) }))).Append(none).ToArray();
            Assert.Equal(sheets.Length, sheets.Distinct().Count());
            // One that came later stands there with its number, or another one with the same value would look like it.
            var written = new StateHasher();
            for (var kind = StatKind.AttackUp; kind <= StatKind.MoveSpeedUp; kind++) written.Add(0L);
            written.Add((int)StatKind.BreakDamageTakenUp);
            written.Add(1_000L);
            Assert.Equal(written.Value, Of(new StatSheet(new[] { new StatValue(StatKind.BreakDamageTakenUp, 1_000) })));
            Assert.NotEqual(Of(new BreakState { Bar = 800, BarMax = 1_000 }), Of(new BreakState { Bar = 800, BarMax = 1_000, WasCut = true }));
            // The first use of T-129 and the part of a tick of T-132 are both numbers of a slot.
            var used = new ActionState();
            used.SetFirstUse(ActionSlot.Basic, inStance: true, 5);
            var ahead = new ActionState();
            ahead.SetReadyAt(ActionSlot.Basic, ahead.ReadyAt(ActionSlot.Basic), 5);
            Assert.NotEqual(Of(used), Of(ahead));

            static ulong Of(IHashed part)
            {
                var hash = new StateHasher();
                part.AddTo(ref hash);
                return hash.Value;
            }
        }

        private static UnitConfig Cutter(long shareBp) => Idle with
        {
            Passives = new[] { new EffectConfig { Id = 9, Kind = EffectKind.BreakBarCut, Target = EffectTarget.AllEnemies, RateBp = shareBp, DurationTicks = SimInfo.Forever } },
        };

        [Fact]
        public void ShareAtArrival()
        {
            // Two bosses in two waves, two units that bring it, one of them more: the first in the team counts, once for each boss.
            UnitConfig boss = Kit.Boss with { Break = new BreakSpec { BarMax = 1_001 } }, mob = Kit.Boss with { Break = new BreakSpec() };
            BattleSetup setup = Kit.Setup(new[] { Cutter(2_000), Cutter(3_000), Breaker }, boss, mob) with { Waves = new[] { Kit.Wave(boss, mob), Kit.Wave(boss) } };
            Battle battle = Battle.Create(Kit.Config, setup, 1, Kit.Fakes(breaks: new BreakModule()));
            UnitState first = battle.State.Units[3], second = battle.State.Units[5];
            Assert.Equal((801L, 1_001L), (first.Break.Bar, first.Break.BarMax));
            Assert.Equal((0L, false), (battle.State.Units[4].Break.Bar, battle.State.Units[4].Break.IsBroken));
            BattleEvent cut = Assert.Single(battle.Events.All(BattleEventType.BreakDamaged));
            Assert.Equal((0, 3, 200L, 801L), (cut.Source, cut.Target, cut.Amount, cut.Extra));
            Assert.Equal(1_001, second.Break.Bar);

            // The blow of 1,000 breaks it now, and it comes back whole: that is not an arrival.
            battle.Step();
            Assert.True(first.Break.IsBroken);
            while (first.Break.IsBroken) battle.Step();
            Assert.Equal(1_001, first.Break.Bar);

            // The next wave.
            first.Health = battle.State.Units[4].Health = 0;
            battle.Step();
            Assert.Equal((1, 801L), (battle.State.Wave, second.Break.Bar));
        }

        [Theory]
        [InlineData(9_999)]
        [InlineData(10_000)]
        [InlineData(50_000)]
        public void ACutNeverEmptiesTheBar(long shareBp)
        {
            Battle battle = Battle.Create(Kit.Config, Kit.Setup(new[] { Cutter(shareBp) }, Kit.Boss), 1, Kit.Fakes(breaks: new BreakModule()));
            Assert.Equal((1L, false), (battle.State.Units[1].Break.Bar, battle.State.Units[1].Break.IsBroken));
        }

        /// <summary>A boss that falls and stands up is the same boss.</summary>
        [Fact]
        public void ACutIsOnceInAFight()
        {
            (BattleContext ctx, UnitState boss) = Start();
            ctx.Modules.Break.CutBar(ctx, ctx.State.Units[0], boss, 2_000);
            Assert.Equal(800, boss.Break.Bar);
            ctx.Modules.OnDeath(ctx, boss);
            ctx.Modules.OnRevive(ctx, boss);
            ctx.Modules.Break.CutBar(ctx, ctx.State.Units[0], boss, 2_000);
            Assert.Equal(1_000, boss.Break.Bar);
        }

        [Fact]
        public void NothingWithoutABarOrWithoutHealth()
        {
            (BattleContext ctx, UnitState boss) = Start(new BreakSpec());
            Hit(ctx, 1_000);
            Assert.False(boss.Break.IsBroken);

            (ctx, boss) = Start();
            boss.Health = 0;
            Hit(ctx, 1_000);
            Assert.False(boss.Break.IsBroken);
            Assert.Empty(ctx.Events.All());
        }

        [Fact]
        public void Immunity()
        {
            (BattleContext ctx, UnitState boss) = Start(new BreakSpec { BarMax = 1_000, DamageOnlyWhileBroken = true });
            IBreak module = ctx.Modules.Break;
            DamageType?[] kinds = { DamageType.Physical, DamageType.Magic, null };
            Assert.All(kinds, kind => Assert.False(module.AllowsDamage(ctx, boss, kind)));
            Hit(ctx, 1_000);
            Assert.All(kinds, kind => Assert.True(module.AllowsDamage(ctx, boss, kind)));

            // Broken or not, only its own kind. Damage over time is of no kind.
            (ctx, boss) = Start(new BreakSpec { BarMax = 1_000, DamageOnlyFrom = DamageType.Magic });
            Assert.Equal(new[] { false, true, false }, kinds.Select(kind => module.AllowsDamage(ctx, boss, kind)));
            Hit(ctx, 1_000);
            Assert.Equal(new[] { false, true, false }, kinds.Select(kind => module.AllowsDamage(ctx, boss, kind)));

            // Both locks at once: both must be open.
            (ctx, boss) = Start(new BreakSpec { BarMax = 1_000, DamageOnlyWhileBroken = true, DamageOnlyFrom = DamageType.Physical });
            Assert.All(kinds, kind => Assert.False(module.AllowsDamage(ctx, boss, kind)));
            Hit(ctx, 1_000);
            Assert.Equal(new[] { true, false, false }, kinds.Select(kind => module.AllowsDamage(ctx, boss, kind)));

            Assert.All(kinds, kind => Assert.True(module.AllowsDamage(ctx, ctx.State.Units[0], kind)));
        }

        [Fact]
        public void AnImmuneBossCanStillBeBroken()
        {
            UnitConfig boss = Kit.Boss with { Break = new BreakSpec { BarMax = 1_000, DamageOnlyWhileBroken = true } };
            UnitConfig striker = Idle with { Actions = new[] { Strike(1_000, 0) with { DurationTicks = 0 } } };
            Battle battle = Battle.Create(Kit.Config, Kit.Setup(new[] { striker }, boss), 1, Kit.Fakes(breaks: new BreakModule()));
            battle.Step();
            Assert.Equal(boss.MaxHealth, battle.State.Units[1].Health);
            Assert.True(battle.State.Units[1].Break.IsBroken);
            battle.Step();
            battle.Step();
            Assert.True(battle.State.Units[1].Health < boss.MaxHealth);
        }

        [Fact]
        public void NoRecoveryInTheTickOfTheFall()
        {
            (BattleContext ctx, UnitState boss) = Start();
            Hit(ctx, 1_000);
            while (ctx.Tick < boss.Break.BrokenUntil - 1)
            {
                ctx.NextTick();
                ctx.Modules.Break.AdvanceBreakTimers(ctx);
            }

            // The tick in which Broken would end. Step 6 takes the last health, step 10 lets it fall.
            Assert.True(boss.Break.IsBroken);
            ctx.NextTick();
            boss.Health = 0;
            ctx.Modules.Break.AdvanceBreakTimers(ctx);
            new DeathStep().ResolveDeaths(ctx);
            Assert.Equal(BattleEventType.UnitDied, Assert.Single(ctx.Events.All()).Type);
            Assert.False(boss.Break.IsBroken);
        }

        [Fact]
        public void AFallEndsBroken()
        {
            (BattleContext ctx, UnitState boss) = Start();
            Hit(ctx, 1_000);
            ctx.Modules.OnDeath(ctx, boss);
            Assert.False(boss.Break.IsBroken);
            ctx.Modules.OnRevive(ctx, boss);
            Assert.Equal(1_000, boss.Break.Bar);
        }
    }
}
