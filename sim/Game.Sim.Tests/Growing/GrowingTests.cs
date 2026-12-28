using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using static Game.Sim.Tests.StatusKit;

namespace Game.Sim.Tests
{
    /// <summary>A bonus that grows with the health its giver has lost, and one that holds for one action only (T-133).</summary>
    public class GrowingTests
    {
        private static readonly EffectConfig Rage = Forever(Buff(StatKind.AttackUp, 6_000)) with { MostAtHealthBp = 3_000, Target = EffectTarget.Self };

        private static long AttackUp(UnitState unit) => unit.Stats[StatKind.AttackUp];

        /// <summary>Nothing unhurt, 60% at 30% of the health, a straight line between them, and no more below.</summary>
        [Fact]
        public void ByMissingHealth()
        {
            var kit = new StatusKit();
            kit.Give(Rage, 0, 0);
            foreach ((long health, long bonus) in new[] { (1_000L, 0L), (999L, 8L), (930L, 600L), (650L, 3_000L), (301L, 5_991L), (300L, 6_000L), (299L, 6_000L), (1L, 6_000L), (650L, 3_000L), (1_000L, 0L) })
            {
                kit[0].Health = health;
                kit.Run(1);
                Assert.Equal((health, bonus), (health, AttackUp(kit[0])));
            }

            // It is told once, with the most, and never again when it changes.
            Assert.Equal(6_000, Assert.Single(kit.All(BattleEventType.BuffStarted)).Amount);
            Assert.Empty(kit.All(BattleEventType.BuffEnded));
        }

        /// <summary>Never too much, never less with less health, and no overflow with the most health a fight can have.</summary>
        [Theory]
        [InlineData(997)]
        [InlineData(1_000_000_000_000)]
        public void TheLineOnlyRises(long most)
        {
            var kit = new StatusKit(setup: Kit.Setup(new[] { Kit.Unit with { MaxHealth = most }, Kit.Unit }, Kit.Boss));
            EffectConfig rage = Rage with { RateBp = 100_000, MostAtHealthBp = 1 };
            long last = -1;
            for (long step = 0; step < 997; step++)
            {
                kit[0].Health = most - (most / 997 * step);
                long now = ConditionFlow.Grown(kit[0], rage);
                Assert.InRange(now, last, 100_000);
                Assert.True(now * 9_999 * most <= (System.Numerics.BigInteger)100_000 * 10_000 * (most - kit[0].Health));
                last = now;
            }

            Assert.True(last > 99_000);
        }

        /// <summary>It is the giver who is asked. When he falls it is worth nothing, for all in the same tick, and it is back when he stands.</summary>
        [Fact]
        public void TheHealthOfTheGiver()
        {
            foreach (int place in new[] { 0, 1, 2, 3 })
            {
                var kit = new StatusKit();
                for (int unit = 0; unit < 4; unit++) kit.Give(Rage, unit, place);
                kit[(place + 1) % 4].Health = 1;
                kit.Run(1);
                Assert.All(Enumerable.Range(0, 4), unit => Assert.Equal(0, AttackUp(kit[unit])));
                kit[place].Health = 650;
                kit.Run(1);
                Assert.All(Enumerable.Range(0, 4), unit => Assert.Equal(3_000, AttackUp(kit[unit])));
                kit[place].Health = 0;
                kit.Run(1);
                Assert.All(Enumerable.Range(0, 4), unit => Assert.Equal(0, AttackUp(kit[unit])));
                kit[place].ReviveHealth = 300;
                kit.Run(2);
                Assert.All(Enumerable.Range(0, 4), unit => Assert.Equal(6_000, AttackUp(kit[unit])));
            }
        }

