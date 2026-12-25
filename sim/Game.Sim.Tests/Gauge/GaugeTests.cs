using System.Linq;
using Xunit;

namespace Game.Sim.Tests
{
    public class GaugeTests
    {
        private const int Second = SimInfo.TicksPerSecond;

        // ---- Categories

        [Theory]
        // The larger total gain wins, whoever comes first.
        [InlineData(GaugeCategory.A, 3_000, 10, GaugeCategory.A, 1_000, 20, 3_000)]
        [InlineData(GaugeCategory.A, 1_000, 20, GaugeCategory.A, 3_000, 10, 3_000)]
        [InlineData(GaugeCategory.A, 3_000, 10, GaugeCategory.A, 1_000, 40, 1_000)]
        // Equal: the later one.
        [InlineData(GaugeCategory.B, 2_000, 10, GaugeCategory.B, 1_000, 20, 1_000)]
        [InlineData(GaugeCategory.B, 1_000, 20, GaugeCategory.B, 2_000, 10, 2_000)]
        // Different ones add, and Independent always.
        [InlineData(GaugeCategory.A, 3_000, 10, GaugeCategory.B, 1_000, 20, 4_000)]
        [InlineData(GaugeCategory.Fire, 3_000, 10, GaugeCategory.Human, 1_000, 20, 4_000)]
        [InlineData(GaugeCategory.Independent, 3_000, 10, GaugeCategory.Independent, 3_000, 10, 6_000)]
        public void CategoryRules(GaugeCategory first, long amount1, int seconds1, GaugeCategory second, long amount2, int seconds2, long each)
        {
            BattleContext ctx = Start();
            Give(ctx, Generator(1, first, amount1, seconds1), source: 0);
            Give(ctx, Generator(1, second, amount2, seconds2), source: 1);
            Assert.Equal(each, Player(ctx).PerSecondMilli);
            Run(ctx, Second);
            Assert.Equal(each, Player(ctx).Milli);
        }

        [Fact]
        public void IndependentAddsEvenFromTheSameUnit()
        {
            BattleContext ctx = Start();
            EffectConfig effect = Generator(1, GaugeCategory.Independent, 1_000, 10);
            Give(ctx, effect);
            Give(ctx, effect);
            Assert.Equal(2_000, Player(ctx).PerSecondMilli);
        }

        [Fact]
        public void TheTotalIsWhatIsLeftNow()
        {
            BattleContext ctx = Start();
            Give(ctx, Generator(1, GaugeCategory.A, 3_000, 10), source: 0);
            Run(ctx, 6 * Second);
            // 12 left against 15.
            Give(ctx, Generator(2, GaugeCategory.A, 1_000, 15), source: 1);
            Assert.Equal(1_000, Player(ctx).PerSecondMilli);
        }

        [Fact]
        public void TheLoserTakesOverWhenTheWinnerEnds()
        {
            BattleContext ctx = Start();
            Give(ctx, Generator(1, GaugeCategory.A, 3_000, 10), source: 0);
            Give(ctx, Generator(2, GaugeCategory.A, 1_000, 15), source: 1);
            Give(ctx, Generator(3, GaugeCategory.A, 1_000, 3), source: 2);
            // The winner stays until its end, also while the other has more left.
            Run(ctx, (10 * Second) - 1);
            Assert.Equal((27_000, 3_000), (Player(ctx).Milli, Player(ctx).PerSecondMilli));
            Run(ctx, 1);
            Assert.Equal((30_000, 1_000), (Player(ctx).Milli, Player(ctx).PerSecondMilli));
            Run(ctx, 10 * Second);
            Assert.Equal((35_000, 0), (Player(ctx).Milli, Player(ctx).PerSecondMilli));
        }

