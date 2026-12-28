using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Game.Sim.Tests
{
    /// <summary>T-132: the cooldowns of items that run faster. 35% faster: 1.35 seconds of them pass in one.</summary>
    public class CooldownTests
    {
        private const int Second = SimInfo.TicksPerSecond, TenMinutes = 600 * Second;
        private static readonly ActionSlot[] Items = { ActionSlot.Equip1, ActionSlot.Equip2, ActionSlot.Equip3 };

        /// <summary>As in the config: at most twice as fast. And no end, so that ten minutes and more fit in.</summary>
        private static readonly BattleConfig Rules = Kit.Config with { Flow = Kit.Config.Flow with { TimeLimitTicks = 0, ItemSpeedUpMaxBp = SimInfo.FullBp } };
        private static readonly EffectConfig Ready = new EffectConfig { Id = 1, Kind = EffectKind.ItemsReady, Target = EffectTarget.Self };

        /// <summary>Over in the tick in which it begins. What it brings lands in that tick.</summary>
        private static ActionConfig Do(ActionSlot slot, int cooldown = 0, params EffectConfig[] effects) =>
            Kit.Action(slot) with { CooldownTicks = cooldown, DurationTicks = 0, Hits = Array.Empty<HitConfig>(), Effects = effects };

        private static EffectConfig Faster(long bp, int ticks = SimInfo.Forever, ItemType type = ItemType.None, int id = 2) =>
            FightKit.Buff(id, StatKinds.ItemSpeedUp(type), bp, ticks) with { CanStack = true, StackGroup = id };

        private static UnitConfig Hero(int cooldown, params ActionConfig[] more) => Kit.Unit with
        {
            Actions = Items.Select((slot, i) => Do(slot, cooldown) with { ItemType = ItemType.Heal + i - 1 }).Concat(more).ToArray(),
        };

        private static Battle Start(UnitConfig hero, BattleConfig? rules = null, params UnitConfig[] friends) =>
            FightKit.Start(Kit.Setup(friends.Prepend(hero).ToArray(), Kit.Boss).ByHand(), config: rules ?? Rules);

        private static BattleInput Tap(int tick, InputAction action) => new BattleInput(tick, 0, 0, action);

        /// <summary>The ticks in which this slot of the first unit says that it is ready.</summary>
        private static int[] ReadyIn(IEnumerable<BattleEvent> events, ActionSlot slot) =>
            events.Where(e => e.Type == BattleEventType.CooldownReady && e.Source == 0 && e.Kind == (int)slot).Select(e => e.Tick).ToArray();

        // ---- How fast

        /// <summary>The first tick in which the ticks of the clock, times one and a bit, reach the cooldown. Not one sooner, not one later, also after ten minutes.</summary>
        [Fact]
        public void Exact()
        {
            foreach (int cooldown in new[] { 1, 2, 3, 7, 599, 600, 900, 1_800, TenMinutes })
                foreach (int faster in new[] { 0, 1, 333, 1_000, 3_333, 3_500, 6_667, 9_999, 10_000 })
                {
                    Battle battle = Start(Hero(cooldown) with { Passives = new[] { Faster(faster) } });
                    int wait = (int)((((long)cooldown * SimInfo.FullBp) + SimInfo.FullBp + faster - 1) / (SimInfo.FullBp + faster));
                    string what = $"{cooldown} ticks, {faster} faster";
                    Assert.True(ReadyIn(battle.Play(5 + wait, Tap(1, InputAction.Equip1)), ActionSlot.Equip1).SequenceEqual(new[] { 1 + wait }), what);

                    // One tap a tick too early, one in time. Whoever uses it in that very tick hears no "ready".
                    battle = Start(Hero(cooldown) with { Passives = new[] { Faster(faster) } });
                    List<BattleEvent> events = battle.Play(1 + wait, Tap(1, InputAction.Equip1), Tap(wait, InputAction.Equip1), Tap(1 + wait, InputAction.Equip1));
                    Assert.True(events.Where(e => e.Type == BattleEventType.ActionStarted).Select(e => e.Tick).SequenceEqual(new[] { 1, 1 + wait }), what);
                    Assert.True(wait == 1 || events.Any(e => e.Type == BattleEventType.InputRejected && e.Tick == wait && e.Kind == (int)ActionRefusal.OnCooldown), what);
                }
        }

        /// <summary>Used by auto play in every tick in which it can be: over ten minutes each wait is as long as the first.</summary>
        [Fact]
        public void EveryWaitIsAsLong()
        {
            BattleSetup setup = Kit.Setup(new[] { Hero(900) with { Passives = new[] { Faster(3_500) } } }, Kit.Boss);
            setup = setup with { Players = new[] { setup.Players[0] with { Auto = new AutoSetup { Modes = FightKit.AllOn } } } };
            int[] uses = FightKit.Start(setup, config: Rules).Play(TenMinutes).Where(e => e.Type == BattleEventType.ActionStarted && e.Kind == (int)ActionSlot.Equip2).Select(e => e.Tick).ToArray();
            // 900 ticks at 1.35 are 666.7. The part of a tick is lost with each use, because nobody uses anything between two ticks.
            Assert.All(uses.Zip(uses.Skip(1)), two => Assert.Equal(667, two.Second - two.First));
            Assert.Equal((TenMinutes - uses[0]) / 667, uses.Length - 1);
        }

        /// <summary>For one kind of item only, or for all, and both add up.</summary>
        [Fact]
        public void OneKindOrAll()
        {
            int[] Waits(params EffectConfig[] passives)
            {
                List<BattleEvent> events = Start(Hero(1_000) with { Passives = passives }).Play(1_100, Tap(1, InputAction.Equip1), Tap(2, InputAction.Equip2), Tap(3, InputAction.Equip3));
                return Items.Select((slot, i) => ReadyIn(events, slot).Single() - 1 - i).ToArray();
            }

            Assert.Equal(new[] { 1_000, 1_000, 1_000 }, Waits());
            Assert.Equal(new[] { 800, 800, 800 }, Waits(Faster(2_500)));
            Assert.Equal(new[] { 1_000, 800, 1_000 }, Waits(Faster(2_500, type: ItemType.Heal)));
            Assert.Equal(new[] { 1_000, 1_000, 1_000 }, Waits(Faster(2_500, type: ItemType.Magic)));
            Assert.Equal(new[] { 800, 625, 800 }, Waits(Faster(2_500), Faster(3_500, type: ItemType.Heal, id: 3)));
        }

        [Fact]
        public void Cap()
        {
            int Wait(int most, params long[] bonuses)
            {
                BattleConfig rules = Rules with { Flow = Rules.Flow with { ItemSpeedUpMaxBp = most } };
                EffectConfig[] passives = bonuses.Select((bp, i) => Faster(bp, type: i % 2 == 0 ? ItemType.None : ItemType.Heal, id: 2 + i)).ToArray();
                return ReadyIn(Start(Hero(900) with { Passives = passives }, rules).Play(1_000, Tap(1, InputAction.Equip2)), ActionSlot.Equip2).Single() - 1;
            }

            Assert.Equal(600, Wait(10_000, 5_000));
            Assert.Equal(450, Wait(10_000, 10_000));
            Assert.Equal(450, Wait(10_000, 6_000, 7_000));
            Assert.Equal(450, Wait(10_000, 100_000, 100_000, 100_000));
            Assert.Equal(600, Wait(5_000, 6_000, 7_000));
            Assert.Equal(900, Wait(0, 6_000, 7_000));
        }

        // ---- While it runs

        /// <summary>It works on what is waiting already, for as many ticks as the buff has, in whatever step the buff came.</summary>
        [Fact]
        public void InTheMiddle()
        {
            // 300 ticks at 35% are 105 more.
            UnitConfig hero = Hero(900, Do(ActionSlot.Arts, 0, Faster(3_500, 300)));
            foreach (int at in new[] { 2, 100, 494 })
                Assert.Equal(1 + 900 - 105, ReadyIn(Start(hero).Play(1_000, Tap(1, InputAction.Equip1), Tap(at, InputAction.Arts)), ActionSlot.Equip1).Single());

            // Ready before the buff is over. 101 ticks alone, then 799 at 1.35 are 591.9.
            hero = Hero(900, Do(ActionSlot.Arts, 0, Faster(3_500, 1_000)));
            Assert.Equal(102 + 592, ReadyIn(Start(hero).Play(1_000, Tap(1, InputAction.Equip1), Tap(102, InputAction.Arts)), ActionSlot.Equip1).Single());

            // A buff that ran before: only its last 200 ticks, 70 more. And a second one adds the part of a tick that the first left over: 1.05 and 1.05 are two.
            hero = Hero(900, Do(ActionSlot.Arts, 0, Faster(3_500, 300)), Do(ActionSlot.Skill, 0, Faster(3_500, 3)));
            Assert.Equal(101 + 900 - 70, ReadyIn(Start(hero).Play(1_100, Tap(1, InputAction.Arts), Tap(101, InputAction.Equip1)), ActionSlot.Equip1).Single());
            Assert.Equal(1 + 900 - 1, ReadyIn(Start(hero).Play(1_100, Tap(1, InputAction.Equip1), Tap(9, InputAction.Skill)), ActionSlot.Equip1).Single());
            Assert.Equal(1 + 900 - 3, ReadyIn(Start(hero).Play(1_100, Tap(1, InputAction.Equip1), Tap(9, InputAction.Skill), Tap(50, InputAction.Skill), Tap(90, InputAction.Skill)), ActionSlot.Equip1).Single());
        }

        /// <summary>A moment comes in step 10, after the timers. The buff has all its ticks there too.</summary>
        [Fact]
        public void FromAMoment()
        {
            UnitConfig hero = Hero(900) with { Moments = new[] { new MomentConfig { When = Moment.AllyFell, Effects = new[] { Faster(10_000, 100) } } } };
            Battle battle = Start(hero, null, Kit.Unit);
            battle.Play(50, Tap(1, InputAction.Equip1));
            battle.State.Units[1].Health = 0;
            Assert.Equal(1 + 900 - 100, ReadyIn(battle.Play(1_000), ActionSlot.Equip1).Single());
        }

        /// <summary>Whoever falls loses the buff in that tick. The cooldown goes on alone, and a passive works again when he stands.</summary>
        [Theory]
        [InlineData(300, 40)]
        [InlineData(SimInfo.Forever, 700)]
        public void AFallEndsIt(int ticks, int faster)
        {
            var call = new EffectConfig { Id = 9, Kind = EffectKind.Revive, Target = EffectTarget.AllAllies, RateBp = SimInfo.FullBp };
            Battle battle = Start(Hero(900, Do(ActionSlot.Arts, 0, Faster(10_000, ticks))), null, Kit.Unit with { Actions = new[] { Do(ActionSlot.Arts, 0, call) } });
            // From tick 11 to the fall in tick 50, or again from 191 on.
            battle.Play(49, Tap(1, InputAction.Equip1), Tap(10, InputAction.Arts));
            battle.State.Units[0].Health = 0;
            battle.Play(189);
            Assert.False(battle.State.Units[0].Alive);
            List<BattleEvent> events = battle.Play(1_000, new BattleInput(190, 0, 1, InputAction.Arts));
            Assert.True(battle.State.Units[0].Alive);
            int alone = 1 + 900 - 40;
            Assert.Equal(ticks == SimInfo.Forever ? 190 + ((alone - 190 + 1) / 2) : 1 + 900 - faster, ReadyIn(events, ActionSlot.Equip1).Single());
        }

        /// <summary>With a question of T-129 it is faster only while the answer is yes.</summary>
        [Fact]
        public void OnlyWhileHealthy()
        {
            EffectConfig healthy = Faster(10_000) with { OnlyIf = new EffectCondition { Kind = ConditionKind.OwnHealthAtLeast, ShareBp = 5_000 } };
            Battle battle = Start(Hero(900) with { Passives = new[] { healthy } });
            UnitState hero = battle.State.Units[0];
            battle.Play(100, Tap(1, InputAction.Equip1));
            hero.Health = 1;
            battle.Play(300);
            hero.Health = hero.MaxHealth;
            // It switches in step 8, and the end of that tick already counts: 100 ticks are two each, 200 one, and the last 250 two again.
            int[] ready = ReadyIn(battle.Play(1_000), ActionSlot.Equip1);
            Assert.Equal(new[] { 1 + 100 + 200 + 250 }, ready);
        }

        /// <summary>An action that never began gives its item back, ahead or not.</summary>
        [Fact]
        public void GivenBackIsReady()
        {
            ActionConfig far = Kit.Action(ActionSlot.Equip1) with { CooldownTicks = 900, ReachMilli = 1 };
            UnitConfig hero = Kit.Unit with { Actions = new[] { far }, Passives = new[] { Faster(3_500) } };
            Battle battle = Start(hero);
            battle.Play(19, Tap(1, InputAction.Equip1));
            UnitState unit = battle.State.Units[0];
            Assert.Equal(ActionPhase.Approaching, unit.Action.Phase);
            Assert.NotEqual(0, unit.Action.AheadBp(ActionSlot.Equip1));
            battle.Give(FightKit.Ailment(5, StatusKind.Freeze, SimInfo.FullBp) with { DurationTicks = 5 }, 0, 1);
            battle.Step();
            Assert.Equal((ActionPhase.None, 20, 0), (unit.Action.Phase, unit.Action.ReadyAt(ActionSlot.Equip1), unit.Action.AheadBp(ActionSlot.Equip1)));
        }

        /// <summary>Two fights that differ only in the part of a tick, or in whose it is, are two fights.</summary>
        [Fact]
        public void ThePartOfATickIsInTheHash()
        {
            BattleState state = Kit.Context().State;
            var seen = new HashSet<ulong> { StateHasher.Of(state) };
            foreach (UnitState unit in state.Units)
                foreach (ActionSlot slot in Items)
                {
                    foreach (int ahead in new[] { 1, 2, 9_999 })
                    {
                        unit.Action.SetReadyAt(slot, 0, ahead);
                        Assert.True(seen.Add(StateHasher.Of(state)), $"unit {unit.Index}, {slot}, {ahead}");
                    }

                    unit.Action.SetReadyAt(slot, 0);
                }

            Assert.Contains(StateHasher.Of(state), seen);
        }

        // ---- What it does not touch

        [Fact]
        public void SkillStays()
        {
            int[] Waits(ActionSlot slot, InputAction input, params EffectConfig[] passives)
            {
                UnitConfig hero = Hero(900, Do(ActionSlot.Skill, 500), Do(ActionSlot.Arts, 700, Ready)) with { Passives = passives };
                return ReadyIn(Start(hero).Play(1_000, Tap(1, input), Tap(3, InputAction.Equip1), Tap(5, InputAction.Arts)), slot);
            }

            EffectConfig[] all = Enum.GetValues<ItemType>().Select((type, i) => Faster(10_000, type: type, id: 10 + i)).ToArray();
            Assert.Equal(new[] { 501 }, Waits(ActionSlot.Skill, InputAction.Skill));
            Assert.Equal(new[] { 501 }, Waits(ActionSlot.Skill, InputAction.Skill, all));
            Assert.Equal(new[] { 701 }, Waits(ActionSlot.Arts, InputAction.Arts, all));

            // Nor those of an enemy.
            UnitConfig enemy = Kit.Boss with { Actions = new[] { Do(ActionSlot.Skill, 400), Do(ActionSlot.EnemySkill2, 300) }, Passives = all };
            Battle battle = FightKit.Start(Kit.Setup(new[] { Kit.Unit }, enemy).ByHand(), config: Rules);
            foreach (IGrouping<int, BattleEvent> uses in battle.Play(4_000).Where(e => e.Type == BattleEventType.ActionStarted).GroupBy(e => e.Kind))
                Assert.All(uses.Zip(uses.Skip(1)), two => Assert.True(two.Second.Tick - two.First.Tick >= (uses.Key == (int)ActionSlot.Skill ? 400 : 300)));
        }

        /// <summary>A defender of the Arena stands on the other side and wears items too.</summary>
        [Fact]
        public void ADefenderToo()
        {
            BattleSetup setup = Kit.Setup(new[] { Kit.Unit }, Hero(900) with { Passives = new[] { Faster(5_000) } }).ByHand();
            UnitSetup defender = setup.Waves[0].Enemies[0] with { Auto = new AutoSetup { Modes = FightKit.AllOn } };
            Battle battle = FightKit.Start(setup with { Waves = new[] { new WaveSetup { Enemies = new[] { defender } } } }, config: Rules);
            // Written after the end of tick 0, so tick 1 is a usual one.
            battle.State.Units[1].Action.SetReadyAt(ActionSlot.Equip3, 901);
            Assert.Equal(601, battle.Play(900).First(e => e.Type == BattleEventType.CooldownReady && e.Source == 1 && e.Kind == (int)ActionSlot.Equip3).Tick);
        }

        // ---- Ready again

        [Fact]
        public void OnceReady()
        {
            Battle battle = Start(Hero(900, Do(ActionSlot.Arts, 0, Ready), Do(ActionSlot.Skill, 500)));
            UnitState hero = battle.State.Units[0];
            // Nothing waits yet: the one time is not spent.
            List<BattleEvent> events = battle.Play(10, Tap(1, InputAction.Arts));
            Assert.False(hero.Action.ItemsWereReadied);

            // All three at once, in the next tick, and not the skill.
            events = battle.Play(30, Tap(11, InputAction.Equip1), Tap(12, InputAction.Equip2), Tap(13, InputAction.Equip3), Tap(14, InputAction.Skill), Tap(20, InputAction.Arts), Tap(21, InputAction.Equip2));
            Assert.All(new[] { ActionSlot.Equip1, ActionSlot.Equip3 }, slot => Assert.Equal(new[] { 21 }, ReadyIn(events, slot)));
            Assert.Empty(ReadyIn(events, ActionSlot.Skill));
            Assert.Contains(events, e => e.Type == BattleEventType.ActionStarted && e.Tick == 21 && e.Kind == (int)ActionSlot.Equip2);
            Assert.True(hero.Action.ItemsWereReadied);

            // Never again.
            events = battle.Play(900, Tap(31, InputAction.Arts), Tap(40, InputAction.Arts));
            Assert.Empty(ReadyIn(events, ActionSlot.Equip2));
            Assert.Equal(new[] { 921 }, ReadyIn(battle.Play(1_000), ActionSlot.Equip2));
        }

        /// <summary>Each unit has its own one time. No fall and no Continue gives it back.</summary>
        [Fact]
        public void OnceForEachAndNeverBack()
        {
            UnitConfig unit = Hero(900, Do(ActionSlot.Arts, 0, Ready));
            Battle battle = Start(unit, null, unit);
            battle.Play(5, Tap(1, InputAction.Equip1), new BattleInput(1, 0, 1, InputAction.Equip1), Tap(3, InputAction.Arts));
            UnitState hero = battle.State.Units[0], friend = battle.State.Units[1];
            Assert.Equal((4, 901), (hero.Action.ReadyAt(ActionSlot.Equip1), friend.Action.ReadyAt(ActionSlot.Equip1)));
            battle.Play(7, new BattleInput(6, 0, 1, InputAction.Arts));
            Assert.Equal(7, friend.Action.ReadyAt(ActionSlot.Equip1));

            hero.Health = friend.Health = 0;
            battle.Step();
            Assert.Equal(BattleOutcome.Defeat, battle.State.Outcome);
            battle.Step(new[] { BattleInput.Continue(9, 0) });
            battle.Play(20, Tap(10, InputAction.Equip1), Tap(12, InputAction.Arts));
            Assert.Equal((true, 910), (hero.Alive, hero.Action.ReadyAt(ActionSlot.Equip1)));
        }

        /// <summary>One that comes back once in a fight stays used. And a moment that has nothing to make ready keeps its one time.</summary>
        [Fact]
        public void WhatHasNothingToMakeReady()
        {
            Battle battle = Start(Hero(SimInfo.Forever, Do(ActionSlot.Arts, 0, Ready, Faster(10_000, 50))));
            battle.Play(100, Tap(1, InputAction.Equip1), Tap(3, InputAction.Arts));
            UnitState hero = battle.State.Units[0];
            Assert.Equal((SimInfo.Forever, false), (hero.Action.ReadyAt(ActionSlot.Equip1), hero.Action.ItemsWereReadied));

            UnitConfig waits = Hero(900) with { Moments = new[] { new MomentConfig { When = Moment.AllyFell, OncePerFight = true, Effects = new[] { Ready } } } };
            battle = Start(waits, null, Kit.Unit, Kit.Unit);
            hero = battle.State.Units[0];
            battle.State.Units[1].Health = 0;
            battle.Step();
            Assert.Equal(0, hero.Moments.Spent);
            battle.Play(20, Tap(10, InputAction.Equip1));
            battle.State.Units[2].Health = 0;
            // Step 10 is behind the step that says so: it is told in the next tick, once.
            Assert.Equal(new[] { 22 }, ReadyIn(battle.Play(60), ActionSlot.Equip1));
            Assert.Equal(1, hero.Moments.Spent);
        }

        // ---- Fights from before

        /// <summary>A bonus that no rule allows, and the kind of an item that nothing asks for, change no state in any tick.</summary>
        [Fact]
        public void OffChangesNothing()
        {
            for (int number = 0; number < 40; number++)
            {
                ulong Play(Func<UnitSetup, UnitSetup> change)
                {
                    var wild = new WildBattle(number, 300, old: true);
                    BattleSetup setup = wild.Setup with { Players = wild.Setup.Players.Select(change).ToArray() };
                    Battle battle = Battle.Create(WildBattle.Config, setup, wild.Seed);
                    battle.Play(300, wild.Inputs);
                    return battle.StateHash();
                }

                Assert.Equal(Play(unit => unit), Play(unit => unit with { Unit = unit.Unit with { Actions = unit.Unit.Actions.Select(action => action with { ItemType = ItemType.Magic }).ToArray() } }));
            }
        }
    }
}
