using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Config;
using Game.Sim;
using Game.Sim.FromConfig;
using Game.Strings;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using ConditionKind = Game.Sim.ConditionKind;
using EffectCondition = Game.Sim.EffectCondition;
using DamageType = Game.Sim.DamageType;
using EffectKind = Game.Sim.EffectKind;
using EffectTarget = Game.Sim.EffectTarget;
using Element = Game.Sim.Element;
using GaugeCategory = Game.Sim.GaugeCategory;
using Moment = Game.Sim.Moment;
using Race = Game.Sim.Race;
using StatusKind = Game.Sim.StatusKind;

namespace Game.BattleOverlay.Tests
{
    /// <summary>T-180: what the text of an item says is what the sim does with it, also for effects that no item has yet.</summary>
    public sealed class FightWordsTests
    {
        private static readonly StringTable Texts = Fights.Texts();
        private static readonly FightWords Words = new FightWords(Texts, Fights.Config);

        /// <summary>With the two limits that a config has only when it has an effect for them.</summary>
        private static readonly BattleConfig Rules = RulesFromConfig.Make(Fights.Config) is var rules ? rules with
        {
            Status = rules.Status with { HealByDamageMaxBp = Fights.Config.Combat.Actions.HealByDamageMaxBp!.Value },
            Flow = rules.Flow with { ItemSpeedUpMaxBp = Fights.Config.Combat.Actions.EquipmentSpeedUpMaxBp!.Value },
        } : rules;

        private static string[] Says(EffectConfig effect, BattleConfig? rules = null) => Words.Lines(new ActionConfig { Effects = new[] { effect } }, rules).ToArray();

        private static string[] SaysInTheBlow(params EffectConfig[] bonuses) => Words.Lines(new ActionConfig { Slot = ActionSlot.Equip1, Hits = new[] { new HitConfig { RateBp = 10_000 } }, Bonuses = bonuses }).Skip(1).ToArray();

        private static EffectConfig Buff(StatKind stat, EffectTarget target = EffectTarget.Self) => new EffectConfig { Kind = EffectKind.StatBuff, StatKind = stat, RateBp = 3000, DurationTicks = 300, Target = target };

        /// <summary>
        /// The words themselves. Without its own line each kind would say what the last one says: ItemsReady was "Skill ready 0 s sooner".
        /// </summary>
        [Test]
        public void EveryEffectSaysWhatItDoes()
        {
            void Is(string line, EffectConfig effect) => CollectionAssert.AreEqual(new[] { line }, Says(effect));
            var one = new EffectConfig { Target = EffectTarget.Self };
            Is("You can use all items again at once, once in a fight", one with { Kind = EffectKind.ItemsReady });
            Is("Skill ready 2 s sooner for yourself", one with { Kind = EffectKind.CooldownCut, Amount = 60 });
            Is("Skill ready 1.5 s sooner for yourself", one with { Kind = EffectKind.CooldownCut, Amount = 45 });
            Is("All enemies arrive with a 20% shorter Break bar, once in a fight", new EffectConfig { Kind = EffectKind.BreakBarCut, RateBp = 2000, Target = EffectTarget.AllEnemies });
            Is("You ignite, 180 s", one with { Kind = EffectKind.Stance, DurationTicks = 5400 });
            Is("You go on to stage 2, if ignited", one with { Kind = EffectKind.StanceUp });

            // What works each second says so, and what it costs.
            var share = one with { Basis = AmountBasis.TargetMaxHealth, RateBp = 150 };
            Is("Healing of 1.5% of your full health for yourself", share with { Kind = EffectKind.Heal });
            Is("Healing of 1.5% of your full health each second for yourself, 8 s", share with { Kind = EffectKind.Heal, DurationTicks = 240 });
            Is("Healing of 1.5% of their full health each second for all allies, 8 s", share with { Kind = EffectKind.Heal, DurationTicks = 240, Target = EffectTarget.AllAllies });
            Is("Costs 1.5% of your full health", share with { Kind = EffectKind.SpendHealth });
            Is("Costs 1.5% of your full health each second, 8 s", share with { Kind = EffectKind.Drain, DurationTicks = 240 });

            // One that grows is worth nothing at full health.
            Is("Attack up (30%) for yourself, 10 s", Buff(StatKind.AttackUp));
            Is("Attack up (up to 30%) for yourself, 10 s. All of it at 25% of your health or less", Buff(StatKind.AttackUp) with { MostAtHealthBp = 2500 });
            Is("Attack up (12.5%) for all allies, 10 s. Adds up, 3 at most", Buff(StatKind.AttackUp, EffectTarget.AllAllies) with { RateBp = 1250, CanStack = true, MaxStacks = 3 });

            // For this blow and for no other.
            CollectionAssert.AreEqual(new[] { "Critical chance up (100%) in this blow" }, SaysInTheBlow(Buff(StatKind.CriticalRate) with { RateBp = 10_000, DurationTicks = 0 }));

            // An ailment lasts as long as the rules say, and wounds stay.
            Is("Paralysis for the enemy it hits, 5 s", new EffectConfig { Kind = EffectKind.Ailment, StatusKind = StatusKind.Paralysis });
            Is("Bleed +2 for the enemy it hits, until healed", new EffectConfig { Kind = EffectKind.Ailment, StatusKind = StatusKind.Bleed, Level = 2 });

            var lines = Enum.GetValues(typeof(EffectKind)).Cast<EffectKind>().Select(k => Says(Example(k)).Single()).ToArray();
            Assert.AreEqual(lines.Length, lines.Distinct().Count(), "two kinds say the same: " + string.Join("; ", lines));
        }

        private static EffectConfig Example(EffectKind kind) => new EffectConfig
        {
            Kind = kind,
            Target = kind == EffectKind.Cover || kind == EffectKind.Revive ? EffectTarget.OtherAllies : EffectTarget.Self,
            Amount = kind == EffectKind.GaugeGift || kind == EffectKind.GaugePerSecond ? 5000 : 60,
            RateBp = 1000,
            DurationTicks = kind == EffectKind.Heal || kind == EffectKind.Drain || kind == EffectKind.GaugePerSecond ? 300 : 0,
        };

        /// <summary>The words of each question, and of two bonuses of one kind both. That the sim asks the same: AllTheSchemaAllows.</summary>
        [Test]
        public void EveryConditionIsNamed()
        {
            EffectCondition If(ConditionKind kind, int share = 0, StatusKind status = default, int level = 0) => new EffectCondition { Kind = kind, ShareBp = share, StatusKind = status, Level = level };
            string Asks(EffectConfig effect, EffectCondition condition) => Says(effect with { OnlyIf = condition }).Single();
            var heal = new EffectConfig { Kind = EffectKind.GaugeGift, Amount = 5000, Target = EffectTarget.AllAllies };
            var poison = new EffectConfig { Kind = EffectKind.Ailment, StatusKind = StatusKind.Poison, Target = EffectTarget.AllEnemies };
            Assert.AreEqual("Attack up (30%) for yourself, 10 s, while you are under 40% health", Asks(Buff(StatKind.AttackUp), If(ConditionKind.OwnHealthUnder, 4000)));
            Assert.AreEqual("Attack up (30%) for yourself, 10 s, while you are at 50% health or less", Asks(Buff(StatKind.AttackUp), If(ConditionKind.OwnHealthUnder, 5001)));
            Assert.AreEqual("Attack up (30%) for yourself, 10 s, while you are free of ailments", Asks(Buff(StatKind.AttackUp), If(ConditionKind.NoAilment)));
            Assert.AreEqual("Attack up (30%) for yourself, 10 s, against enemies that are hit by Bleed 2 or more", Asks(Buff(StatKind.AttackUp), If(ConditionKind.EnemyHasStatus, 0, StatusKind.Bleed, 2)));
            Assert.AreEqual("5 gauge for all allies, if you are at 80% health or more", Asks(heal, If(ConditionKind.OwnHealthAtLeast, 8000)));
            Assert.AreEqual("5 gauge for all allies, if the target is broken", Asks(heal, If(ConditionKind.EnemyBroken)));
            Assert.AreEqual("5 gauge for all allies, if a hit was critical", Asks(heal, If(ConditionKind.Critical)));
            Assert.AreEqual("5 gauge for all allies, only the first time in a fight", Asks(heal, If(ConditionKind.FirstUse)));
            Assert.AreEqual("Poison for all enemies, 10 s, only if under 30% health", Asks(poison, If(ConditionKind.EnemyHealthUnder, 3000)));

            Assert.AreEqual("5 gauge for all allies (Fire only)", Says(heal with { OnlyElement = Element.Fire }).Single());
            Assert.AreEqual("5 gauge for all allies (Fire Beasts only)", Says(heal with { OnlyElement = Element.Fire, OnlyRace = Race.Beast }).Single());
            Assert.AreEqual("5 gauge for all allies, if you are ignited to stage 2", Says(heal with { Stage = 2 }).Single());

            CollectionAssert.AreEqual(new[] { "Attack up (30%) for yourself (Fire only) in this blow" }, SaysInTheBlow(Buff(StatKind.AttackUp) with { DurationTicks = 0, OnlyElement = Element.Fire }));
            Assert.AreEqual("Costs 60 health for yourself (Humans only)", Says(new EffectConfig { Kind = EffectKind.SpendHealth, Amount = 60, OnlyRace = Race.Human, Target = EffectTarget.Self }).Single());

            // One for everybody and more against the wounded: both stand there.
            var more = Buff(StatKind.AttackUp) with { RateBp = 1000, OnlyIf = If(ConditionKind.EnemyBroken) };
            CollectionAssert.AreEqual(new[] { "Attack up (30%) for yourself, 10 s", "Attack up (10%) for yourself, 10 s, against enemies that are broken" }, Words.Lines(new ActionConfig { Effects = new[] { Buff(StatKind.AttackUp), more } }));
            CollectionAssert.AreEqual(new[] { "Attack up (30%) in this blow", "Attack up (10%) in this blow, against enemies that are broken" }, SaysInTheBlow(Buff(StatKind.AttackUp) with { DurationTicks = 0 }, more with { DurationTicks = 0 }));
        }