        [Fact]
        public void TheBestOfThoseThatWaitTakesOver()
        {
            BattleContext ctx = Start();
            Give(ctx, Generator(1, GaugeCategory.A, 9_000, 2), source: 0);
            Give(ctx, Generator(2, GaugeCategory.A, 1_000, 8), source: 1);
            Give(ctx, Generator(3, GaugeCategory.A, 2_000, 8), source: 2);
            Give(ctx, Generator(4, GaugeCategory.A, 1_500, 8), source: 3);
            Run(ctx, 2 * Second);
            Assert.Equal(2_000, Player(ctx).PerSecondMilli);
        }

        // ---- Time

        [Fact]
        public void TenSecondsPayTenTimes()
        {
            BattleContext ctx = Start();
            Run(ctx, 17);
            Give(ctx, Generator(1, GaugeCategory.A, 1_000, 10));
            Run(ctx, 20 * Second);
            Assert.Equal(10_000, Player(ctx).Milli);
        }

        [Theory]
        [InlineData(1)]
        [InlineData(29)]
        [InlineData(30)]
        public void ARefreshedOneKeepsPaying(int every)
        {
            BattleContext ctx = Start();
            for (int tick = 0; tick < 10 * Second; tick++)
            {
                if (tick % every == 0) Give(ctx, Generator(1, GaugeCategory.A, 1_000, 5));
                Run(ctx, 1);
            }

            Assert.Equal(10_000, Player(ctx).Milli);
            Assert.Equal(1, Player(ctx).Generators.Count);
        }

        [Fact]
        public void ARefreshMovesTheEnd()
        {
            BattleContext ctx = Start();
            Give(ctx, Generator(1, GaugeCategory.A, 1_000, 5));
            Run(ctx, 3 * Second);
            Give(ctx, Generator(1, GaugeCategory.A, 1_000, 5));
            Assert.Empty(ctx.Events.All(BattleEventType.GeneratorStarted));
            Run(ctx, 20 * Second);
            Assert.Equal(8_000, Player(ctx).Milli);
        }

        [Fact]
        public void ARefreshedLoserCanWin()
        {
            BattleContext ctx = Start();
            Give(ctx, Generator(1, GaugeCategory.A, 1_000, 10), source: 0);
            Give(ctx, Generator(2, GaugeCategory.A, 2_000, 6), source: 1);
            Run(ctx, 2 * Second);
            Assert.Equal(2_000, Player(ctx).PerSecondMilli);
            Give(ctx, Generator(1, GaugeCategory.A, 1_000, 10), source: 0);
            Assert.Equal(1_000, Player(ctx).PerSecondMilli);
        }

        [Fact]
        public void ARefreshedWinnerStaysTheWinner()
        {
            BattleContext ctx = Start();
            Give(ctx, Generator(1, GaugeCategory.A, 3_000, 5), source: 0);
            Give(ctx, Generator(2, GaugeCategory.A, 1_000, 14), source: 1);
            Run(ctx, 2 * Second);
            Give(ctx, Generator(3, GaugeCategory.B, 1_000, 5), source: 0);
            Give(ctx, Generator(1, GaugeCategory.A, 3_000, 5), source: 0);
            Assert.Equal(4_000, Player(ctx).PerSecondMilli);
            Run(ctx, 5 * Second);
            Assert.Equal(1_000, Player(ctx).PerSecondMilli);
        }

        // ---- Nothing for free, limits

        [Fact]
        public void NoFreeGauge()
        {
            UnitConfig enemy = Kit.Boss with { Actions = new[] { Kit.Action(ActionSlot.Basic), Kit.Action(ActionSlot.Skill) } };
            BattleSetup setup = Kit.Setup(new[] { Kit.Unit with { MaxHealth = 1_000_000 } }, enemy);
            Battle battle = Battle.Create(Kit.Config, setup, 1, Kit.Fakes(gauge: new GaugeModule()));
            int hits = 0;
            for (int tick = 0; tick < 60 * Second; tick++)
            {
                battle.Step();
                hits += battle.Events.All(BattleEventType.Hit).Length;
            }

            Assert.True(hits > 10);
            Assert.All(battle.State.Units, unit => Assert.Equal(0, unit.Gauge.Milli));
        }

