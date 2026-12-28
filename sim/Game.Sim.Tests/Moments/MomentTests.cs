using System;
using System.Collections.Generic;
using System.Linq;
using Game.Sim.FromConfig;
using Xunit;

namespace Game.Sim.Tests
{
    /// <summary>Passives that come with a moment: an ally fell, I fell, I was hit.</summary>
    public class MomentTests
    {
        private static readonly EffectConfig CallOne = new EffectConfig { Id = 1, Kind = EffectKind.Revive, Target = EffectTarget.LowestHealthAlly, RateBp = 5_000 };
        private static readonly EffectConfig CallAll = CallOne with { Id = 2, Target = EffectTarget.OtherAllies, RateBp = 3_000 };
        private static readonly EffectConfig Gift = new EffectConfig { Id = 3, Kind = EffectKind.GaugeGift, Target = EffectTarget.Self, Amount = 1_000 };
        private static readonly EffectConfig TeamGift = Gift with { Id = 4, Target = EffectTarget.AllAllies, Amount = 50_000 };

        private static MomentConfig On(Moment when, bool once, params EffectConfig[] effects) => new MomentConfig { When = when, OncePerFight = once, Effects = effects };

        private static UnitConfig With(params MomentConfig[] moments) => Kit.Unit with { Moments = moments };

        /// <summary>Calls back one who falls, once.</summary>
        private static readonly UnitConfig Tank = With(On(Moment.AllyFell, true, CallOne));

        /// <summary>Calls all others back when it falls, once.</summary>
        private static readonly UnitConfig Giver = With(On(Moment.SelfFell, true, CallAll));

        private static Battle Start(params UnitConfig[] team) => Start(Kit.Boss, team);

        private static Battle Start(UnitConfig enemy, UnitConfig[] team, BattleModules? modules = null) =>
            Battle.Create(Kit.Config, Kit.Setup(team, enemy), 1, modules ?? Kit.Fakes());

        /// <summary>These are at 0 health in the next tick.</summary>
        private static BattleEvent[] Fall(Battle battle, params int[] units)
        {
            foreach (int unit in units) battle.State.Units[unit].Health = 0;
            battle.Step();
            return battle.Events.All();
        }

        private static int[] Risen(BattleEvent[] events) => events.Where(e => e.Type == BattleEventType.UnitRevived).Select(e => e.Target).ToArray();

        private static long[] Gauge(Battle battle) => battle.State.Units.Take(battle.State.PlayerCount).Select(unit => unit.Gauge.Milli).ToArray();

        // ---- An ally fell

        [Fact]
        public void AnAllyFell()
        {
            Battle battle = Start(Kit.Unit, Tank, Kit.Unit);
            BattleEvent[] events = Fall(battle, 2);
            Assert.Equal(new[] { BattleEventType.UnitDied, BattleEventType.UnitRevived }, events.Select(e => e.Type).ToArray());
            Assert.Equal((true, 500L), (battle.State.Units[2].Alive, battle.State.Units[2].Health));
            // Once: the second one stays down.
            Assert.Empty(Risen(Fall(battle, 2)));
            Assert.Empty(Risen(Fall(battle, 0)));
        }

        [Fact]
        public void TwoFallTogether()
        {
            foreach (int[] order in new[] { new[] { 0, 2 }, new[] { 2, 0 } })
            {
                Battle battle = Start(Kit.Unit, Tank, Kit.Unit);
                Assert.Equal(new[] { 0 }, Risen(Fall(battle, order)));
                Assert.False(battle.State.Units[2].Alive);
            }

            // Two who call: one for each, whoever stands first takes the lowest. Of two for one, the second keeps it for later.
            Battle both = Start(Tank, Tank, Kit.Unit, Kit.Unit);
            Assert.Equal(new[] { 2, 3 }, Risen(Fall(both, 2, 3)));
            Assert.Equal(new[] { 1L, 1L }, both.State.Units.Take(2).Select(unit => unit.Moments.Spent));
            Battle one = Start(Tank, Tank, Kit.Unit, Kit.Unit);
            Assert.Equal(new[] { 2 }, Risen(Fall(one, 2)));
            Assert.Equal(new[] { 1L, 0L }, one.State.Units.Take(2).Select(unit => unit.Moments.Spent));
            Assert.Equal(new[] { 2 }, Risen(Fall(one, 2)));
            Assert.Empty(Risen(Fall(one, 2)));
        }

