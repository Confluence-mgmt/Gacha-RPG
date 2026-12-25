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