        private static ActionConfig Blow(params EffectConfig[] effects) => new ActionConfig
        {
            Id = 1,
            Slot = ActionSlot.Equip1,
            Element = Element.Fire,
            CooldownTicks = 3,
            DurationTicks = 2,
            EffectsAtTick = 1,
            Hits = new[] { new HitConfig { AtTick = 1, RateBp = 10_000, Effects = effects.Where(e => e.Target == EffectTarget.HitTarget).ToArray() } },
            Effects = effects.Where(e => e.Target != EffectTarget.HitTarget).ToArray(),
        };

        private static string OnlyLine(ActionConfig action, BattleConfig? rules = null) => Words.Lines(action, rules ?? Rules).Skip(1).First();

        /// <summary>The state of a unit, its stages and the shorter bar: no item may have them, so nothing in AllTheSchemaAllows does.</summary>
        [Test]
        public void WhatOnlyAUnitHas()
        {
            var buff = Buff(StatKind.AttackUp) with { DurationTicks = 60 };
            var gauge = new EffectConfig { Kind = EffectKind.GaugeGift, Amount = 5000, Target = EffectTarget.AllAllies };
            var trial = new Trial(Rules);
            foreach (var effect in new[] { buff, gauge })
                foreach (var asked in new[] { 0, 1, 2 })
                {
                    var action = Blow(effect with { Stage = asked });
                    var from = Enumerable.Range(0, 3).First(stage => trial.Play(action, new World { Stage = stage }).Count > 0);
                    Assert.AreEqual(Deserves(action, Rules, false, 2) + new[] { "", ", if you are ignited", ", if you are ignited to stage 2" }[from], OnlyLine(action));
                }

            var lights = Blow(new EffectConfig { Kind = EffectKind.Stance, DurationTicks = 60, Target = EffectTarget.Self });
            Assert.AreEqual(Deserves(lights, Rules), OnlyLine(lights));
            var lifts = Blow(new EffectConfig { Kind = EffectKind.StanceUp, Target = EffectTarget.Self });
            Assert.AreEqual(0, trial.Play(lifts, new World()).Count, "nothing to lift");
            Assert.AreEqual(("You go on to stage 2, if ignited", 1L), (OnlyLine(lifts), trial.Play(lifts, new World { Stage = 1 })[Trial.Stance].Most[0]));

            var shorter = Blow(new EffectConfig { Kind = EffectKind.BreakBarCut, RateBp = 2000, Target = EffectTarget.AllEnemies });
            var bar = trial.Play(shorter, new World { Uses = new[] { 2, 12 } })[Trial.Bar];
            Assert.AreEqual(("5 6 7", -2000L, 1), (bar.Who, bar.Last[5], bar.Steps[5].Count), "a fifth of 10,000, once");
            Assert.AreEqual("All enemies arrive with a 20% shorter Break bar, once in a fight", OnlyLine(shorter));
        }

        /// <summary>So often as it says, over many uses.</summary>
        [Test]
        public void TheChanceIsTheOneSaid()
        {
            foreach (var effect in new[]
            {
                new EffectConfig { Kind = EffectKind.CooldownCut, Amount = 1, Target = EffectTarget.Self }, // from a skill that waits for 5,000 ticks
                new EffectConfig { Kind = EffectKind.Ailment, StatusKind = StatusKind.Paralysis, DurationTicks = 2, Target = EffectTarget.HitTarget },
            })
            {
                var action = Blow(effect with { ChanceBp = 2500 });
                var uses = Enumerable.Range(0, 800).Select(i => 2 + i * 5).ToArray();
                var came = new Trial(Rules).Play(action, new World { Uses = uses }).Values.First();
                // An ailment comes and goes, a tick less stays.
                var often = came.Steps.Values.First().Count / (effect.Kind == EffectKind.Ailment ? 2.0 : 1) / uses.Length;
                Assert.AreEqual(.25, often, .05, "{0}: {1} times, the last in tick {2}", effect.Kind, came.Steps.Values.First().Count, came.Steps.Values.First().Last());
                StringAssert.EndsWith(". 25% chance", OnlyLine(action));
            }
        }

        /// <summary>What comes by itself, with each moment of the schema: before the moment there is nothing, with it comes what the line says, and once in a fight is once.</summary>
        [Test]
        public void WhatComesByItself()
        {
            var moments = Schema("skills")["properties"]!["skills"]!["items"]!["properties"]!["when"]!["enum"]!.Select(m => ((string)m!).Replace("_", "")).ToArray();
            CollectionAssert.AreEquivalent(moments, Enum.GetNames(typeof(Moment)).Select(m => m.ToLowerInvariant()));
            var gift = new EffectConfig { Id = 1, Kind = EffectKind.GaugeGift, Amount = 5000, Target = EffectTarget.OtherAllies };
            foreach (Moment when in Enum.GetValues(typeof(Moment)))
                foreach (var isOnce in new[] { false, true })
                {
                    var moment = new MomentConfig { When = when, OncePerFight = isOnce, Effects = new[] { gift } };
                    UnitSetup Unit(int slot, params MomentConfig[] its) => new UnitSetup { UnitSlot = slot, StartX = 1000 + slot, Unit = new UnitConfig { MaxHealth = 1_000_000, Attack = 100, Moments = its } };
                    var strikes = new ActionConfig { Id = 1, Slot = ActionSlot.Basic, DurationTicks = 10, ReachMilli = 100_000, Hits = new[] { new HitConfig { AtTick = 1, RateBp = 10_000 } }, Area = new AreaSpec { Shape = AreaShape.All } };
                    var foe = Unit(0);
                    var battle = Battle.Create(Rules, new BattleSetup { Players = new[] { Unit(0, moment), Unit(1), Unit(2) }, Waves = new[] { new WaveSetup { Enemies = new[] { foe with { StartX = 9000, Unit = foe.Unit with { Actions = when == Moment.WasHit ? new[] { strikes } : Array.Empty<ActionConfig>() } } } } } }, 1);
                    var units = battle.State.Units;
                    void Play(int ticks) { for (var i = 0; i < ticks; i++) battle.Step(); }
                    if (when != Moment.WasHit)
                    {
                        Play(20);
                        Assert.AreEqual(0, units[2].Gauge.Milli, "nothing has happened yet");
                        units[when == Moment.SelfFell ? 0 : 1].Health = 0;
                    }
                    Play(3);
                    Assert.AreEqual((0L, 5000L), (units[0].Gauge.Milli, units[2].Gauge.Milli), "{0}", when);
                    // Again: another blow, or the same one falls once more.
                    if (when != Moment.WasHit)
                    {
                        var fallen = units[when == Moment.SelfFell ? 0 : 1];
                        (fallen.Alive, fallen.Health) = (true, 0);
                    }
                    Play(12);
                    Assert.AreEqual(isOnce, units[2].Gauge.Milli == 5000, "{0}", when);
                    var name = when == Moment.AllyFell ? "When an ally falls" : when == Moment.SelfFell ? "When you fall" : "When you are hit";
                    CollectionAssert.AreEqual(new[] { name + (isOnce ? ", once in a fight: " : ": ") + "5 gauge for all other allies" }, Words.Lines(moment, Rules));
                }
            // Nobody chooses there. The sim takes the one with the least health.
            var heal = new MomentConfig { Effects = new[] { new EffectConfig { Kind = EffectKind.Cleanse, Target = EffectTarget.LowestHealthAlly } } };
            CollectionAssert.AreEqual(new[] { "When an ally falls: Takes away all ailments from the ally with the least health" }, Words.Lines(heal));
        }

        /// <summary>Whom a blow reaches, and so who gets what it brings.</summary>
        [Test]
        public void ABlowSaysWhomItReaches()
        {
            foreach (var (shape, blow, who, reached) in new[]
            {
                (AreaShape.Single, "to one enemy", "the enemy it hits", "5"), (AreaShape.Box, "to all enemies near the target", "every enemy it hits", "5 6"),
                (AreaShape.Line, "to all enemies in one line", "every enemy it hits", "5 6"), (AreaShape.All, "to all enemies", "every enemy it hits", "5 6 7"),
            })
            {
                // They stand 500 apart, each in a row of its own, 400 deeper than the one before.
                var action = Blow(new EffectConfig { Kind = EffectKind.Ailment, StatusKind = StatusKind.Seal, Target = EffectTarget.HitTarget, DurationTicks = 60 }) with { Area = new AreaSpec { Shape = shape, WidthMilli = 1200, DepthMilli = 900 } };
                Assert.AreEqual(reached, new Trial(Rules).Play(action, new World())[Trial.Status + (int)StatusKind.Seal].Who, "{0}", shape);
                CollectionAssert.AreEqual(new[] { "100% physical damage " + blow, "Seal for " + who + ", 2 s", "Ready again after 0.1 s" }, Words.Lines(action, Rules));
            }
            StringAssert.EndsWith("to all enemies, but not to those that float", Words.Lines(new ActionConfig { Hits = new[] { new HitConfig { RateBp = 1 } }, Area = new AreaSpec { Shape = AreaShape.All, IsGround = true } }).First());
        }

        /// <summary>In the Arena a heal is worth less than it is in a stage, and the text of the same item says so there.</summary>
        [Test]
        public void HealsAreSaidAsTheyAreInThisFight()
        {
            var arena = Rules with { Status = Rules.Status with { HealingBp = 8000 } };
            foreach (var ticks in new[] { 0, 60 })
            {
                var heal = Blow(new EffectConfig { Kind = EffectKind.Heal, Basis = AmountBasis.TargetMaxHealth, RateBp = 250, DurationTicks = ticks, Target = EffectTarget.AllAllies });
                Assert.AreEqual(Deserves(heal, Rules), OnlyLine(heal));
                Assert.AreEqual(Deserves(heal, arena), OnlyLine(heal, arena));
                StringAssert.StartsWith("Healing of 2% of ", OnlyLine(heal, arena));
            }

            // What comes back of the damage, and the most of it.
            foreach (var (rules, share, most) in new[] { (Rules, "10%", "5%"), (arena, "8%", "4%") })
            {
                var back = Blow() with { Bonuses = new[] { Buff(StatKind.HealByDamage) with { RateBp = 1000, DurationTicks = 0 } } };
                Assert.AreEqual("You get " + share + " of the damage done back as health in this blow. No more than " + most + " of full health for each action", OnlyLine(back, rules));
                foreach (var (power, isMost) in new[] { (1_000_000L, false), (100_000_000_000L, true) })
                {
                    var changes = new Trial(rules).Play(back with { Hits = new[] { new HitConfig { AtTick = 1, RateBp = power } } }, new World());
                    var damage = Hit(power, rules);
                    var healed = changes[Trial.Health].Last[0];
                    var wanted = isMost ? Trial.HealthOf(0) * double.Parse(most.TrimEnd('%')) / 100 : damage * double.Parse(share.TrimEnd('%')) / 100;
                    Assert.AreEqual(1, healed / wanted, .001);
                }
            }

            // What a blow of this power takes: the same without the bonus, against nothing.
            static double Hit(long power, BattleConfig rules)
            {
                var unit = new UnitSetup { Unit = new UnitConfig { Attack = 1000, Defense = 1000, MaxHealth = 1 } };
                var setup = new BattleSetup { Players = new[] { unit }, Waves = new[] { new WaveSetup { Enemies = new[] { unit } } } };
                var state = Battle.Create(rules, setup, 1).State;
                return new DamageModule().Calculate(new BattleContext(rules, setup, state, new BattleModules()), state.Units[0], state.Units[1], new ActionConfig { Element = Element.Fire }, new HitConfig { RateBp = power }).Amount;
            }
        }

