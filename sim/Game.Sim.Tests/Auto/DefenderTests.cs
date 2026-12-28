using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Xunit;
using static Game.Sim.Tests.FightKit;

namespace Game.Sim.Tests
{
    /// <summary>The team of another player on the other side (T-070): it plays as the attackers do, and nothing about the side it stands on helps or hurts it.</summary>
    public class DefenderTests
    {
        private const int Width = 20_000;

        /// <summary>The same units on the other side, with the places turned round.</summary>
        private static WaveSetup Opposite(UnitSetup[] team, bool isTeam = true) =>
            new WaveSetup { IsTeam = isTeam, Enemies = team.Select(unit => unit with { StartX = Width - unit.StartX, PlayerSlot = 0, UnitSlot = 0 }).ToArray() };

        private static BattleSetup Against(UnitSetup[] mine, UnitSetup[] theirs) => new BattleSetup { Players = mine, Waves = new[] { Opposite(theirs) } };

        /// <summary>Damage is far less than in a stage, as in the Arena, so that a fight has time for Arts and items.</summary>
        private static UnitSetup[] Team(Func<UnitSetup, int, UnitSetup>? change = null) =>
            FightKit.Setup().Players.Select(unit => unit with { ContentBp = 200 }).Select(change ?? ((unit, _) => unit)).ToArray();

        /// <summary>Four with every action against four with every action. Only the first of the defenders has settings. Starts nothing.</summary>
        private static (BattleContext Ctx, FakeActions Actions) Bench(AutoSetup auto, int boss = -1)
        {
            var off = new AutoSetup { Modes = AutoBench.AllOff };
            UnitConfig[] four = Enumerable.Repeat(AutoBench.Fighter, 4).ToArray();
            BattleSetup setup = Kit.Setup(four, four);
            WaveSetup theirs = setup.Waves[0] with { IsTeam = true, Enemies = setup.Waves[0].Enemies.Select((unit, i) => unit with { Auto = i == 0 ? auto : off }).ToArray() };
            var actions = new FakeActions();
            UnitSetup Boss(UnitSetup unit, int index) => index == boss ? unit with { Unit = unit.Unit with { IsBoss = true } } : unit;
            theirs = theirs with { Enemies = theirs.Enemies.Select((unit, i) => Boss(unit, 4 + i)).ToArray() };
            setup = setup with { Players = setup.Players.Select((unit, i) => Boss(unit with { Auto = off }, i)).ToArray(), Waves = new[] { theirs } };
            return (Kit.Context(Kit.Fakes(auto: new AutoModule(), actions: actions), setup), actions);
        }

        private static (ActionSlot Slot, int? Target)? Next(BattleContext ctx, FakeActions actions)
        {
            actions.Started.Clear();
            ctx.NextTick();
            ctx.Modules.Auto.ApplyAutoRules(ctx);
            Assert.All(actions.Started, start => Assert.Equal(4, start.Unit));
            return actions.Started.Count == 0 ? null : (actions.Started.Single().Slot, actions.Started.Single().Target);
        }

