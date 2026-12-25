using System.Linq;
using Xunit;

namespace Game.Sim.Tests
{
    public class EtherTests
    {
        private const long Orb = 66_000;
        private const int BossIndex = 4;

        [Theory]
        [InlineData(new[] { Orb - 1 }, 0)]
        [InlineData(new[] { Orb }, 1)]
        [InlineData(new[] { (2 * Orb) - 1 }, 1)]
        [InlineData(new[] { Orb / 2, Orb / 2 }, 1)]
        [InlineData(new[] { 5 * Orb }, 5)]
        [InlineData(new[] { 40 * Orb }, 5)]
        [InlineData(new[] { 3 * Orb, 3 * Orb, 3 * Orb }, 5)]
        public void OrbRules(long[] hits, int orbs)
        {
            BattleContext ctx = Start();
            foreach (long power in hits) Land(ctx, power);
            ctx.Modules.Gauge.DropEther(ctx);
            BattleEvent[] dropped = ctx.Events.All(BattleEventType.EtherDropped);
            Assert.Equal(orbs, dropped.Length);
            Assert.All(dropped, e => Assert.Equal((BossIndex, 10_000L, 7), (e.Source, e.Amount, e.ActionSerial)));
            Assert.Equal(orbs * 10_000L, ctx.State.Units.Sum(unit => unit.Gauge.Milli));
        }

        [Fact]
        public void TheLimitHoldsOverAllTicksOfOneActionOnly()
        {
            BattleContext ctx = Start();
            Assert.Equal(3, Drop(ctx, 3 * Orb, serial: 7));
            Assert.Equal(2, Drop(ctx, 3 * Orb, serial: 7));
            Assert.Equal(0, Drop(ctx, 3 * Orb, serial: 7));
            // Nothing above the limit is left for the next action.
            Assert.Equal(0, Drop(ctx, Orb - 1, serial: 8));
        }

        [Fact]
        public void SmallHitsAddUpFromOneActionToTheNext()
        {
            BattleContext ctx = Start();
            Assert.Equal(new[] { 0, 0, 0, 0, 0, 0, 1 }, Enumerable.Range(1, 7).Select(serial => Drop(ctx, SimInfo.FullBp, serial)));
            // Each unit counts for itself.
            Assert.Equal(0, Drop(ctx, Orb - 1, serial: 20, source: 1));
            Assert.Equal(0, Drop(ctx, Orb - 1, serial: 21, source: 2));
        }

        [Fact]
        public void OnlyTheEtherStreamPicksALivingAlly()
        {
            BattleContext ctx = Start();
            ctx.State.Units[1].Health = 0;
            ctx.State.Units[2].Alive = false;
            var before = new RngStreams(1);
            var got = new int[5];
            for (int serial = 1; serial <= 400; serial++)
            {
                Drop(ctx, Orb, serial);
                got[Assert.Single(ctx.Events.All(BattleEventType.EtherDropped)).Target]++;
            }

            Assert.Equal((0, 0, 0), (got[1], got[2], got[BossIndex]));
            Assert.InRange(got[0], 150, 250);
            Assert.Equal((before.Crit, before.Status, before.Enemy), (ctx.Rng.Crit, ctx.Rng.Status, ctx.Rng.Enemy));
            Assert.NotEqual(before.Ether, ctx.Rng.Ether);
        }

        [Fact]
        public void WithNobodyLeftNothingDrops()
        {
            BattleContext ctx = Start();
            foreach (UnitState unit in ctx.State.Units.Take(4)) unit.Health = 0;
            Assert.Equal(0, Drop(ctx, Orb, serial: 1));
        }

        [Theory]
        [InlineData(false, 0)]
        [InlineData(true, 2)]
        public void BrokenSwitch(bool drops, int orbs)
        {
            BattleContext ctx = Start(GaugeTestRules.Spec with { BrokenTargetsDrop = drops });
            Assert.Equal(orbs, Drop(ctx, 2 * Orb, serial: 1, broken: true));
            // What a Broken one took does not count for later either.
            Assert.Equal(1, Drop(ctx, Orb, serial: 2));
        }

        [Fact]
        public void WithoutRulesNothingDrops() => Assert.Equal(0, Drop(Start(new GaugeRules()), 9 * Orb, serial: 1));

        private static BattleContext Start(GaugeRules? rules = null) => Kit.Context(
            Kit.Fakes(gauge: new GaugeModule()), config: Kit.Config with { Gauge = rules ?? GaugeTestRules.Spec });

        private static void Land(BattleContext ctx, long power, int serial = 7, int source = 0, bool broken = false) =>
            ctx.LandedHits.Add(new LandedHit(source, BossIndex, serial, power, broken));

        /// <summary>One hit in a tick of its own. How many orbs?</summary>
        private static int Drop(BattleContext ctx, long power, int serial, int source = 0, bool broken = false)
        {
            ctx.NextTick();
            Land(ctx, power, serial, source, broken);
            ctx.Modules.Gauge.DropEther(ctx);
            return ctx.Events.All(BattleEventType.EtherDropped).Length;
        }
    }
}
