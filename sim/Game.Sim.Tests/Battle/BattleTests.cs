using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using static Game.Sim.Tests.FightKit;

namespace Game.Sim.Tests
{
    /// <summary>The six modules together, as the game plays them.</summary>
    public partial class BattleTests
    {
        [Fact]
        public void FullFight()
        {
            Battle won = Start();
            List<BattleEvent> events = won.Events.All().ToList();
            events.AddRange(won.Play());
            Assert.Equal((BattleOutcome.Victory, 2, 0), (won.State.Outcome, won.State.Wave, won.State.Continues));
            Assert.Equal(
                new[]
                {
                    (BattleEventType.BattleStarted, 0), (BattleEventType.WaveStarted, 0), (BattleEventType.WaveCleared, 0), (BattleEventType.WaveStarted, 1),
                    (BattleEventType.WaveCleared, 1), (BattleEventType.WaveStarted, 2), (BattleEventType.BattleEnded, (int)BattleOutcome.Victory),
                },
                events.Where(e => e.Type <= BattleEventType.BattleContinued).Select(e => (e.Type, e.Kind)));
            Assert.All(won.State.Units.Skip(4), enemy => Assert.False(enemy.Alive));

            // It was a real fight: every module had its part, and every kind of action was used.
            foreach (BattleEventType type in new[]
            {
                BattleEventType.Hit, BattleEventType.EtherDropped, BattleEventType.GaugeChanged, BattleEventType.Broken, BattleEventType.BreakRecovered,
                BattleEventType.BossOrbFilled, BattleEventType.StatusLanded, BattleEventType.StatusResisted, BattleEventType.DamageOverTime,
                BattleEventType.BarrierAbsorbed, BattleEventType.CoverRedirected, BattleEventType.Healed, BattleEventType.TauntStarted,
            })
                Assert.Contains(events, e => e.Type == type);
            Assert.Equal(
                new[] { ActionSlot.Basic, ActionSlot.Skill, ActionSlot.Arts, ActionSlot.TrueArts, ActionSlot.Equip1 },
                events.Where(e => e.Type == BattleEventType.ActionStarted && e.Source < 4).Select(e => (ActionSlot)e.Kind).Distinct().OrderBy(slot => slot));

            Battle lost = Start(Setup(strengthBp: 100_000));
            events = lost.Play();
            Assert.Equal(BattleOutcome.Defeat, lost.State.Outcome);
            Assert.All(lost.State.Units.Take(4), unit => Assert.False(unit.Alive));
            Assert.Equal((int)BattleOutcome.Defeat, Assert.Single(events, e => e.Type == BattleEventType.BattleEnded).Kind);
        }

        // ---- Inputs

        /// <summary>One attacker with every action against a boss that never falls. Cost and answer of each action of section 6.3.</summary>
        [Theory]
        [InlineData(InputAction.Skill, 0, 360)]
        [InlineData(InputAction.Arts, 100_000, 0)]
        [InlineData(InputAction.TrueArts, 200_000, 0)]
        [InlineData(InputAction.SuperArts, 300_000, 0)]
        [InlineData(InputAction.Equip1, 0, 900)]
        [InlineData(InputAction.Equip2, 0, 1_200)]
        [InlineData(InputAction.Equip3, 0, 1_800)]
        public void InputRules(InputAction action, int gauge, int cooldown)
        {
            ActionSlot slot = ActionSlot.Skill + (int)action;
            Battle battle = Duel(Everything);
            UnitState unit = battle.State.Units[0];

            // Too little gauge: refused, logged, and nothing is taken.
            unit.Gauge.Milli = Math.Max(0, gauge - 1);
            if (gauge > 0) Assert.Equal(ActionRefusal.NotEnoughGauge, Tap(battle, action));
            Assert.Equal(Math.Max(0, gauge - 1), unit.Gauge.Milli);

            unit.Gauge.Milli = unit.Gauge.MaxMilli;
            Assert.Equal(ActionRefusal.None, Tap(battle, action));
            int tapped = battle.State.Tick;
            Assert.Equal((300_000L - gauge, slot), (unit.Gauge.Milli, unit.Action.Slot));
            Assert.Equal(cooldown == 0 ? tapped : tapped + cooldown, unit.Action.ReadyAt(slot));
            // Arts have no cooldown that could end.
            Assert.Empty(battle.Events.All(BattleEventType.CooldownReady));

            // One thing at a time.
            Assert.Equal(ActionRefusal.Busy, Tap(battle, action));
            battle.Play(tapped + 60);
            unit.Gauge.Milli = unit.Gauge.MaxMilli;
            Assert.Equal(cooldown == 0 ? ActionRefusal.None : ActionRefusal.OnCooldown, Tap(battle, action));
            if (cooldown == 0) return;
            List<BattleEvent> events = battle.Play(tapped + cooldown);
            Assert.Equal((int)slot, Assert.Single(events, e => e.Type == BattleEventType.CooldownReady && e.Source == 0).Kind);
            Assert.Equal(ActionRefusal.None, Tap(battle, action));
        }

