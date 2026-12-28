using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Xunit;

namespace Game.Sim.Tests
{
    /// <summary>Arts of different players soon after each other hit harder: spec 13.3.</summary>
    public class ArtsChainTests
    {
        /// <summary>
        /// Written down on 2026-12-25 from the sim before it knew the Arts Chain: every state, by its hash, and every event of 60
        /// wild fights and of the full fight of four players. Another change of the fight rules or of these fights changes them
        /// too. Then take the new numbers, but only after you know why.
        /// The wild one is new since T-156, and only for this: of two revives for one ally in the same tick the second takes the next fallen
        /// one, not the same again. Without that line in EffectFlow.LowestHealthAlly the number is the old one, 4817279115128268610.
        /// </summary>
        private const ulong WildBefore = 16_370_998_073_458_211_738, FullBefore = 22_510_604_697_478_417;

        /// <summary>One hit of 100% with no bonus.</summary>
        private const int Plain = 350;
        private const int Window = 90;

        private static readonly EffectConfig Heal =
            new EffectConfig { Id = 1, Kind = EffectKind.Heal, Target = EffectTarget.Self, RateBp = SimInfo.FullBp, Basis = AmountBasis.SourceAttack };

        private static readonly UnitConfig Hero = Kit.Unit with
        {
            Attack = 3_500,
            MaxHealth = 1_000_000,
            Actions = new[] { ActionSlot.Skill, ActionSlot.Arts, ActionSlot.TrueArts, ActionSlot.SuperArts }.Select(slot => Kit.Action(slot) with
            {
                Hits = new[] { new HitConfig { RateBp = SimInfo.FullBp }, new HitConfig { AtTick = 5, RateBp = SimInfo.FullBp } },
            }).ToArray(),
        };

        private static readonly UnitConfig Enemy = Kit.Boss with { MaxHealth = 1_000_000_000 };

        // ---- Links

        [Fact]
        public void LinksAddDamage()
        {
            // Three players in turn, each kind of Arts, always on the last tick that is in time.
            Assert.Equal(new[] { 0, 10, 20, 30, 30 }, Bonuses(
                new[] { 0, 1, 2 }, (1, 0, InputAction.Arts), (91, 1, InputAction.TrueArts), (181, 2, InputAction.SuperArts), (271, 0, InputAction.Arts), (361, 1, InputAction.Arts)));
            // A skill neither gets a bonus nor counts.
            Assert.Equal(new[] { 0, 0, 10 }, Bonuses(new[] { 0, 1, 2 }, (1, 0, InputAction.Arts), (11, 1, InputAction.Skill), (21, 2, InputAction.Arts)));
            Assert.Equal(new[] { 0, 0 }, Bonuses(new[] { 0, 1 }, (1, 0, InputAction.Skill), (11, 1, InputAction.Arts)));
        }

        [Fact]
        public void TwoInOneTickGoByTheOrderOfTheUnits()
        {
            // Units of two players side by side: each one is another player than the one before it, except the third.
            (int, int, InputAction)[] taps = { (1, 4, InputAction.Arts), (1, 2, InputAction.Arts), (1, 0, InputAction.Arts), (1, 3, InputAction.Arts), (1, 1, InputAction.Arts) };
            Assert.Equal(new[] { 0, 10, 0, 20, 30 }, Bonuses(new[] { 0, 1, 1, 0, 1 }, taps));
        }

        [Fact]
        public void TheLimitHoldsHoweverLongTheChainIs()
        {
            Battle battle = Start(new[] { 0, 1 }, rules: Rules with { ArtsChainStepBp = 700 });
            var told = new List<(long Links, long Bonus)>();
            for (int tick = 1; tick <= 3_000; tick++)
            {
                if (tick % 20 == 1) battle.Step(new[] { Tap(tick, new[] { 0, 1 }, tick / 20 % 2) });
                else battle.Step();
                told.AddRange(battle.Events.All(BattleEventType.ArtsChained).Select(e => (e.Amount, e.Extra)));
            }

            Assert.Equal(Enumerable.Range(1, 149).Select(links => ((long)links, Math.Min(links * 700L, 3_000))), told);
        }

