using System.Linq;
using Xunit;
using static Game.Sim.Tests.StatusKit;

namespace Game.Sim.Tests
{
    public class BarrierTests
    {
        private static readonly EffectConfig Cover = new EffectConfig { Id = 90, Kind = EffectKind.Cover, DurationTicks = 10 * Second };

        [Fact]
        public void AbsorbAndCover()
        {
            var kit = new StatusKit();
            kit.Give(Barrier(300));
            Assert.Equal(0, kit.Status.AbsorbWithBarrier(kit.Ctx, kit[0], 200));
            Assert.Equal(100, kit[0].Status.Barrier);
            Assert.Equal(150, kit.Status.AbsorbWithBarrier(kit.Ctx, kit[0], 250));
            Assert.Equal(400, kit.Status.AbsorbWithBarrier(kit.Ctx, kit[0], 400));
            Assert.Equal(new[] { (200L, 100L), (100L, 0L) }, kit.All(BattleEventType.BarrierAbsorbed).Select(e => (e.Amount, e.Extra)));
            kit.Run(1);
            Assert.Equal((300L, 300L), Assert.Single(kit.All(BattleEventType.BarrierEnded).Select(e => (e.Amount, e.Extra))));

            kit.Give(Cover, target: 0, source: 2);
            Assert.Same(kit[2], kit.Status.RedirectHit(kit.Ctx, kit[0]));
            Assert.Same(kit[1], kit.Status.RedirectHit(kit.Ctx, kit[1]));
            kit.Run(10 * Second);
            Assert.Same(kit[0], kit.Status.RedirectHit(kit.Ctx, kit[0]));
            Assert.Single(kit.All(BattleEventType.CoverEnded));
        }

        [Fact]
        public void AHitGoesToTheDefenderAndHisBarrier()
        {
            var kit = new StatusKit();
            kit.Give(Cover, target: 0, source: 2);
            kit.Give(Barrier(60), target: 2);
            kit.Ctx.PendingHits.Add(new PendingHit(Boss, 0, Kit.Action(ActionSlot.Skill), 0, 1));
            new ResolveStep().ResolveHits(kit.Ctx); // 100 damage
            Assert.Equal((1_000L, 960L), (kit[0].Health, kit[2].Health));
        }

        [Fact]
        public void SeveralBarriersAddAndTheOldestGoesFirst()
        {
            var kit = new StatusKit();
            kit.Give(Barrier(100, seconds: 10, group: 1));
            kit.Give(Barrier(100, seconds: 1, group: 2));
            Assert.Equal(200, kit[0].Status.Barrier);
            Assert.Equal(0, kit.Status.AbsorbWithBarrier(kit.Ctx, kit[0], 150));
            kit.Run(Second);
            Assert.Equal(0, kit[0].Status.Barrier);
            Assert.Equal(2, kit.All(BattleEventType.BarrierEnded).Length);
            // The same group: the newest replaces, it does not add.
            kit.Give(Barrier(100));
            kit.Give(Barrier(40));
            Assert.Equal(40, kit[0].Status.Barrier);
        }

        [Fact]
        public void ShareOfTheCastersHealthIsFixedWhenCast()
        {
            var kit = new StatusKit();
            kit[1].MaxHealth = 5_000;
            kit.Give(Barrier(0) with { Basis = AmountBasis.SourceMaxHealth, RateBp = 2_000 });
            kit[1].MaxHealth = 10;
            Assert.Equal(1_000, kit[0].Status.Barrier);
        }

        [Fact]
        public void DamageOverTimeMeetsTheBarrier()
        {
            var kit = new StatusKit();
            kit.Give(Ailment(StatusKind.Poison));
            kit.Give(Barrier(15));
            kit.Run(2 * Second);
            Assert.Equal(995, kit[0].Health);
            Assert.Equal(new[] { 0L, 5L }, kit.All(BattleEventType.DamageOverTime).Select(e => e.Amount));
        }