        [Theory]
        [InlineData(UnitTier.Base, 100_000)]
        [InlineData(UnitTier.Awakened, 200_000)]
        [InlineData(UnitTier.Ascended, 300_000)]
        public void Caps(UnitTier tier, long most)
        {
            BattleContext ctx = Start(Kit.Unit with { Tier = tier });
            UnitState unit = ctx.State.Units[0];
            Assert.Equal(most, unit.Gauge.MaxMilli);
            ctx.Modules.Gauge.Gain(ctx, unit, unit, most - 1_000);
            ctx.Modules.Gauge.Gain(ctx, unit, unit, 5_000);
            Assert.Equal(new[] { (most - 1_000, most - 1_000), (1_000, most) }, ctx.Events.All(BattleEventType.GaugeChanged).Select(e => (e.Amount, e.Extra)));

            unit.Gauge.Milli = most - 500;
            Give(ctx, Generator(1, GaugeCategory.A, 1_000, 5));
            Run(ctx, 3 * Second);
            Assert.Equal(most, unit.Gauge.Milli);

            unit.Gauge.Milli = most - 500;
            ctx.NextTick();
            ctx.LandedHits.Add(new LandedHit(0, 1, 1, 5 * 66_000, false));
            ctx.Modules.Gauge.DropEther(ctx);
            Assert.Equal(most, unit.Gauge.Milli);
        }

        [Fact]
        public void SpendingTakesAllOrNothing()
        {
            BattleContext ctx = Start();
            UnitState unit = ctx.State.Units[0];
            unit.Gauge.Milli = 100_000;
            Assert.False(ctx.Modules.Gauge.TrySpend(ctx, unit, 100_001));
            Assert.True(ctx.Modules.Gauge.TrySpend(ctx, unit, 0));
            Assert.Empty(ctx.Events.All());
            Assert.True(ctx.Modules.Gauge.TrySpend(ctx, unit, 60_000));
            BattleEvent spent = Assert.Single(ctx.Events.All(BattleEventType.GaugeChanged));
            Assert.Equal((-60_000, 40_000), (spent.Amount, spent.Extra));
        }

        [Fact]
        public void GaugeGainUpCountsForEverySource()
        {
            BattleContext ctx = Start();
            UnitState unit = ctx.State.Units[0];
            unit.Stats[StatKind.GaugeGainUp] = 5_000;
            Give(ctx, Generator(1, GaugeCategory.A, 1_000, 1));
            Assert.Equal(1_500, unit.Gauge.PerSecondMilli);
            Run(ctx, Second);
            Assert.Equal(1_500, unit.Gauge.Milli);
            ctx.Modules.Gauge.Gain(ctx, unit, unit, 10_000);
            Assert.Equal(16_500, unit.Gauge.Milli);
            ctx.LandedHits.Add(new LandedHit(0, 1, 1, 66_000, false));
            ctx.Modules.Gauge.DropEther(ctx);
            Assert.Equal(31_500, unit.Gauge.Milli);
        }

        // ---- State of the unit

        [Fact]
        public void ConditionsFollowState()
        {
            BattleContext ctx = Start();
            UnitState unit = ctx.State.Units[0];
            Give(ctx, Generator(1, GaugeCategory.Hp50, 1_000, 60));
            Give(ctx, Generator(2, GaugeCategory.NoAilment, 3_000, 60));

            long GainOfASecond(long health, bool poisoned)
            {
                unit.Health = health;
                unit.Status.Set(StatusKind.Poison, poisoned);
                long before = unit.Gauge.Milli;
                Run(ctx, Second);
                Assert.Equal(unit.Gauge.Milli - before, unit.Gauge.PerSecondMilli);
                return unit.Gauge.Milli - before;
            }

            Assert.Equal(4_000, GainOfASecond(1_000, false));
            Assert.Equal(4_000, GainOfASecond(500, false));
            Assert.Equal(3_000, GainOfASecond(499, false));
            Assert.Equal(0, GainOfASecond(499, true));
            Assert.Equal(1_000, GainOfASecond(500, true));
            Assert.Equal(4_000, GainOfASecond(501, false));
        }

