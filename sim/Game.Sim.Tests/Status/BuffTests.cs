using System.Linq;
using Xunit;
using static Game.Sim.Tests.StatusKit;

namespace Game.Sim.Tests
{
    public class BuffTests
    {
        [Fact]
        public void NewestReplaces()
        {
            var kit = new StatusKit();
            kit.Give(Buff(StatKind.AttackUp, 5_000, seconds: 10), source: 1);
            kit.Run(Second);
            kit.Give(Buff(StatKind.AttackUp, 2_000, seconds: 3), source: 2); // weaker and shorter: still the newest
            Assert.Equal(2_000, kit[0].Stats[StatKind.AttackUp]);
            kit.Run((3 * Second) - 1);
            Assert.Equal(2_000, kit[0].Stats[StatKind.AttackUp]);
            kit.Run(1);
            Assert.Equal(0, kit[0].Stats[StatKind.AttackUp]);
            Assert.Equal(new[] { (1, 5_000L, 300L), (2, 2_000L, 90L) }, kit.All(BattleEventType.BuffStarted).Select(e => (e.Source, e.Amount, e.Extra)));
            Assert.Equal(new[] { (1, 5_000L, 300L), (2, 2_000L, 90L) }, kit.All(BattleEventType.BuffEnded).Select(e => (e.Source, e.Amount, e.Extra)));
        }

        [Fact]
        public void StackingOtherGroupsAndOtherStatsAdd()
        {
            var kit = new StatusKit();
            kit.Give(Buff(StatKind.AttackUp, 1_000, group: 1, stacks: true));
            kit.Give(Buff(StatKind.AttackUp, 1_000, group: 1, stacks: true));
            kit.Give(Buff(StatKind.AttackUp, 500, group: 2));
            kit.Give(Buff(StatKind.DefenseUp, 700, group: 2));
            Assert.Equal((2_500L, 700L), (kit[0].Stats[StatKind.AttackUp], kit[0].Stats[StatKind.DefenseUp]));
        }

        [Fact]
        public void BaseValuesStay()
        {
            UnitConfig unit = Kit.Unit with { BaseStats = new[] { new StatValue(StatKind.CriticalRate, 700) } };
            var kit = new StatusKit(setup: Kit.Setup(new[] { unit, unit }, Kit.Boss));
            kit.Give(Buff(StatKind.CriticalRate, 1_000, seconds: 1));
            Assert.Equal(1_700, kit[0].Stats[StatKind.CriticalRate]);
            kit.Run(Second);
            Assert.Equal(700, kit[0].Stats[StatKind.CriticalRate]);
        }

        [Fact]
        public void APassiveComesBackAfterTheBuffThatReplacedIt()
        {
            var kit = new StatusKit();
            kit.Give(Forever(Buff(StatKind.AttackUp, 500)));
            kit.Give(Buff(StatKind.AttackUp, 3_000, seconds: 2));
            Assert.Equal(3_000, kit[0].Stats[StatKind.AttackUp]);
            kit.Run(2 * Second);
            Assert.Equal(500, kit[0].Stats[StatKind.AttackUp]);
            kit.Give(Forever(Buff(StatKind.AttackUp, 800)));
            Assert.Equal(800, kit[0].Stats[StatKind.AttackUp]);
            Assert.Equal(1, kit[0].Status.Running.Count);
        }

        [Fact]
        public void TauntLastsItsTime()
        {
            var kit = new StatusKit();
            kit.Give(new EffectConfig { Kind = EffectKind.Taunt, DurationTicks = 40 });
            kit.Run(39);
            Assert.True(kit[0].Status.IsTaunting);
            kit.Run(1);
            Assert.False(kit[0].Status.IsTaunting);
            Assert.Equal(40, Assert.Single(kit.All(BattleEventType.TauntStarted)).Amount);
            Assert.Single(kit.All(BattleEventType.TauntEnded));
        }

        // ---- Layers

        /// <summary>Two at most, whoever gives them. The third takes the place of the oldest, with a clock of its own.</summary>
        [Fact]
        public void MaxStacks()
        {
            var kit = new StatusKit();
            EffectConfig weak = Buff(StatKind.PhysicalResistDown, 1_500, seconds: 3, group: 70, stacks: true) with { MaxStacks = 2 };
            long Down() => kit[0].Stats[StatKind.PhysicalResistDown];
            kit.Give(weak, source: 1);
            Assert.Equal(1_500, Down());
            kit.Run(30);
            kit.Give(weak, source: 2);
            Assert.Equal(3_000, Down());
            kit.Run(30);
            kit.Give(weak, source: 3); // at 60: in the place of the one from tick 0
            Assert.Equal((3_000L, 2), (Down(), kit[0].Status.Running.Count));
            Assert.Equal(new[] { 2, 3 }, Enumerable.Range(0, 2).Select(i => kit[0].Status.Running[i].Source));
            Assert.Equal(new[] { 1 }, kit.All(BattleEventType.BuffEnded).Select(e => e.Source));
            kit.Run(59);
            Assert.Equal(3_000, Down());
            kit.Run(1); // 120: the one from tick 30
            Assert.Equal(1_500, Down());
            kit.Run(30);
            Assert.Equal(0, Down());

            // Without a number there is no end, as before, and another row has its own layers.
            for (int i = 0; i < 5; i++) kit.Give(weak with { MaxStacks = 0, StackGroup = 71 });
            for (int i = 0; i < 5; i++) kit.Give(weak);
            Assert.Equal(7 * 1_500, Down());
        }