        [Fact]
        public void CoverNeedsAStandingDefender()
        {
            var kit = new StatusKit();
            kit.Give(Cover, target: 0, source: 1);
            kit.Give(Forever(Cover), target: 0, source: 2);
            kit.Give(Cover, target: 0, source: 3);
            Assert.Same(kit[3], kit.Status.RedirectHit(kit.Ctx, kit[0]));
            kit[3].Health = 0;
            Assert.Same(kit[2], kit.Status.RedirectHit(kit.Ctx, kit[0]));
            kit[2].Health = 0;
            kit.Run(1);
            Assert.Same(kit[1], kit.Status.RedirectHit(kit.Ctx, kit[0]));
            Assert.Equal(3, Assert.Single(kit.All(BattleEventType.CoverEnded)).Source);
            // Back again: the cover for a time is gone, the one for ever is not.
            kit[2].ReviveHealth = kit[3].ReviveHealth = 10;
            kit.Run(1);
            Assert.Same(kit[2], kit.Status.RedirectHit(kit.Ctx, kit[0]));
        }

        [Fact]
        public void NobodyCoversHimselfOrAnEnemyAndCoverIsOneStep()
        {
            var kit = new StatusKit();
            kit.Give(Cover, target: 0, source: 0);
            kit.Give(Cover, target: 0, source: Boss);
            Assert.Same(kit[0], kit.Status.RedirectHit(kit.Ctx, kit[0]));
            kit.Give(Cover, target: 0, source: 1);
            kit.Give(Cover, target: 1, source: 0);
            Assert.Same(kit[1], kit.Status.RedirectHit(kit.Ctx, kit[0]));
            Assert.Same(kit[0], kit.Status.RedirectHit(kit.Ctx, kit[1]));
        }

        // ---- A passive against a timed one, ruling R39

        [Theory]
        [InlineData(500, 300)]
        [InlineData(300, 500)]
        public void TheLargerBarrierCountsAndTheOtherTakesTheRestOfTheHit(long passive, long timed)
        {
            var kit = new StatusKit();
            kit.Give(Forever(Barrier(passive)));
            kit.Give(Barrier(timed));
            Assert.Equal(500, kit[0].Status.Barrier);
            Assert.Equal(0, kit.Status.AbsorbWithBarrier(kit.Ctx, kit[0], 400));
            Assert.Equal(100, kit[0].Status.Barrier);
            Assert.Equal((timed == 500 ? 100L : 300L, passive == 500 ? 100L : 300L), (LeftOf(kit, false), LeftOf(kit, true)));
            Assert.Equal(0, kit.Status.AbsorbWithBarrier(kit.Ctx, kit[0], 150));
            Assert.Equal(250, kit[0].Status.Barrier);
            Assert.Equal(50, kit.Status.AbsorbWithBarrier(kit.Ctx, kit[0], 300));
            Assert.Equal(new[] { (400L, 100L), (150L, 250L), (250L, 0L) }, kit.All(BattleEventType.BarrierAbsorbed).Select(e => (e.Amount, e.Extra)));
            kit.Run(1);
            Assert.Equal(0, kit[0].Status.Running.Count);
        }

        [Fact]
        public void WhatIsLeftDecidesWhenANewBarrierComes()
        {
            var kit = new StatusKit();
            kit.Give(Forever(Barrier(500)));
            kit.Status.AbsorbWithBarrier(kit.Ctx, kit[0], 400);
            kit.Give(Barrier(300, seconds: 1));
            Assert.Equal(300, kit[0].Status.Barrier);
            kit.Run(Second);
            Assert.Equal(100, kit[0].Status.Barrier);
        }

        [Fact]
        public void CoverSaysWhenItStarts()
        {
            var kit = new StatusKit();
            kit.Give(Cover, target: 0, source: 2);
            BattleEvent started = Assert.Single(kit.All(BattleEventType.CoverStarted));
            Assert.Equal((2, 0, 300L), (started.Source, started.Target, started.Amount));
        }

        private static long LeftOf(StatusKit kit, bool forever)
        {
            RefList<RunningEffect> list = kit[0].Status.Running;
            for (int i = 0; i < list.Count; i++)
                if (list[i].IsForever == forever) return list[i].Left;
            return -1;
        }
    }
}
