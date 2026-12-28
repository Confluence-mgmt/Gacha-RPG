using System;
using System.Collections.Generic;
using System.Linq;
using Game.Sim.FromConfig;
using Xunit;

namespace Game.Sim.Tests
{
    /// <summary>The state that a unit brings itself into: Kaeda's blade bursts out of its shell and burns, and from then on she is another fighter.</summary>
    public class StanceTests
    {
        private const int Second = SimInfo.TicksPerSecond, Long = 180 * Second;

        private static readonly EffectConfig Light = new EffectConfig { Id = 1, Kind = EffectKind.Stance, Target = EffectTarget.Self, DurationTicks = Long };
        private static readonly EffectConfig Raise = new EffectConfig { Id = 2, Kind = EffectKind.StanceUp, Target = EffectTarget.Self };
        private static readonly EffectConfig Strong = FightKit.Buff(3, StatKind.AttackUp, 2_500, SimInfo.Forever) with { Stage = 1 };
        private static readonly EffectConfig Spring = FightKit.Generator(4, GaugeCategory.Independent, 1_000, SimInfo.Forever) with { Target = EffectTarget.Self, Stage = 1 };
        private static readonly EffectConfig White = FightKit.Buff(5, StatKind.ArtsDamageUp, 3_500, SimInfo.Forever) with { Stage = 2 };

        /// <summary>Nobody has to walk for it.</summary>
        private static readonly AreaSpec Everywhere = new AreaSpec { Shape = AreaShape.All };

        /// <summary>Lights her in the sixth tick, lasts eleven, does no damage.</summary>
        private static readonly ActionConfig Ignite = Kit.Action(ActionSlot.TrueArts, 10) with { GaugeCostMilli = 200_000, Hits = Array.Empty<HitConfig>(), Effects = new[] { Light }, EffectsAtTick = 5 };
        private static readonly ActionConfig Blow = Kit.Action(ActionSlot.TrueArts, 11) with { GaugeCostMilli = 200_000, InStance = true, Area = Everywhere, Hits = new[] { 2, 8 }.Select(at => new HitConfig { AtTick = at, RateBp = SimInfo.FullBp }).ToArray() };
        private static readonly ActionConfig Slash = Kit.Action(ActionSlot.Arts, 12) with { GaugeCostMilli = 100_000, Area = Everywhere, Effects = new[] { Raise } };

        private static readonly UnitConfig Kaeda = Kit.Unit with
        {
            Tier = UnitTier.Awakened,
            Actions = new[] { Ignite, Blow, Slash },
            Passives = new[] { Strong, Spring, White },
        };

        private static readonly UnitConfig Rock = Kit.Boss with { MaxHealth = 1_000_000_000 };

        private static Battle Start(UnitConfig? hero = null, BattleSetup? setup = null) =>
            FightKit.Start((setup ?? Kit.Setup(new[] { hero ?? Kaeda, Kit.Unit }, Rock)).ByHand());

        private static BattleInput Tap(Battle battle, InputAction action) => new BattleInput(battle.State.Tick + 1, 0, 0, action);

        /// <summary>Fills her gauge, taps, and plays the whole action.</summary>
        private static List<BattleEvent> Use(Battle battle, InputAction action)
        {
            battle.State.Units[0].Gauge.Milli = 300_000;
            return battle.Play(battle.State.Tick + 12, Tap(battle, action));
        }

        private static (int Stage, int Until) Of(Battle battle) => (battle.State.Units[0].Stance.Stage, battle.State.Units[0].Stance.Until);

        private static (long Attack, long Arts, long PerSecond) Gives(Battle battle)
        {
            UnitState her = battle.State.Units[0];
            return (her.Stats[StatKind.AttackUp], her.Stats[StatKind.ArtsDamageUp], her.Gauge.PerSecondMilli);
        }

        // ---- One state, one clock

        [Fact]
        public void TwoStages()
        {
            Battle battle = Start();
            // Nothing to lift yet.
            Use(battle, InputAction.Arts);
            Assert.Equal((0, 0), Of(battle));

            Use(battle, InputAction.TrueArts);
            int until = 13 + 5 + Long;
            Assert.Equal((1, until), Of(battle));
            battle.Play(1_000);
            Use(battle, InputAction.Arts);
            Assert.Equal((2, until), Of(battle));
            // There is no third one, and no more time.
            Use(battle, InputAction.Arts);
            Assert.Equal((2, until), Of(battle));

            battle.Play(until - 1);
            Assert.Equal((2, until), Of(battle));
            battle.Step();
            Assert.Equal((0, 0), Of(battle));
            // The next time it begins at the first stage again.
            Use(battle, InputAction.TrueArts);
            Assert.Equal((1, until + 6 + Long), Of(battle));
        }

