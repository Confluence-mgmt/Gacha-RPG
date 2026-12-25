using System.Linq;
using Xunit;
using static Game.Sim.Tests.StatusKit;

namespace Game.Sim.Tests
{
    public class HealTests
    {
        private static readonly EffectConfig Heal =
            new EffectConfig { Id = 95, Kind = EffectKind.Heal, Basis = AmountBasis.TargetMaxHealth, RateBp = 2_000 };

        [Fact]
        public void CapAndDisease()
        {
            var kit = new StatusKit();
            kit[0].Health = 500;
            kit.Give(Heal);
            Assert.Equal(700, kit[0].Health);
            kit.Give(Ailment(StatusKind.Disease));
            kit.Give(Heal);
            Assert.Equal(800, kit[0].Health);
            kit.Give(Heal with { Amount = 5_000 });
            Assert.Equal(1_000, kit[0].Health);
            kit.Give(Heal);
            Assert.Equal(1_000, kit[0].Health);
            Assert.Equal(new[] { (200L, 200L), (100L, 200L), (200L, 5_200L), (0L, 200L) }, kit.All(BattleEventType.Healed).Select(e => (e.Amount, e.Extra)));
        }

        [Fact]
        public void OtherBasesAndTheHealersBonus()
        {
            var kit = new StatusKit();
            kit[0].MaxHealth = 100_000;
            kit.Give(Heal with { Basis = AmountBasis.SourceAttack, RateBp = 20_000 });
            Assert.Equal(1_000 + 2_000, kit[0].Health);
            kit[1].Stats[StatKind.HealingUp] = 5_000;
            kit.Give(Heal with { Basis = AmountBasis.None, Amount = 100 });
            Assert.Equal(3_150, kit[0].Health);
        }

        [Fact]
        public void HealingEachSecond()
        {
            var kit = new StatusKit();
            kit[0].Health = 100;
            kit.Give(Heal with { Basis = AmountBasis.None, Amount = 10, DurationTicks = 3 * Second });
            Assert.Equal(100, kit[0].Health);
            kit.Run(200);
            Assert.Equal(new[] { 30, 60, 90 }, kit.All(BattleEventType.Healed).Select(e => e.Tick));
            Assert.Equal(130, kit[0].Health);
        }

        [Fact]
        public void TheFallenAreNotHealed()
        {
            var kit = new StatusKit();
            kit[0].Health = 0;
            kit.Give(Heal);
            Assert.Equal(0, kit[0].Health);
        }
    }
}
