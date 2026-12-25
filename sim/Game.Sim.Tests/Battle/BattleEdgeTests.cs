using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using static Game.Sim.Tests.FightKit;

namespace Game.Sim.Tests
{
    /// <summary>The edge cases of a battle from section 23 of the spec, with the real modules, and those beside them.</summary>
    public class BattleEdgeTests
    {
        /// <summary>Strikes everybody on the other side for more than they have, in the tick of the tap.</summary>
        private static readonly ActionConfig Doom = Kit.Action(ActionSlot.Skill) with
        {
            Area = new AreaSpec { Shape = AreaShape.All },
            Hits = new[] { new HitConfig { RateBp = 1_000_000_000 } },
        };

        private static UnitConfig With(params ActionConfig[] actions) => Kit.Unit with { Actions = actions };

        private static EffectConfig Revive(EffectTarget target) => new EffectConfig { Id = 1, Kind = EffectKind.Revive, Target = target, RateBp = 5_000 };

        private static ActionConfig Raise => Kit.Action(ActionSlot.Equip1) with { Hits = Array.Empty<HitConfig>(), Effects = new[] { Revive(EffectTarget.OtherAllies) } };

        [Fact]
        public void EverybodyDownInOneTickIsAVictory()
        {
            Battle battle = Start(Kit.Setup(new[] { With(Doom), With() }, Kit.Boss with { Actions = new[] { Doom } }).ByHand());
            battle.Step(new[] { new BattleInput(1, 0, 0, InputAction.Skill) });
            Assert.Equal(3, battle.Events.All(BattleEventType.UnitDied).Length);
            Assert.Equal(BattleOutcome.Victory, battle.State.Outcome);

            // Not in the last wave: the team is down, so it is a defeat, and the next wave does not come.
            BattleSetup two = Kit.Setup(new[] { With(Doom) }) with { Waves = new[] { Kit.Wave(With(Doom)), Kit.Wave(With()) } };
            battle = Start(two.ByHand());
            battle.Step(new[] { new BattleInput(1, 0, 0, InputAction.Skill) });
            Assert.Equal((BattleOutcome.Defeat, 0), (battle.State.Outcome, battle.State.Wave));

            // Going on after that: the wave is empty, so the next one comes at once.
            battle.Step(new[] { BattleInput.Continue(2, 0) });
            Assert.Equal((BattleOutcome.Running, 1, true), (battle.State.Outcome, battle.State.Wave, battle.State.Units[0].Alive));
        }

        [Fact]
        public void TwoBreaksInOneTickAreOne()
        {
            ActionConfig crack = Kit.Action(ActionSlot.Skill) with { ReachMilli = 20_000, Hits = new[] { new HitConfig { RateBp = 1, BreakDamage = 1_000 } } };
            Battle battle = Start(Kit.Setup(new[] { With(crack), With(crack) }, Kit.Boss).ByHand());
            battle.Step(new[] { new BattleInput(1, 0, 0, InputAction.Skill), new BattleInput(1, 0, 1, InputAction.Skill) });
            Assert.Equal(2, battle.Events.All(BattleEventType.Hit).Length);
            Assert.Single(battle.Events.All(BattleEventType.Broken));
            Assert.Equal(1_000, Assert.Single(battle.Events.All(BattleEventType.BreakDamaged)).Amount);
            Assert.Equal(1 + (10 * Second), battle.State.Units[2].Break.BrokenUntil);

            // The bar is full again afterwards: the second break took nothing in advance.
            battle.Play(1 + (10 * Second));
            Assert.Equal((false, 1_000L), (battle.State.Units[2].Break.IsBroken, battle.State.Units[2].Break.Bar));
        }

        [Fact]
        public void AReviveInTheTickOfTheWaveChange()
        {
            BattleSetup setup = Kit.Setup(new[] { With(Doom), With(Raise), With() }) with { Waves = new[] { Kit.Wave(With()), Kit.Wave(With()) } };
            Battle battle = Start(setup.ByHand());
            battle.State.Units[2].Health = 0;
            battle.Step();
            Assert.False(battle.State.Units[2].Alive);
            battle.Step(new[] { new BattleInput(2, 0, 0, InputAction.Skill), new BattleInput(2, 0, 1, InputAction.Equip1) });
            Assert.Equal((1, true, 500L), (battle.State.Wave, battle.State.Units[2].Alive, battle.State.Units[2].Health));
            Assert.Equal(
                new[] { BattleEventType.UnitDied, BattleEventType.UnitRevived, BattleEventType.WaveCleared, BattleEventType.WaveStarted },
                battle.Events.All().Select(e => e.Type).Where(type => type >= BattleEventType.UnitDied || type <= BattleEventType.WaveCleared));

            // Ready like everybody else.
            Assert.Equal(ActionRefusal.None, battle.State.Units[2].CanAct ? ActionRefusal.None : ActionRefusal.CannotAct);
        }

