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
        public void AFightCanHealLess()
        {
            var kit = new StatusKit();
            BattleConfig rules = kit.Ctx.Config with { Status = kit.Ctx.Config.Status with { HealingBp = 7_000 } };
            kit = new StatusKit(rules: rules);
            kit[0].Health = 100;
            kit.Give(Heal); // 200 of 1,000
            Assert.Equal(240, kit[0].Health);
            kit[1].Stats[StatKind.HealingUp] = 5_000;
            kit.Give(Heal); // 300 with the bonus of the healer
            Assert.Equal(450, kit[0].Health);
            kit.Give(Ailment(StatusKind.Disease));
            kit.Give(Heal); // half of it
            Assert.Equal(555, kit[0].Health);
            Assert.Equal(new[] { (140L, 140L), (210L, 210L), (105L, 210L) }, kit.All(BattleEventType.Healed).Select(e => (e.Amount, e.Extra)));
        }

        [Fact]
        public void AFightCanHealLessEachSecond()
        {
            var kit = new StatusKit();
            kit = new StatusKit(rules: kit.Ctx.Config with { Status = kit.Ctx.Config.Status with { HealingBp = 7_000 } });
            kit[0].Health = 100;
            kit.Give(Heal with { Basis = AmountBasis.None, Amount = 10, DurationTicks = 3 * Second });
            kit.Run(200);
            Assert.Equal(new[] { 7L, 7L, 7L }, kit.All(BattleEventType.Healed).Select(e => e.Amount));
        }

        /// <summary>Nothing changes for all other fights: not a hit point, and not the number that app and server compare.</summary>
        [Fact]
        public void WithoutItAllIsHealed() => Assert.Equal(SimInfo.FullBp, new StatusRules().HealingBp);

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

        // ---- A passive against a timed one, ruling R39

        [Fact]
        public void TheSecondsGoOnWhenThePassiveAndATimedHealChangePlaces()
        {
            var kit = new StatusKit();
            kit[0].MaxHealth = 1_000_000;
            EffectConfig heal = Heal with { Basis = AmountBasis.None, StackGroup = 3 };
            kit.Give(Forever(heal with { Amount = 10 }));
            kit.Run(40);
            kit.Give(heal with { Amount = 50, DurationTicks = 2 * Second }); // until 100
            kit.Run(75);
            kit.Give(heal with { Amount = 5, DurationTicks = 2 * Second }); // at 115: weaker, never pays
            kit.Run(95);
            Assert.Equal(
                new[] { (30, 10L), (60, 50L), (90, 50L), (120, 10L), (150, 10L), (180, 10L), (210, 10L) },
                kit.All(BattleEventType.Healed).Select(e => (e.Tick, e.Amount)));
        }

        [Fact]
        public void APassiveThatComesInBetweenKeepsTheSecondsToo()
        {
            var kit = new StatusKit();
            kit[0].MaxHealth = 1_000_000;
            EffectConfig heal = Heal with { Basis = AmountBasis.None, StackGroup = 3 };
            kit.Give(heal with { Amount = 50, DurationTicks = 2 * Second });
            kit.Run(20);
            kit.Give(Forever(heal with { Amount = 10 }));
            kit.Run(100);
            Assert.Equal(new[] { (30, 50L), (60, 50L), (90, 10L), (120, 10L) }, kit.All(BattleEventType.Healed).Select(e => (e.Tick, e.Amount)));
        }
    }
}