        /// <summary>
        /// The names of the numbers that the damage reads, asked of the damage itself: up is more and down is less, seen from whoever has it, and one that counts for one element, race or type only says
        /// for which.
        /// </summary>
        [Test]
        public void EveryStatIsCalledWhatItDoes()
        {
            var asked = 0;
            foreach (StatKind stat in Enum.GetValues(typeof(StatKind)))
            {
                var name = Texts.Text(TextIds.StatOf + stat);
                foreach (var isMine in new[] { true, false })
                {
                    var ways = new List<(Element Element, DamageType Type, Race Race)>();
                    var signs = new HashSet<int>();
                    foreach (Element element in Enum.GetValues(typeof(Element)))
                        foreach (DamageType type in Enum.GetValues(typeof(DamageType)))
                            foreach (Race race in Enum.GetValues(typeof(Race)))
                                foreach (var critical in new[] { 0, SimInfo.FullBp })
                                {
                                    long Damage(long bp)
                                    {
                                        UnitSetup Unit(bool has) => new UnitSetup { Unit = new UnitConfig { Attack = 1000, Defense = 1000, MaxHealth = 1, Race = race, BaseStats = new[] { new StatValue(stat, has ? bp : 0), new StatValue(StatKind.CriticalRate, critical) } } };
                                        var setup = new BattleSetup { Players = new[] { Unit(isMine) }, Waves = new[] { new WaveSetup { Enemies = new[] { Unit(!isMine) } } } };
                                        var state = Battle.Create(Rules, setup, 1).State;
                                        return new DamageModule().Calculate(new BattleContext(Rules, setup, state, new BattleModules()), state.Units[0], state.Units[1], new ActionConfig { Slot = ActionSlot.Arts, Element = element, DamageType = type }, new HitConfig { RateBp = 1_000_000 }).Amount;
                                    }
                                    var sign = Math.Sign(Damage(SimInfo.FullBp / 2 * (stat == StatKind.CriticalRate || stat == StatKind.CriticalResist ? 2 : 1)) - Damage(0));
                                    if (sign == 0) continue;
                                    signs.Add(sign);
                                    ways.Add((element, type, race));
                                }
                    if (ways.Count == 0) continue;
                    asked++;
                    Assert.AreEqual(1, signs.Count, "{0}", stat);
                    var isLess = name.Contains("down") || name.Contains("less");
                    // He who takes more has less resistance, or "takes more".
                    if (isMine) Assert.AreEqual(signs.Single() < 0, isLess, name);
                    else Assert.AreEqual(signs.Single() > 0, name.Contains("down") || name.Contains("more"), name);
                    foreach (var only in new object[] { ways[0].Element, ways[0].Type, ways[0].Race })
                    {
                        var isOnly = ways.All(w => only is Element ? w.Element.Equals(only) : only is DamageType ? w.Type.Equals(only) : w.Race.Equals(only));
                        var word = only.ToString()!;
                        Assert.AreEqual(isOnly, name.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0, "{0}: {1}", name, word);
                    }
                }
            }
            Assert.AreEqual(42, asked, "so many the damage reads");
        }

        /// <summary>T-188: a revive that comes by itself is for the one who fell, and so is what comes with it. The sim is asked who that is.</summary>
        [Test]
        public void WhoFell()
        {
            var revive = new EffectConfig { Id = 1, Kind = EffectKind.Revive, RateBp = 3000, Target = EffectTarget.LowestHealthAlly };
            var gift = new EffectConfig { Id = 2, Kind = EffectKind.GaugeGift, Amount = 5000, Target = EffectTarget.LowestHealthAlly };
            var guard = new EffectConfig { Id = 3, Kind = EffectKind.StatBuff, StatKind = StatKind.DamageTakenDown, RateBp = 1000, DurationTicks = 300, Target = EffectTarget.LowestHealthAlly };
            const string ally = "When an ally falls, once in a fight: ", own = "When you fall, once in a fight: ", brings = "Brings the one who fell back with 30% health", either = "the one who fell or else the ally with the least health";
            // Who fell is of Water, all others of Fire.
            foreach (var (when, effects, back, gifted, lines) in new[]
            {
                (Moment.AllyFell, new[] { revive, gift }, "1", "1", new[] { ally + brings, ally + "5 gauge for the one who fell" }),
                (Moment.AllyFell, new[] { gift }, "", "2", new[] { ally + "5 gauge for the ally with the least health" }),
                (Moment.AllyFell, new[] { revive, gift with { OnlyElement = Element.Fire } }, "1", "2", new[] { ally + brings, ally + "5 gauge for " + either + " (Fire only)" }),
                (Moment.AllyFell, new[] { revive, gift with { OnlyElement = Element.Water } }, "1", "1", new[] { ally + brings, ally + "5 gauge for " + either + " (Water only)" }),
                (Moment.AllyFell, new[] { revive, gift with { OnlyRace = Race.Human } }, "1", "1", new[] { ally + brings, ally + "5 gauge for " + either + " (Humans only)" }),
                (Moment.AllyFell, new[] { revive with { ChanceBp = 1 }, gift }, "", "2", new[] { ally + brings + ". 0.01% chance", ally + "5 gauge for " + either }),
                (Moment.AllyFell, new[] { revive with { ChanceBp = 9999 }, gift }, "1", "1", new[] { ally + brings + ". 99.99% chance", ally + "5 gauge for " + either }),
                (Moment.AllyFell, new[] { revive with { OnlyElement = Element.Fire }, gift }, "", "", new[] { ally + "Brings the one who fell (Fire only) back with 30% health", ally + "5 gauge for " + either }),
                (Moment.AllyFell, new[] { revive with { OnlyElement = Element.Water }, gift }, "1", "1", new[] { ally + "Brings the one who fell (Water only) back with 30% health", ally + "5 gauge for " + either }),
                (Moment.AllyFell, new[] { revive, gift, guard }, "1", "1", new[] { ally + brings, ally + "5 gauge for the one who fell", ally + "The one who fell takes 10% less damage, 10 s" }),
                (Moment.AllyFell, new[] { revive with { ChanceBp = 9999 }, gift, guard }, "1", "1", new[] { ally + brings + ". 99.99% chance", ally + "5 gauge for " + either, ally + "The one who fell or else the ally with the least health takes 10% less damage, 10 s" }),
                (Moment.AllyFell, new[] { gift, guard }, "", "2", new[] { ally + "5 gauge for the ally with the least health", ally + "The ally with the least health takes 10% less damage, 10 s" }),
                (Moment.SelfFell, new[] { revive with { Target = EffectTarget.OtherAllies }, gift }, "3", "2", new[] { own + "Brings all other fallen allies back with 30% health", own + "5 gauge for the ally with the least health" }),
            })
            {
                var moment = new MomentConfig { When = when, OncePerFight = true, Effects = effects };
                UnitSetup Unit(int slot) => new UnitSetup { UnitSlot = slot, StartX = 1000 + slot, Unit = new UnitConfig { MaxHealth = 1000, Element = slot == 1 ? Element.Water : Element.Fire, Moments = slot == 0 ? new[] { moment } : Array.Empty<MomentConfig>() } };
                var battle = Battle.Create(Rules, new BattleSetup { Players = Enumerable.Range(0, 4).Select(Unit).ToArray(), Waves = new[] { new WaveSetup { Enemies = new[] { Unit(9) } } } }, 1);
                var state = battle.State;
                // The third one is badly hurt, the fourth one fell long ago.
                state.Units[2].Health = 100;
                (state.Units[3].Health, state.Units[3].Alive) = (0, false);
                state.Units[when == Moment.SelfFell ? 0 : 1].Health = 0;
                battle.Step();
                string Which(Func<UnitState, bool> isSo) => string.Join(" ", state.Units.Where(isSo).Select(u => u.Index));
                Assert.AreEqual((back, gifted), (Which(u => u.Alive && u.Health == 300), Which(u => u.Gauge.Milli == 5000)), string.Join(" | ", lines));
                if (effects.Contains(guard)) Assert.AreEqual(gifted, Which(u => u.Stats[StatKind.DamageTakenDown] > 0));
                CollectionAssert.AreEqual(lines, Words.Lines(moment, Rules));
            }
            // Nobody fell just now, and nobody chooses.
            CollectionAssert.AreEqual(new[] { "When you are hit: Brings one fallen ally back with 30% health" }, Words.Lines(new MomentConfig { When = Moment.WasHit, Effects = new[] { revive } }));
        }

        /// <summary>A bonus with a time of its own is given if the state is there, and stays when it goes. One without goes with it.</summary>
        [Test]
        public void IfOrWhile()
        {
            var trial = new Trial(Rules);
            foreach (var stage in new[] { 1, 2 })
            {
                var end = stage == 1 ? "" : " to stage 2";
                var action = Blow(Buff(StatKind.AttackUp) with { DurationTicks = 60, Stage = stage });
                const int key = Trial.Stats + (int)StatKind.AttackUp;
                Assert.AreEqual(60, trial.Play(action, new World { Stage = stage, StageUntil = 20 })[key].Ticks[0], "the state ends long before it");
                Assert.AreEqual("Attack up (30%) for yourself, 2 s, if you are ignited" + end, OnlyLine(action));

                var passive = Buff(StatKind.AttackUp) with { DurationTicks = SimInfo.Forever, Stage = stage };
                var lights = new EffectConfig { Kind = EffectKind.Stance, DurationTicks = 60, Target = EffectTarget.Self };
                var burns = trial.Play(Blow(lights, new EffectConfig { Kind = EffectKind.StanceUp, Target = EffectTarget.Self }), new World { Passives = new[] { passive } });
                Assert.AreEqual(burns[Trial.Stance].Ticks[0], burns[key].Ticks[0], "as long as the state");
                Assert.AreEqual("Attack up (30%) for yourself, while you are ignited" + end, OnlyLine(Blow(passive)));
            }
        }

