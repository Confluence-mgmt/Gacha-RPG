using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Game.Sim.Tests
{
    /// <summary>Effects with an "only if": one test for each thing they can ask, then what lasts.</summary>
    public class ConditionTests
    {
        private const long Gift = 7_000;
        private static readonly EffectConfig GiftToSelf = new EffectConfig { Id = 1, Kind = EffectKind.GaugeGift, Target = EffectTarget.Self, Amount = Gift };

        private static EffectCondition If(ConditionKind kind, int shareBp = 0) => new EffectCondition { Kind = kind, ShareBp = shareBp };

        private static EffectCondition IfBleeds(int level) => new EffectCondition { Kind = ConditionKind.EnemyHasStatus, StatusKind = StatusKind.Bleed, Level = level };

        private static EffectConfig Bleed(int level) => FightKit.Ailment(90 + level, StatusKind.Bleed, 100_000) with { Level = level, DurationTicks = SimInfo.Forever };

        /// <summary>One hit in the first tick, with these beside it.</summary>
        private static ActionConfig Skill(params EffectConfig[] effects) => Kit.Action(ActionSlot.Skill) with { DurationTicks = 1, Effects = effects };

        private static UnitConfig Hero(params ActionConfig[] actions) => Kit.Unit with { Actions = actions };

        private static BattleModules Modules(IDamage? damage = null, IMovement? movement = null) =>
            Kit.Fakes(damage: damage ?? new FakeDamage { Result = new DamageResult(1, HitFlags.None) }, status: new StatusModule(), movement: movement);

        private static Battle Start(UnitConfig hero, BattleModules? modules = null) =>
            Battle.Create(Kit.Config, Kit.Setup(new[] { hero, Kit.Unit }, Kit.Boss, Kit.Unit), 1, modules ?? Modules());

        private static UnitState Me(Battle battle) => battle.State.Units[0];
        private static UnitState Enemy(Battle battle) => battle.State.Units[2];

        /// <summary>Does the skill give its gauge, with this done to the fight before?</summary>
        private static bool Pays(EffectCondition condition, Action<Battle> before)
        {
            Battle battle = Start(Hero(Skill(GiftToSelf with { OnlyIf = condition })));
            before(battle);
            Use(battle);
            Assert.Contains(Me(battle).Gauge.Milli, new[] { 0, Gift });
            return Me(battle).Gauge.Milli == Gift;
        }

        private static void Use(Battle battle, InputAction action = InputAction.Skill) => battle.Step(new[] { new BattleInput(battle.State.Tick + 1, 0, 0, action) });

        // ---- One for each question

        [Fact]
        public void OwnHealth()
        {
            foreach ((long health, bool atLeast) in new[] { (1_000L, true), (800L, true), (799L, false), (1L, false) })
            {
                Assert.Equal(atLeast, Pays(If(ConditionKind.OwnHealthAtLeast, 8_000), battle => Me(battle).Health = health));
                Assert.Equal(!atLeast, Pays(If(ConditionKind.OwnHealthUnder, 8_000), battle => Me(battle).Health = health));
            }

            // Of nobody else.
            Assert.True(Pays(If(ConditionKind.OwnHealthAtLeast, 8_000), battle => battle.State.Units[1].Health = Enemy(battle).Health = 1));
        }

        [Fact]
        public void NoAilmentOnMe()
        {
            Assert.True(Pays(If(ConditionKind.NoAilment), _ => { }));
            Assert.True(Pays(If(ConditionKind.NoAilment), battle => { battle.Give(Bleed(1), 1, 2); battle.Give(Bleed(1), 2, 0); }));
            Assert.False(Pays(If(ConditionKind.NoAilment), battle => battle.Give(Bleed(1), 0, 2)));
        }

        /// <summary>The one it is aimed at, not another one who stands there.</summary>
        [Fact]
        public void TheEnemyIsBroken()
        {
            Assert.False(Pays(If(ConditionKind.EnemyBroken), battle => battle.State.Units[3].Break.IsBroken = true));
            Assert.True(Pays(If(ConditionKind.EnemyBroken), battle => Enemy(battle).Break.IsBroken = true));
        }

        [Fact]
        public void TheEnemysHealthIsUnder()
        {
            Assert.False(Pays(If(ConditionKind.EnemyHealthUnder, 3_000), battle => Enemy(battle).Health = 30_000));
            Assert.True(Pays(If(ConditionKind.EnemyHealthUnder, 3_000), battle => Enemy(battle).Health = 29_999));
            Assert.False(Pays(If(ConditionKind.EnemyHealthUnder, 3_000), battle => battle.State.Units[3].Health = 1));
        }

        [Fact]
        public void TheEnemyHasAStatus()
        {
            Assert.False(Pays(IfBleeds(2), battle => battle.Give(Bleed(1), 2, 0)));
            Assert.True(Pays(IfBleeds(2), battle => { battle.Give(Bleed(1), 2, 0); battle.Give(Bleed(1), 2, 1); }));
            Assert.True(Pays(IfBleeds(2), battle => battle.Give(Bleed(3), 2, 0)));
            Assert.False(Pays(IfBleeds(1), battle => battle.Give(FightKit.Ailment(5, StatusKind.Curse, 100_000), 2, 0)));
            Assert.True(Pays(IfBleeds(1) with { StatusKind = StatusKind.Curse }, battle => battle.Give(FightKit.Ailment(5, StatusKind.Curse, 100_000), 2, 0)));
        }

        /// <summary>Any hit of the action, also an earlier one, also the one in the very tick of the effect. The next action begins anew.</summary>
        [Fact]
        public void ThisActionWasCritical()
        {
            foreach (int critical in new[] { -1, 0, 1 })
            {
                var damage = new FakeDamage();
                ActionConfig twice = Skill(GiftToSelf with { OnlyIf = If(ConditionKind.Critical) }) with
                {
                    DurationTicks = 5,
                    EffectsAtTick = 3,
                    Hits = new[] { new HitConfig { RateBp = 1 }, new HitConfig { AtTick = 3, RateBp = 1 } },
                };
                Battle battle = Start(Hero(twice), Modules(damage));
                void Play(int hit)
                {
                    long before = Me(battle).Gauge.Milli;
                    for (int tick = 0; tick < 6; tick++)
                    {
                        damage.Result = new DamageResult(1, (tick == 0 && hit == 0) || (tick == 3 && hit == 1) ? HitFlags.Critical : HitFlags.None);
                        if (tick == 0) Use(battle);
                        else battle.Step();
                    }

                    Assert.Equal(hit < 0 ? 0 : Gift, Me(battle).Gauge.Milli - before);
                }

                Play(critical);
                Play(-1);
            }
        }

        /// <summary>For those who are hit it is one question too: the second blow was critical, so the first enemy gets it as well.</summary>
        [Fact]
        public void CriticalIsOfTheWholeAction()
        {
            var movement = new FakeMovement { Covers = (_, _, _) => new[] { 2, 3 } };
            var damage = new CriticalOn { Target = 3 };
            EffectConfig burn = FightKit.Ailment(8, StatusKind.Burn, 100_000) with { OnlyIf = If(ConditionKind.Critical) };
            foreach ((int on, int burning) in new[] { (3, 2), (2, 2), (-1, 0) })
            {
                damage.Target = on;
                Battle battle = Start(Hero(Skill() with { Hits = new[] { new HitConfig { RateBp = 1, Effects = new[] { burn } } } }), Modules(damage, movement));
                Use(battle);
                Assert.Equal(burning, battle.State.Units.Count(unit => unit.Status.Has(StatusKind.Burn)));
            }
        }

        /// <summary>Hits of one tick are simultaneous: whoever strikes critically and is struck to 0 in the same tick still gives what the hit gives.</summary>
        [Fact]
        public void CriticalOfOneWhoFallsInThatTick()
        {
            var movement = new FakeMovement { Covers = (source, _, _) => new[] { source.Side == Side.Players ? 2 : 0 } };
            EffectConfig burn = FightKit.Ailment(8, StatusKind.Burn, 100_000) with { OnlyIf = If(ConditionKind.Critical) };
            UnitConfig hero = Hero(Skill() with { Hits = new[] { new HitConfig { RateBp = 1, Effects = new[] { burn } } } }) with { MaxHealth = 1 };
            Battle battle = Battle.Create(Kit.Config, Kit.Setup(new[] { hero, Kit.Unit }, Kit.Boss with { Actions = new[] { Kit.Action(ActionSlot.Basic) } }), 1, Modules(new CriticalOn { Target = 2 }, movement));
            Use(battle);
            Assert.Equal((false, true), (Me(battle).Alive, Enemy(battle).Status.Has(StatusKind.Burn)));
        }

        private sealed class CriticalOn : BattleModule, IDamage
        {
            public int Target;

            public DamageResult Calculate(BattleContext ctx, UnitState source, UnitState target, ActionConfig action, HitConfig hit) =>
                new DamageResult(1, target.Index == Target ? HitFlags.Critical : HitFlags.None);

            public long AttackPowerMilli(BattleContext ctx, UnitState unit) => 1_000_000;
        }

        [Fact]
        public void FirstUseInThisFight()
        {
            EffectConfig first = GiftToSelf with { OnlyIf = If(ConditionKind.FirstUse) };
            // Two effects ask, and both belong to the first use. Each slot has its own.
            Battle battle = Start(Hero(Skill(first, first with { Id = 2 }), Skill(first) with { Slot = ActionSlot.Equip1, Id = 77 }));
            Use(battle);
            Assert.Equal(2 * Gift, Me(battle).Gauge.Milli);
            battle.Step();
            Use(battle);
            Assert.Equal(2 * Gift, Me(battle).Gauge.Milli);
            battle.Step();
            Use(battle, InputAction.Equip1);
            Assert.Equal(3 * Gift, Me(battle).Gauge.Milli);

            // No fall and no Continue gives it back.
            battle.Step();
            Me(battle).Health = battle.State.Units[1].Health = 0;
            battle.Step();
            battle.Step(new[] { BattleInput.Continue(battle.State.Tick + 1, 0) });
            Assert.Equal(BattleOutcome.Running, battle.State.Outcome);
            Use(battle);
            Assert.Equal(3 * Gift, Me(battle).Gauge.Milli);
        }

        [Fact]
        public void AUseThatWasStoppedWasNone()
        {
            Battle battle = Start(Hero(Skill(GiftToSelf with { OnlyIf = If(ConditionKind.FirstUse) }) with { DurationTicks = 5, EffectsAtTick = 3 }));
            Use(battle);
            Me(battle).Status.Set(StatusKind.Freeze, true);
            battle.Step();
            Assert.Equal(ActionPhase.None, Me(battle).Action.Phase);
            Me(battle).Status.Set(StatusKind.Freeze, false);
            Use(battle);
            for (int i = 0; i < 6; i++) battle.Step();
            Assert.Equal(Gift, Me(battle).Gauge.Milli);
        }

        // ---- Against whom

        /// <summary>What one blow on both enemies and one more does to each of them, with these passives.</summary>
        private static long[] Blow(Action<Battle> before, EffectConfig[] passives, UnitConfig? hero = null)
        {
            var movement = new FakeMovement { Covers = (_, _, _) => new[] { 1, 2, 3 } };
            UnitConfig enemy = Kit.Boss with { Defense = 2_000 };
            UnitConfig one = (hero ?? Kit.Unit) with { Passives = passives, Actions = new[] { Kit.Action(ActionSlot.Skill) with { DurationTicks = 1, Hits = new[] { new HitConfig { RateBp = 100_000 } } } } };
            Battle battle = Battle.Create(Kit.Config, Kit.Setup(new[] { one }, enemy, enemy, enemy), 1, Kit.Fakes(damage: new DamageModule(), status: new StatusModule(), movement: movement));
            before(battle);
            Use(battle);
            return battle.Events.All(BattleEventType.Hit).OrderBy(e => e.Target).Select(e => e.Extra).ToArray();
        }

        /// <summary>One blow on three: for each question about the enemy, and for each bonus that an attacker can have.</summary>
        [Theory]
        [InlineData(StatKind.AttackUp)]
        [InlineData(StatKind.IgnoreDefense)]
        [InlineData(StatKind.DamageUp)]
        [InlineData(StatKind.PhysicalDamageUp)]
        [InlineData(StatKind.NeutralDamageUp)]
        [InlineData(StatKind.HumanKiller)]
        [InlineData(StatKind.CriticalRate)]
        public void EachTargetAlone(StatKind stat)
        {
            var questions = new (EffectCondition If, Action<Battle, int> Make)[]
            {
                (If(ConditionKind.EnemyBroken), (battle, enemy) => battle.State.Units[enemy].Break.IsBroken = true),
                (If(ConditionKind.EnemyHealthUnder, 5_000), (battle, enemy) => battle.State.Units[enemy].Health = 49_999),
                (IfBleeds(2), (battle, enemy) => battle.Give(Bleed(2), enemy, 0)),
            };
            foreach ((EffectCondition question, Action<Battle, int> make) in questions)
            {
                EffectConfig always = FightKit.Buff(1, stat, 10_000, SimInfo.Forever) with { Target = EffectTarget.Self };
                for (int enemy = 1; enemy <= 3; enemy++)
                {
                    void Before(Battle battle) => make(battle, enemy);
                    long[] without = Blow(Before, Array.Empty<EffectConfig>()), with = Blow(Before, new[] { always }), asked = Blow(Before, new[] { always with { OnlyIf = question } });
                    Assert.True(with[enemy - 1] > without[enemy - 1]);
                    Assert.Equal(Enumerable.Range(1, 3).Select(i => i == enemy ? with[i - 1] : without[i - 1]), asked);
                }
            }
        }

        [Fact]
        public void CriticalBonusesAgainstOne()
        {
            UnitConfig sure = Kit.Unit with { BaseStats = new[] { new StatValue(StatKind.CriticalRate, 10_000) } };
            void Before(Battle battle) => battle.State.Units[2].Break.IsBroken = true;
            foreach (StatKind stat in new[] { StatKind.CriticalDamageUp, StatKind.SuperCritical })
            {
                EffectConfig always = FightKit.Buff(1, stat, 5_000, SimInfo.Forever) with { Target = EffectTarget.Self };
                long[] without = Blow(Before, Array.Empty<EffectConfig>(), sure), with = Blow(Before, new[] { always }, sure);
                Assert.Equal(new[] { without[0], with[1], without[2] }, Blow(Before, new[] { always with { OnlyIf = If(ConditionKind.EnemyBroken) } }, sure));
                Assert.NotEqual(without[1], with[1]);
            }
        }

        /// <summary>The sheet that everybody sees has none of it: a heal or a burn is against nobody.</summary>
        [Fact]
        public void NothingOfItIsInTheSheet()
        {
            Battle battle = Start(Kit.Unit with { Passives = new[] { FightKit.Buff(1, StatKind.AttackUp, 5_000, SimInfo.Forever) with { Target = EffectTarget.AllAllies, OnlyIf = If(ConditionKind.EnemyBroken) } } });
            Enemy(battle).Break.IsBroken = true;
            battle.Step();
            Assert.All(battle.State.Units.Take(2), unit => Assert.Equal((0L, 1L << (int)StatKind.AttackUp, 1), (unit.Stats[StatKind.AttackUp], unit.Status.Against, unit.Status.Running.Count)));
        }

        /// <summary>A passive and a timed one with the same question about the enemy: R39 holds, so the larger counts and not both.</summary>
        [Fact]
        public void TheSmallerOneWaitsAgainstTheEnemyToo()
        {
            EffectConfig large = FightKit.Buff(1, StatKind.DamageUp, 6_000, SimInfo.Forever) with { OnlyIf = If(ConditionKind.EnemyBroken) };
            void Broken(Battle battle) => battle.State.Units[1].Break.IsBroken = true;
            long[] one = Blow(Broken, new[] { large });
            Assert.Equal(one, Blow(battle => { Broken(battle); battle.Give(large with { Id = 2, RateBp = 2_000, DurationTicks = 90 }, 0, 0); }, new[] { large }));
            Assert.True(Blow(battle => { Broken(battle); battle.Give(large with { Id = 2, RateBp = 9_000, DurationTicks = 90 }, 0, 0); }, new[] { large })[0] > one[0]);
        }

        /// <summary>One row may stand twice in a kit with two questions. Which of them runs is a difference between two fights.</summary>
        [Fact]
        public void TheQuestionIsInTheHash()
        {
            ulong Of(EffectCondition? condition)
            {
                var hash = new StateHasher();
                new RunningEffect { Effect = new EffectConfig { Id = 5, OnlyIf = condition } }.AddTo(ref hash);
                return hash.Value;
            }

            EffectCondition?[] all = { null, If(ConditionKind.NoAilment), If(ConditionKind.OwnHealthUnder, 5_000), If(ConditionKind.OwnHealthUnder, 5_001), IfBleeds(1), IfBleeds(2), IfBleeds(2) with { StatusKind = StatusKind.Burn } };
            Assert.Equal(all.Length, all.Select(Of).Distinct().Count());
        }

        /// <summary>What a heal or a burn is worth is asked without an enemy. The healer who is hurt himself is not the enemy either.</summary>
        [Fact]
        public void AgainstNobody()
        {
            EffectConfig strong = FightKit.Buff(1, StatKind.AttackUp, 10_000, SimInfo.Forever) with { OnlyIf = If(ConditionKind.EnemyHealthUnder, 9_000) };
            Battle Of(params EffectConfig[] passives) => Battle.Create(Kit.Config, Kit.Setup(new[] { Kit.Unit with { Passives = passives } }, Kit.Boss), 1, Kit.Fakes(damage: new DamageModule(), status: new StatusModule()));
            long Power(Battle battle)
            {
                battle.State.Units[0].Health = 1;
                var ctx = new BattleContext(Kit.Config, new BattleSetup(), battle.State, new BattleModules());
                return ctx.Modules.Damage.AttackPowerMilli(ctx, battle.State.Units[0]);
            }

            Assert.Equal(Power(Of()), Power(Of(strong)));
            Assert.True(Power(Of(strong with { OnlyIf = null })) > Power(Of()));
        }

        /// <summary>For those who are hit the question is about each of them, when the effect comes: after the blow.</summary>
        [Fact]
        public void WhoIsHitIsAskedAlone()
        {
            var movement = new FakeMovement { Covers = (_, _, _) => new[] { 2, 3 } };
            foreach (EffectTarget target in new[] { EffectTarget.HitTarget, EffectTarget.AllEnemies })
            {
                EffectConfig down = FightKit.Buff(4, StatKind.DefenseDown, 1_000, 60) with { Target = target, OnlyIf = If(ConditionKind.EnemyBroken) };
                ActionConfig blow = target == EffectTarget.AllEnemies ? Skill(down) : Skill() with { Hits = new[] { new HitConfig { RateBp = 1, Effects = new[] { down } } } };
                Battle battle = Start(Hero(blow), Modules(movement: movement));
                battle.State.Units[3].Break.IsBroken = true;
                Use(battle);
                Assert.Equal(new[] { 0L, 0, 0, 1_000 }, battle.State.Units.Select(unit => unit.Stats[StatKind.DefenseDown]));
                // It asks once. What it gave stays for its time.
                battle.State.Units[3].Break.IsBroken = false;
                battle.Step();
                Assert.Equal(1_000, battle.State.Units[3].Stats[StatKind.DefenseDown]);
            }

            Battle dying = Start(Hero(Skill() with { Hits = new[] { new HitConfig { RateBp = 1, Effects = new[] { Bleed(1) with { OnlyIf = If(ConditionKind.EnemyHealthUnder, 5_000) } } } } }));
            Enemy(dying).Health = 50_000;
            Use(dying);
            Assert.True(Enemy(dying).Status.Has(StatusKind.Bleed));
        }

        // ---- While

        private static readonly EffectConfig TeamAttack = FightKit.Buff(1, StatKind.AttackUp, 2_500, SimInfo.Forever) with { Target = EffectTarget.AllAllies };

        /// <summary>
        /// The one who gives it stands in each of the four places. He is hurt, healed, gets an ailment and falls; who has the bonus is written down after each
        /// tick, by the one it is and not by the place. All have it or none has it, in the same ticks.
        /// </summary>
        [Fact]
        public void SameForEveryOrder()
        {
            foreach (EffectCondition question in new[] { If(ConditionKind.OwnHealthAtLeast, 8_000), If(ConditionKind.OwnHealthUnder, 8_000), If(ConditionKind.NoAilment) })
            {
                var seen = new HashSet<string>();
                for (int place = 0; place < 4; place++)
                {
                    UnitConfig[] team = Enumerable.Repeat(Kit.Unit, 4).ToArray();
                    team[place] = Kit.Unit with { Passives = new[] { TeamAttack with { OnlyIf = question } } };
                    // Hits everybody in tick 3, in the order of the units.
                    UnitConfig boss = Kit.Boss with { Actions = new[] { Kit.Action(ActionSlot.Basic) with { DurationTicks = 90, Hits = new[] { new HitConfig { AtTick = 2, RateBp = 1 } } } } };
                    var movement = new FakeMovement { Covers = (_, _, _) => new[] { 0, 1, 2, 3 } };
                    Battle battle = Battle.Create(Kit.Config, Kit.Setup(team, boss), 1, Modules(new FakeDamage { Result = new DamageResult(201, HitFlags.None) }, movement));
                    UnitState giver = battle.State.Units[place];
                    var line = new List<string>();
                    void Look()
                    {
                        long[] all = battle.State.Units.Take(4).Where(unit => unit.Alive).Select(unit => unit.Stats[StatKind.AttackUp]).Distinct().ToArray();
                        line.Add(Assert.Single(all).ToString());
                    }

                    Look();
                    for (int tick = 1; tick <= 14; tick++)
                    {
                        if (tick == 5) battle.Give(FightKit.Heal(2, 5_000, EffectTarget.Self), place, place);
                        if (tick == 7) battle.Give(FightKit.Ailment(3, StatusKind.Curse, 100_000) with { DurationTicks = 2 }, place, 4);
                        if (tick == 11) giver.Health = 0;
                        if (tick == 13) giver.ReviveHealth = 1_000;
                        battle.Step();
                        Look();
                    }

                    seen.Add(string.Join(" ", line));
                }

                string expected = question.Kind switch
                {
                    // Tick 0, then 1 to 14. In 13 he stands up in step 10, and all have it again from the next step 8 on.
                    ConditionKind.OwnHealthAtLeast => "2500 2500 2500 0 0 2500 2500 2500 2500 2500 2500 0 0 0 2500",
                    ConditionKind.OwnHealthUnder => "0 0 0 2500 2500 0 0 0 0 0 0 0 0 0 0",
                    _ => "2500 2500 2500 2500 2500 2500 2500 0 2500 2500 2500 0 0 0 2500",
                };
                Assert.Equal(expected, Assert.Single(seen));
            }
        }

        /// <summary>A timed one too, and it is the giver who is asked, also for a bonus that only another one has.</summary>
        [Fact]
        public void ATimedBuffAsksItsGiver()
        {
            EffectConfig buff = FightKit.Buff(1, StatKind.DamageUp, 3_000, 4) with { Target = EffectTarget.OtherAllies, OnlyIf = If(ConditionKind.OwnHealthAtLeast, 5_000) };
            Battle battle = Start(Hero(Skill(buff)));
            UnitState friend = battle.State.Units[1];
            friend.Health = 1;
            Use(battle);
            Assert.Equal(3_000, friend.Stats[StatKind.DamageUp]);
            Me(battle).Health = 400;
            battle.Step();
            Assert.Equal((0L, 1), (friend.Stats[StatKind.DamageUp], friend.Status.Running.Count));
            Me(battle).Health = 500;
            battle.Step();
            Assert.Equal(3_000, friend.Stats[StatKind.DamageUp]);
            battle.Step();
            battle.Step();
            Assert.Equal((0L, 0), (friend.Stats[StatKind.DamageUp], friend.Status.Running.Count));
        }

        /// <summary>Another question is another bonus: neither takes the place of the other, and one that is off keeps nobody waiting.</summary>
        [Fact]
        public void WhatAddsUp()
        {
            EffectConfig plain = FightKit.Buff(1, StatKind.DamageUp, 1_000, 90) with { Target = EffectTarget.HitTarget }, healthy = plain with { Id = 2, RateBp = 5_000, DurationTicks = SimInfo.Forever, OnlyIf = If(ConditionKind.OwnHealthAtLeast, 8_000) };
            Battle battle = Start(Kit.Unit);
            UnitState friend = battle.State.Units[1];
            long Now()
            {
                battle.Step();
                return friend.Stats[StatKind.DamageUp];
            }

            battle.Give(healthy, 1, 0);
            battle.Give(plain, 1, 0);
            Assert.Equal(6_000, Now());

            // The same question of two givers: one bonus. The larger one whose giver is healthy counts, and a passive is not lost for a while.
            battle.Give(healthy with { Id = 3, RateBp = 2_000 }, 1, 1);
            Assert.Equal(6_000, Now());
            Me(battle).Health = 700;
            Assert.Equal(3_000, Now());
            friend.Health = 700;
            Assert.Equal(1_000, Now());
            Me(battle).Health = 900;
            Assert.Equal(6_000, Now());
            friend.Health = 900;
            Assert.Equal(6_000, Now());

            // The same question of one giver, for a time: as always the larger one counts, and after it the other.
            battle.Give(healthy with { Id = 4, RateBp = 7_000, DurationTicks = 3 }, 1, 0);
            Assert.Equal(new[] { 8_000L, 8_000, 6_000 }, new[] { Now(), Now(), Now() });
        }

        // ---- With other rules

        /// <summary>A moment whose effects all say no is not spent.</summary>
        [Fact]
        public void AMomentIsKept()
        {
            var moment = new MomentConfig { When = Moment.AllyFell, OncePerFight = true, Effects = new[] { GiftToSelf with { OnlyIf = If(ConditionKind.OwnHealthUnder, 5_000) } } };
            Battle battle = Battle.Create(Kit.Config, Kit.Setup(new[] { Kit.Unit with { Moments = new[] { moment } }, Kit.Unit, Kit.Unit }, Kit.Boss), 1, Modules());
            battle.State.Units[1].Health = 0;
            battle.Step();
            Assert.Equal((0L, 0L), (Me(battle).Moments.Spent, Me(battle).Gauge.Milli));
            Me(battle).Health = 499;
            battle.State.Units[2].Health = 0;
            battle.Step();
            Assert.Equal((1L, Gift), (Me(battle).Moments.Spent, Me(battle).Gauge.Milli));
        }

        /// <summary>A no costs no roll, so the chances that follow are those of a fight without the effect.</summary>
        [Fact]
        public void ANoRollsNothing()
        {
            RngStreams After(EffectCondition? condition)
            {
                Battle battle = Start(Hero(Skill(GiftToSelf with { ChanceBp = 5_000, OnlyIf = condition })));
                Use(battle);
                return battle.State.Rng;
            }

            ulong none = Hash(Start(Hero(Skill())).State.Rng);
            Assert.NotEqual(none, Hash(After(null)));
            Assert.Equal(none, Hash(After(If(ConditionKind.EnemyBroken))));

            static ulong Hash(RngStreams rng)
            {
                var hash = new StateHasher();
                rng.AddTo(ref hash);
                return hash.Value;
            }
        }

        /// <summary>What an effect without a question does is kept nowhere: neither a critical hit nor a first use is in the hash then.</summary>
        [Fact]
        public void WithoutAQuestionNothingIsKept()
        {
            Battle battle = Start(Hero(Skill(GiftToSelf)), Modules(new FakeDamage { Result = new DamageResult(1, HitFlags.Critical) }));
            Use(battle);
            Assert.Equal((false, 0), (Me(battle).Action.WasCritical, Me(battle).Action.FirstUse(ActionSlot.Skill, false)));
        }
    }
}