        /// <summary>A second light while it runs neither renews the time nor takes the stage back.</summary>
        [Fact]
        public void LitTwiceChangesNothing()
        {
            Battle battle = Start(Kaeda with { Actions = new[] { Ignite, Slash } });
            Use(battle, InputAction.TrueArts);
            Use(battle, InputAction.Arts);
            var before = Of(battle);
            Assert.DoesNotContain(Use(battle, InputAction.TrueArts), e => e.Type == BattleEventType.StanceStarted || e.Type == BattleEventType.BuffStarted);
            Assert.Equal(before, Of(battle));
            Assert.Equal((2_500, 3_500, 1_000), Gives(battle));
        }

        // ---- Another action on the same button

        [Fact]
        public void OtherAction()
        {
            Battle battle = Start(Kaeda with { Passives = Array.Empty<EffectConfig>() });
            int[] Began(List<BattleEvent> events) => events.Where(e => e.Type == BattleEventType.ActionStarted).Select(e => e.ActionId).ToArray();
            int Hits(List<BattleEvent> events) => events.Count(e => e.Type == BattleEventType.Hit);

            // The state begins in the middle of the first one. It stays what it was: no blow of the other comes out of it.
            List<BattleEvent> events = Use(battle, InputAction.TrueArts);
            Assert.Equal((10, 0), (Assert.Single(Began(events)), Hits(events)));
            Assert.Equal(100_000, battle.State.Units[0].Gauge.Milli);

            for (int i = 0; i < 2; i++)
            {
                events = Use(battle, InputAction.TrueArts);
                Assert.Equal((11, 2), (Assert.Single(Began(events)), Hits(events)));
                Assert.Equal(100_000, battle.State.Units[0].Gauge.Milli);
                Assert.Equal(new[] { 11 }, events.Where(e => e.Type == BattleEventType.ActionFinished).Select(e => e.ActionId));
            }

            // A slot without another action does what it always does.
            Assert.Equal(new[] { 12 }, Began(Use(battle, InputAction.Arts)));

            // The state ends between its two blows: the second one comes all the same.
            battle.Play(Of(battle).Until - 6);
            events = Use(battle, InputAction.TrueArts);
            Assert.Equal((11, 2, 0), (Assert.Single(Began(events)), Hits(events), Of(battle).Stage));
            Assert.Equal(new[] { 10 }, Began(Use(battle, InputAction.TrueArts)));
        }

        /// <summary>It was paid for, so it is what was tapped, also when the state is over before she is there. One that never begins gives the gauge back.</summary>
        [Fact]
        public void OnTheWayItStaysWhatWasTapped()
        {
            foreach (bool stunned in new[] { false, true })
            {
                var movement = new FakeMovement();
                BattleModules modules = Kit.Fakes(movement: movement, status: new StatusModule());
                Battle battle = Battle.Create(Kit.Config, Kit.Setup(new[] { Kaeda with { Actions = new[] { Ignite, Blow with { Area = new AreaSpec() } } } }, Rock), 1, modules);
                (battle.State.Units[0].Stance.Stage, battle.State.Units[0].Stance.Until, battle.State.Units[0].Gauge.Milli) = (1, 5, 200_000);
                movement.Reaches = false;
                battle.Play(10, Tap(battle, InputAction.TrueArts));
                Assert.Equal((0, 0L, true), (Of(battle).Stage, battle.State.Units[0].Gauge.Milli, battle.State.Units[0].Action.InStance));
                if (stunned) battle.State.Units[0].Status.Set(StatusKind.Freeze, true);
                movement.Reaches = true;
                battle.Step();
                Assert.Equal(stunned ? BattleEventType.ActionCancelled : BattleEventType.ActionStarted, Assert.Single(battle.Events.All(), e => e.ActionId == 11).Type);
                Assert.Equal(stunned ? 200_000 : 0, battle.State.Units[0].Gauge.Milli);
            }
        }