        /// <summary>What it is worth counts between rivals, at every moment, and it is no rival of a bonus that does not grow.</summary>
        [Fact]
        public void AmongOthers()
        {
            var kit = new StatusKit();
            kit.Give(Buff(StatKind.AttackUp, 2_500), 0, 1);
            kit.Give(Rage with { DurationTicks = 300 }, 0, 0);
            kit.Give(Rage with { DurationTicks = 300 }, 0, 1); // the newer one, and its giver is unhurt
            kit[0].Health = 650;
            kit.Run(1);
            Assert.Equal((2_500 + 3_000, 3), (AttackUp(kit[0]), kit[0].Status.Running.Count));
            kit[1].Health = 300;
            kit.Run(1);
            Assert.Equal(2_500 + 6_000, AttackUp(kit[0]));
            kit[1].Health = 990;
            kit.Run(1);
            Assert.Equal(2_500 + 3_000, AttackUp(kit[0]));

            // Of one giver the newer one takes the place, and one without an end waits for a larger one.
            kit.Give(Rage with { DurationTicks = 300, RateBp = 4_000 }, 0, 0);
            Assert.Equal(2_500 + 2_000, AttackUp(kit[0]));
            kit.Give(Rage, 0, 0);
            Assert.Equal((2_500 + 3_000, 4), (AttackUp(kit[0]), kit[0].Status.Running.Count));
        }

        /// <summary>With a question about himself, and with one about the enemy, where it is in no sheet.</summary>
        [Fact]
        public void WithAQuestion()
        {
            var kit = new StatusKit();
            kit.Give(Rage with { OnlyIf = new EffectCondition { Kind = ConditionKind.OwnHealthUnder, ShareBp = 5_000 } }, 0, 0);
            kit[0].Health = 650;
            kit.Run(1);
            Assert.Equal(0, AttackUp(kit[0]));
            kit[0].Health = 475;
            kit.Run(1);
            Assert.Equal(4_500, AttackUp(kit[0]));

            kit = new StatusKit();
            kit.Give(Rage with { OnlyIf = new EffectCondition { Kind = ConditionKind.EnemyBroken } }, 0, 0);
            kit[0].Health = 650;
            kit.Run(1);
            Assert.Equal((0L, 0L), (AttackUp(kit[0]), new StatsAgainst(kit[0], kit[Boss])[StatKind.AttackUp]));
            kit[Boss].Break.IsBroken = true;
            Assert.Equal((0L, 3_000L), (AttackUp(kit[0]), new StatsAgainst(kit[0], kit[Boss])[StatKind.AttackUp]));
        }

        /// <summary>The blow itself: at 30% health it is exactly as hard as with a plain bonus of the most, in between as hard as with that much.</summary>
        [Fact]
        public void TheBlowIsHarder()
        {
            long Hit(long health, EffectConfig? passive)
            {
                var blow = Kit.Action(ActionSlot.Skill) with { DurationTicks = 1, Hits = new[] { new HitConfig { RateBp = 1_000_000 } } };
                UnitConfig hero = Kit.Unit with { Actions = new[] { blow }, Passives = passive == null ? Array.Empty<EffectConfig>() : new[] { passive } };
                Battle battle = Battle.Create(Kit.Config, Kit.Setup(new[] { hero }, Kit.Boss), 1, Kit.Fakes(damage: new DamageModule(), status: new StatusModule()));
                battle.State.Units[0].Health = health;
                battle.Step();
                battle.Step(new[] { new BattleInput(2, 0, 0, InputAction.Skill) });
                return Assert.Single(battle.Events.All(BattleEventType.Hit)).Extra;
            }

            EffectConfig plain = Rage with { MostAtHealthBp = 0 };
            Assert.Equal(Hit(1_000, null), Hit(1_000, Rage));
            Assert.Equal(Hit(650, plain with { RateBp = 3_000 }), Hit(650, Rage));
            Assert.Equal(Hit(300, plain), Hit(300, Rage));
            Assert.True(Hit(300, Rage) > Hit(650, Rage) && Hit(650, Rage) > Hit(1_000, Rage));
        }

        // ---- One action only

        private static readonly EffectConfig Sure = Buff(StatKind.CriticalRate, 10_000) with { DurationTicks = 0, Target = EffectTarget.Self };