        [Fact]
        public void SamePlayerChangesNothing()
        {
            int[] team = { 0, 0, 1 };
            Assert.Equal(new[] { 0, 0 }, Bonuses(team, (1, 0, InputAction.Arts), (31, 0, InputAction.TrueArts)));
            // Not longer: the other player gets one link. Not renewed: the time runs from the first Arts.
            Assert.Equal(new[] { 0, 0, 10 }, Bonuses(team, (1, 0, InputAction.Arts), (61, 1, InputAction.Arts), (91, 2, InputAction.Arts)));
            Assert.Equal(new[] { 0, 0, 0 }, Bonuses(team, (1, 0, InputAction.Arts), (61, 1, InputAction.Arts), (92, 2, InputAction.Arts)));
            // In the middle of a chain, and a player who comes back after another one counts again.
            Assert.Equal(new[] { 0, 10, 0, 20, 30 }, Bonuses(
                team, (1, 0, InputAction.Arts), (11, 2, InputAction.Arts), (41, 2, InputAction.Arts), (101, 1, InputAction.Arts), (111, 2, InputAction.Arts)));
        }

        [Theory]
        [InlineData(91, 10, 20)]
        [InlineData(92, 0, 10)]
        public void TooLate(int second, int bonus, int next)
        {
            Assert.Equal(new[] { 0, bonus, next }, Bonuses(
                new[] { 0, 1, 2 }, (1, 0, InputAction.Arts), (second, 1, InputAction.Arts), (second + Window, 2, InputAction.Arts)));
            // The same player after the window: a new chain, and it counts.
            Assert.Equal(new[] { 0, 0, 10 }, Bonuses(new[] { 0, 1 }, (1, 0, InputAction.Arts), (92, 0, InputAction.Arts), (182, 1, InputAction.Arts)));
        }

        // ---- When it counts

        [Fact]
        public void CancelledNeverCounts()
        {
            var movement = new FakeMovement { Reaches = false };
            int[] team = { 0, 1, 2 };
            Battle battle = Start(team, movement);
            battle.Step(new[] { Tap(1, team, 0) });
            Assert.Equal(ActionPhase.Approaching, battle.State.Units[0].Action.Phase);
            battle.State.Units[0].Status.Set(StatusKind.Freeze, true);
            battle.Step();
            Assert.Single(battle.Events.All(BattleEventType.ActionCancelled));
            Assert.Equal((0, 0, 0), Chain(battle));

            // This one is asked for in tick 3 and begins in tick 40: from there the time runs.
            battle.Step(new[] { Tap(3, team, 1) });
            To(battle, 39);
            Assert.Equal((0, 0, 0), Chain(battle));
            movement.Reaches = true;
            battle.Step();
            Assert.Equal((1, 40, 0), Chain(battle));

            // One that has begun has counted, and stays counted when it is stopped.
            battle.State.Units[1].Status.Set(StatusKind.Freeze, true);
            To(battle, 40 + Window - 1);
            battle.Step(new[] { Tap(40 + Window, team, 2) });
            Assert.Equal((2, 40 + Window, 1), Chain(battle));
        }

        [Fact]
        public void AllHitsHaveTheBonusAlsoAfterTheWindow()
        {
            UnitConfig slow = Hero with
            {
                Actions = new[] { Hero.ActionIn(ActionSlot.Arts)! with { DurationTicks = 300, Hits = new[] { 0, 100, 300 }.Select(at => new HitConfig { AtTick = at, RateBp = SimInfo.FullBp }).ToArray() } },
            };
            int[] team = { 0, 1, 2 };
            Battle battle = Start(team, hero: slow);
            var hits = new List<(int, long)>();
            for (int tick = 1; tick <= 400; tick++)
            {
                // The third one begins a new chain while the second one still strikes.
                battle.Step(tick switch { 1 => new[] { Tap(1, team, 0) }, 2 => new[] { Tap(2, team, 1) }, 95 => new[] { Tap(95, team, 2) }, _ => Array.Empty<BattleInput>() });
                hits.AddRange(battle.Events.All(BattleEventType.Hit).Where(e => e.Source > 0).Select(e => (e.Source, e.Amount)));
            }

            Assert.Equal(new[] { 385L, 385, 385 }, hits.Where(hit => hit.Item1 == 1).Select(hit => hit.Item2));
            Assert.Equal(new[] { 350L, 350, 350 }, hits.Where(hit => hit.Item1 == 2).Select(hit => hit.Item2));
        }