        [Fact]
        public void PlaysItsOwnRules()
        {
            // Each slot by its own switch: the three items, the skill, and the Arts it chose. All Off: nothing.
            foreach (AutoSlot slot in Enum.GetValues<AutoSlot>())
            {
                var (ctx, actions) = Bench(new AutoSetup { Modes = AutoBench.Only(slot, AutoMode.On), Arts = AutoArts.SuperArts });
                Assert.Equal(slot switch { AutoSlot.Skill => ActionSlot.Skill, AutoSlot.Arts => ActionSlot.SuperArts, _ => ActionSlot.Equip1 + (slot - AutoSlot.Equip1) }, Next(ctx, actions)?.Slot);
            }

            var (idle, none) = Bench(new AutoSetup { Modes = AutoBench.AllOff });
            Assert.Null(Next(idle, none));

            // Its enemies are the attackers, its allies the defenders. Unit 0 to 3 attack, 4 to 7 defend.
            Holds(AutoCondition.AnyAllyHealthUnder, 5_000, units => units[1].Health = 1, units => units[6].Health = 1, null);
            Holds(AutoCondition.EnemiesAtLeast, 4, units => units[2].Health = 0, _ => { }, null);
            Holds(AutoCondition.EnemyBroken, 0, units => units[6].Break.IsBroken = true, units => units[2].Break.IsBroken = true, 2);
            Holds(AutoCondition.EnemyHasStatus, AutoRule.StatusValue(StatusKind.Poison, 1), units => Poison(units[7]), units => Poison(units[3]), 3);
            Holds(AutoCondition.OwnHealthUnder, 5_000, units => units[0].Health = 1, units => units[4].Health = 1, null);

            // "Boss only" waits for a boss of the other side, and goes for him.
            foreach (int boss in new[] { -1, 5, 2 })
            {
                var (ctx, actions) = Bench(new AutoSetup { Modes = AutoBench.Modes(AutoMode.BossOnly) }, boss);
                Assert.Equal(boss == 2 ? 2 : null, Next(ctx, actions)?.Target);
                Assert.Equal(boss == 2, actions.Started.Count > 0);
            }

            // And in a whole fight: everybody uses what is On, pays for the Arts it chose with the orbs of its own side, and nothing goes by chance.
            UnitSetup[] theirs = Team((unit, i) => unit with
            {
                Auto = new AutoSetup { Modes = AllOn, Arts = AutoArts.Arts, Rules = i != 2 ? Array.Empty<AutoRule>() : new[] { AutoBench.Rule(AutoCondition.WaveIs, 2, ActionSlot.Skill) } },
            });
            // The attackers are weak, so that all four of the others live long enough.
            Battle battle = Start(Against(Team((unit, _) => unit with { ContentBp = 20 }), theirs));
            ulong chance = StateHasher.Of(battle.State.Rng.Enemy);
            List<BattleEvent> starts = battle.Play().Where(e => e.Type == BattleEventType.ActionStarted && e.Source >= 4 && e.Kind != (int)ActionSlot.Basic).ToList();
            Assert.Equal(chance, StateHasher.Of(battle.State.Rng.Enemy));
            foreach (int unit in new[] { 4, 5, 6, 7 })
            {
                int[] used = starts.Where(e => e.Source == unit).Select(e => e.Kind).Distinct().ToArray();
                Assert.Contains((int)ActionSlot.Equip1, used);
                Assert.Contains((int)ActionSlot.Arts, used);
                Assert.DoesNotContain((int)ActionSlot.TrueArts, used);
                // The rule of the third one never comes true, so the skill waits for ever.
                Assert.Equal(unit != 6, used.Contains((int)ActionSlot.Skill));
            }

            static void Poison(UnitState unit) => unit.Status.Set(StatusKind.Poison, true);

            static void Holds(AutoCondition condition, long value, Action<UnitState[]> not, Action<UnitState[]> yes, int? target)
            {
                foreach (bool holds in new[] { false, true })
                {
                    var (ctx, actions) = Bench(new AutoSetup
                    {
                        Modes = AutoBench.AllOn,
                        Rules = Enumerable.Range((int)ActionSlot.Skill, 7)
                        .Where(slot => slot != (int)ActionSlot.TrueArts && slot != (int)ActionSlot.SuperArts).Select(slot => AutoBench.Rule(condition, value, (ActionSlot)slot)).ToArray()
                    });
                    (holds ? yes : not)(ctx.State.Units);
                    Assert.True(Next(ctx, actions) is { } next ? holds && next.Target == target : !holds, $"{condition}, {holds}");
                }
            }
        }