        [Fact]
        public void WrongInputsAreLoggedAndChangeNothing()
        {
            // One spare tick for the unit to be found, then every wrong input there is.
            BattleInput[] wrong =
            {
                new BattleInput(1, 0, 0, InputAction.Skill, 1), new BattleInput(1, 0, 0, InputAction.Skill, -2),
                new BattleInput(1, 0, 0, InputAction.Skill, int.MinValue), new BattleInput(1, 0, 0, InputAction.Skill, int.MaxValue),
                new BattleInput(0, 0, 0, InputAction.Skill), new BattleInput(2, 0, 0, InputAction.Skill), new BattleInput(1, 1, 0, InputAction.Skill),
                new BattleInput(1, 0, 1, InputAction.Skill), new BattleInput(1, -1, -1, InputAction.Skill), new BattleInput(1, 0, 0, (InputAction)(-1)),
                new BattleInput(1, 0, 0, (InputAction)77), new BattleInput(1, 0, 0, InputAction.SetAuto, 15), new BattleInput(1, 0, 0, InputAction.SetAuto, int.MinValue),
                new BattleInput(1, 0, 0, InputAction.SetAutoArts, 3), new BattleInput(1, 0, 0, InputAction.SetAutoArts, -1), BattleInput.Continue(1, 0),
            };
            Battle quiet = Duel(Everything);
            quiet.Step();
            foreach (BattleInput input in wrong)
            {
                Battle battle = Duel(Everything);
                battle.Step(new[] { input });
                BattleEvent refused = Assert.Single(battle.Events.All(BattleEventType.InputRejected));
                Assert.Equal((int)input.Action, refused.Amount);
                Assert.NotEqual(0, refused.Kind);
                Assert.Equal(quiet.StateHash(), battle.StateHash());
            }
        }