        /// <summary>An ailment without an end stays when the state of its giver goes, so it is no "while".</summary>
        [Test]
        public void AnAilmentStaysAfterTheState()
        {
            var action = Blow(new EffectConfig { Kind = EffectKind.Ailment, StatusKind = StatusKind.Bleed, Level = 1, Stage = 1, DurationTicks = SimInfo.Forever, Target = EffectTarget.HitTarget });
            Assert.AreEqual(1, new Trial(Rules).Play(action, new World { Stage = 1, StageUntil = 20 }, 0, 100)[Trial.Status + (int)StatusKind.Bleed].Last[5], "long after the state");
            Assert.AreEqual("Bleed +1 for the enemy it hits, until healed, if you are ignited", OnlyLine(action));
        }

        /// <summary>
        /// The answer to a question about oneself is the one after the effects that came before. Each pair is played at healths around the edge: a sentence says "after the effects above" exactly where the
        /// first one can change whether the second one comes.
        /// </summary>
        [Test]
        public void WhatComesBeforeCounts()
        {
            var trial = new Trial(Rules);
            var self = new EffectConfig { Id = 1, Target = EffectTarget.Self, Basis = AmountBasis.TargetMaxHealth, RateBp = 1000 };
            var firsts = new[]
            {
                self with { Kind = EffectKind.Heal }, self with { Kind = EffectKind.Heal, Target = EffectTarget.AllAllies }, self with { Kind = EffectKind.Heal, Target = EffectTarget.OtherAllies },
                self with { Kind = EffectKind.Heal, Target = EffectTarget.LowestHealthAlly }, self with { Kind = EffectKind.Heal, DurationTicks = 60 }, self with { Kind = EffectKind.SpendHealth },
                self with { Kind = EffectKind.Cleanse }, self with { Kind = EffectKind.Ailment, StatusKind = StatusKind.Poison }, self with { Kind = EffectKind.CooldownCut, Amount = 1 },
                self with { Kind = EffectKind.Heal, OnlyIf = new EffectCondition { Kind = ConditionKind.Critical } },
            };
            var turned = 0;
            foreach (var first in firsts)
                foreach (var kind in new[] { ConditionKind.OwnHealthUnder, ConditionKind.OwnHealthAtLeast, ConditionKind.NoAilment })
                    foreach (var isBonus in new[] { false, true })
                    {
                        var asks = (isBonus ? Buff(StatKind.AttackUp) with { DurationTicks = 60 } : new EffectConfig { Kind = EffectKind.StanceUp }) with { Id = 2, Target = EffectTarget.Self, OnlyIf = new EffectCondition { Kind = kind, ShareBp = kind == ConditionKind.NoAilment ? 0 : 5000 } };
                        bool Comes(int health, bool isAiling, params EffectConfig[] effects) =>
                            trial.Play(Blow(effects), new World { Stage = 1, OwnHealth = health, IsAiling = isAiling, CriticalBp = SimInfo.FullBp }, -1).ContainsKey(isBonus ? Trial.Stats + (int)StatKind.AttackUp : Trial.Stance);
                        var isTurned = new[] { 4500, 5500 }.Any(h => new[] { false, true }.Any(a => Comes(h, a, first, asks) != Comes(h, a, asks)));
                        var line = Words.Lines(Blow(first, asks), Rules).ElementAt(2);
                        // A bonus asks all the time, so it says nothing of what came before.
                        Assert.AreEqual(isTurned && !isBonus, line.EndsWith(" after the effects above"), "{0}, {1}: {2}", first.Kind, first.Target, line);
                        if (isTurned && !isBonus) turned++;
                    }
            Assert.AreEqual(10, turned, "three heals and a price for two questions of health, and two for the ailments");
        }

        /// <summary>
        /// Two of one kind that do not add up, for each two targets, played alone and together. Where the later one always takes the place of the first, that one has no sentence. Where it may, the
        /// sentence says so. Where nobody can get both, nothing is said.
        /// </summary>
        [Test]
        public void WhichOneCounts()
        {
            var trial = new Trial(Rules);
            var own = new[] { EffectTarget.Self, EffectTarget.LowestHealthAlly, EffectTarget.AllAllies, EffectTarget.OtherAllies };
            var foes = new[] { EffectTarget.HitTarget, EffectTarget.AllEnemies };
            var heal = new EffectConfig { Kind = EffectKind.Heal, Basis = AmountBasis.TargetMaxHealth };
            var barrier = new EffectConfig { Kind = EffectKind.Barrier, Basis = AmountBasis.SourceMaxHealth };
            var checks = 0;
            foreach (var (kind, targets) in new[] { (Buff(StatKind.AttackUp), own), (Buff(StatKind.DefenseDown), foes), (heal, own), (barrier, own), (Buff(StatKind.AttackUp) with { CanStack = true }, own) })
                foreach (var a in targets)
                    foreach (var b in targets)
                    {
                        // The first one is the stronger one, and still it goes.
                        var ones = new[] { kind with { Id = 1, StackGroup = kind.CanStack ? 1 : 0, RateBp = 300, DurationTicks = 90, Target = a }, kind with { Id = 2, StackGroup = kind.CanStack ? 2 : 0, RateBp = 100, DurationTicks = 60, Target = b } };
                        var both = Blow(ones);
                        ones = both.Effects.Concat(both.Hits[0].Effects).ToArray(); // as they come
                        bool isLeft = false, meets = false;
                        foreach (var choice in targets == foes ? new[] { 0, 1 } : new[] { -1, 0, 1 })
                        {
                            Change Of(ActionConfig action) => Fact(trial.Play(action, new World(), choice, 160)).Change!;
                            Change first = Of(Blow(ones[0])), later = Of(Blow(ones[1])), together = Of(both);
                            foreach (var unit in first.Most.Keys)
                            {
                                var shared = later.Most.ContainsKey(unit);
                                meets |= shared;
                                if (!shared) isLeft = true;
                                if (!shared) Assert.AreEqual(first.Most[unit], together.Most[unit]);
                                else if (kind.CanStack) Assert.AreEqual(first.Most[unit] + later.Most[unit], together.Most[unit]);
                                else Assert.AreEqual((later.Most[unit], later.Ticks[unit]), (together.Most[unit], together.Ticks[unit]), "the later one, as if there were no other");
                            }
                        }
                        const string note = ", but if both come, only the last one counts";
                        var lines = Words.Lines(both, Rules).Skip(1).Reverse().Skip(1).Reverse().ToArray();
                        var name = kind.Kind + ": " + a + ", " + b;
                        if (kind.CanStack) meets = false;
                        Assert.AreEqual(isLeft || kind.CanStack ? 2 : 1, lines.Length, name);
                        StringAssert.Contains("" + ones[1].RateBp / 100 + "%", lines[^1], name);
                        if (lines.Length > 1) Assert.AreEqual((true, meets), (lines[0].Contains(ones[0].RateBp / 100 + "%"), lines[0].Contains(note)), name);
                        StringAssert.DoesNotContain(note, lines[^1]);
                        checks++;
                    }
            Assert.AreEqual(4 * 16 + 4, checks);

            // What comes at once takes no place and has none, in both orders. Two prices are one. And one that adds up stands beside one that does not.
            var now = heal with { Id = 1, RateBp = 1000, Target = EffectTarget.Self };
            var each = heal with { Id = 2, RateBp = 200, DurationTicks = 150, Target = EffectTarget.Self };
            var price = new EffectConfig { Id = 1, Kind = EffectKind.Drain, Basis = AmountBasis.TargetMaxHealth, RateBp = 300, DurationTicks = 90, Target = EffectTarget.Self };
            var plain = Buff(StatKind.AttackUp) with { Id = 1, RateBp = 300, DurationTicks = 60 };
            foreach (var (first, last, change, says) in new[]
            {
                (each, now, 2000, new[] { "Healing of 2% of your full health each second for yourself, 5 s", "Healing of 10% of your full health for yourself" }),
                (now, each, 2000, new[] { "Healing of 10% of your full health for yourself", "Healing of 2% of your full health each second for yourself, 5 s" }),
                (price, price with { Id = 2, RateBp = 100 }, -300, new[] { "Costs 1% of your full health each second, 3 s" }),
                (plain, plain with { Id = 2, RateBp = 100, CanStack = true, StackGroup = 2 }, 400, new[] { "Attack up (3%) for yourself, 2 s", "Attack up (1%) for yourself, 2 s. Adds up" }),
                (plain with { CanStack = true, StackGroup = 1 }, plain with { Id = 2, RateBp = 100 }, 400, new[] { "Attack up (3%) for yourself, 2 s. Adds up", "Attack up (1%) for yourself, 2 s" }),
            })
            {
                var action = Blow(first, last);
                var (key, did) = Fact(trial.Play(action, new World { OwnHealth = 5000 }));
                Assert.AreEqual(change, key == Trial.Health ? did!.Last[0] * SimInfo.FullBp / Trial.HealthOf(0) : did!.Most[0], string.Join(" | ", says));
                CollectionAssert.AreEqual(says, Words.Lines(action, Rules).Skip(1).Take(says.Length));
                Assert.AreEqual(says.Length + 2, Words.Lines(action, Rules).Count());
            }
            // Two calls for the weakest ally find two, if one of them asks for an element.
            Assert.AreEqual(2, Words.Lines(new ActionConfig { Effects = new[] { plain with { Target = EffectTarget.LowestHealthAlly, OnlyElement = Element.Fire }, plain with { Target = EffectTarget.LowestHealthAlly } } }).Count());

            // A later one that may not come takes nothing away for sure.
            var strong = Buff(StatKind.AttackUp);
            foreach (var weak in new[] { strong with { RateBp = 100, ChanceBp = 5000 }, strong with { RateBp = 100, OnlyElement = Element.Water }, strong with { RateBp = 100, OnlyRace = Race.God }, strong with { RateBp = 100, Stage = 1 } })
                StringAssert.EndsWith("only the last one counts", Words.Lines(new ActionConfig { Effects = new[] { strong, weak } }).First());
            // Those are two things.
            foreach (var other in new[] { strong with { MostAtHealthBp = 5000 }, strong with { OnlyIf = new EffectCondition { Kind = ConditionKind.NoAilment } }, strong with { StatKind = StatKind.DamageUp } })
            {
                var lines = Words.Lines(new ActionConfig { Effects = new[] { strong, other } }).ToArray();
                Assert.AreEqual((2, false), (lines.Length, lines[0].Contains("counts")));
            }

            // Of one category of the gauge only one pays at a time.
            foreach (var (category, note) in new[] { (GaugeCategory.A, ", but the two do not add up"), (GaugeCategory.Independent, "") })
            {
                EffectConfig Gauge(int id, long amount) => new EffectConfig { Id = id, Kind = EffectKind.GaugePerSecond, Amount = amount, GaugeCategory = category, DurationTicks = 90, Target = EffectTarget.Self };
                var paid = trial.Play(Blow(Gauge(1, 2000), Gauge(2, 1000)), new World())[Trial.Gauge].Last[0];
                Assert.AreEqual(note == "" ? 9000 : 6000, paid);
                var lines = Words.Lines(new ActionConfig { Effects = new[] { Gauge(1, 2000), Gauge(2, 1000) } }).ToArray();
                CollectionAssert.AreEqual(note == "" ? new[] { "2 gauge each second for yourself, 3 s. Adds up", "1 gauge each second for yourself, 3 s. Adds up" }
                    : new[] { "2 gauge each second for yourself, 3 s", "1 gauge each second for yourself, 3 s" + note }, lines);
            }
        }

