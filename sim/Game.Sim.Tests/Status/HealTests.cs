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

        // ---- Out of the damage

        private static readonly EffectConfig Thirst = Forever(Buff(StatKind.HealByDamage, 100)) with { Target = EffectTarget.Self };

        /// <summary>A hero who strikes the boss in ticks 1, 3 and 5 with this much, and has 100 of 1,000 health.</summary>
        private static Battle Thirsty(long damage, int mostBp = 500, int healingBp = SimInfo.FullBp, EffectConfig? passive = null, EffectConfig[]? bonuses = null)
        {
            ActionConfig blow = Kit.Action(ActionSlot.Skill) with
            {
                DurationTicks = 5,
                Hits = new[] { new HitConfig { RateBp = 1 }, new HitConfig { AtTick = 2, RateBp = 1 }, new HitConfig { AtTick = 4, RateBp = 1 } },
                Bonuses = bonuses ?? System.Array.Empty<EffectConfig>(),
            };
            UnitConfig hero = Kit.Unit with { Actions = new[] { blow }, Passives = bonuses != null ? System.Array.Empty<EffectConfig>() : new[] { passive ?? Thirst } };
            BattleConfig rules = Kit.Config with { Status = Kit.Config.Status with { HealByDamageMaxBp = mostBp, HealingBp = healingBp } };
            Battle battle = Battle.Create(rules, Kit.Setup(new[] { hero, Kit.Unit }, Kit.Boss, Kit.Boss), 1, Kit.Fakes(damage: new FakeDamage { Result = new DamageResult(damage, HitFlags.None) }, status: new StatusModule()));
            battle.State.Units[0].Health = 100;
            return battle;
        }

        private static (int Tick, long Amount)[] Heals(Battle battle, int ticks = 8)
        {
            var seen = new System.Collections.Generic.List<(int, long)>();
            int first = battle.State.Tick + 1;
            for (int i = 0; i < ticks; i++)
            {
                if (i == 0) battle.Step(new[] { new BattleInput(first, 0, 0, InputAction.Skill) });
                else battle.Step();
                seen.AddRange(battle.Events.All(BattleEventType.Healed).Select(e => (e.Tick - first, e.Amount)));
            }

            return seen.ToArray();
        }

        /// <summary>1% of the damage, 5% of the own health for the whole action at most, and what a barrier swallowed is no damage done.</summary>
        [Fact]
        public void ByDamageDone()
        {
            // 19.9 each: nothing is rounded away between two hits, and the third is cut at 50. The next action begins anew.
            Battle battle = Thirsty(1_990);
            Assert.Equal(new[] { (0, 19L), (2, 20L), (4, 11L) }, Heals(battle));
            Assert.Equal(new[] { (0, 19L), (2, 20L), (4, 11L) }, Heals(battle));
            Assert.Equal((200L, 1_000L), (battle.State.Units[0].Health, battle.State.Units[1].Health));

            // The barrier takes the first blow and half of the second.
            battle = Thirsty(1_000);
            battle.Give(Barrier(1_500, seconds: 60), 2, 2);
            Assert.Equal(new[] { (2, 5L), (4, 10L) }, Heals(battle));

            // Small hits add up, one blow never gives more than the most, and without a rule nothing comes back.
            Assert.Equal(new[] { (2, 1L) }, Heals(Thirsty(60)));
            Assert.Equal(new[] { (0, 50L) }, Heals(Thirsty(90_000)));
            Assert.Empty(Heals(Thirsty(90_000, mostBp: 0)));
            // Never more than all of it, whatever adds up.
            Assert.Equal(new[] { (0, 30L), (2, 30L), (4, 30L) }, Heals(Thirsty(30, mostBp: 10_000, passive: Thirst with { RateBp = 25_000 })));
            Assert.Empty(Heals(Thirsty(90_000, passive: Thirst with { StatKind = StatKind.HealingUp })));
        }

        [Fact]
        public void ByDamageDoneIsAHeal()
        {
            // Half with Disease, 70% in a fight that heals less, and not above the most health.
            Battle sick = Thirsty(2_000);
            sick.Give(Ailment(StatusKind.Disease, 100_000), 0, 2);
            Assert.Equal(new[] { (0, 10L), (2, 10L), (4, 5L) }, Heals(sick));
            Assert.Equal(new[] { (0, 14L), (2, 14L), (4, 7L) }, Heals(Thirsty(2_000, healingBp: 7_000)));
            Battle whole = Thirsty(2_000);
            whole.State.Units[0].Health = 990;
            Assert.Equal(new[] { (0, 10L), (2, 0L), (4, 0L) }, Heals(whole));
        }

        /// <summary>For this blow only, and only against those it asks for: Garrick against three wounds.</summary>
        [Fact]
        public void ByDamageDoneAgainstSomeAndInOneAction()
        {
            Assert.Equal(new[] { (0, 20L), (2, 20L), (4, 10L) }, Heals(Thirsty(2_000, bonuses: new[] { Thirst })));
            EffectConfig wounds = Thirst with { OnlyIf = new EffectCondition { Kind = ConditionKind.EnemyHasStatus, StatusKind = StatusKind.Bleed, Level = 3 } };
            foreach (int level in new[] { 2, 3 })
            {
                Battle battle = Thirsty(2_000, passive: wounds);
                battle.Give(Ailment(StatusKind.Bleed, 100_000) with { Level = level }, 2, 0);
                Assert.Equal(level == 3 ? 3 : 0, Heals(battle).Length);
            }
        }

        /// <summary>All hits of a tick land at the same time: whoever is at 0 by then stays there, whoever strikes first in the list.</summary>
        [Fact]
        public void ByDamageDoneSavesNobodyWhoHasFallen()
        {
            foreach (bool heroFirst in new[] { true, false })
            {
                UnitConfig thirsty = Kit.Unit with { Passives = new[] { Thirst with { RateBp = 10_000 } }, Actions = new[] { Kit.Action(ActionSlot.Basic) } };
                UnitConfig other = Kit.Boss with { Actions = new[] { Kit.Action(ActionSlot.Basic) } };
                BattleConfig rules = Kit.Config with { Status = Kit.Config.Status with { HealByDamageMaxBp = 10_000 } };
                BattleSetup setup = heroFirst ? Kit.Setup(new[] { thirsty }, other) : Kit.Setup(new[] { other }, thirsty);
                Battle battle = Battle.Create(rules, setup, 1, Kit.Fakes(status: new StatusModule()));
                UnitState one = battle.State.Units[heroFirst ? 0 : 1];
                one.Health = 100;
                battle.Step();
                Assert.Equal((0L, false), (one.Health, one.Alive));
                Assert.Empty(battle.Events.All(BattleEventType.Healed));
            }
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