        /// <summary>A bad rule of a defender ends the fight before it begins, as one of an attacker does. An enemy of a stage has none.</summary>
        [Fact]
        public void ABadRuleIsRefused()
        {
            UnitSetup[] bad = Team((unit, _) => unit with { Auto = new AutoSetup { Rules = new[] { AutoBench.Rule(AutoCondition.WaveIs, 0, ActionSlot.Skill) } } });
            Assert.Throws<ArgumentException>(() => Start(Against(Team(), bad)));
            Start(Against(Team(), bad) with { Waves = new[] { Opposite(bad, isTeam: false) } });
        }

        /// <summary>The hits of a side drop orbs for that side, by the same power and up to the same most. Those of an enemy of a stage drop none.</summary>
        [Fact]
        public void Orbs()
        {
            foreach (bool isTeam in new[] { false, true })
            {
                UnitConfig[] two = { Kit.Unit, Kit.Unit };
                BattleSetup setup = Kit.Setup(two, two);
                foreach (int source in new[] { 0, 2 })
                {
                    BattleContext ctx = Kit.Context(Kit.Fakes(gauge: new GaugeModule()), setup with { Waves = new[] { setup.Waves[0] with { IsTeam = isTeam } } });
                    var got = new HashSet<int>();
                    for (int serial = 1; serial <= 60; serial++)
                    {
                        ctx.NextTick();
                        ctx.LandedHits.Add(new LandedHit(source, 2 - source, serial, GaugeTestRules.Spec.PowerPerOrbBp * 9, false));
                        ctx.Modules.Gauge.DropEther(ctx);
                        BattleEvent[] orbs = ctx.Events.All(BattleEventType.EtherDropped);
                        Assert.Equal(source == 0 || isTeam ? GaugeTestRules.Spec.MaxOrbsPerAction : 0, orbs.Length);
                        got.UnionWith(orbs.Select(orb => orb.Target));
                    }

                    // Both of the own side in turn, nobody of the other one.
                    int[] own = source == 0 ? new[] { 0, 1 } : isTeam ? new[] { 2, 3 } : Array.Empty<int>();
                    Assert.Equal(own, got.OrderBy(unit => unit));
                    Assert.Equal(own, ctx.State.Units.Where(unit => unit.Gauge.Milli > 0).Select(unit => unit.Index));
                }
            }
        }

        /// <summary>
        /// The same team on both sides. The side that is asked first in a tick, and that wins when both fall in the same one, may have a little of it, but no more than
        /// 10 points of a hundred: with 400 fights chance alone stays within 7.5 of the half in 997 of 1,000 tries. The limit was written before the first run.
        /// </summary>
        [Fact]
        public void Mirror()
        {
            const int Fights = 400;
            var won = new bool[Fights];
            var ends = new ulong[Fights];
            BattleSetup setup = Against(Team(), Team()), same = Against(Team(), Team());
            Parallel.For(0, Fights, seed =>
            {
                Battle first = Start(setup, (ulong)seed), again = Start(same, (ulong)seed);
                while (first.State.Outcome == BattleOutcome.Running)
                {
                    first.Step();
                    again.Step();
                    if (first.StateHash() != again.StateHash()) Assert.Fail($"seed {seed}, tick {first.State.Tick}: two numbers for one fight");
                }

                won[seed] = first.State.Outcome == BattleOutcome.Victory;
                ends[seed] = first.StateHash();
            });

            Assert.Equal(Fights, ends.Distinct().Count());
            Assert.InRange(won.Count(one => one), Fights * 40 / 100, Fights * 60 / 100);
        }

        /// <summary>On every machine: the number is from the one on which this was built, and every other one has to come to it.</summary>
        [Fact]
        public void TheSameOnEveryMachine()
        {
            Battle battle = Start(Against(Team(), Team()), 7);
            battle.Play();
            Assert.True(7386850700420710215UL == battle.StateHash(), $"{battle.State.Outcome} at {battle.State.Tick}: {battle.StateHash()}");
        }
    }
}
