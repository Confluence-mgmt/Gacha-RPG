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
    }
}