        /// <summary>Whoever keeps a distance goes in as far as the tapped one needs, also when the state is over before she is there.</summary>
        [Fact]
        public void SheWalksForWhatWasTapped()
        {
            UnitConfig archer = Kaeda with
            {
                Movement = new MovementSpec { Style = MovementStyle.Ranged, SpeedMilli = 200 },
                Actions = new[] { Ignite, Blow with { Area = new AreaSpec(), ReachMilli = 2_000 } },
            };
            Battle battle = Start(archer);
            (battle.State.Units[0].Stance.Stage, battle.State.Units[0].Stance.Until, battle.State.Units[0].Gauge.Milli) = (1, 5, 200_000);
            List<BattleEvent> events = battle.Play(200, Tap(battle, InputAction.TrueArts));
            BattleEvent began = events.Single(e => e.Type == BattleEventType.ActionStarted);
            Assert.Equal((11, true), (began.ActionId, began.Tick > 5));
        }

        /// <summary>A cooldown is that of the one that was used, and only one that has one says that it is over.</summary>
        [Fact]
        public void EachHasItsOwnCooldown()
        {
            Battle battle = Start(Kaeda with { Actions = new[] { Ignite, Blow with { CooldownTicks = 20 } } });
            Assert.DoesNotContain(Use(battle, InputAction.TrueArts), e => e.Type == BattleEventType.CooldownReady);
            int tapped = battle.State.Tick + 1;
            List<BattleEvent> events = Use(battle, InputAction.TrueArts);
            events.AddRange(battle.Play(tapped + 40));
            Assert.Equal(tapped + 20, events.Single(e => e.Type == BattleEventType.CooldownReady).Tick);
        }

        // ---- What asks for a stage

        [Fact]
        public void OnlyInState()
        {
            Battle battle = Start();
            Assert.Equal((0, 0, 0), Gives(battle));
            Use(battle, InputAction.TrueArts);
            Assert.Equal((2_500, 0, 1_000), Gives(battle));
            Use(battle, InputAction.Arts);
            Assert.Equal((2_500, 3_500, 1_000), Gives(battle));
            battle.Play(Of(battle).Until - 1);
            Assert.Equal((2_500, 3_500, 1_000), Gives(battle));
            battle.Step();
            Assert.Equal((0, 0, 0), Gives(battle));
        }

        /// <summary>Her own 10% for 25 seconds must not take the 25% of the state away (ruling R39), and comes to nothing beside it.</summary>
        [Fact]
        public void AWeakerBuffDoesNotSwitchItOff()
        {
            Battle battle = Start();
            Use(battle, InputAction.TrueArts);
            battle.Give(FightKit.Buff(9, StatKind.AttackUp, 1_000, 25 * Second), 0, 0);
            Assert.Equal(2_500, battle.State.Units[0].Stats[StatKind.AttackUp]);
            battle.Play(battle.State.Tick + (30 * Second));
            Assert.Equal(2_500, battle.State.Units[0].Stats[StatKind.AttackUp]);

            // One that waited for the state counts when it is over.
            battle.Play(Of(battle).Until - 1);
            battle.Give(FightKit.Buff(9, StatKind.AttackUp, 1_000, 25 * Second), 0, 0);
            battle.Step();
            Assert.Equal(1_000, battle.State.Units[0].Stats[StatKind.AttackUp]);
        }

        /// <summary>1 gauge a second for 180 seconds is 180, not one more and not one less.</summary>
        [Fact]
        public void PaysEverySecondOfIt()
        {
            Battle battle = Start();
            battle.State.Units[0].Gauge.Milli = 200_000;
            List<BattleEvent> events = battle.Play(Long + (20 * Second), Tap(battle, InputAction.TrueArts));
            Assert.Equal(180, events.Count(e => e.Type == BattleEventType.GaugeChanged && e.Amount == 1_000));
        }