        /// <summary>Not one who has been lying there for a while, though he has the lower slot.</summary>
        [Fact]
        public void WhoFellNowIsCalled()
        {
            Battle battle = Start(Kit.Unit, Tank with { Moments = new[] { On(Moment.AllyFell, true, CallOne with { OnlyRace = Race.God }) } }, Kit.Unit with { Race = Race.God });
            // The one he can do nothing for costs him nothing.
            Assert.Empty(Risen(Fall(battle, 0)));
            Assert.Equal(0, battle.State.Units[1].Moments.Spent);
            Assert.Equal(new[] { 2 }, Risen(Fall(battle, 2)));

            battle = Start(Kit.Unit, Tank, Kit.Unit);
            battle.State.Units[0].Health = 0;
            battle.State.Units[0].Alive = false;
            Assert.Equal(new[] { 2 }, Risen(Fall(battle, 2)));

            // Of two who call, the second does not spend his on the one who lay there before.
            battle = Start(Kit.Unit, Tank, Kit.Unit, Tank);
            battle.State.Units[0].Health = 0;
            battle.State.Units[0].Alive = false;
            Assert.Equal(new[] { 2 }, Risen(Fall(battle, 2)));
            Assert.Equal((1L, 0L), (battle.State.Units[1].Moments.Spent, battle.State.Units[3].Moments.Spent));
        }

        [Fact]
        public void WhoFallsTooCallsNobody()
        {
            Battle battle = Start(Kit.Unit, Tank, Kit.Unit);
            Assert.Empty(Risen(Fall(battle, 1, 2)));
            Assert.Equal((BattleOutcome.Running, 0L), (battle.State.Outcome, battle.State.Units[1].Moments.Spent));
            // Nobody is left who could: a defeat as always.
            Assert.Empty(Risen(Fall(battle, 0)));
            Assert.Equal(BattleOutcome.Defeat, battle.State.Outcome);
        }

        /// <summary>It is no action: neither a stun nor what he does just now has a say, and it stops nothing.</summary>
        [Fact]
        public void AStunnedOneCallsToo()
        {
            Battle battle = Start(Kit.Unit, Tank);
            battle.State.Units[1].Status.Set(StatusKind.Freeze, true);
            Assert.False(battle.State.Units[1].CanAct);
            Assert.Equal(new[] { 0 }, Risen(Fall(battle, 0)));
            Assert.True(battle.State.Units[1].Status.IsStunned);
        }

        /// <summary>An Arts that calls him back in the same tick comes first, and nothing is spent.</summary>
        [Fact]
        public void WhoIsCalledBackAnywayCostsNothing()
        {
            Battle battle = Start(Kit.Unit, Tank);
            battle.State.Units[0].ReviveHealth = 70;
            Assert.Equal(new[] { 0 }, Risen(Fall(battle, 0)));
            Assert.Equal((70L, 0L), (battle.State.Units[0].Health, battle.State.Units[1].Moments.Spent));
        }

        [Fact]
        public void WithoutOnceItComesForEachWhoFalls()
        {
            Battle battle = Start(Kit.Unit, With(On(Moment.AllyFell, false, Gift)), Kit.Unit);
            Fall(battle, 0, 2);
            Assert.Equal(2_000, battle.State.Units[1].Gauge.Milli);
            battle.Step();
            Assert.Equal(2_000, battle.State.Units[1].Gauge.Milli);
            // Only of his own side.
            Fall(battle, 3);
            Assert.Equal(2_000, battle.State.Units[1].Gauge.Milli);
        }

        // ---- I fell

        [Fact]
        public void LastBreath()
        {
            Battle battle = Start(Kit.Unit, Kit.Unit, Giver, Kit.Unit);
            Assert.Equal(new[] { 0, 1, 3 }, Risen(Fall(battle, 0, 1, 2, 3)));
            Assert.Equal(BattleOutcome.Running, battle.State.Outcome);
            Assert.Equal(new[] { 300L, 300, 0, 300 }, battle.State.Units.Take(4).Select(unit => unit.Health));
            battle.Step();
            Assert.Equal(BattleOutcome.Running, battle.State.Outcome);

            // Once: the next time it is the end.
            Assert.Empty(Risen(Fall(battle, 0, 1, 3)));
            Assert.Equal(BattleOutcome.Defeat, battle.State.Outcome);
        }