        // Down and called back in the same tick: it never counts as lost.
        [Fact]
        public void TheLastOneCalledBackInTimeSavesTheBattle()
        {
            Battle battle = Start(Kit.Setup(new[] { With(Raise), With() }, Kit.Boss with { Actions = new[] { Doom } }).ByHand());
            battle.State.Units[1].Health = 0;
            battle.Step(new[] { new BattleInput(1, 0, 0, InputAction.Equip1) });
            Assert.Equal((BattleOutcome.Running, false, true), (battle.State.Outcome, battle.State.Units[0].Alive, battle.State.Units[1].Alive));
        }

        [Fact]
        public void HealingAboveTheMaximumIsIgnored()
        {
            Battle battle = Start(Kit.Setup(new[] { With(Kit.Action(ActionSlot.Skill) with { Hits = Array.Empty<HitConfig>(), Effects = new[] { Heal(1, 8_000, EffectTarget.AllAllies) } }), With() }, Kit.Boss).ByHand());
            battle.State.Units[1].Health = 900;
            battle.Step(new[] { new BattleInput(1, 0, 0, InputAction.Skill) });
            Assert.Equal(new[] { (0L, 800L), (100L, 800L) }, battle.Events.All(BattleEventType.Healed).Select(e => (e.Amount, e.Extra)));
            Assert.Equal((1_000L, 1_000L), (battle.State.Units[0].Health, battle.State.Units[1].Health));
        }

        [Fact]
        public void TenMinutesAreALoss()
        {
            const int Limit = 10 * 60 * Second;
            Battle battle = Start(Kit.Setup(new[] { With(), With() }, Kit.Boss).ByHand());
            battle.State.Units[0].Health = 400;
            battle.State.Units[0].Gauge.Milli = 7_000;
            battle.Play();
            Assert.Equal((BattleOutcome.Defeat, Limit), (battle.State.Outcome, battle.State.Tick));

            // Whoever pays to go on gets the whole time again, not one tick of it.
            battle.Step(new[] { BattleInput.Continue(Limit + 1, 0) });
            Assert.Equal((1_000L, 7_000L), (battle.State.Units[0].Health, battle.State.Units[0].Gauge.Milli));
            Assert.Equal(600, Assert.Single(battle.Events.All(BattleEventType.Healed)).Amount);
            Assert.Empty(battle.Events.All(BattleEventType.UnitRevived));
            battle.Play();
            Assert.Equal((BattleOutcome.Defeat, (2 * Limit) + 1), (battle.State.Outcome, battle.State.Tick));

            // The boss falls in the very last tick: a victory.
            battle = Start(Kit.Setup(new[] { With(Doom) }, Kit.Boss).ByHand());
            battle.Play(Limit - 1);
            battle.Step(new[] { new BattleInput(Limit, 0, 0, InputAction.Skill) });
            Assert.Equal((BattleOutcome.Victory, Limit), (battle.State.Outcome, battle.State.Tick));
        }

        // ---- Left over from the review of T-003

        [Fact]
        public void LowestHealthGoesByShare()
        {
            Battle battle = Start(Kit.Setup(new[] { With(), With() with { MaxHealth = 10_000 }, With() }, Kit.Boss).ByHand());
            battle.State.Units[0].Health = 600; // 60%, fewer points
            battle.State.Units[1].Health = 5_000; // 50%
            battle.Give(Heal(1, 1_000, EffectTarget.LowestHealthAlly), 0, 0);
            Assert.Equal((600L, 6_000L), (battle.State.Units[0].Health, battle.State.Units[1].Health));
        }