        /// <summary>An effect of an action asks when it comes. It has a time of its own then, so the end of the state does not take it away.</summary>
        [Fact]
        public void AnEffectOfAnActionAsksToo()
        {
            EffectConfig gift = new EffectConfig { Id = 6, Kind = EffectKind.GaugeGift, Target = EffectTarget.OtherAllies, Amount = 5_000, Stage = 1 };
            EffectConfig shout = FightKit.Buff(7, StatKind.DamageUp, 1_000, 60 * Second) with { Target = EffectTarget.AllAllies, Stage = 2 };
            EffectConfig wound = FightKit.Ailment(8, StatusKind.Bleed, SimInfo.FullBp) with { Level = 1, Stage = 2 };
            UnitConfig hero = Kaeda with
            {
                Actions = new[] { Ignite, Kit.Action(ActionSlot.Skill, 13) with { Area = Everywhere, Effects = new[] { gift, shout }, Hits = new[] { new HitConfig { RateBp = 1, Effects = new[] { wound } } } }, Slash },
            };
            Battle battle = Start(hero);
            (long Gauge, long Damage, bool Bleeds) Got() => (battle.State.Units[1].Gauge.Milli, battle.State.Units[1].Stats[StatKind.DamageUp], battle.State.Units[2].Status.Has(StatusKind.Bleed));
            Use(battle, InputAction.Skill);
            Assert.Equal((0, 0, false), Got());
            Use(battle, InputAction.TrueArts);
            Use(battle, InputAction.Skill);
            Assert.Equal((5_000, 0, false), Got());
            Use(battle, InputAction.Arts);
            battle.Play(Of(battle).Until - 12);
            Use(battle, InputAction.Skill);
            Assert.Equal((0, (10_000, 1_000, true)), (Of(battle).Stage, Got()));
        }

        /// <summary>A moment that only brings something in the state is not of use outside of it, so its "once" is kept.</summary>
        [Fact]
        public void AMomentAsksToo()
        {
            var moment = new MomentConfig { When = Moment.AllyFell, OncePerFight = true, Effects = new[] { new EffectConfig { Id = 6, Kind = EffectKind.GaugeGift, Target = EffectTarget.Self, Amount = 7_000, Stage = 1 } } };
            BattleSetup setup = Kit.Setup(new[] { Kaeda with { Moments = new[] { moment } }, Kit.Unit, Kit.Unit }, Rock);
            Battle battle = Start(setup: setup);
            void Falls(int unit)
            {
                battle.State.Units[0].Gauge.Milli = 0;
                battle.State.Units[unit].Health = 0;
                battle.Step();
            }

            Falls(1);
            Assert.Equal((0L, 0L), (battle.State.Units[0].Gauge.Milli, battle.State.Units[0].Moments.Spent));
            Use(battle, InputAction.TrueArts);
            Falls(2);
            Assert.Equal((7_000L, 1L), (battle.State.Units[0].Gauge.Milli, battle.State.Units[0].Moments.Spent));
        }

        /// <summary>A light while it burns, and a lift with nothing to lift, are of no use: the "once" is kept for the time when they are.</summary>
        [Fact]
        public void AMomentIsNotSpentForNothing()
        {
            foreach (EffectConfig effect in new[] { Light, Raise })
            {
                for (int stage = 0; stage <= StanceState.Most; stage++)
                {
                    var moment = new MomentConfig { When = Moment.AllyFell, OncePerFight = true, Effects = new[] { effect } };
                    Battle battle = Start(setup: Kit.Setup(new[] { Kaeda with { Moments = new[] { moment } }, Kit.Unit, Kit.Unit }, Rock));
                    if (stage > 0) (battle.State.Units[0].Stance.Stage, battle.State.Units[0].Stance.Until) = (stage, Long);
                    battle.State.Units[1].Health = 0;
                    battle.Step();
                    bool isOfUse = stage == (effect == Light ? 0 : 1);
                    Assert.Equal((isOfUse ? stage + 1 : stage, isOfUse ? 1L : 0L), (battle.State.Units[0].Stance.Stage, battle.State.Units[0].Moments.Spent));
                }
            }
        }

        /// <summary>
        /// Two abilities on one button are two things to a player, each with a text of its own. So each has a first use of its own: the light does not use up that of
        /// the blow, and a second state does not give it back.
        /// </summary>
        [Fact]
        public void EachHasItsOwnFirstUse()
        {
            EffectConfig first = new EffectConfig { Id = 6, Kind = EffectKind.GaugeGift, Target = EffectTarget.OtherAllies, Amount = 5_000, OnlyIf = new EffectCondition { Kind = ConditionKind.FirstUse } };
            Battle battle = Start(Kaeda with { Actions = new[] { Ignite with { Effects = new[] { Light, first } }, Blow with { Effects = new[] { first } } } });
            long Now() => battle.State.Units[1].Gauge.Milli;
            Use(battle, InputAction.TrueArts);
            Assert.Equal(5_000, Now());
            Use(battle, InputAction.TrueArts);
            Assert.Equal(10_000, Now());
            Use(battle, InputAction.TrueArts);
            battle.Play(Of(battle).Until);
            Use(battle, InputAction.TrueArts);
            Assert.Equal(1, Of(battle).Stage);
            Use(battle, InputAction.TrueArts);
            Assert.Equal(10_000, Now());
        }