        /// <summary>The team gets its gauge after it stands again, or those who fell would have nothing of it.</summary>
        [Fact]
        public void WhoStandsUpGetsTheRest()
        {
            Battle battle = Start(Kit.Unit, With(On(Moment.SelfFell, true, CallAll, TeamGift)), Kit.Unit);
            Fall(battle, 0, 1);
            Assert.Equal(new[] { 50_000L, 0, 50_000 }, Gauge(battle));
        }

        /// <summary>One that calls back is kept until there is somebody to call.</summary>
        [Fact]
        public void AloneItIsKept()
        {
            Battle battle = Start(Kit.Unit, With(On(Moment.SelfFell, true, CallAll, TeamGift)), Kit.Unit);
            Fall(battle, 1);
            Assert.Equal((0L, 0L), (battle.State.Units[1].Moments.Spent, battle.State.Units[0].Gauge.Milli));
            battle.State.Units[1].ReviveHealth = 10;
            battle.Step();
            Assert.Equal(new[] { 0 }, Risen(Fall(battle, 0, 1)));

            // Without a call it needs only somebody who gets it.
            battle = Start(Kit.Unit, With(On(Moment.SelfFell, true, TeamGift)));
            Fall(battle, 1);
            Assert.Equal((1L, 50_000L), (battle.State.Units[1].Moments.Spent, battle.State.Units[0].Gauge.Milli));
        }

        /// <summary>Two who call each other: each fall counts once, so it ends, also where nothing limits it.</summary>
        [Fact]
        public void TwoWhoCallEachOther()
        {
            foreach (bool once in new[] { true, false })
            {
                UnitConfig giver = With(On(Moment.SelfFell, once, CallAll));
                Battle battle = Start(giver, giver);
                Assert.Equal(new[] { 1, 0 }, Risen(Fall(battle, 0, 1)));
                Assert.Equal(BattleOutcome.Running, battle.State.Outcome);
                Assert.Equal(once ? 0 : 2, Risen(Fall(battle, 0, 1)).Length);
                Assert.Equal(once ? BattleOutcome.Defeat : BattleOutcome.Running, battle.State.Outcome);
            }
        }

        /// <summary>The last breaths come first. Whoever fell in this tick has not seen another one fall in it, whatever his slot.</summary>
        [Fact]
        public void BothMomentsInOneTick()
        {
            foreach (bool tankFirst in new[] { true, false })
            {
                Battle battle = tankFirst ? Start(Tank, Giver, Kit.Unit) : Start(Giver, Tank, Kit.Unit);
                (int tank, int giver) = tankFirst ? (0, 1) : (1, 0);
                Assert.Equal(new[] { tank, 2 }, Risen(Fall(battle, 0, 1, 2)));
                Assert.Equal((0L, false), (battle.State.Units[tank].Moments.Spent, battle.State.Units[giver].Alive));

                // He stands: first her last breath, then he calls her.
                battle = tankFirst ? Start(Tank, Giver, Kit.Unit) : Start(Giver, Tank, Kit.Unit);
                Assert.Equal(new[] { 2, giver }, Risen(Fall(battle, giver, 2)));
            }
        }

        [Fact]
        public void TheLastEnemyTooCallsBack()
        {
            BattleSetup setup = Kit.Setup(new[] { Kit.Unit }, Kit.Unit, Giver);
            Battle battle = Battle.Create(Kit.Config, setup, 1, Kit.Fakes());
            Assert.Equal(new[] { 1 }, Risen(Fall(battle, 1, 2)));
            Assert.Equal(BattleOutcome.Running, battle.State.Outcome);
            Fall(battle, 1);
            Assert.Equal(BattleOutcome.Victory, battle.State.Outcome);

            // Both sides in one tick: the last wave down is still a victory.
            battle = Battle.Create(Kit.Config, Kit.Setup(new[] { Kit.Unit, Giver }, Kit.Unit), 1, Kit.Fakes());
            Fall(battle, 0, 1, 2);
            Assert.Equal(BattleOutcome.Victory, battle.State.Outcome);
        }

        /// <summary>Raid: one of each player. A moment is for the whole side, whoever it belongs to.</summary>
        [Fact]
        public void UnitsOfOtherPlayersCount()
        {
            BattleSetup setup = Kit.Setup(new[] { Kit.Unit, Kit.Unit, Tank }, Kit.Boss);
            setup = setup with { Players = setup.Players.Select((unit, i) => unit with { PlayerSlot = i, UnitSlot = 0 }).ToArray() };
            Assert.Equal(new[] { 1 }, Risen(Fall(Battle.Create(Kit.Config, setup, 1, Kit.Fakes()), 1)));
        }