        /// <summary>A heal for all with a question about oneself: the sim asks for each in turn, so the giver may be lifted over it before the others are asked. A sentence says so exactly where that can be.</summary>
        [Test]
        public void AskedAnewForEach()
        {
            var trial = new Trial(Rules);
            var heal = new EffectConfig { Kind = EffectKind.Heal, Basis = AmountBasis.TargetMaxHealth, RateBp = 250 };
            var anew = 0;
            foreach (var effect in new[] { heal, heal with { DurationTicks = 60 }, new EffectConfig { Kind = EffectKind.GaugeGift, Amount = 5000 }, new EffectConfig { Kind = EffectKind.Ailment, StatusKind = StatusKind.Poison }, Buff(StatKind.AttackUp) })
                foreach (var target in new[] { EffectTarget.Self, EffectTarget.AllAllies, EffectTarget.OtherAllies })
                    foreach (var kind in new[] { ConditionKind.OwnHealthUnder, ConditionKind.OwnHealthAtLeast, ConditionKind.NoAilment })
                    {
                        var condition = new EffectCondition { Kind = kind, ShareBp = kind == ConditionKind.NoAilment ? 0 : 5000 };
                        var asks = Blow(effect with { Target = target, OnlyIf = condition });
                        var who = Fact(trial.Play(asks, Sides(condition).Yes)).Change!.Who;
                        var isLost = who != Fact(trial.Play(Blow(effect with { Target = target }), new World())).Change!.Who;
                        Assert.AreEqual(isLost, OnlyLine(asks).Contains(effect.Kind == EffectKind.Heal ? ", but if it lifts you over that, the allies after you get nothing" : ", but if you get it, the allies after you do not"), OnlyLine(asks));
                        if (isLost) anew++;
                        if (isLost) Assert.AreEqual("0", who, "only the giver, who stands before the others");
                    }
            Assert.AreEqual(2, anew, "a heal at once under a share of health, and an ailment for whoever has none");
        }

        /// <summary>As one would say it.</summary>
        [Test]
        public void PlainEnglish()
        {
            string Of(StatKind stat, EffectTarget target) => Says(Buff(stat, target) with { RateBp = 1000 }).Single();
            Assert.AreEqual("All enemies take 10% more damage, 10 s", Of(StatKind.DamageTakenUp, EffectTarget.AllEnemies));
            Assert.AreEqual("The enemy it hits takes 10% more Break damage, 10 s", Of(StatKind.BreakDamageTakenUp, EffectTarget.HitTarget));
            Assert.AreEqual("All other allies take 10% less damage, 10 s", Of(StatKind.DamageTakenDown, EffectTarget.OtherAllies));
            Assert.AreEqual("One ally takes 10% less damage, 10 s. Drag it to choose", Of(StatKind.DamageTakenDown, EffectTarget.LowestHealthAlly));
            Assert.AreEqual("You ignore 10% of defense, 10 s", Of(StatKind.IgnoreDefense, EffectTarget.Self));
            Assert.AreEqual("You ignore up to 10% of defense, 10 s. All of it at 30% of your health or less. 50% chance", Says(Buff(StatKind.IgnoreDefense) with { RateBp = 1000, MostAtHealthBp = 3000, ChanceBp = 5000 }).Single());

            string Asks(ConditionKind kind, int share) => Says(Buff(StatKind.AttackUp) with { OnlyIf = new EffectCondition { Kind = kind, ShareBp = share } }).Single();
            Assert.AreEqual("Attack up (30%) for yourself, 10 s, while you are at full health", Asks(ConditionKind.OwnHealthAtLeast, 10_000));
            Assert.AreEqual("Attack up (30%) for yourself, 10 s, while you are below full health", Asks(ConditionKind.OwnHealthUnder, 10_000));

            var one = new EffectConfig { Target = EffectTarget.LowestHealthAlly, DurationTicks = 300 };
            Assert.AreEqual("You take the hits for one ally, 10 s. Drag it to choose", Says(one with { Kind = EffectKind.Cover }).Single());
            Assert.AreEqual("Enemies go for you first, 10 s", Says(one with { Kind = EffectKind.Taunt, Target = EffectTarget.Self }).Single());
            Assert.AreEqual("Brings one fallen ally back with 25% health. Drag it to choose", Says(one with { Kind = EffectKind.Revive, RateBp = 2500, DurationTicks = 0 }).Single());

            // Each who with each thing that somebody does: all there, and with the right ending.
            foreach (EffectTarget target in Enum.GetValues(typeof(EffectTarget)))
                foreach (var stat in new[] { StatKind.DamageTakenUp, StatKind.DamageTakenDown, StatKind.BreakDamageTakenUp, StatKind.IgnoreDefense, StatKind.HealByDamage })
                {
                    var line = Words.Lines(new ActionConfig { Effects = new[] { Buff(stat, target) } }, Rules).Single();
                    var isOne = target == EffectTarget.HitTarget || target == EffectTarget.LowestHealthAlly;
                    Assert.IsTrue(System.Text.RegularExpressions.Regex.IsMatch(line, isOne ? "^(The|One) .* (takes|ignores|gets) 30%" : "^(You|All) .*?(take|ignore|get) 30%"), line);
                    StringAssert.DoesNotContain("[[", line);
                }
        }

        /// <summary>What works each second pays once in exactly one second, and never in a tick less.</summary>
        [Test]
        public void ExactlyOneSecond()
        {
            var share = new EffectConfig { Basis = AmountBasis.TargetMaxHealth, RateBp = 250, Target = EffectTarget.Self };
            foreach (var effect in new[] { share with { Kind = EffectKind.Heal }, share with { Kind = EffectKind.Drain }, new EffectConfig { Kind = EffectKind.GaugePerSecond, Amount = 1500, Target = EffectTarget.Self } })
                foreach (var ticks in new[] { 29, 30 })
                {
                    var action = Blow(effect with { DurationTicks = ticks });
                    var pays = Fact(new Trial(Rules).Play(action, new World())).Change;
                    Assert.AreEqual(ticks == 30 ? 1 : 0, pays?.Steps[0].Count ?? 0);
                    var line = OnlyLine(action);
                    Assert.AreEqual(ticks == 30, line.Contains(" each second") && line.EndsWith(", 1 s"), line);
                    if (ticks == 29) StringAssert.StartsWith("Ready again after", line);
                }
        }

        // ---- Compared with the sim

        /// <summary>What a row may have besides its kind. A key that the schema gets is red in AllTheSchemaAllows until somebody plays it here.</summary>
        private static readonly string[] Keys =
        {
            "id", "kind", "stacks", "maxStacks", "mostAtHealthBp", "thisAction", "durationMs", "amountBp", "gauge", "gaugeMilliPerSecond", "category", "status", "level", "element", "damageType", "cooldownMs",
            "equipmentType", "breakValue", "raidAmountBp", "race", "onlyElement", "onlyRace",
        };

#if !UNITY_5_3_OR_NEWER // it takes long there and needs nothing of Unity: UnityJobTests.WhatUnityLeavesOutRunsHere
        /// <summary>
        /// Every kind of effect with every word that the schema has for it, for every target, with every question: made as an item by the code that starts battles, used in the sim, and the sentence that
        /// what then happened deserves is compared with the one that a player reads. What does nothing has none.
        /// </summary>
        [Test]
        public void AllTheSchemaAllows()
        {
            var (kinds, seen, played) = Compared(null);
            Assert.Greater(seen.Count, 1200, "so many different ones were played");
            // Those three no item may have. A unit has them: WhatOnlyAUnitHas.
            CollectionAssert.AreEquivalent(new[] { "break_bar_cut", "stance", "stance_up" }, kinds.Except(played.Select(p => p.Kind)));
            CollectionAssert.AreEquivalent(played.Select(p => p.Kind).Distinct(), played.Where(p => seen[p.Key]).Select(p => p.Kind).Distinct(), "a kind that never does anything");
        }
#endif

        /// <summary>One kind of it in Unity too, with the numbers that dotnet has for it: who takes the test above from Unity must know that both say and play the same.</summary>
        [Test]
        public void OneKindIsTheSameEverywhere()
        {
            var (_, seen, played) = Compared("gauge_gift");
            TestContext.Out.WriteLine($"{seen.Count} different ones of {played.Count}, {seen.Values.Count(does => does)} do something");
            Assert.AreEqual((120, 258, 120), (seen.Count, played.Count, seen.Values.Count(does => does)));
        }