        /// <summary>Both are asked: the stage and the question.</summary>
        [Fact]
        public void AStageAndAQuestion()
        {
            EffectCondition healthy = new EffectCondition { Kind = ConditionKind.OwnHealthAtLeast, ShareBp = 5_000 };
            EffectConfig gift = new EffectConfig { Id = 6, Kind = EffectKind.GaugeGift, Target = EffectTarget.OtherAllies, Amount = 5_000, Stage = 1, OnlyIf = healthy };
            foreach ((bool lit, long health, bool holds) in new[] { (true, 1_000L, true), (true, 499, false), (false, 1_000, false) })
            {
                Battle battle = Start(Kaeda with { Passives = new[] { Strong with { OnlyIf = healthy } }, Actions = new[] { Ignite, Kit.Action(ActionSlot.Skill, 13) with { Area = Everywhere, Effects = new[] { gift } } } });
                if (lit) Use(battle, InputAction.TrueArts);
                battle.State.Units[0].Health = health;
                Use(battle, InputAction.Skill);
                Assert.Equal((holds ? 5_000L : 0, holds ? 2_500L : 0), (battle.State.Units[1].Gauge.Milli, battle.State.Units[0].Stats[StatKind.AttackUp]));
            }
        }

        // ---- Waves, falls, Continue

        [Fact]
        public void WavesAndFall()
        {
            BattleSetup setup = Kit.Setup(new[] { Kaeda, Kit.Unit }, Rock);
            setup = setup with { Waves = new[] { setup.Waves[0], setup.Waves[0] } };
            Battle battle = Start(setup: setup);
            Use(battle, InputAction.TrueArts);
            Use(battle, InputAction.Arts);
            var before = Of(battle);
            battle.State.Units[2].Health = 0;
            battle.Step();
            Assert.Equal((1, before, (2_500L, 3_500L, 1_000L)), (battle.State.Wave, Of(battle), Gives(battle)));
            // Only one of each: the next wave does not give the passives again.
            Assert.Equal((2, 1), (battle.State.Units[0].Status.Running.Count, battle.State.Units[0].Gauge.Generators.Count));

            battle.State.Units[0].Health = 0;
            battle.Step();
            Assert.Equal((0, 0), Of(battle));
            Assert.Equal((0, 0), (battle.State.Units[0].Status.Running.Count, battle.State.Units[0].Gauge.Generators.Count));

            // Whoever is called back stands without it, and may light it again.
            battle.State.Units[0].ReviveHealth = 500;
            battle.Step();
            Assert.Equal((true, (0, 0), (0L, 0L, 0L)), (battle.State.Units[0].Alive, Of(battle), Gives(battle)));
            Use(battle, InputAction.TrueArts);
            Assert.Equal((1, (2_500L, 0L, 1_000L)), (Of(battle).Stage, Gives(battle)));
        }

        /// <summary>After a defeat by falls it is gone, after one by time it goes on: nobody has fallen, and no tick has passed.</summary>
        [Fact]
        public void Continue()
        {
            foreach (bool byTime in new[] { false, true })
            {
                BattleConfig rules = Kit.Config with { Flow = Kit.Config.Flow with { TimeLimitTicks = 30 } };
                Battle battle = FightKit.Start(Kit.Setup(new[] { Kaeda }, Rock).ByHand(), config: rules);
                Use(battle, InputAction.TrueArts);
                var before = Of(battle);
                if (!byTime) battle.State.Units[0].Health = 0;
                battle.Play();
                Assert.Equal(BattleOutcome.Defeat, battle.State.Outcome);
                battle.Step(new[] { BattleInput.Continue(battle.State.Tick + 1, 0) });
                Assert.Equal(byTime ? before : (0, 0), Of(battle));
            }
        }

        // ---- What the view is told