        [Fact]
        public void OnlyWhatLastsForeverSurvivesAFall()
        {
            BattleContext ctx = Start();
            UnitState unit = ctx.State.Units[0];
            EffectConfig passive = Generator(1, GaugeCategory.A, 1_000, 0) with { DurationTicks = SimInfo.Forever };
            EffectConfig other = passive with { Id = 2, Amount = 2_000 };
            Give(ctx, passive, source: 0);
            Give(ctx, other, source: 1);
            Give(ctx, Generator(3, GaugeCategory.B, 4_000, 60));
            Assert.Equal(6_000, unit.Gauge.PerSecondMilli);

            unit.Health = 0;
            unit.Alive = false;
            ctx.Modules.OnDeath(ctx, unit);
            Assert.Equal(0, unit.Gauge.PerSecondMilli);
            Assert.Equal((int)GaugeCategory.B, Assert.Single(ctx.Events.All(BattleEventType.GeneratorEnded)).Kind);
            Run(ctx, 5 * Second);
            Assert.Equal(0, unit.Gauge.Milli);

            unit.Health = 1_000;
            unit.Alive = true;
            ctx.Modules.OnRevive(ctx, unit);
            Assert.Equal(2_000, unit.Gauge.PerSecondMilli);
            Run(ctx, Second);
            Assert.Equal(2_000, unit.Gauge.Milli);
        }

        [Fact]
        public void EachStartHasOneEnd()
        {
            BattleContext ctx = Start();
            Give(ctx, Generator(1, GaugeCategory.A, 1_500, 1), source: 1);
            BattleEvent started = Assert.Single(ctx.Events.All(BattleEventType.GeneratorStarted));
            Run(ctx, Second);
            BattleEvent ended = Assert.Single(ctx.Events.All(BattleEventType.GeneratorEnded));
            foreach (BattleEvent item in new[] { started, ended })
                Assert.Equal((1, 0, (int)GaugeCategory.A, 1_500), (item.Source, item.Target, item.Kind, item.Amount));
            BattleEvent paid = Assert.Single(ctx.Events.All(BattleEventType.GaugeChanged));
            Assert.Equal((1, 0, 1_500, 1_500), (paid.Source, paid.Target, paid.Amount, paid.Extra));
            Run(ctx, Second);
            Assert.Empty(ctx.Events.All());
        }

        private static BattleContext Start(UnitConfig? player = null)
        {
            UnitConfig[] players = player == null ? new[] { Kit.Unit, Kit.Unit, Kit.Unit, Kit.Unit } : new[] { player };
            // An ally at 0 health cannot be chosen, so orbs in these tests have one place to go.
            BattleContext ctx = Kit.Context(Kit.Fakes(gauge: new GaugeModule()), Kit.Setup(players, Kit.Boss));
            for (int i = 1; i < players.Length; i++) ctx.State.Units[i].Health = 0;
            return ctx;
        }

        private static GaugeState Player(BattleContext ctx) => ctx.State.Units[0].Gauge;

        private static EffectConfig Generator(int id, GaugeCategory category, long amount, int seconds) => new EffectConfig
        {
            Id = id,
            Kind = EffectKind.GaugePerSecond,
            GaugeCategory = category,
            Amount = amount,
            DurationTicks = seconds * Second,
        };

        private static void Give(BattleContext ctx, EffectConfig effect, int source = 0) =>
            ctx.Modules.Gauge.AddGenerator(ctx, ctx.State.Units[source], ctx.State.Units[0], effect);

        private static void Run(BattleContext ctx, int ticks)
        {
            for (int i = 0; i < ticks; i++)
            {
                ctx.NextTick();
                ctx.Modules.Gauge.GainPerSecond(ctx);
            }
        }
    }
}