        // ---- I was hit

        private static readonly UnitConfig Struck = With(On(Moment.WasHit, false, Gift));

        /// <summary>Three hits on whoever is in front, in ticks 1, 2 and 4 of the action.</summary>
        private static UnitConfig Striker => Kit.Boss with
        {
            Actions = new[]
            {
                Kit.Action(ActionSlot.Basic) with { DurationTicks = 6, CooldownTicks = 12, Hits = new[] { 0, 1, 3 }.Select(at => new HitConfig { AtTick = at, RateBp = 100 }).ToArray() },
            },
        };

        /// <summary>The gauge of the first unit after each tick, and how many hits there were by then.</summary>
        private static (long Gauge, int Hits)[] Play(Battle battle, int ticks)
        {
            int hits = 0;
            return Enumerable.Range(0, ticks).Select(_ =>
            {
                battle.Step();
                hits += battle.Events.All(BattleEventType.Hit).Length;
                return (battle.State.Units[0].Gauge.Milli, hits);
            }).ToArray();
        }

        [Fact]
        public void OncePerAction()
        {
            Assert.Equal(
                new[] { (1_000L, 1), (1_000, 2), (1_000, 2), (1_000, 3) }.Concat(Enumerable.Repeat((1_000L, 3), 8)).Concat(new[] { (2_000L, 4), (2_000, 5), (2_000, 5), (2_000, 6) }),
                Play(Start(Striker, new[] { Struck with { MaxHealth = 100_000 } }), 16));

            // Two enemies whose hits come in turn: each has paid once, not each change between the two.
            BattleSetup two = Kit.Setup(new[] { Struck with { MaxHealth = 100_000 } }, Striker, Striker);
            Battle battle = Battle.Create(Kit.Config, two, 1, Kit.Fakes());
            Assert.Equal((2_000L, 6), Play(battle, 4)[^1]);
            // What is over is forgotten, or the list would grow for the whole fight.
            Play(battle, 600);
            Assert.InRange(battle.State.Units[0].Moments.HitBy.Count, 1, 2);
        }

        /// <summary>He takes the hits of all others: one action, four hits in one tick, one payment.</summary>
        [Fact]
        public void WhoCoversIsPaidOnce()
        {
            var movement = new FakeMovement { Covers = (_, _, _) => new[] { 0, 1, 2, 3 } };
            BattleContext? now = null;
            var status = new FakeStatus { Redirect = _ => now!.State.Units[0] };
            now = Kit.Context(Kit.Fakes(movement: movement, status: status), Kit.Setup(new[] { Struck, Struck, Kit.Unit, Kit.Unit }, Striker));
            now.NextTick();
            new ActionStep().AdvanceActions(now);
            new ResolveStep().ResolveHits(now);
            Assert.Equal(4, now.Events.All(BattleEventType.Hit).Length);
            Assert.Equal(new[] { 1_000L, 0, 0, 0 }, now.State.Units.Take(4).Select(unit => unit.Gauge.Milli));
        }

        /// <summary>A barrier that takes all of it does not matter. A miss, a hit that cannot hurt and one without power do.</summary>
        [Fact]
        public void WhatIsAHit()
        {
            long Paid(BattleModules modules, UnitConfig? enemy = null) => Play(Start(enemy ?? Striker, new[] { Struck }, modules), 6)[^1].Gauge;
            Assert.Equal(1_000, Paid(Kit.Fakes(status: new FakeStatus { Absorbs = 1_000_000 })));
            Assert.Equal(0, Paid(Kit.Fakes(status: new FakeStatus { Misses = true })));
            Assert.Equal(0, Paid(Kit.Fakes(breaks: new FakeBreak { Allows = (_, _) => false })));
            Assert.Equal(0, Paid(Kit.Fakes(), Striker with { Actions = new[] { Kit.Action(ActionSlot.Basic) with { Hits = new[] { new HitConfig { BreakDamage = 5 } } } } }));
        }

        [Fact]
        public void DamageOverTimeIsNoHit()
        {
            Battle battle = FightKit.Start(Kit.Setup(new[] { Struck with { MaxHealth = 10_000 } }, Kit.Boss));
            battle.Give(FightKit.Ailment(9, StatusKind.Burn, SimInfo.FullBp), 0, 1);
            List<BattleEvent> events = battle.Play(100);
            Assert.True(events.Count(e => e.Type == BattleEventType.DamageOverTime) >= 3);
            Assert.Equal((0L, 0), (battle.State.Units[0].Gauge.Milli, battle.State.Units[0].Moments.HitBy.Count));
        }