        [Fact]
        public void TheNextActionOfTheUnitHasNoBonus()
        {
            Assert.Equal(new[] { 0, 10, 0 }, Bonuses(new[] { 0, 1 }, (1, 0, InputAction.Arts), (2, 1, InputAction.Arts), (20, 1, InputAction.Skill)));
        }

        [Fact]
        public void ArtsOfEnemiesDoNotCount()
        {
            Battle battle = Start(new[] { 0, 1 }, enemy: Enemy with { Actions = new[] { Kit.Action(ActionSlot.Arts) } });
            // Not player 0, whose number an enemy has too.
            battle.Step(new[] { Tap(1, new[] { 0, 1 }, 1) });
            var ctx = new BattleContext(Config(Rules), new BattleSetup(), battle.State, Kit.Fakes());
            Assert.Equal(ActionRefusal.None, ctx.Modules.Actions.TryStart(ctx, battle.State.Units[2], ActionSlot.Arts));
            battle.Step();
            Assert.Equal(ActionPhase.Performing, battle.State.Units[2].Action.Phase);
            Assert.Equal((1, 1, 0), Chain(battle));
        }

        [Fact]
        public void FallsWavesAndContinuesDoNotBreakIt()
        {
            int[] team = { 0, 1 };
            BattleSetup setup = Setup(team, Hero, Kit.Unit with { MaxHealth = 1 });
            setup = setup with { Waves = new[] { setup.Waves[0], Kit.Wave(Enemy) } };
            Battle battle = Battle.Create(Config(Rules), setup, 1, Modules());
            battle.Step(new[] { Tap(1, team, 0) });
            Assert.Equal(1, battle.State.Wave);
            foreach (UnitState unit in battle.State.Units.Take(2)) unit.Health = 0;
            battle.Step();
            Assert.Equal(BattleOutcome.Defeat, battle.State.Outcome);
            battle.Step(new[] { BattleInput.Continue(3, 0) });
            battle.Step(new[] { Tap(4, team, 1) });
            Assert.Equal((1, 4, 1), Chain(battle));
        }

        [Fact]
        public void HealingGaugeAndBreakDamageStayTheSame()
        {
            UnitConfig hero = Hero with
            {
                Actions = new[]
                {
                    Kit.Action(ActionSlot.Arts) with
                    {
                        Hits = new[] { new HitConfig { RateBp = SimInfo.FullBp, BreakDamage = 10 } },
                        Effects = new[] { Heal, new EffectConfig { Id = 2, Kind = EffectKind.GaugeGift, Target = EffectTarget.Self, Amount = 5_000 } },
                    },
                },
            };
            int[] team = { 0, 1 };
            BattleModules modules = Kit.Fakes(damage: new DamageModule(), gauge: new GaugeModule(), breaks: new BreakModule(), status: new StatusModule());
            Battle battle = Battle.Create(Config(Rules), Setup(team, hero, Enemy), 1, modules);
            foreach (UnitState unit in battle.State.Units.Take(2)) unit.Health = 1;
            battle.Step(new[] { Tap(1, team, 0), Tap(1, team, 1) });
            Assert.Equal(new[] { 350L, 385 }, battle.Events.All(BattleEventType.Hit).Select(e => e.Amount));
            foreach (BattleEventType type in new[] { BattleEventType.Healed, BattleEventType.GaugeChanged, BattleEventType.BreakDamaged })
            {
                BattleEvent[] both = battle.Events.All(type);
                Assert.Equal(2, both.Length);
                Assert.Equal(both[0].Amount, both[1].Amount);
            }
        }

        // ---- Off, hash, event, rules

        [Fact]
        public void OffChangesNothing()
        {
            // The numbers were taken when an awakened unit held 200 of gauge. It holds 300 since T-143, and this is not about that.
            BattleConfig before = Kit.Config with { Gauge = Kit.Config.Gauge! with { MaxAwakenedMilli = 200_000 } };
            var wild = new StateHasher();
            for (int number = 0; number < 60; number++) new WildBattle(number, 400, old: true).Play(battle => Add(ref wild, battle), before);

            BattleSetup setup = FightKit.Setup();
            Battle full = FightKit.Start(setup with { Players = setup.Players.Select((unit, i) => unit with { PlayerSlot = i, UnitSlot = 0 }).ToArray() }, config: before);
            var fight = new StateHasher();
            while (full.State.Outcome == BattleOutcome.Running)
            {
                full.Step();
                Add(ref fight, full);
            }

            Assert.Equal((WildBefore, FullBefore), (wild.Value, fight.Value));
        }