        // The enemy fell in the tick before the tap: no fault of the player.
        [Fact]
        public void ATapAtSomebodyWhoJustFellGoesToTheNearest()
        {
            Battle battle = Start(Kit.Setup(new[] { Everything }, Kit.Unit, Kit.Boss).ByHand());
            battle.State.Units[1].Health = 0;
            battle.Step();
            Assert.Equal(ActionRefusal.None, Tap(battle, InputAction.Skill, target: 0));
            Assert.Equal(2, battle.State.Units[0].Action.Target);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void ConfigDecidesWhetherASkillStopsTheBasicAttack(bool cancels)
        {
            BattleConfig config = Kit.Config with { Flow = Kit.Config.Flow with { SkillCancelsBasic = cancels } };
            Battle battle = Battle.Create(config, Kit.Setup(new[] { Everything }, Dummy).ByHand(), 1);
            while (battle.State.Units[0].Action.Phase != ActionPhase.Performing && battle.State.Tick < 1_000) battle.Step();
            Assert.Equal(cancels ? ActionRefusal.None : ActionRefusal.Busy, Tap(battle, InputAction.Skill));
            Assert.Equal(cancels ? ActionSlot.Skill : ActionSlot.Basic, battle.State.Units[0].Action.Slot);
        }

        /// <summary>An item for one ally: the ally that was chosen, else the one the item chooses (design add-on C4).</summary>
        [Fact]
        public void ItemOnChosenAlly()
        {
            ActionConfig potion = Kit.Action(ActionSlot.Equip1) with
            {
                Hits = Array.Empty<HitConfig>(),
                Effects = new[] { Heal(1, 1_000, EffectTarget.LowestHealthAlly) },
                CooldownTicks = 600,
            };
            Battle Ready(ActionConfig item)
            {
                Battle battle = Start(Kit.Setup(new[] { Quiet(item), Quiet(), Quiet(), Quiet() }, Dummy).ByHand());
                for (int i = 0; i < 4; i++) battle.State.Units[i].Health = 500 + (i * 100);
                battle.State.Units[3].Health = 0;
                battle.Step();
                return battle;
            }

            int HealedBy(Battle battle, int target)
            {
                Assert.Equal(ActionRefusal.None, Tap(battle, InputAction.Equip1, target: target));
                return Assert.Single(battle.Events.All(BattleEventType.Healed)).Target;
            }

            Assert.Equal(2, HealedBy(Ready(potion), 2));
            Assert.Equal(1, HealedBy(Ready(potion), 1));
            Assert.Equal(0, HealedBy(Ready(potion), BattleInput.AnyTarget));

            foreach (int wrong in new[] { 3, 4, -2 })
            {
                Battle battle = Ready(potion);
                Assert.Equal(ActionRefusal.BadTarget, Tap(battle, InputAction.Equip1, target: wrong));
                Assert.Equal(0, battle.State.Units[0].Action.ReadyAt(ActionSlot.Equip1)); // still there to be used
            }

            // It names a race: nobody else may be chosen, and the item does not choose anybody else either.
            Battle picky = Ready(potion with { Effects = new[] { potion.Effects[0] with { OnlyRace = Race.God } } });
            Assert.Equal(ActionRefusal.BadTarget, Tap(picky, InputAction.Equip1, target: 1));

            // To bring somebody back it must be one who is down.
            ActionConfig feather = potion with { Effects = new[] { new EffectConfig { Kind = EffectKind.Revive, Target = EffectTarget.LowestHealthAlly, RateBp = 5_000 } } };
            Battle down = Ready(feather);
            Assert.Equal(ActionRefusal.BadTarget, Tap(down, InputAction.Equip1, target: 1));
            Assert.Equal(ActionRefusal.None, Tap(down, InputAction.Equip1, target: 3));
            Assert.Equal(500, down.State.Units[3].Health);

            // An item that strikes still names an enemy, and the choice of an ally stands apart from who is struck.
            Battle bomb = Ready(potion with { Effects = Array.Empty<EffectConfig>(), Hits = new[] { new HitConfig { RateBp = 100 } }, Area = new AreaSpec { Shape = AreaShape.All } });
            Assert.Equal(ActionRefusal.BadTarget, Tap(bomb, InputAction.Equip1, target: 1));
            Assert.Equal(ActionRefusal.None, Tap(bomb, InputAction.Equip1, target: 0));
        }

        // ---- Waves and Continue

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void SkillsReadyEachWave(bool ready)
        {
            BattleConfig config = Kit.Config with { Flow = Kit.Config.Flow with { SkillsReadyAtWaveStart = ready } };
            UnitConfig unit = Quiet(Help(ActionSlot.Skill, 100), Help(ActionSlot.Equip1, 100));
            BattleSetup setup = Kit.Setup(new[] { unit, unit }) with { Waves = new[] { Kit.Wave(Dummy), Kit.Wave(Dummy), Kit.Wave(Dummy) } };
            Battle battle = Battle.Create(config, setup.ByHand(), 1);
            for (int wave = 0; wave < 3; wave++)
            {
                Assert.Equal(wave == 0 || ready ? ActionRefusal.None : ActionRefusal.OnCooldown, Tap(battle, InputAction.Skill, 1));
                battle.Play(battle.State.Tick + 5);
                Assert.Equal(wave == 0 ? ActionRefusal.None : ActionRefusal.OnCooldown, Tap(battle, InputAction.Equip1, 1)); // items are not
                battle.State.Units[2 + wave].Health = 0;
                battle.Step();
            }

            Assert.Equal(BattleOutcome.Victory, battle.State.Outcome);
        }

        [Fact]
        public void Continue()
        {
            Battle battle = Start(Setup(strengthBp: 100_000));
            battle.Play();
            Assert.Equal((BattleOutcome.Defeat, 0, false), (battle.State.Outcome, battle.State.Continues, battle.State.BonusGoalsFailed));
            int ended = battle.State.Tick, wave = battle.State.Wave;
            ulong hash = battle.StateHash();
            long[] enemies = battle.State.Units.Skip(4).Select(unit => unit.Health).ToArray();

            // Nothing else wakes it: no input, a tap, a Continue for another tick or from a stranger.
            foreach (BattleInput[] inputs in new[]
            {
                Array.Empty<BattleInput>(), new[] { new BattleInput(ended + 1, 0, 0, InputAction.Skill) }, new[] { BattleInput.Continue(ended, 0) },
                new[] { BattleInput.Continue(ended + 1, 5) },
            })
            {
                battle.Step(inputs);
                Assert.Equal((ended, hash, 0), (battle.State.Tick, battle.StateHash(), battle.Events.Count));
            }

            battle.Step(new[] { BattleInput.Continue(ended + 1, 0), BattleInput.Continue(ended + 1, 0) });
            Assert.Equal((BattleOutcome.Running, ended + 1, wave, 1, true), (battle.State.Outcome, battle.State.Tick, battle.State.Wave, battle.State.Continues, battle.State.BonusGoalsFailed));
            Assert.Equal(BattleEventType.BattleContinued, battle.Events[0].Type);
            Assert.Equal(new[] { 0, 1, 2, 3 }, battle.Events.All(BattleEventType.UnitRevived).Select(e => e.Target));
            Assert.All(battle.Events.All(BattleEventType.UnitRevived), e => Assert.Equal(6_400, e.Amount));
            Assert.Empty(battle.Events.All(BattleEventType.InputRejected));
            Assert.Equal(enemies.Select(health => health > 0), battle.State.Units.Skip(4).Select(unit => unit.Alive));

            // It can be lost and gone on with again.
            foreach (UnitState unit in battle.State.Units.Take(4)) unit.Health = 0;
            battle.Step();
            Assert.Equal((BattleOutcome.Defeat, 1), (battle.State.Outcome, battle.State.Continues));
            battle.Step(new[] { BattleInput.Continue(battle.State.Tick + 1, 0) });
            Assert.Equal((BattleOutcome.Running, 2), (battle.State.Outcome, battle.State.Continues));

            // The config decides how much and whether the goals are lost.
            BattleConfig half = Kit.Config with { Flow = Kit.Config.Flow with { ContinueHealBp = 5_000, ContinueFailsBonusGoals = false } };
            Battle other = Start(Setup(strengthBp: 100_000), config: half);
            other.Play();
            other.Step(new[] { BattleInput.Continue(other.State.Tick + 1, 0) });
            Assert.Equal((1, false), (other.State.Continues, other.State.BonusGoalsFailed));
            Assert.All(other.Events.All(BattleEventType.UnitRevived), e => Assert.Equal(3_200, e.Amount));
        }

        [Fact]
        public void PassivesReachEnemiesOfEveryWaveAndThoseOfEnemiesLeaveWithThem()
        {
            EffectConfig weaken = Buff(1, StatKind.DefenseDown, 1_000, SimInfo.Forever) with { Target = EffectTarget.AllEnemies };
            EffectConfig curse = Buff(2, StatKind.AttackDown, 700, SimInfo.Forever) with { Target = EffectTarget.AllEnemies };
            EffectConfig own = Buff(3, StatKind.AttackUp, 500, SimInfo.Forever) with { Target = EffectTarget.AllAllies, CanStack = true };
            EffectConfig bleed = new EffectConfig { Id = 4, Kind = EffectKind.Ailment, StatusKind = StatusKind.Bleed, Target = EffectTarget.AllEnemies };
            BattleSetup setup = Kit.Setup(new[] { Quiet() with { Passives = new[] { weaken, own } }, Quiet() }) with
            {
                Waves = new[] { Kit.Wave(Dummy with { Passives = new[] { curse, bleed } }), Kit.Wave(Dummy, Dummy) },
            };
            Battle battle = Start(setup);
            StatSheet Of(int unit) => battle.State.Units[unit].Stats;
            Assert.Equal((1_000L, 0L), (Of(2)[StatKind.DefenseDown], Of(3)[StatKind.DefenseDown]));
            Assert.Equal((700L, 700L, 500L, 500L), (Of(0)[StatKind.AttackDown], Of(1)[StatKind.AttackDown], Of(0)[StatKind.AttackUp], Of(1)[StatKind.AttackUp]));

            battle.State.Units[2].Health = 0;
            battle.Step();
            Assert.Equal(1, battle.State.Wave);
            Assert.Equal((1_000L, 1_000L), (Of(3)[StatKind.DefenseDown], Of(4)[StatKind.DefenseDown]));
            Assert.Equal((0L, 0L, 500L, 500L), (Of(0)[StatKind.AttackDown], Of(1)[StatKind.AttackDown], Of(0)[StatKind.AttackUp], Of(1)[StatKind.AttackUp]));
            Assert.Equal(2, battle.Events.All(BattleEventType.BuffEnded).Length);
            Assert.True(battle.State.Units[0].Status.Has(StatusKind.Bleed)); // until it is cleansed
        }

        // ---- Bosses and enemies

        /// <summary>Skills on every tick they are ready, two seconds of warning, and the big attack exactly at the end of it.</summary>
        [Theory]
        [InlineData(20)]
        [InlineData(200)] // longer than the warning: the skill gives way
        public void WarningIsKept(int skillLength)
        {
            UnitConfig boss = Dummy with
            {
                Actions = new[]
                {
                    Kit.Action(ActionSlot.Basic), Kit.Action(ActionSlot.Skill) with { DurationTicks = skillLength, CooldownTicks = 1, ReachMilli = 20_000 },
                    // Out of reach for a melee boss: it does not walk first.
                    Kit.Action(ActionSlot.BossAttack) with { Area = new AreaSpec { Shape = AreaShape.Line }, DurationTicks = 30 },
                },
            };
            Battle battle = Start(Kit.Setup(new[] { Quiet() with { MaxHealth = 1_000_000_000 } }, boss));
            List<BattleEvent> events = battle.Play(3_000);
            int[] warnings = events.Where(e => e.Type == BattleEventType.BossWarning).Select(e => e.Tick).ToArray();
            int[] attacks = events.Where(e => e.Type == BattleEventType.ActionStarted && e.Kind == (int)ActionSlot.BossAttack).Select(e => e.Tick).ToArray();
            Assert.Equal(3, warnings.Length);
            Assert.Equal(warnings.Select(tick => tick + 60), attacks);
            foreach (int warning in warnings)
                Assert.DoesNotContain(events, e => e.Type == BattleEventType.ActionStarted && e.Kind == (int)ActionSlot.Skill && e.Tick >= warning && e.Tick < warning + 60);
            Assert.Contains(events, e => e.Type == BattleEventType.ActionStarted && e.Kind == (int)ActionSlot.Skill && e.Tick > attacks[0]);
        }

        [Fact]
        public void EnemiesUseAllTheirSkills()
        {
            UnitConfig enemy = Dummy with
            {
                IsBoss = false,
                Actions = new[] { ActionSlot.Skill, ActionSlot.EnemySkill2, ActionSlot.EnemySkill4 }.Select(slot => Kit.Action(slot) with { ReachMilli = 20_000 }).ToArray(),
            };
            Battle battle = Start(Kit.Setup(new[] { Quiet() with { MaxHealth = 1_000_000_000 } }, enemy));
            var counts = battle.Play(1_000).Where(e => e.Type == BattleEventType.ActionStarted).GroupBy(e => (ActionSlot)e.Kind).ToDictionary(g => g.Key, g => g.Count());
            Assert.Equal(new[] { ActionSlot.Skill, ActionSlot.EnemySkill2, ActionSlot.EnemySkill4 }, counts.Keys.OrderBy(slot => slot));
            Assert.All(counts.Values, count => Assert.InRange(count, 15, 60));

            battle.State.Units[1].Status.Running.Add(new RunningEffect { Effect = Ailment(1, StatusKind.Seal, 0), Until = 5_000 });
            battle.State.Units[1].Status.Set(StatusKind.Seal, true);
            battle.Play(1_020); // the one under way
            Assert.DoesNotContain(battle.Play(1_200), e => e.Type == BattleEventType.ActionStarted);
        }

        /// <summary>Only what strikes one unit follows a taunt (ruling R22), at the start and when the first target falls.</summary>
        [Theory]
        [InlineData(AreaShape.Single, 2)]
        [InlineData(AreaShape.Box, 0)]
        [InlineData(AreaShape.Line, 0)]
        [InlineData(AreaShape.All, 0)]
        public void TauntOnlySingle(AreaShape shape, int expected)
        {
            ActionConfig strike = Kit.Action(ActionSlot.Basic) with
            {
                ReachMilli = 20_000,
                DurationTicks = 10,
                Area = new AreaSpec { Shape = shape, WidthMilli = 1, DepthMilli = 1 },
                Hits = new[] { new HitConfig { AtTick = 5, RateBp = 1 } },
            };
            BattleSetup setup = new BattleSetup
            {
                Players = new[] { At(Quiet(), 8_000, 0), At(Quiet(), 5_000, 0), At(Quiet(), 2_000, 0), At(Quiet(), 10_000, 0) },
                Waves = new[] { new WaveSetup { Enemies = new[] { At(Dummy with { IsBoss = false, Actions = new[] { strike } }, 18_000, 0) } } },
            };
            Battle battle = Start(setup);
            // The nearest falls while the strike at it is under way.
            battle.Step();
            Assert.Equal(3, battle.State.Units[4].Action.Target);
            Give(battle, new EffectConfig { Kind = EffectKind.Taunt, DurationTicks = 500 }, 2, 2);
            battle.State.Units[3].Health = 0;
            battle.Step();
            battle.Step();
            Assert.Equal(expected, battle.State.Units[4].Action.Target);
            // And the next one from its start.
            battle.Play(14);
            Assert.True(battle.State.Units[4].Action.StartTick > 5);
            Assert.Equal(expected, battle.State.Units[4].Action.Target);
        }

        /// <summary>Reach goes from edge to edge, both ways.</summary>
        [Fact]
        public void MeleeStopsAtBossEdge()
        {
            const int Half = 3_000, Reach = 1_500;
            UnitConfig Fighter(int half) => Dummy with
            {
                IsBoss = false,
                Movement = new MovementSpec { Style = MovementStyle.Melee, SpeedMilli = 200, HalfWidthMilli = half },
                Actions = new[] { Kit.Action(ActionSlot.Basic) },
            };
            int StopsAt(UnitConfig player, UnitConfig enemy, int who)
            {
                Battle battle = Start(new BattleSetup
                {
                    Players = new[] { At(player, 2_000, 2_000) },
                    Waves = new[] { new WaveSetup { Enemies = new[] { At(enemy, 14_000, 2_000) } } },
                });
                while (battle.State.Units[who].Action.Phase != ActionPhase.Performing && battle.State.Tick < 1_000) battle.Step();
                Assert.Equal(ActionPhase.Performing, battle.State.Units[who].Action.Phase);
                return battle.State.Units[1].Movement.X - battle.State.Units[0].Movement.X;
            }

            UnitConfig wall = Dummy with { Movement = new MovementSpec { HalfWidthMilli = Half } };
            Assert.Equal(Half + Reach, StopsAt(Fighter(0), wall, 0));
            Assert.Equal(Half + 500 + Reach, StopsAt(Fighter(500), wall, 0));
            Assert.Equal(Reach, StopsAt(Fighter(0), Dummy, 0));
            Assert.Equal(Half + Reach, StopsAt(Quiet(), Fighter(Half), 1)); // a giant does not step on its victim
        }

        // ---- Actions that never began

        [Fact]
        public void AnActionThatNeverBeganCostsNothing()
        {
            ActionConfig arts = Kit.Action(ActionSlot.Arts) with { GaugeCostMilli = 60_000 }, skill = Kit.Action(ActionSlot.Skill) with { CooldownTicks = 300 };
            BattleSetup setup = Kit.Setup(new[] { Quiet(arts, skill) with { BaseStats = new[] { new StatValue(StatKind.GaugeGainUp, 10_000) } } }, Dummy);
            foreach (InputAction action in new[] { InputAction.Arts, InputAction.Skill })
            {
                Battle battle = Start(setup.ByHand());
                UnitState unit = battle.State.Units[0];
                unit.Gauge.Milli = 70_000;
                Tap(battle, action);
                Assert.Equal(ActionPhase.Approaching, unit.Action.Phase); // out of reach
                Assert.Equal(action == InputAction.Arts ? 10_000 : 70_000, unit.Gauge.Milli);
                Give(battle, Ailment(1, StatusKind.Freeze, SimInfo.FullBp), 0, 1);
                battle.Step();
                Assert.Equal((ActionPhase.None, 70_000L), (unit.Action.Phase, unit.Gauge.Milli));
                Assert.Equal(action == InputAction.Skill ? 1 : 0, battle.Events.All(BattleEventType.CooldownReady).Length);
                Assert.True(unit.Action.ReadyAt(ActionSlot.Skill) <= battle.State.Tick);
            }
        }

        // ---- Where two modules meet

        /// <summary>Fallen in step 10, after step 8 has said which cooldowns are over: the skill is ready one tick later, and says so once.</summary>
        [Fact]
        public void ASkillGivenBackOnAFallIsReadyInTheNextTick()
        {
            // On its way since step 1, struck down in step 6 of the same tick.
            ActionConfig strike = Kit.Action(ActionSlot.Basic) with { ReachMilli = 20_000, DurationTicks = 100, Hits = new[] { new HitConfig { RateBp = 1_000_000 } } };
            Battle battle = Start(Kit.Setup(new[] { Quiet(Kit.Action(ActionSlot.Skill) with { CooldownTicks = 300 }), Quiet() }, Dummy with { Actions = new[] { strike } }).ByHand());
            UnitState unit = battle.State.Units[0];
            Tap(battle, InputAction.Skill);
            Assert.False(unit.Alive);
            Assert.Equal((int)CancelReason.Down, Assert.Single(battle.Events.All(BattleEventType.ActionCancelled)).Kind);
            Assert.Equal((ActionPhase.None, battle.State.Tick + 1), (unit.Action.Phase, unit.Action.ReadyAt(ActionSlot.Skill)));
            Assert.Empty(battle.Events.All(BattleEventType.CooldownReady));
            Assert.Single(battle.Play(battle.State.Tick + 10), e => e.Type == BattleEventType.CooldownReady);
        }

        /// <summary>No hits, but an effect on an enemy: it has to get there first.</summary>
        [Fact]
        public void AnEffectOnTheTargetNeedsReach()
        {
            ActionConfig curse = Kit.Action(ActionSlot.Skill) with
            {
                Hits = Array.Empty<HitConfig>(),
                Effects = new[] { Ailment(1, StatusKind.Curse, 100_000) with { Target = EffectTarget.HitTarget } },
                CooldownTicks = 300,
            };
            UnitConfig walker = Quiet(curse) with { Movement = new MovementSpec { SpeedMilli = 200 } };
            Battle battle = Start(Kit.Setup(new[] { walker }, Dummy).ByHand());
            Tap(battle, InputAction.Skill);
            Assert.Equal(ActionPhase.Approaching, battle.State.Units[0].Action.Phase);
            Assert.False(battle.State.Units[1].Status.HasAilment);
            while (!battle.State.Units[1].Status.Has(StatusKind.Curse) && battle.State.Tick < 200) battle.Step();
            Assert.True(battle.State.Units[1].Status.Has(StatusKind.Curse));
            Assert.InRange(battle.State.Units[1].Movement.X - battle.State.Units[0].Movement.X, 1, MovementTestRules.Spec.MeleeReachMilli);
        }

        /// <summary>A skill is aimed at an enemy, also one that heals somebody on the way. Only an item is dragged to an ally.</summary>
        [Fact]
        public void TheTargetOfASkillIsAlwaysAnEnemy()
        {
            ActionConfig drain = Kit.Action(ActionSlot.Skill) with { ReachMilli = 20_000, Effects = new[] { Heal(1, 1_000, EffectTarget.LowestHealthAlly) } };
            Battle battle = Start(Kit.Setup(new[] { Quiet(), Quiet(drain) }, Dummy, Dummy, Dummy).ByHand());
            battle.State.Units[0].Health = 100;
            battle.State.Units[1].Health = 800;
            Assert.Equal(ActionRefusal.None, Tap(battle, InputAction.Skill, unit: 1, target: 1)); // slot 1 is an ally as well
            Assert.Equal(0, Assert.Single(battle.Events.All(BattleEventType.Healed)).Target);
            Assert.Equal(3, Assert.Single(battle.Events.All(BattleEventType.Hit)).Target);
            battle.Play(20);
            // And slot 2 is nobody of ours.
            Battle other = Start(Kit.Setup(new[] { Quiet(), Quiet(drain) }, Dummy, Dummy, Dummy).ByHand());
            Assert.Equal(ActionRefusal.None, Tap(other, InputAction.Skill, unit: 1, target: 2));
        }

        /// <summary>He is gone when the item lands: it goes to who needs it most, instead of to nobody.</summary>
        [Fact]
        public void TheChosenAllyFallsBeforeTheItemLands()
        {
            ActionConfig potion = new ActionConfig
            {
                Slot = ActionSlot.Equip1,
                CooldownTicks = 900,
                DurationTicks = 10,
                EffectsAtTick = 5,
                Effects = new[] { Heal(1, 1_000, EffectTarget.LowestHealthAlly) },
            };
            Battle battle = Start(Kit.Setup(new[] { Quiet(potion), Quiet(), Quiet() }, Dummy).ByHand());
            battle.State.Units[1].Health = 700;
            battle.State.Units[2].Health = 500;
            Assert.Equal(ActionRefusal.None, Tap(battle, InputAction.Equip1, target: 1));
            battle.State.Units[1].Health = 0;
            BattleEvent healed = Assert.Single(battle.Play(20), e => e.Type == BattleEventType.Healed);
            Assert.Equal((2, 100L), (healed.Target, healed.Amount));
            Assert.False(battle.State.Units[1].Alive);
        }

        /// <summary>Who takes the hit decides whether it hurts, not who it was meant for.</summary>
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void TheDefenderDecidesWhetherAHitHurts(bool defenderIsImmune)
        {
            UnitConfig immune = Dummy with { Break = new BreakSpec { DamageOnlyFrom = DamageType.Magic } };
            ActionConfig strike = Kit.Action(ActionSlot.Skill) with { ReachMilli = 20_000 };
            Battle battle = Start(Kit.Setup(new[] { Quiet(strike) }, defenderIsImmune ? Dummy : immune, defenderIsImmune ? immune : Dummy).ByHand());
            Give(battle, new EffectConfig { Kind = EffectKind.Cover, DurationTicks = 100 }, 1, 2);
            Tap(battle, InputAction.Skill, target: 0);
            BattleEvent hit = Assert.Single(battle.Events.All(BattleEventType.Hit));
            Assert.Equal((2, defenderIsImmune), (hit.Target, (hit.Flags & HitFlags.Immune) != 0));
            Assert.Equal(defenderIsImmune, hit.Amount == 0);
        }

        /// <summary>Ranged units keep their distance from the edge of a giant, and not from his middle.</summary>
        [Theory]
        [InlineData(0, 3_000)] // comes as near as its reach
        [InlineData(12_000, 7_000)] // backs off
        public void RangedStaysAwayFromTheEdge(int from, int rest)
        {
            UnitConfig archer = Quiet() with { Movement = new MovementSpec { Style = MovementStyle.Ranged, SpeedMilli = 200 } };
            Battle battle = Start(new BattleSetup
            {
                Players = new[] { At(archer, from, 0) },
                Waves = new[] { new WaveSetup { Enemies = new[] { At(Dummy with { Movement = new MovementSpec { HalfWidthMilli = 3_000 } }, 18_000, 0) } } },
            });
            battle.Play(100);
            Assert.Equal(rest, battle.State.Units[0].Movement.X);
        }

        /// <summary>The player goes on, and not one of his units: it counts without a unit in slot 0 as well.</summary>
        [Fact]
        public void ContinueNeedsNoUnitInTheFirstSlot()
        {
            BattleSetup setup = Kit.Setup(new[] { Quiet() }, Dummy);
            setup.Players[0] = setup.Players[0] with { PlayerSlot = 1, UnitSlot = 2 };
            Battle battle = Start(setup);
            battle.State.Units[0].Health = 0;
            battle.Step();
            Assert.Equal(BattleOutcome.Defeat, battle.State.Outcome);
            battle.Step(new[] { BattleInput.Continue(2, 1) });
            Assert.Equal((BattleOutcome.Running, 1), (battle.State.Outcome, battle.State.Continues));
            Assert.Empty(battle.Events.All(BattleEventType.InputRejected));
            // And one too many, or from a stranger, is logged once.
            foreach ((int player, int tick, ActionRefusal reason) in new[] { (1, 3, ActionRefusal.NotDefeated), (0, 4, ActionRefusal.NoSuchUnit), (1, 9, ActionRefusal.WrongTick) })
            {
                battle.Step(new[] { BattleInput.Continue(tick, player) });
                Assert.Equal((-1, (int)reason), (Assert.Single(battle.Events.All(BattleEventType.InputRejected)).Source, battle.Events.All(BattleEventType.InputRejected)[0].Kind));
            }
        }

        // ---- Short ways

        /// <summary>Takes hits for ever and does nothing.</summary>
        private static UnitConfig Dummy => Kit.Boss with { MaxHealth = 1_000_000_000, Break = new BreakSpec() };

        private static UnitConfig Quiet(params ActionConfig[] actions) => Kit.Unit with { Actions = actions };

        private static ActionConfig Help(ActionSlot slot, int cooldown) =>
            new ActionConfig { Slot = slot, CooldownTicks = cooldown, DurationTicks = 3, Effects = new[] { Buff(9, StatKind.AttackUp, 1, 5) } };

        /// <summary>An ascended unit with every action, in reach from the start.</summary>
        private static UnitConfig Everything => Kit.Unit with
        {
            Tier = UnitTier.Ascended,
            Actions = new[] { (0, 40), (0, 360), (100, 0), (200, 0), (300, 0), (0, 900), (0, 1_200), (0, 1_800) }.Select((cost, i) =>
                Kit.Action((ActionSlot)i) with { ReachMilli = 20_000, GaugeCostMilli = cost.Item1 * 1_000, CooldownTicks = cost.Item2 }).ToArray(),
        };

        private static Battle Duel(UnitConfig unit) => Start(Kit.Setup(new[] { unit }, Dummy).ByHand());

        /// <summary>One tick with this tap. Gives the reason when it was refused.</summary>
        private static ActionRefusal Tap(Battle battle, InputAction action, int unit = 0, int target = BattleInput.AnyTarget)
        {
            battle.Step(new[] { new BattleInput(battle.State.Tick + 1, 0, unit, action, target) });
            BattleEvent[] refused = battle.Events.All(BattleEventType.InputRejected);
            return refused.Length == 0 ? ActionRefusal.None : (ActionRefusal)Assert.Single(refused).Kind;
        }

        private static void Give(Battle battle, EffectConfig effect, int target, int source) => battle.Give(effect, target, source);
    }
}