        /// <summary>Plays and reads them, and is red when a sentence is not true. only: one kind of effect, null: all there are. Back come all kinds, what was played, and whether it did anything.</summary>
        private static (string[] Kinds, Dictionary<string, bool> Seen, List<(string Kind, string Key)> Played) Compared(string? only)
        {
            var rows = Schema("effects")["properties"]!["effects"]!["items"]!["properties"]!;
            var entry = Schema("skills")["properties"]!["skills"]!["items"]!["properties"]!["effects"]!["items"]!["properties"]!;
            CollectionAssert.AreEquivalent(Keys, ((JObject)rows).Properties().Select(p => p.Name), "a new key of an effect");
            CollectionAssert.AreEquivalent(new[] { "effect", "chanceBp", "target", "onlyIf", "stage" }, ((JObject)entry).Properties().Select(p => p.Name), "a new key where an effect is applied");
            string[] Words(JToken key) => key["enum"]!.Select(v => (string)v!).ToArray();
            string[] kinds = Words(rows["kind"]!), targets = Words(entry["target"]!);

            // Each kind with each word that a key can have, and with each other key. The second word is the name of what is special about a row.
            var effects = new List<(JObject Row, string Special)>();
            foreach (var kind in only == null ? kinds : new[] { only })
            {
                void Add(string special, params (string Key, JToken? Value)[] values)
                {
                    var row = new JObject { ["id"] = "x_" + effects.Count, ["kind"] = kind, ["stacks"] = false };
                    void Has(string name, JToken given, params string[] of) { if (of.Contains(kind)) row[name] = given; }
                    if (!new[] { "cleanse", "cover", "taunt", "status" }.Contains(kind)) row["amountBp"] = 250;
                    if (!AtOnce.Contains(kind)) row["durationMs"] = 2000;
                    Has("gauge", 5, "gauge_gift");
                    Has("gaugeMilliPerSecond", 1500, "gauge_per_second");
                    Has("category", "a", "gauge_per_second");
                    Has("status", "poison", "status", "status_resistance_up");
                    Has("element", "fire", "element_damage_up");
                    Has("race", "human", "killer");
                    Has("cooldownMs", 2000, "cooldown_cut");
                    Has("breakValue", 700, "break_damage");
                    Has("raidAmountBp", 250, "break_bar_cut");
                    foreach (var (key, value) in values)
                        if (value == null) row.Remove(key);
                        else row[key] = value;
                    effects.Add((row, special));
                }
                Add("");
                Add("", ("thisAction", true), ("amountBp", 10_000), ("durationMs", null));
                foreach (var key in new[] { "status", "element", "damageType", "race", "category", "equipmentType" })
                    foreach (var word in Words(rows[key]!))
                    {
                        // Most kinds do not read most words. Which of them do shows in what the sim makes of it, and for that two targets are enough.
                        var isNeeded = effects.First(e => (string)e.Row["kind"]! == kind).Row[key] != null;
                        Add(isNeeded ? "" : Word, (key, word));
                        if (isNeeded) Add("", (key, word), ("thisAction", true), ("amountBp", 10_000), ("durationMs", null));
                    }
                Add("", ("element", null));
                foreach (var key in new[] { "onlyElement", "onlyRace" })
                    foreach (var word in Words(rows[key]!)) Add(key + (kind == "atk_up" ? word : ""), (key, word));
                foreach (var ms in new[] { 500, 2500 }) Add("durationMs " + ms, ("durationMs", ms));
                Add("no durationMs", ("durationMs", null));
                Add("mostAtHealthBp", ("mostAtHealthBp", 3000));
                Add("stacks", ("stacks", true));
                Add("maxStacks", ("stacks", true), ("maxStacks", 2));
                Add("level", ("status", "bleed"), ("level", 2));
            }

            var seen = new Dictionary<string, bool>();
            var played = new List<(string Kind, string Key)>();
            var bad = new List<string>();
            void Compare((JObject Row, string Special, ActionConfig Action)[] items)
            {
                var ones = new List<(string Key, string Special, ActionConfig Action)>();
                foreach (var (row, special, action) in items)
                {
                    if (!(KeyOf(special, action) is { } key)) continue;
                    played.Add(((string)row["kind"]!, key));
                    if (seen.TryAdd(key, false)) ones.Add((key, special, action));
                }
                foreach (var (key, expected, lines) in ones.AsParallel().AsOrdered().Select(one => (one.Key, Expected(one.Action, one.Special != ""), FightWordsTests.Words.Lines(one.Action, Rules).ToArray())))
                {
                    seen[key] = expected != null;
                    // The first one is the damage, and the last one the wait.
                    var says = lines.Skip(1).Take(lines.Length - 2).ToArray();
                    if (!says.SequenceEqual(expected == null ? Array.Empty<string>() : new[] { expected })) bad.Add("does: " + (expected ?? "nothing") + "\n  says: " + string.Join(" | ", says));
                }
            }

            JObject To(string target) => new JObject { ["effect"] = "", ["chanceBp"] = 10_000, ["target"] = target };
            var all = Items(effects.Where(e => e.Special != Word).ToArray(), targets.Select(t => (To(t), "")).ToArray())
                .Concat(Items(effects.Where(e => e.Special == Word).Select(e => (e.Row, "")).ToArray(), new[] { (To("self"), ""), (To("hit"), "") })).ToArray();
            Compare(all);

            // Each question for each target, of every kind that lasts or comes at once, and for a bonus in the blow.
            var ways = targets.SelectMany(t => Questions(entry["onlyIf"]!["properties"]!).Select(q =>
            {
                var way = To(t);
                way["onlyIf"] = q;
                return (way, q.ToString());
            })).ToArray();
            Compare(Items(all.Where(i => i.Special == "").GroupBy(i => KeyOf("one", i.Action)).Select(g => (g.First().Row, "")).Distinct().ToArray(), ways));

            Assert.IsEmpty(string.Join("\n", bad.Take(12)), "{0} of {1} sentences are not true", bad.Count, seen.Count);
            return (kinds, seen, played);
        }

        /// <summary>
        /// Two with one key are the same to the sim but for their numbers. What is special about a row, such as its time or its question, is so for all plain bonuses in the same way, so once for each
        /// target is enough. Null: the trial cannot tell what it does.
        /// </summary>
        private static string? KeyOf(string special, ActionConfig action)
        {
            var effect = TheOne(action);
            var isPlain = effect.Kind == EffectKind.StatBuff && effect.StatKind != StatKind.SuperCritical && effect.StatKind != StatKind.HealByDamage;
            var end = effect.Target + " " + action.Bonuses.Length;
            if (effect.OnlyIf is { Kind: ConditionKind.EnemyHasStatus, Level: 1 } asks && asks.StatusKind != StatusKind.Burn) return effect.Kind == EffectKind.StatBuff ? "asks for " + asks.StatusKind + action.Bonuses.Length : null;
            // The sim asks again for each of the team, and by then the one who acts is ailing himself. And whoever has no ailment loses none.
            if ((effect.Kind == EffectKind.Ailment || effect.Kind == EffectKind.Cleanse) && effect.OnlyIf?.Kind == ConditionKind.NoAilment && (effect.Target == EffectTarget.AllAllies || effect.Target == EffectTarget.Self)) return null;
            return special == "" ? (effect with { Id = 0, StackGroup = 0 }) + end : special + effect.Kind + (isPlain ? "" : effect.StatKind.ToString()) + end;
        }

        private static EffectConfig TheOne(ActionConfig action) => action.Effects.Concat(action.Hits.SelectMany(h => h.Effects)).Concat(action.Bonuses).Single();

        private static readonly string[] AtOnce = { "cleanse", "heal", "gauge_gift", "revive", "spend_health", "cooldown_cut", "break_damage", "break_bar_cut", "stance_up", "equipment_ready" };

        /// <summary>All that can be asked, each with a "no" right beside its "yes".</summary>
        private static JObject[] Questions(JToken keys)
        {
            CollectionAssert.AreEquivalent(new[] { "is", "healthBp", "status", "level" }, ((JObject)keys).Properties().Select(p => p.Name), "a new key of a question");
            var all = new List<JObject>();
            foreach (var word in keys["is"]!["enum"]!)
            {
                if (((string)word!).Contains("health")) all.AddRange(new[] { 5000, 5001 }.Select(bp => new JObject { ["is"] = word, ["healthBp"] = bp }));
                else if ((string)word! != "enemy_has_status") all.Add(new JObject { ["is"] = word });
                else
                {
                    all.AddRange(keys["status"]!["enum"]!.Select(s => new JObject { ["is"] = word, ["status"] = s }));
                    all.Add(new JObject { ["is"] = word, ["status"] = "bleed", ["level"] = 2 });
                }
            }
            return all.ToArray();
        }

        private static JObject Schema(string name) => JObject.Parse(File.ReadAllText(Fights.InRepo("config/schemas/" + name + ".schema.json")));

        private const int Some = 50;
        private const string Word = "one of the words";

        /// <summary>An item for each effect and each way to apply it. Without those that no battle takes. Some at a time: to find a row in a long table takes longer than to load many short ones.</summary>
        private static (JObject Row, string Special, ActionConfig Action)[] Items(IReadOnlyList<(JObject Row, string Special)> effects, (JObject Way, string Special)[] ways) =>
            Enumerable.Range(0, effects.Count / Some + 1).AsParallel().AsOrdered().SelectMany(i => SomeItems(effects.Skip(i * Some).Take(Some).ToArray(), ways)).ToArray();