        // Without a window or without a step there is nothing to win, and nothing is remembered.
        [Theory]
        [InlineData(0, 1_000)]
        [InlineData(90, 0)]
        public void HalfOnIsOff(int window, int step)
        {
            int[] team = { 0, 1 };
            Battle half = Start(team, rules: Rules with { ArtsChainTicks = window, ArtsChainStepBp = step }), off = Start(team, rules: Kit.Config.Flow);
            foreach (Battle battle in new[] { half, off }) battle.Step(new[] { Tap(1, team, 0), Tap(1, team, 1) });
            Assert.Equal(off.Events.All(), half.Events.All());
            Assert.Equal(off.StateHash(), half.StateHash());
        }

        [Fact]
        public void SameHash()
        {
            int[] team = { 0, 1, 2 };
            Battle battle = Start(team), replay = Start(team);
            void Both(int toTick, params BattleInput[] inputs)
            {
                while (battle.State.Tick < toTick)
                {
                    BattleInput[] now = inputs.Where(input => input.Tick == battle.State.Tick + 1).ToArray();
                    battle.Step(now);
                    replay.Step(now);
                    Assert.Equal(battle.StateHash(), replay.StateHash());
                    Assert.Equal(battle.Events.All(), replay.Events.All());
                }
            }

            // In tick 33 the chain runs, and an action with a bonus still has a hit to come.
            Both(33, Tap(1, team, 0), Tap(31, team, 1));
            Assert.Equal((1, 31, 1), Chain(battle));
            Battle copy = Start(team);
            Copy(battle.State, copy.State);
            Assert.Equal(StateHasher.Of(battle.State), StateHasher.Of(copy.State));
            replay = copy;
            Both(200, Tap(60, team, 2), Tap(61, team, 0));
            Assert.Equal((0, 61, 3), Chain(copy));

            // Each part of it alone makes another hash, also a small number in both halves.
            var hashes = new HashSet<ulong>();
            for (int player = 0; player < 4; player++)
                for (int tick = 0; tick < 4; tick++)
                    for (int links = 0; links < 4; links++)
                        for (int bonus = 0; bonus < 4; bonus++)
                        {
                            (copy.State.ArtsChainPlayer, copy.State.ArtsChainTick, copy.State.ArtsChainLinks) = (player, tick, links);
                            copy.State.Units[0].Action.ArtsChainBp = bonus;
                            hashes.Add(StateHasher.Of(copy.State));
                        }

            Assert.Equal(256, hashes.Count);
        }

        [Fact]
        public void TellsTheScreen()
        {
            int[] team = { 0, 1 };
            Battle battle = Start(team);
            battle.Step(new[] { Tap(1, team, 0) });
            Assert.Empty(battle.Events.All(BattleEventType.ArtsChained));
            battle.Step(new[] { Tap(2, team, 1) });
            BattleEvent[] events = battle.Events.All();
            int at = Array.FindIndex(events, e => e.Type == BattleEventType.ArtsChained);
            BattleEvent told = events[at], started = events[at - 1];
            Assert.Equal((BattleEventType.ActionStarted, 1), (started.Type, started.Source));
            Assert.Equal((2, 1, 2, 1L, 1_000L), (told.Tick, told.Source, told.Target, told.Amount, told.Extra));
            Assert.Equal((started.ActionId, started.ActionSerial), (told.ActionId, told.ActionSerial));
            Assert.Single(events, e => e.Type == BattleEventType.ArtsChained);
        }