        /// <summary>The hit that fells him pays nothing. If he is called back, the next hit of the same action may.</summary>
        [Fact]
        public void TheLastHitPaysNothing()
        {
            Battle battle = Start(Striker, new[] { Struck with { MaxHealth = 150 }, Tank });
            Assert.Equal(new[] { (1_000L, 1), (1_000, 2) }, Play(battle, 2));
            battle = Start(Striker, new[] { Struck with { MaxHealth = 100 }, Tank });
            // Tick 1 fells him and he is called back with 50, tick 2 fells him again.
            Assert.Equal(new[] { (0L, 1), (0, 2) }, Play(battle, 2));
            Assert.Equal((false, 0), (battle.State.Units[0].Alive, battle.State.Units[0].Moments.HitBy.Count));
        }

        /// <summary>Two who call when they are hit, hit in one tick, and one ally down: the second keeps his. With two down, one for each.</summary>
        [Theory]
        [InlineData(EffectTarget.LowestHealthAlly)]
        [InlineData(EffectTarget.OtherAllies)]
        public void TwoWhoCallForOneAlly(EffectTarget target)
        {
            UnitConfig caller = With(On(Moment.WasHit, true, CallOne with { Target = target })) with { MaxHealth = 100_000 };
            var movement = new FakeMovement { Covers = (_, _, _) => new[] { 0, 1 } };
            Battle battle = Start(Striker, new[] { caller, caller, Kit.Unit, Kit.Unit }, Kit.Fakes(movement: movement));
            LieDown(battle, 2);
            battle.Step();
            Assert.Equal(new[] { 2 }, Risen(battle.Events.All()));
            Assert.Equal(new[] { 1L, 0 }, battle.State.Units.Take(2).Select(unit => unit.Moments.Spent));

            if (target != EffectTarget.LowestHealthAlly) return;
            battle = Start(Striker, new[] { caller, caller, Kit.Unit, Kit.Unit }, Kit.Fakes(movement: movement));
            LieDown(battle, 2, 3);
            battle.Step();
            Assert.Equal(new[] { 2, 3 }, Risen(battle.Events.All()));
            Assert.Equal(new[] { 1L, 1 }, battle.State.Units.Take(2).Select(unit => unit.Moments.Spent));
        }

        private static void LieDown(Battle battle, params int[] units)
        {
            foreach (int unit in units) (battle.State.Units[unit].Health, battle.State.Units[unit].Alive) = (0, false);
        }

        /// <summary>Whoever is called by one who was hit stands in step 10, not in the middle of the hits of this tick.</summary>
        [Fact]
        public void WhoIsCalledByABlowStandsInStepTen()
        {
            BattleContext now = Kit.Context(Kit.Fakes(), Kit.Setup(new[] { With(On(Moment.WasHit, true, CallOne)), Kit.Unit }, Striker));
            (now.State.Units[1].Health, now.State.Units[1].Alive) = (0, false);
            now.NextTick();
            new ActionStep().AdvanceActions(now);
            new ResolveStep().ResolveHits(now);
            Assert.Equal((1L, false, 500L), (now.State.Units[0].Moments.Spent, now.State.Units[1].Alive, now.State.Units[1].ReviveHealth));
            new DeathStep().ResolveDeaths(now);
            Assert.Equal((true, 500L), (now.State.Units[1].Alive, now.State.Units[1].Health));
        }

        /// <summary>The enemies of an earlier wave are still in the list of units, but they strike nobody any more.</summary>
        [Fact]
        public void AnEarlierWaveIsForgotten()
        {
            BattleSetup setup = Kit.Setup(new[] { Struck with { MaxHealth = 100_000 } }, Striker);
            Battle battle = Battle.Create(Kit.Config, setup with { Waves = new[] { setup.Waves[0], setup.Waves[0] } }, 1, Kit.Fakes());
            Play(battle, 1);
            Fall(battle, 1);
            Play(battle, 5);
            Assert.Equal((1, 2_000L), (battle.State.Wave, battle.State.Units[0].Gauge.Milli));
            RefList<int> paid = battle.State.Units[0].Moments.HitBy;
            Assert.Equal((1, battle.State.Units[2].Action.Serial), (paid.Count, paid[0]));
        }

        // ---- Once