        [Fact]
        public void Events()
        {
            (BattleEventType, int, int, int, long, long)[] Told(List<BattleEvent> events) => events
                .Where(e => e.Type is BattleEventType.StanceStarted or BattleEventType.StanceRaised or BattleEventType.StanceEnded)
                .Select(e => (e.Type, e.Source, e.Target, e.Kind, e.Amount, e.Extra)).ToArray();

            Battle battle = Start();
            Assert.Empty(Told(Use(battle, InputAction.Arts)));
            Assert.Equal(new[] { (BattleEventType.StanceStarted, 0, 0, 1, (long)Long, 0L) }, Told(Use(battle, InputAction.TrueArts)));
            int until = Of(battle).Until;
            int at = battle.State.Tick + 1;
            Assert.Equal(new[] { (BattleEventType.StanceRaised, 0, 0, 2, (long)(until - at), 0L) }, Told(Use(battle, InputAction.Arts)));
            Assert.Empty(Told(Use(battle, InputAction.Arts)));
            List<BattleEvent> rest = battle.Play(until + 100);
            Assert.Equal(new[] { (BattleEventType.StanceEnded, 0, 0, 2, 0L, 0L) }, Told(rest));
            Assert.Equal(until, rest.Single(e => e.Type == BattleEventType.StanceEnded).Tick);

            // A fall says it too, before it says that she fell.
            Use(battle, InputAction.TrueArts);
            battle.State.Units[0].Health = 0;
            battle.Step();
            BattleEventType[] types = battle.Events.All().Select(e => e.Type).ToArray();
            Assert.True(Array.IndexOf(types, BattleEventType.StanceEnded) is >= 0 and var ended && ended < Array.IndexOf(types, BattleEventType.UnitDied));
        }

        // ---- The same everywhere

        /// <summary>500 random fights with taps, in which everybody can light the state: twice the same, tick by tick.</summary>
        [Fact]
        public void RandomBattles()
        {
            int lit = 0, raised = 0, other = 0;
            for (int number = 0; number < 500; number++)
            {
                ulong[] Play(bool count)
                {
                    var random = new RandomBattle(number);
                    BattleSetup setup = random.Setup with { Players = random.Setup.Players.Select(player => player with { Unit = WithState(player.Unit), Auto = new AutoSetup { Modes = AutoBench.AllOn } }).ToArray() };
                    Battle battle = FightKit.Start(setup, random.Seed);
                    ILookup<int, BattleInput> taps = random.Inputs.ToLookup(input => input.Tick);
                    var hashes = new List<ulong>();
                    for (int tick = 1; tick <= random.Ticks; tick++)
                    {
                        battle.Step(taps[tick].ToArray());
                        hashes.Add(battle.StateHash());
                        if (!count) continue;
                        lit += battle.Events.All(BattleEventType.StanceStarted).Length;
                        raised += battle.Events.All(BattleEventType.StanceRaised).Length;
                        other += battle.Events.All(BattleEventType.ActionStarted).Count(e => e.ActionId == 11);
                    }

                    return hashes.ToArray();
                }

                Assert.Equal(Play(true), Play(false));
            }

            Assert.True(lit > 500 && raised > 100 && other > 100, $"lit {lit}, raised {raised}, other action {other}");
        }

        /// <summary>The skill lights it for 3 seconds and hits hard in it, an item raises it.</summary>
        private static UnitConfig WithState(UnitConfig unit) => unit with
        {
            Passives = unit.Passives.Concat(Kaeda.Passives).ToArray(),
            Actions = unit.Actions.Where(action => action.Slot != ActionSlot.Skill && action.Slot != ActionSlot.Equip1).Concat(new[]
            {
                Ignite with { Slot = ActionSlot.Skill, GaugeCostMilli = 0, CooldownTicks = 40, Effects = new[] { Light with { DurationTicks = 3 * Second } } },
                Blow with { Slot = ActionSlot.Skill, GaugeCostMilli = 0, CooldownTicks = 40 },
                Slash with { Slot = ActionSlot.Equip1, GaugeCostMilli = 0, CooldownTicks = 50 },
            }).ToArray(),
        };

        /// <summary>Two fights that differ only in the state, its time or in which of two actions runs, are two fights.</summary>
        [Fact]
        public void InTheHash()
        {
            BattleState state = Kit.Context().State;
            var seen = new HashSet<ulong> { StateHasher.Of(state) };
            foreach (UnitState unit in state.Units)
            {
                for (int stage = 1; stage <= StanceState.Most; stage++)
                    for (int until = 0; until < 5; until++)
                    {
                        (unit.Stance.Stage, unit.Stance.Until) = (stage, until);
                        Assert.True(seen.Add(StateHasher.Of(state)));
                    }

                (unit.Stance.Stage, unit.Stance.Until) = (0, 0);
                unit.Action.InStance = true;
                Assert.True(seen.Add(StateHasher.Of(state)));
                unit.Action.InStance = false;
            }

            Assert.Contains(StateHasher.Of(state), seen);
        }
    }
}