        private static IEnumerable<(JObject Row, string Special, ActionConfig Action)> SomeItems(IReadOnlyList<(JObject Row, string Special)> effects, (JObject Way, string Special)[] ways)
        {
            var files = ConfigFiles.FromFolder(Fights.InRepo("config"));
            JObject File(string name) => JObject.Parse(files.Text(name)!);
            JObject skills = File("skills"), items = File("equipment"), all = File("effects");
            var made = new List<(JObject Row, string Special, string Item)>();
            foreach (var (effect, _) in effects) ((JArray)all["effects"]!).Add(effect);
            foreach (var (effect, special) in effects)
                foreach (var (way, asks) in ways)
                {
                    var id = "x_" + made.Count;
                    var applied = (JObject)way.DeepClone();
                    applied["effect"] = effect["id"];
                    ((JArray)skills["skills"]!).Add(new JObject
                    {
                        ["id"] = id,
                        ["kind"] = "equipment",
                        ["element"] = "fire",
                        ["damageType"] = "physical",
                        ["powerBp"] = 10_000,
                        ["cooldownMs"] = 100,
                        ["durationTicks"] = 2,
                        ["area"] = new JObject { ["type"] = "single" },
                        ["hits"] = new JArray(new JObject { ["atTick"] = 1, ["shareBp"] = 10_000 }),
                        ["effects"] = new JArray(applied),
                        ["art"] = new JObject { ["placeholder"] = true },
                    });
                    var item = (JObject)items["equipment"]![0]!.DeepClone();
                    (item["id"], item["skill"]) = (id, id);
                    ((JArray)items["equipment"]!).Add(item);
                    made.Add((effect, special + asks, id));
                }
            var config = ConfigLoader.Load(files.With("effects", all.ToString()).With("skills", skills.ToString()).With("equipment", items.ToString()));
            var unit = config.Tables.UnitTable.All[0].Id;
            foreach (var (row, special, item) in made)
            {
                ActionConfig? action = null;
                try
                {
                    var setup = SetupFromConfig.Make(config, FightOrderStage, new[] { new PlayerUnit { UnitId = unit, MaxHealth = 1000, Attack = 100, Defense = 100, Equipment = new string?[] { item } } });
                    action = setup.Players[0].Unit.ActionIn(ActionSlot.Equip1);
                }
                catch (ConfigToSimException)
                {
                    // No battle takes it, so no player ever reads it.
                }
                if (action != null) yield return (row, special, action);
            }
        }

        private static string FightOrderStage => Fights.Config.Tables.StageTable.All[0].Id;

        // ---- The sentence that something deserves for what it did

        /// <summary>It stands in the list of what is wrong, with all others.</summary>
        private static void Must(bool isSo, string what)
        {
            if (!isSo) throw new InvalidOperationException(what);
        }

        private static string? Expected(ActionConfig action, bool isSpecial)
        {
            try
            {
                return Deserves(action, Rules, isSpecial);
            }
            catch (InvalidOperationException e)
            {
                return "something else (" + e.Message + "): " + TheOne(action);
            }
        }

        private static string? Deserves(ActionConfig action, BattleConfig rules, bool isSpecial = true, int stage = 0)
        {
            var trial = new Trial(rules);
            var effect = TheOne(action);
            var (yes, no, state) = Sides(effect.OnlyIf);
            var world = yes.With(w =>
            {
                w.Element = effect.OnlyElement ?? Element.Fire;
                w.Race = effect.OnlyRace ?? Race.Human;
                w.Stage = stage;
            });
            // Not right at the edge, where a heal of the one who acts would be the end of it for the next one: that comes last.
            if (effect.Kind == EffectKind.Heal && effect.OnlyIf?.Kind == ConditionKind.OwnHealthUnder) world = world.With(w => w.OwnHealth = 4000);
            if (effect.Kind == EffectKind.Cleanse)
            {
                // Somebody has to have something that can be taken away, also where the answer is no.
                World Ailing(World w) => w.With(o =>
                {
                    o.AreAlliesAiling = true;
                    o.IsAiling |= effect.OnlyIf?.Kind != ConditionKind.NoAilment;
                    if (o.Chosen.Status == null) (o.Chosen.Status, o.Chosen.Level) = (StatusKind.Seal, 1);
                    if (o.Others.Status == null) (o.Others.Status, o.Others.Level) = (StatusKind.Seal, 1);
                });
                world = Ailing(world);
                if (no is { } plainNo) no = w => Ailing(plainNo(w));
            }
            if (action.Bonuses.Length > 0) return InTheBlow(trial, action, effect, world, no, state);

            var first = trial.Play(action, world);
            var (key, change) = Fact(first);
            if (change == null || !Works(key, rules)) return null;
            var second = Fact(trial.Play(action, world, 1)).Change;
            var who = Who(change.Who, second?.Who);
            var unit = change.Most.Keys.First();
            string? extra = null, up = null, only = null;
            var bonus = change.Most.Values.First();
            var isPaid = change.Steps[unit].Count > 1 && (key == Trial.Health || key == Trial.Gauge);
            if (isPaid)
            {
                Must(change.Steps[unit].Zip(change.Steps[unit].Skip(1), (a, b) => b - a).All(d => d == SimInfo.TicksPerSecond), "each second");
            }

            // How much it is at other healths of the one who gives it.
            if (key >= Trial.Stats && effect.OnlyIf == null && isSpecial)
            {
                long At(int health) => Fact(trial.Play(action, world.With(w => w.OwnHealth = health))).Change?.Most.Values.First() ?? 0;
                if (At(10_000) != At(1))
                {
                    Must(At(10_000) == 0 && At(6000) > 0 && At(6000) < At(3001), "more with each point that is lost");
                    var most = effect.MostAtHealthBp / 100;
                    Must(At(most * 100 - 1) == At(1) && At(most * 100 + 1) < At(1), "from there on it is all of it");
                    bonus = At(1);
                    extra = "All of it at " + most + "% of your health or less";
                }
            }

            // Three times in a row. What lasts and is there two or three times as much adds up.
            var lasts = isPaid || key == Trial.Barrier || key >= Trial.Stats;
            if (lasts && effect.DurationTicks >= 60 && effect.OnlyIf == null && (isSpecial || key == Trial.Gauge))
            {
                var thrice = Fact(trial.Play(action, world.With(w => w.Uses = new[] { 2, 12, 22 }))).Change!;
                // What pays goes on at the seconds of the first one, so what is counted is how often it pays in the second after the last use.
                var times = isPaid ? thrice.Steps[unit].Count(s => s > 23 && s < 54) : thrice.Most[unit] / (double)change.Most[unit];
                // Twice sure is sure.
                if (times > 1.01 && key != Trial.Stats + (int)StatKind.SuperCritical) up = times > 2.9 ? "Adds up" : "Adds up, 2 at most";
                Must(Math.Abs(times - Math.Round(times)) < .02, // a blow goes into a barrier
                    "it is " + times + " times as much");
            }

            // Everybody of another element or race.
            foreach (var element in new[] { true, false })
            {
                if (!isSpecial) break;
                var others = world.With(w => (w.Element, w.Race) = element ? (w.Element == Element.Fire ? Element.Water : Element.Fire, w.Race) : (w.Element, w.Race == Race.Human ? Race.Beast : Race.Human));
                if (Fact(trial.Play(action, others)).Change == null) only = element ? " (" + world.Element + " only)" : only == null ? " (" + world.Race + "s only)" : only.Replace(" only", " " + world.Race + "s only");
            }
            var line = Sentence(key, change, isPaid ? change.Steps[unit].Count : 0, bonus, who, only, extra);
            // What follows behind the first sentence. An enemy is hit, whichever it is, but an ally is chosen.
            var notes = string.Concat(new[]
            {
                extra, key == Trial.Stats + (int)StatKind.HealByDamage ? "No more than " + Percent(rules.Status.HealByDamageMaxBp) + "% of full health for each action" : null, up,
                change.Who != second?.Who && effect.Target != EffectTarget.HitTarget ? "Drag it to choose" : null,
            }.Where(n => n != null).Select(n => ". " + n));
            if (key >= Trial.Status && change.Last[unit] > 0 && key < Trial.Stats) line += ", until healed";
            else if (isPaid) line += ", " + Seconds(Math.Max(effect.DurationTicks, change.Steps[unit].Count * 30)) + " s"; // the part of a second that pays nothing cannot be seen
            else if (key >= Trial.Status && change.Most[unit] > 0 || key == Trial.Barrier || key == Trial.Taunt || key == Trial.Cover || key == Trial.Stance) line += ", " + Seconds(change.Ticks[unit]) + " s";

            // The two categories of the gauge ask whoever has it.
            if (isPaid && key == Trial.Gauge && state == null)
            {
                bool Pays(Action<World> change2) => trial.Play(action, world.With(change2)).ContainsKey(Trial.Gauge);
                if (!Pays(w => { w.OwnHealth = w.AllyHealth = 4999; w.Chosen = w.Others = (4999, false, null, 0); }))
                {
                    Must(Pays(w => { w.OwnHealth = w.AllyHealth = 5000; w.Chosen = w.Others = (5001, false, null, 0); }), "at half health it pays");
                    line += ", while at 50% health or more";
                }
                if (!Pays(w => { w.IsAiling = w.AreAlliesAiling = true; w.Chosen = w.Others = (10_000, false, StatusKind.Seal, 1); })) line += ", while free of ailments";
            }
            if (state == null) return line + notes;
            line += ", " + Question(trial, action, effect, world, no, state, key, change.Who);
            // Right at the edge what the one who acts gets himself may be the end of it for the others.
            var edge = yes.With(w => (w.Element, w.Race) = (world.Element, world.Race));
            return effect.Kind == EffectKind.Cleanse || Fact(trial.Play(action, edge)).Change?.Who == change.Who ? line + notes : line + (effect.Kind == EffectKind.Heal ? ", but if it lifts you over that, the allies after you get nothing" : "?") + notes;
        }

        /// <summary>With the "no" nothing comes. And is it asked once or all the time, and of whom?</summary>
        private static string Question(Trial trial, ActionConfig action, EffectConfig effect, World yes, Func<World, World>? no, string state, int key, string who)
        {
            if (effect.OnlyIf!.Kind == ConditionKind.FirstUse)
            {
                // Once more when all of the first one is over.
                var again = effect.DurationTicks + (effect.Kind == EffectKind.Ailment ? 500 : 60);
                Must(trial.Play(action, yes.With(w => w.Uses = new[] { 2, again }))[key].Steps.Values.All(s => s.All(t => t < again - 1)), "it comes again");
                return state;
            }
            var never = trial.Play(action, no!(yes));
            Must(!(never.TryGetValue(key, out var there) && there.Most.Keys.Any(u => who.Contains(u.ToString()) && u != 5 + 1 && u != 5 + 2)), "it comes though that is not so");
            if (effect.OnlyIf.Kind == ConditionKind.Critical) return state;
            if (effect.OnlyIf.Kind == ConditionKind.OwnHealthAtLeast || effect.OnlyIf.Kind == ConditionKind.OwnHealthUnder || effect.OnlyIf.Kind == ConditionKind.NoAilment)
            {
                var later = trial.Play(action, yes.With(w => { var other = no(yes); (w.LaterHealth, w.LaterAiling) = (other.OwnHealth, other.IsAiling); }));
                var stays = Fact(later).Change is { } change && change.Ticks.Values.First() > 20;
                return (stays || key < Trial.Stats ? "if you are " : "while you are ") + state;
            }
            if (who.Split(' ').All(u => int.Parse(u) >= Trial.Own)) return "only if " + state;
            // On the own side: all enemies but the one it is aimed at are so.
            var others = trial.Play(action, yes.With(w => (w.Chosen, w.Others) = (no(yes).Chosen, yes.Chosen)));
            return (others.Keys.Any(k => k >= Trial.Stats) ? "against enemies that are " : "if the target is ") + state;
        }