        [Fact]
        public void Continue()
        {
            UnitConfig hurt = With(On(Moment.WasHit, true, Gift), On(Moment.SelfFell, true, CallAll), On(Moment.WasHit, false, Gift with { Amount = 1 })) with { MaxHealth = 100_000 };
            Battle battle = Start(Striker, new[] { hurt, Tank });
            Assert.Equal(1_001, Play(battle, 1)[0].Gauge);
            Assert.Equal(new[] { 1 }, Risen(Fall(battle, 0, 1)));
            Fall(battle, 1);
            Assert.Equal(BattleOutcome.Defeat, battle.State.Outcome);
            Assert.Equal((3L, 0L), (battle.State.Units[0].Moments.Spent, battle.State.Units[1].Moments.Spent));

            battle.Step(new[] { BattleInput.Continue(battle.State.Tick + 1, 0) });
            Assert.Equal(BattleOutcome.Running, battle.State.Outcome);
            // What is spent stays spent, what comes each time still comes, and what was kept is still there.
            long before = battle.State.Units[0].Gauge.Milli;
            Assert.Equal(1, Play(battle, 20)[^1].Gauge - before);
            Assert.Equal((3L, 0L), (battle.State.Units[0].Moments.Spent, battle.State.Units[1].Moments.Spent));
            Assert.Equal(new[] { 0 }, Risen(Fall(battle, 0)));
            Assert.Empty(Risen(Fall(battle, 0, 1)));

            // A new fight has it again.
            Assert.Equal(1_001, Play(Start(Striker, new[] { hurt, Tank }), 1)[0].Gauge);
        }

        [Fact]
        public void TheNextWaveDoesNotGiveItBack()
        {
            BattleSetup setup = Kit.Setup(new[] { Kit.Unit, Tank }, Kit.Unit);
            Battle battle = Battle.Create(Kit.Config, setup with { Waves = new[] { setup.Waves[0], setup.Waves[0] } }, 1, Kit.Fakes());
            Assert.Equal(new[] { 0 }, Risen(Fall(battle, 0, 2)));
            Assert.Equal(1, battle.State.Wave);
            Assert.Empty(Risen(Fall(battle, 0)));
        }

        /// <summary>Each has its own "once", up to the last place there is.</summary>
        [Fact]
        public void ManyMomentsOfOneUnit()
        {
            MomentConfig[] many = Enumerable.Range(0, MomentState.Most).Select(i => On(Moment.AllyFell, i % 2 == 1, Gift with { Amount = 1 })).ToArray();
            Battle battle = Start(With(many), Kit.Unit, Kit.Unit);
            Fall(battle, 1);
            Assert.Equal(64, battle.State.Units[0].Gauge.Milli);
            Fall(battle, 2);
            Assert.Equal(64 + 32, battle.State.Units[0].Gauge.Milli);
            Assert.Throws<ArgumentException>(() => Start(With(many.Append(many[0]).ToArray())));
        }

        /// <summary>A chance is drawn only when the moment comes, and one that fails has been.</summary>
        [Fact]
        public void AChanceThatFailsIsSpent()
        {
            int called = 0;
            for (ulong seed = 0; seed < 200; seed++)
            {
                UnitConfig tank = With(On(Moment.AllyFell, true, CallOne with { ChanceBp = 5_000 }));
                Battle battle = Battle.Create(Kit.Config, Kit.Setup(new[] { Kit.Unit, tank }, Kit.Boss), seed, Kit.Fakes());
                called += Risen(Fall(battle, 0)).Length;
                Assert.Equal(1, battle.State.Units[1].Moments.Spent);
            }

            Assert.InRange(called, 70, 130);
        }

        // ---- Fights from before

        /// <summary>
        /// Written down on 2026-12-28 from the code before moments: the start number of the 60 wild fights and of the full fight. Their states and events, tick by
        /// tick, are in ArtsChainTests.OffChangesNothing. So a fight that is open while the app is updated goes on, and a stored one plays the same.
        /// </summary>
        [Fact]
        public void AFightWithoutMomentsKeepsItsNumber()
        {
            var all = new StateHasher();
            for (int number = 0; number < 60; number++)
            {
                var wild = new WildBattle(number, 400, old: true);
                all.Add(unchecked((long)BattleFingerprint.Of(WildBattle.Config, wild.Setup, wild.Seed)));
            }

            all.Add(unchecked((long)BattleFingerprint.Of(Kit.Config, FightKit.Setup(), 1)));
            Assert.Equal(17_446_496_666_512_056_118UL, all.Value);
        }
    }
}