        /// <summary>
        /// All hits of this action, also the first, and no hit before, after or of anybody else, also not in the very same tick. Nothing is on the unit.
        /// </summary>
        [Fact]
        public void ThisActionOnly()
        {
            var hits = new[] { new HitConfig { RateBp = 10_000 }, new HitConfig { AtTick = 2, RateBp = 10_000 }, new HitConfig { AtTick = 4, RateBp = 10_000 } };
            UnitConfig hero = Kit.Unit with
            {
                Actions = new[]
                {
                    Kit.Action(ActionSlot.Basic) with { DurationTicks = 1 },
                    Kit.Action(ActionSlot.Skill) with { DurationTicks = 5, Hits = hits, Bonuses = new[] { Sure } },
                    Kit.Action(ActionSlot.Equip1) with { DurationTicks = 5, Hits = hits },
                },
            };
            Battle battle = Battle.Create(Kit.Config, Kit.Setup(new[] { hero, hero }, Kit.Boss with { MaxHealth = 1_000_000_000 }), 1, Kit.Fakes(damage: new DamageModule(), status: new StatusModule()));
            var seen = new List<BattleEvent>();
            for (int tick = 1; tick <= 40; tick++)
            {
                if (tick == 5) battle.Step(new[] { new BattleInput(5, 0, 0, InputAction.Skill) });
                else if (tick == 20) battle.Step(new[] { new BattleInput(20, 0, 0, InputAction.Equip1) });
                else battle.Step();
                seen.AddRange(battle.Events.All());
                Assert.Equal((0, 0L), (battle.State.Units[0].Status.Running.Count, battle.State.Units[0].Stats[StatKind.CriticalRate]));
            }

            BattleEvent[] blows = seen.Where(e => e.Type == BattleEventType.Hit).ToArray();
            Assert.Equal(3, blows.Count(e => e.ActionId == 101));
            Assert.Equal(3, blows.Count(e => e.ActionId == 105));
            Assert.Contains(blows, e => e.Source == 1 && e.Tick == blows.First(blow => blow.ActionId == 101).Tick);
            Assert.All(blows, e => Assert.Equal(e.ActionId == 101, (e.Flags & HitFlags.Critical) != 0));
            Assert.DoesNotContain(seen, e => e.Type is BattleEventType.BuffStarted or BattleEventType.BuffEnded);
        }

        /// <summary>It adds to what is there, asks about each enemy alone, and is for the state and the kind of unit it names.</summary>
        [Fact]
        public void WhatABonusOfAnActionAsks()
        {
            BattleContext ctx = Kit.Context(setup: Kit.Setup(new[] { Kit.Unit with { Element = Element.Fire } }, Kit.Boss, Kit.Boss));
            UnitState hero = ctx.State.Units[0], broken = ctx.State.Units[1], whole = ctx.State.Units[2];
            broken.Break.IsBroken = true;
            hero.Stats[StatKind.CriticalRate] = 500;
            long Of(UnitState? enemy, EffectConfig bonus) => new StatsAgainst(hero, enemy, Kit.Action(ActionSlot.Skill) with { Bonuses = new[] { bonus } })[StatKind.CriticalRate];
            Assert.Equal((10_500L, 500L), (Of(whole, Sure), Of(null, Sure)));
            EffectConfig asks = Sure with { OnlyIf = new EffectCondition { Kind = ConditionKind.EnemyBroken } };
            Assert.Equal((10_500L, 500L), (Of(broken, asks), Of(whole, asks)));
            Assert.Equal((10_500L, 500L), (Of(whole, Sure with { OnlyElement = Element.Fire }), Of(whole, Sure with { OnlyElement = Element.Water })));
            Assert.Equal((10_500L, 500L), (Of(whole, Sure with { OnlyRace = Race.Human }), Of(whole, Sure with { OnlyRace = Race.God })));
            Assert.Equal(500, Of(whole, Sure with { Stage = 1 }));
            hero.Stance.Stage = 1;
            Assert.Equal((10_500L, 500L), (Of(whole, Sure with { Stage = 1 }), Of(whole, Sure with { Stage = 2 })));
            Assert.Equal(500, Of(whole, Sure with { StatKind = StatKind.AttackUp }));
        }
    }
}