        [Theory]
        [InlineData(-1, 1_000, 3_000, false)]
        [InlineData(90, -1, 3_000, false)]
        [InlineData(90, -2, -1, false)]
        [InlineData(0, 0, -1, false)]
        [InlineData(90, 3_001, 3_000, false)]
        [InlineData(90, 3_000, 3_000, true)]
        [InlineData(SimInfo.Forever, int.MaxValue, int.MaxValue, true)]
        public void BadRulesAreRefused(int window, int step, int max, bool good)
        {
            FlowRules rules = Rules with { ArtsChainTicks = window, ArtsChainStepBp = step, ArtsChainMaxBp = max };
            Exception? refused = Record.Exception(() => Start(new[] { 0, 1 }, rules: rules));
            if (good) Assert.Null(refused);
            else Assert.IsType<ArgumentException>(refused);
        }

        // ---- Helpers

        private static FlowRules Rules => WildBattle.Config.Flow;

        private static BattleConfig Config(FlowRules rules) => Kit.Config with { Flow = rules };

        private static BattleModules Modules(FakeMovement? movement = null) => Kit.Fakes(movement: movement, damage: new DamageModule());

        /// <summary>One unit for each entry, which says whose it is.</summary>
        private static BattleSetup Setup(int[] players, UnitConfig hero, UnitConfig enemy)
        {
            BattleSetup setup = Kit.Setup(players.Select(_ => hero).ToArray(), enemy);
            return setup with { Players = setup.Players.Select((unit, i) => unit with { PlayerSlot = players[i] }).ToArray() };
        }

        private static Battle Start(int[] players, FakeMovement? movement = null, FlowRules? rules = null, UnitConfig? hero = null, UnitConfig? enemy = null) =>
            Battle.Create(Config(rules ?? Rules), Setup(players, hero ?? Hero, enemy ?? Enemy), 1, Modules(movement));

        private static BattleInput Tap(int tick, int[] players, int unit, InputAction action = InputAction.Arts) =>
            new BattleInput(tick, players[unit], unit, action);

        private static void To(Battle battle, int tick)
        {
            while (battle.State.Tick < tick) battle.Step();
        }

        private static (int Player, int Tick, int Links) Chain(Battle battle) =>
            (battle.State.ArtsChainPlayer, battle.State.ArtsChainTick, battle.State.ArtsChainLinks);

        /// <summary>What each action got on top, in percent, in the order they began. Read from the damage of both of its hits.</summary>
        private static int[] Bonuses(int[] players, params (int Tick, int Unit, InputAction Action)[] taps)
        {
            Battle battle = Start(players);
            var hits = new List<BattleEvent>();
            for (int tick = 1; tick <= taps.Max(tap => tap.Tick) + 10; tick++)
            {
                battle.Step(taps.Where(tap => tap.Tick == tick).Select(tap => Tap(tick, players, tap.Unit, tap.Action)).ToArray());
                hits.AddRange(battle.Events.All(BattleEventType.Hit));
            }

            return hits.GroupBy(hit => hit.ActionSerial).OrderBy(action => action.Key).Select(action =>
            {
                Assert.Equal(2, action.Count());
                long amount = Assert.Single(action.Select(hit => hit.Amount).Distinct());
                Assert.Equal(0, amount * 100 % Plain);
                return (int)(amount * 100 / Plain) - 100;
            }).ToArray();
        }

        /// <summary>Everything that can change, from one state into another of the same setup.</summary>
        private static void Copy(object from, object to)
        {
            foreach (FieldInfo field in from.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            {
                object? value = field.GetValue(from);
                if (value is Array array && field.GetValue(to) is Array other && field.IsInitOnly)
                {
                    if (array is UnitState[]) for (int i = 0; i < array.Length; i++) Copy(array.GetValue(i)!, other.GetValue(i)!);
                    else Array.Copy(array, other, array.Length);
                }
                else if (value is Array items) field.SetValue(to, items.Clone());
                else if (!field.FieldType.IsValueType && value is not (null or UnitSetup or string)) Copy(value, field.GetValue(to)!);
                else if (!field.IsInitOnly) field.SetValue(to, value);
            }
        }

        private static void Add(ref StateHasher all, Battle battle)
        {
            all.Add(unchecked((long)battle.StateHash()));
            foreach (BattleEvent e in battle.Events.All())
                foreach (long value in new[] { (long)e.Type, e.Source, e.Target, e.ActionId, e.ActionSerial, e.HitIndex, e.Kind, e.Amount, e.Extra, (long)e.Flags })
                    all.Add(value);
        }
    }
}