        /// <summary>Two questions of one row are two things: neither takes a place away from the other.</summary>
        [Fact]
        public void LayersCountForEachQuestion()
        {
            var kit = new StatusKit();
            EffectConfig row = Buff(StatKind.AttackUp, 1_000, group: 70, stacks: true) with { MaxStacks = 2 };
            EffectConfig healthy = row with { OnlyIf = new EffectCondition { Kind = ConditionKind.OwnHealthAtLeast, ShareBp = 5_000 } };
            EffectConfig clean = row with { OnlyIf = new EffectCondition { Kind = ConditionKind.NoAilment } };
            for (int i = 0; i < 4; i++)
                foreach (EffectConfig one in new[] { row, healthy, clean }) kit.Give(one, source: i);
            Assert.Equal((6_000L, 6), (kit[0].Stats[StatKind.AttackUp], kit[0].Status.Running.Count));
        }

        /// <summary>What pays each second goes on paying, however often its oldest layer is renewed. And a barrier that is empty is no layer.</summary>
        [Fact]
        public void LayersThatPayAndThatBreak()
        {
            var kit = new StatusKit();
            kit[0].Health = 1;
            EffectConfig heal = new EffectConfig { Id = 95, Kind = EffectKind.Heal, Amount = 10, DurationTicks = 60, CanStack = true, StackGroup = 95, MaxStacks = 2 };
            kit.Give(heal);
            for (int i = 0; i < 6; i++)
            {
                kit.Run(20);
                kit.Give(heal);
            }

            // At 30, then both of them each second.
            Assert.Equal(new[] { 30, 50, 60, 80, 90, 110, 120 }, kit.All(BattleEventType.Healed).Select(e => e.Tick));

            kit = new StatusKit();
            EffectConfig wall = Barrier(100, group: 80) with { CanStack = true, MaxStacks = 2 };
            kit.Give(wall);
            kit.Give(wall);
            Assert.Equal(0, kit.Status.AbsorbWithBarrier(kit.Ctx, kit[0], 130));
            Assert.Equal(70, kit[0].Status.Barrier);
            kit.Give(wall);
            Assert.Equal(170, kit[0].Status.Barrier);
            kit.Give(wall); // the one with 70 is the oldest now
            Assert.Equal(200, kit[0].Status.Barrier);
        }

        // ---- A passive against a timed one, ruling R39

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void ThePassiveCountsWhenItIsLarger(bool passiveFirst)
        {
            var kit = new StatusKit();
            if (passiveFirst) kit.Give(Forever(Buff(StatKind.AttackUp, 3_000)));
            kit.Give(Buff(StatKind.AttackUp, 500, seconds: 2));
            if (!passiveFirst) kit.Give(Forever(Buff(StatKind.AttackUp, 3_000)));
            Assert.Equal(3_000, kit[0].Stats[StatKind.AttackUp]);
            kit.Run(Second);
            kit.Give(Buff(StatKind.AttackUp, 4_000, seconds: 2)); // takes the place of the 500, and beats the passive
            Assert.Equal(4_000, kit[0].Stats[StatKind.AttackUp]);
            kit.Run(2 * Second);
            Assert.Equal((3_000L, 1), (kit[0].Stats[StatKind.AttackUp], kit[0].Status.Running.Count));
        }

        [Fact]
        public void AWeakPassiveThatComesLaterWaits()
        {
            var kit = new StatusKit();
            kit.Give(Buff(StatKind.AttackUp, 3_000, seconds: 2));
            kit.Give(Forever(Buff(StatKind.AttackUp, 500)));
            Assert.Equal(3_000, kit[0].Stats[StatKind.AttackUp]);
            kit.Run(2 * Second);
            Assert.Equal(500, kit[0].Stats[StatKind.AttackUp]);
        }

        /// <summary>The old one says whether it lets itself be replaced.</summary>
        [Theory]
        [InlineData(false, true, 200)]
        [InlineData(true, false, 1_200)]
        public void WhenOnlyOneOfTwoStacks(bool oldStacks, bool newStacks, long sum)
        {
            var kit = new StatusKit();
            kit.Give(Buff(StatKind.AttackUp, 1_000, stacks: oldStacks));
            kit.Give(Buff(StatKind.AttackUp, 200, stacks: newStacks));
            Assert.Equal(sum, kit[0].Stats[StatKind.AttackUp]);
        }

        [Fact]
        public void ASecondTauntReplacesTheFirst()
        {
            var kit = new StatusKit();
            EffectConfig taunt = new EffectConfig { Kind = EffectKind.Taunt, DurationTicks = 40 };
            kit.Give(taunt, source: 1);
            kit.Give(taunt with { DurationTicks = 60 }, source: 2);
            Assert.Equal(1, kit[0].Status.Running.Count);
            kit.Run(59);
            Assert.True(kit[0].Status.IsTaunting);
            kit.Run(1);
            Assert.False(kit[0].Status.IsTaunting);
            Assert.Single(kit.All(BattleEventType.TauntEnded));
        }
    }
}