        /// <summary>A bonus for the hits of this action: more damage or health now, and nothing any more in the next blow.</summary>
        private static string? InTheBlow(Trial trial, ActionConfig action, EffectConfig effect, World world, Func<World, World>? no, string? state)
        {
            bool Counts(Func<World, World> of) => new[] { 0, 10_000 }.SelectMany(c => Enum.GetValues(typeof(Race)).Cast<Race>().Select(r => of(world).With(w => (w.CriticalBp, w.Race) = (c, r)))).Any(w =>
            {
                var changes = trial.Play(action, w);
                Must(changes.Keys.All(k => k == Trial.Health), "nothing runs");
                Must(changes.Values.All(c => c.Steps.Values.All(s => s.Count == 1)), "once");
                return changes.Count > 0;
            });
            if (!Counts(w => w)) return null;
            var line = Bonus(effect.StatKind, effect.RateBp, "yourself", null, null).Replace(" for yourself", "") + " in this blow";
            var note = effect.StatKind == StatKind.HealByDamage ? ". No more than " + Percent(Rules.Status.HealByDamageMaxBp) + "% of full health for each action" : "";
            if (state == null) return line + note;
            Must(!(Counts(no!)), "it counts though that is not so");
            return line + ", against enemies that are " + state + note;
        }

        /// <summary>A world in which the answer is yes, what makes it a no with the least change, and how a player would say it. Nothing is taken from the words of the game.</summary>
        private static (World Yes, Func<World, World>? No, string? State) Sides(EffectCondition? condition)
        {
            var world = new World();
            if (condition == null) return (world, null, null);
            World Foes(int health = 10_000, bool isBroken = false, StatusKind? status = null, int level = 0) => world.With(w => w.Chosen = w.Others = (health, isBroken, status, level));
            Func<World, World> But(Action<World> change) => w => w.With(change);
            var share = condition.ShareBp;
            var whole = share % 100 == 1 ? (share - 1) / 100 : share / 100;
            switch (condition.Kind)
            {
                case ConditionKind.OwnHealthAtLeast: return (world.With(w => w.OwnHealth = share), But(w => w.OwnHealth = share - 1), share % 100 == 1 ? "above " + whole + "% health" : "at " + whole + "% health or more");
                case ConditionKind.OwnHealthUnder: return (world.With(w => w.OwnHealth = share - 1), But(w => w.OwnHealth = share), share % 100 == 1 ? "at " + whole + "% health or less" : "under " + whole + "% health");
                case ConditionKind.EnemyHealthUnder: return (Foes(share - 1), But(w => w.Chosen = (share + 1, false, null, 0)), share % 100 == 1 ? "at " + whole + "% health or less" : "under " + whole + "% health");
                case ConditionKind.NoAilment: return (world, But(w => w.IsAiling = true), "free of ailments");
                case ConditionKind.EnemyBroken: return (Foes(isBroken: true), But(w => w.Chosen = World.Well), "broken");
                case ConditionKind.EnemyHasStatus:
                    var lower = condition.Level > 1 ? (10_000, false, condition.StatusKind, condition.Level - 1) : World.Well;
                    return (Foes(status: condition.StatusKind, level: Math.Max(1, condition.Level)), But(w => w.Chosen = lower), "hit by " + condition.StatusKind + (condition.Level > 1 ? " " + condition.Level + " or more" : ""));
                case ConditionKind.Critical: return (world.With(w => w.CriticalBp = 10_000), But(w => w.CriticalBp = 0), "if a hit was critical");
                default: return (world, null, "only the first time in a fight");
            }
        }

        /// <summary>What it is for. The others follow from it: a burn costs health, a wound is more damage taken, and faster items are ready sooner.</summary>
        private static (int Key, Change? Change) Fact(Dictionary<int, Change> changes)
        {
            var order = Enumerable.Range(Trial.Status, Trial.Keys + Trial.Foes * StatKinds.Count - Trial.Status).Concat(new[] { Trial.Barrier, Trial.Cover, Trial.Taunt, Trial.Alive, Trial.Stance, Trial.Gauge, Trial.Bar, Trial.ItemReady, Trial.SkillReady, Trial.Health });
            foreach (var key in order)
                if (changes.TryGetValue(key, out var change)) return (key < Trial.Stats ? key : Trial.Stats + (key - Trial.Stats) % StatKinds.Count, change);
            return (-1, null);
        }

        private static string Who(string first, string? second) => (first, second) switch
        {
            ("0", "0") => "yourself",
            ("0 1 2", "0 1 2") => "all allies",
            ("1 2", "1 2") => "all other allies",
            ("1", "2") => "one ally",
            ("3", "4") => "one fallen ally",
            ("3 4", "3 4") => "all fallen allies",
            ("5", "6") => "the enemy it hits",
            ("5 6 7", "5 6 7") => "all enemies",
            _ => "units " + first + " or " + second,
        };

        /// <param name="most">The most that it is at any health.</param>
        /// <param name="payments">How often it paid, or 0 when it came at once or is there for a while.</param>
        private static string Sentence(int key, Change change, int payments, long most, string who, string? only, string? grows)
        {
            var each = payments > 0 ? " each second" : "";
            var amount = change.Last.Values.First() / Math.Max(1, payments);
            var them = " for " + who + only;
            // Every unit has another health, so it shows whose is meant.
            string Of(long value)
            {
                var units = change.Last.Keys.ToArray();
                return Percent(Math.Abs(value) * SimInfo.FullBp / Trial.HealthOf(units[0])) + "% of " + (units.Length == 1 && units[0] == 0 ? "your" : "their") + " full health";
            }
            if (key >= Trial.Stats) return Bonus((StatKind)(key - Trial.Stats), most, who, only, grows);
            if (key >= Trial.Status)
            {
                var status = (StatusKind)(key - Trial.Status);
                return most < 0 ? "Takes away all ailments from " + who + only : (status == StatusKind.Bleed ? "Bleed +" + most : status.ToString()) + them;
            }
            switch (key)
            {
                case Trial.Barrier: return "Barrier of " + Percent((long)Math.Round(most * (double)SimInfo.FullBp / Trial.HealthOf(0))) + "% of your full health" + them;
                case Trial.Cover: return "You take the hits" + them;
                case Trial.Taunt: return "Enemies go for " + (who == "yourself" ? "you" : who) + only + " first";
                case Trial.Alive: return "Brings " + who + only + " back with 2.5% health";
                case Trial.Stance: return "You ignite";
                case Trial.Gauge: return (amount / 1000m).ToString("0.##") + " gauge" + each + them;
                case Trial.Bar: return Math.Abs(amount) + " Break damage to " + who + only;
                case Trial.ItemReady: return "You" + only + " can use all items again at once, once in a fight";
                case Trial.SkillReady: return "Skill ready " + -amount / 30m + " s sooner" + them;
                case Trial.Health: return amount > 0 ? "Healing of " + Of(amount) + each + them : "Costs " + Of(amount) + each + (only == null ? "" : them);
                default: return "nobody knows " + key;
            }
        }

        /// <summary>That "more" is more and "less" is less, and which number is read for what: EveryStatIsCalledWhatItDoes and PlainEnglish.</summary>
        private static string Bonus(StatKind stat, long bp, string who, string? only, string? grows)
        {
            var percent = Percent(bp) + "%";
            var does = stat switch
            {
                StatKind.DamageTakenUp => " take @ more damage",
                StatKind.DamageTakenDown => " take @ less damage",
                StatKind.BreakDamageTakenUp => " take @ more Break damage",
                StatKind.IgnoreDefense => " ignore @ of defense",
                StatKind.HealByDamage => " get @ of the damage done back as health",
                _ => null,
            };
            if (does != null)
            {
                var subject = who == "yourself" ? "You" : char.ToUpperInvariant(who[0]) + who.Substring(1);
                if (who.StartsWith("one ") || who.StartsWith("the ")) does = does.Replace(" take ", " takes ").Replace(" ignore ", " ignores ").Replace(" get ", " gets ");
                return subject + only + does.Replace("@", (grows == null ? "" : "up to ") + percent);
            }
            var name = Texts.Text(TextIds.StatOf + stat);
            return name + (stat == StatKind.SuperCritical ? "" : grows == null ? " (" + percent + ")" : " (up to " + percent + ")") + " for " + who + only;
        }

        private static string Seconds(int ticks) => (ticks / 30.0).ToString("0.#");
        private static string Percent(long bp) => (bp / 100m).ToString("0.##");

        /// <summary>A number on the sheet that nobody reads is nothing: Faint cannot be resisted.</summary>
        private static bool Works(int key, BattleConfig rules) => key < Trial.Stats + (int)StatKind.PoisonResist || key > Trial.Stats + (int)StatKind.BleedResist
            || !Lands((StatusKind)(key - Trial.Stats - (int)StatKind.PoisonResist), rules);

        /// <summary>On somebody who resists it wholly.</summary>
        private static bool Lands(StatusKind status, BattleConfig rules)
        {
            var unit = new UnitSetup { Unit = new UnitConfig { MaxHealth = 100, BaseStats = new[] { new StatValue(StatKinds.Resist(status), SimInfo.FullBp) } } };
            var setup = new BattleSetup { Players = new[] { unit }, Waves = new[] { new WaveSetup { Enemies = new[] { unit } } } };
            var state = Battle.Create(rules, setup, 1).State;
            new StatusModule().Apply(new BattleContext(rules, setup, state, new BattleModules()), state.Units[0], state.Units[1], new EffectConfig { Kind = EffectKind.Ailment, StatusKind = status, DurationTicks = 100 });
            return state.Units[1].Status.Has(status);
        }
    }
}