        [Fact]
        public void SpendingHealthLeavesOne()
        {
            Battle battle = Start(Kit.Setup(new[] { With(), With() with { MaxHealth = 600 } }, Kit.Boss).ByHand());
            battle.Give(new EffectConfig { Kind = EffectKind.SpendHealth, Amount = 5_000 }, 0, 0);
            Assert.Equal(1, battle.State.Units[0].Health);
            // A share of the giver's health, and of the payer's.
            battle.Give(new EffectConfig { Kind = EffectKind.SpendHealth, RateBp = 1_000, Basis = AmountBasis.SourceMaxHealth }, 1, 0);
            Assert.Equal(500, battle.State.Units[1].Health);
            battle.Give(new EffectConfig { Kind = EffectKind.SpendHealth, RateBp = 1_000, Basis = AmountBasis.TargetMaxHealth }, 1, 0);
            Assert.Equal(440, battle.State.Units[1].Health);
        }

        [Fact]
        public void AReviveStopsAtTheMaximum()
        {
            Battle battle = Start(Kit.Setup(new[] { With(), With() }, Kit.Boss).ByHand());
            battle.State.Units[1].Health = 0;
            battle.Step();
            battle.Give(Revive(EffectTarget.HitTarget) with { RateBp = 25_000 }, 1, 0);
            battle.Step();
            Assert.Equal(1_000, battle.State.Units[1].Health);
        }

        [Fact]
        public void ACutLeavesACooldownWithoutAnEndAlone()
        {
            Battle battle = Start(Kit.Setup(new[] { With(Doom with { CooldownTicks = SimInfo.Forever }) }, Kit.Boss with { MaxHealth = long.MaxValue / 4 }).ByHand());
            battle.Step(new[] { new BattleInput(1, 0, 0, InputAction.Skill) });
            battle.Give(new EffectConfig { Kind = EffectKind.CooldownCut, Amount = 1_000_000 }, 0, 0);
            Assert.Equal(SimInfo.Forever, battle.State.Units[0].Action.ReadyAt(ActionSlot.Skill));
        }
    }

    public class EffectTargetTests
    {
        private static readonly UnitConfig[] Team =
        {
            Kit.Unit with { Element = Element.Fire, Race = Race.Human }, Kit.Unit with { Element = Element.Water, Race = Race.Human },
            Kit.Unit with { Element = Element.Fire, Race = Race.God }, Kit.Unit with { Element = Element.Dark, Race = Race.Beast },
        };

        /// <summary>Ruling R33, on every way an effect finds its target, and through every module.</summary>
        [Theory]
        [InlineData(Element.Fire, null, new[] { 0, 2 })]
        [InlineData(null, Race.Human, new[] { 0, 1 })]
        [InlineData(Element.Fire, Race.God, new[] { 2 })]
        [InlineData(Element.Light, null, new int[0])]
        [InlineData(null, null, new[] { 0, 1, 2, 3 })]
        public void OnlyElementOrRace(Element? element, Race? race, int[] expected)
        {
            Battle battle = Start(Kit.Setup(Team, Kit.Boss with { Element = Element.Fire, Race = Race.God }).ByHand());
            UnitState[] units = battle.State.Units;
            battle.Give(Generator(1, GaugeCategory.A, 1_000, 300) with { OnlyElement = element, OnlyRace = race }, 1, 1);
            battle.Give(Buff(2, StatKind.AttackUp, 100, 300) with { Target = EffectTarget.AllAllies, OnlyElement = element, OnlyRace = race }, 1, 1);
            for (int i = 0; i < 4; i++)
            {
                Assert.Equal(expected.Contains(i) ? 1 : 0, units[i].Gauge.Generators.Count);
                Assert.Equal(expected.Contains(i) ? 100 : 0, units[i].Stats[StatKind.AttackUp]);
            }

            // One ally: the weakest of those it may reach, not nobody because the weakest of all is another.
            units[3].Health = 1;
            if (expected.Length > 0) units[expected[^1]].Health = 100;
            battle.Give(Heal(3, 10_000, EffectTarget.LowestHealthAlly) with { OnlyElement = element, OnlyRace = race }, 1, 1);
            Assert.Equal(expected.Contains(3) ? 1_000 : 1, units[3].Health);
            if (expected.Length > 0) Assert.Equal(1_000, units[expected[^1]].Health);

            // Nobody it does not reach rolls for it.
            ulong before = StateHasher.Of(battle.State.Rng.Status);
            battle.Give(Buff(4, StatKind.AttackUp, 100, 300) with { Target = EffectTarget.Self, ChanceBp = 5_000, OnlyElement = element, OnlyRace = race }, 1, 1);
            Assert.Equal(expected.Contains(1), before != StateHasher.Of(battle.State.Rng.Status));
        }
    }
}
