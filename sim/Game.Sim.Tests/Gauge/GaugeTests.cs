using System;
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

        [Theory]
        // Two units take turns in one category. The seconds go on, whoever counts.
        [InlineData(32, 15)]
        [InlineData(29, 14)]
        public void TakingTurnsNeitherLosesNorDoublesPay(int first, int second)
        {
            BattleContext ctx = Start();
            EffectConfig effect = Generator(1, GaugeCategory.A, 1_000, 15);
            Player(ctx).MaxMilli = 1_000_000;
            for (int tick = 1; tick <= 60 * Second; tick++)
            {
                ctx.NextTick();
                if (tick == 1 || (tick >= first && (tick - first) % Second == 0)) Give(ctx, effect, source: 0);
                if (tick == 14 || (tick >= second && (tick - second) % Second == 0)) Give(ctx, effect, source: 1);
                ctx.Modules.Gauge.GainPerSecond(ctx);
            }

            Assert.InRange(Player(ctx).Milli, 59_000, 60_000);
        }

        [Fact]
        public void WhoTakesOverPaysOnTheClockOfTheOneThatEnded()
        {
            BattleContext ctx = Start();
            Give(ctx, Generator(1, GaugeCategory.A, 3_000, 2), source: 0);
            Run(ctx, 1);
            Give(ctx, Generator(2, GaugeCategory.A, 1_000, 4), source: 1);
            // On its own clock it would pay one tick after the last pay of the winner.
            Run(ctx, (2 * Second) + Second - 2);
            Assert.Equal(6_000, Player(ctx).Milli);
            Run(ctx, 1);
            Assert.Equal(7_000, Player(ctx).Milli);
        }

        [Fact]
        public void APassiveThatLostToATimedOnePaysAgainAfterAFall()
        {
            BattleContext ctx = Start();
            UnitState unit = ctx.State.Units[0];
            Give(ctx, Generator(2, GaugeCategory.A, 5_000, 60), source: 1);
            Run(ctx, 10);
            Give(ctx, Forever(1, 500), source: 0);
            Assert.Equal(5_000, unit.Gauge.PerSecondMilli);

            Fall(ctx, unit);
            Run(ctx, 5);
            Revive(ctx, unit);
            Assert.Equal(500, unit.Gauge.PerSecondMilli);
            // Tick 30 on the clock of the one that ended, not tick 40.
            Run(ctx, 14);
            Assert.Equal(0, unit.Gauge.Milli);
            Run(ctx, 1);
            Assert.Equal(500, unit.Gauge.Milli);
            Run(ctx, Second);
            Assert.Equal(1_000, unit.Gauge.Milli);
        }

        [Theory]
        // Ruling R36: against one that lasts forever the gain per second decides.
        [InlineData(500, 5_000, 5_000)]
        [InlineData(5_000, 500, 5_000)]
        public void ForeverAgainstTimedGoesByTheRate(long forever, long timed, long each)
        {
            foreach (bool foreverFirst in new[] { true, false })
            {
                BattleContext ctx = Start();
                if (foreverFirst) Give(ctx, Forever(1, forever), source: 0);
                Give(ctx, Generator(2, GaugeCategory.A, timed, 10), source: 1);
                if (!foreverFirst) Give(ctx, Forever(1, forever), source: 0);
                Assert.Equal(each, Player(ctx).PerSecondMilli);
                Run(ctx, 10 * Second);
                Assert.Equal(10 * each, Player(ctx).Milli);
                Assert.Equal(forever, Player(ctx).PerSecondMilli);
            }
        }

        [Fact]
        public void WithEqualRatesTheLaterOfForeverAndTimedWins()
        {
            foreach (bool foreverLast in new[] { true, false })
            {
                BattleContext ctx = Start();
                if (!foreverLast) Give(ctx, Forever(1, 1_000), source: 0);
                Give(ctx, Generator(2, GaugeCategory.A, 1_000, 10), source: 1);
                if (foreverLast) Give(ctx, Forever(1, 1_000), source: 0);
                Assert.Equal(foreverLast ? 1 : 2, Winner(ctx));
            }
        }

        public static TheoryData<int[]> Orders => new TheoryData<int[]>
        {
            new[] { 1, 2, 3 }, new[] { 1, 3, 2 }, new[] { 2, 1, 3 }, new[] { 2, 3, 1 }, new[] { 3, 1, 2 }, new[] { 3, 2, 1 },
        };

        // By pairs these three go round in a circle: 1 beats 2 by total, 3 beats 1 by rate, 2 beats 3 by rate. What loses to the
        // one that lasts forever is out while that one runs, so 2 wins, and 3 comes after it.
        private static EffectConfig OfTheCircle(int id) => id switch
        {
            1 => Generator(1, GaugeCategory.A, 1_000, 60),
            2 => Generator(2, GaugeCategory.A, 3_000, 10),
            _ => Forever(3, 2_000),
        };

        [Theory]
        [MemberData(nameof(Orders))]
        public void TheOrderOfArrivalDoesNotMatter(int[] order)
        {
            BattleContext ctx = Start(Kit.Unit with { Tier = UnitTier.Ascended });
            foreach (int id in order) Give(ctx, OfTheCircle(id));
            for (int second = 1; second <= 60; second++)
            {
                Assert.Equal(second <= 10 ? 2 : 3, Winner(ctx));
                Run(ctx, Second);
            }

            Assert.Equal(130_000, Player(ctx).Milli);
        }

        [Theory]
        [MemberData(nameof(Orders))]
        public void TheOrderOfThoseThatWaitDoesNotMatter(int[] order)
        {
            BattleContext ctx = Start();
            Give(ctx, Generator(9, GaugeCategory.A, 900_000, 1));
            foreach (int id in order) Give(ctx, OfTheCircle(id));
            Assert.Equal(9, Winner(ctx));
            Run(ctx, Second);
            Assert.Equal(2, Winner(ctx));
        }

        [Fact]
        public void ARefreshedLoserMustAlsoBeatTheForeverOneThatWaits()
        {
            BattleContext ctx = Start();
            foreach (int id in new[] { 3, 1, 2 }) Give(ctx, OfTheCircle(id));
            Run(ctx, Second);
            Give(ctx, OfTheCircle(1));
            Assert.Equal(2, Winner(ctx));
        }

        [Fact]
        public void WithEqualTotalsTheOrderOfArrivalDecidesThePay()
        {
            // "The later one wins" and "the winner stays to its end" hold here, and so the pay is not the same in both orders.
            long PayOf(params int[] seconds)
            {
                BattleContext ctx = Start();
                foreach (int length in seconds) Give(ctx, Generator(length, GaugeCategory.A, 30_000 / length, length));
                Run(ctx, 40 * Second);
                return Player(ctx).Milli;
            }

            Assert.Equal(30_000, PayOf(10, 30));
            Assert.Equal(50_000, PayOf(30, 10));
        }

        [Fact]
        public void RandomMixesFollowAPlainModel()
        {
            for (int seed = 0; seed < 300; seed++)
            {
                var random = new Random(seed);
                EffectConfig[] given = Enumerable.Range(1, random.Next(3, 5))
                    .Select(id => Generator(id, GaugeCategory.A, random.Next(1, 7) * 500, random.Next(1, 30))).ToArray();
                int place = random.Next(given.Length);
                given[place] = Forever(given[place].Id, random.Next(1, 7) * 500);
                BattleContext ctx = Start(Kit.Unit with { Tier = UnitTier.Ascended });
                foreach (EffectConfig effect in given) Give(ctx, effect);

                EffectConfig? winner = null;
                long pay = 0;
                for (int second = 0; second < 35; second++)
                {
                    if (winner == null || winner.DurationTicks <= second * Second) winner = Named(given, place, second * Second);
                    Assert.True(winner.Id == Winner(ctx), $"seed {seed}, second {second}: {winner.Id}, not {Winner(ctx)}");
                    Run(ctx, Second);
                    pay += winner.Amount;
                    Assert.Equal(pay, Player(ctx).Milli);
                }
            }
        }

        /// <summary>Ruling R36 in plain words: the largest total of the timed ones that beat the forever one, else the forever one.</summary>
        private static EffectConfig Named(EffectConfig[] given, int place, int ticks) => given
            .Select((effect, i) => (effect, i))
            .Where(item => item.i != place && item.effect.DurationTicks > ticks)
            .Where(item => item.effect.Amount > given[place].Amount || (item.effect.Amount == given[place].Amount && item.i > place))
            .OrderByDescending(item => item.effect.Amount * (item.effect.DurationTicks - ticks)).ThenByDescending(item => item.i)
            .Select(item => item.effect).FirstOrDefault() ?? given[place];

        [Fact]
        public void TwoEffectsOfOneUnitAreNoRefresh()
        {
            BattleContext ctx = Start();
            Give(ctx, Generator(1, GaugeCategory.A, 1_000, 10));
            Give(ctx, Generator(2, GaugeCategory.A, 3_000, 5));
            Assert.Equal((2, 3_000), (Player(ctx).Generators.Count, Player(ctx).PerSecondMilli));
            Assert.Equal(2, ctx.Events.All(BattleEventType.GeneratorStarted).Length);
            Run(ctx, 5 * Second);
            Assert.Equal((1, 1_000), (Player(ctx).Generators.Count, Player(ctx).PerSecondMilli));
        }

        [Fact]
        public void EqualAtATakeoverTheLaterOneWins()
        {
            BattleContext ctx = Start();
            Give(ctx, Generator(1, GaugeCategory.A, 9_000, 2), source: 0);
            Give(ctx, Generator(2, GaugeCategory.A, 1_000, 8), source: 1);
            Give(ctx, Generator(3, GaugeCategory.A, 1_000, 8), source: 2);
            Run(ctx, 2 * Second);
            Assert.Equal(3, Winner(ctx));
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
            // Each tier with a number of its own, or one that is read for another would not be seen.
            BattleContext ctx = Start(Kit.Unit with { Tier = tier }, GaugeTestRules.Spec with { MaxAwakenedMilli = 200_000 });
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
        public void AFullGaugePaysForExactlyAllOfIt()
        {
            BattleContext ctx = Start();
            UnitState unit = ctx.State.Units[0];
            unit.Gauge.Milli = 100_000;
            Assert.True(ctx.Modules.Gauge.TrySpend(ctx, unit, 100_000));
            Assert.Equal(0, unit.Gauge.Milli);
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

            Fall(ctx, unit);
            Assert.Equal(0, unit.Gauge.PerSecondMilli);
            Assert.Equal((int)GaugeCategory.B, Assert.Single(ctx.Events.All(BattleEventType.GeneratorEnded)).Kind);
            Run(ctx, 5 * Second);
            Assert.Equal(0, unit.Gauge.Milli);

            Revive(ctx, unit);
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

        private static BattleContext Start(UnitConfig? player = null, GaugeRules? rules = null)
        {
            UnitConfig[] players = player == null ? new[] { Kit.Unit, Kit.Unit, Kit.Unit, Kit.Unit } : new[] { player };
            // An ally at 0 health cannot be chosen, so orbs in these tests have one place to go.
            BattleContext ctx = Kit.Context(Kit.Fakes(gauge: new GaugeModule()), Kit.Setup(players, Kit.Boss), config: Kit.Config with { Gauge = rules ?? GaugeTestRules.Spec });
            for (int i = 1; i < players.Length; i++) ctx.State.Units[i].Health = 0;
            return ctx;
        }

        private static GaugeState Player(BattleContext ctx) => ctx.State.Units[0].Gauge;

        private static int Winner(BattleContext ctx) =>
            Enumerable.Range(0, Player(ctx).Generators.Count).Select(i => Player(ctx).Generators[i]).Single(item => item.Counts).Effect.Id;

        private static void Fall(BattleContext ctx, UnitState unit)
        {
            unit.Health = 0;
            unit.Alive = false;
            ctx.Modules.OnDeath(ctx, unit);
        }

        private static void Revive(BattleContext ctx, UnitState unit)
        {
            unit.Health = 1_000;
            unit.Alive = true;
            ctx.Modules.OnRevive(ctx, unit);
        }

        private static EffectConfig Forever(int id, long amount) =>
            Generator(id, GaugeCategory.A, amount, 0) with { DurationTicks = SimInfo.Forever };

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
