using System;
using System.Collections.Generic;
using System.Linq;
using Game.Config;
using Game.Sim.FromConfig;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Game.Sim.Tests
{
    public class ConfigToSimTests
    {
        /// <summary>What no fight reads, and why. Everything else in the file must change something when it changes.</summary>
        private static readonly Dictionary<string, string[]> NotForTheFight = new()
        {
            ["combat"] = new[]
            {
                // Bought by the server, shown by the client.
                "battle.wavesUsual", "battle.continueCostCrystals", "battle.continueCostStepCrystals", "cutIn", "auto.soloSpeeds", "auto.coopSpeeds",
                // Spans and goals for whoever makes the content: the validator and the balance bot read them.
                "actions.basicPowerBp", "actions.skill.powerBp", "actions.skill.cooldownMs", "actions.skill.breakValue", "actions.arts.powerBp", "actions.arts.breakValue",
                "actions.trueArts.powerBp", "actions.trueArts.breakValue", "actions.superArts.powerBp", "actions.superArts.breakValue", "actions.equipment.cooldownMs", "actions.equipment.breakValue",
                "gauge.targetMilliPerSecond", "difficulty", "actions.healBp", "actions.healPerSecondBp",
                "actions.basic", "actions.skill.durationTicks", "actions.skill.hits", "actions.arts.durationTicks", "actions.arts.hits", "actions.trueArts.durationTicks", "actions.trueArts.hits", "actions.superArts.durationTicks", "actions.superArts.hits",
            },
            ["bosses"] = Array.Empty<string>(),
            ["status"] = Array.Empty<string>(),
            ["effects"] = Array.Empty<string>(),
            ["skills"] = new[] { "kind", "art", "healthShareBp" }, // decides which slot a row may stand in, and the validator watches that; the picture; for the balance tool
            ["equipment"] = new[] { "stars", "stats", "smallerOf", "ownPower", "unearnable" }, // already in the numbers of PlayerUnit
            ["units"] = new[] { "stars", "damageType", "role", "stats90", "slots", "gauge", "starter", "farmed", "fragment", "unearnable", "standardFrom" },
            ["enemies"] = new[] { "kind", "level" }, // which targets it is measured with. One kind counts, and has a test of its own: OtherShareInARaid
            ["stages"] = new[] { "energy", "drops", "level", "unitXp", "luckTable", "mainItem", "story", "daily" }, // what it costs and gives, and when it is open
        };

        /// <summary>Changes one value after the other and looks whether the fight notices. A value that nobody reads would be a lie in the config.</summary>
        [Theory]
        [InlineData("combat")]
        [InlineData("bosses")]
        [InlineData("status")]
        [InlineData("effects")]
        [InlineData("skills")]
        [InlineData("equipment")]
        [InlineData("units")]
        [InlineData("enemies")]
        [InlineData("stages")]
        public void EveryValueArrives(string file)
        {
            string before = All(ConfigKit.Full);
            var unread = new List<string>();
            int count = 0;
            foreach (JValue value in ConfigLoader.Parse(ConfigKit.Full, file).DescendantsAndSelf().OfType<JValue>().ToArray())
            {
                string path = value.Path, name = Name(path);
                if (path == "$schema" || name == "id") continue;
                count++;
                if (!Others(value).Any(other => Notices(before, file, path, other))) unread.Add(name);
            }

            // And each entry of a list counts, not only the first.
            foreach (JArray list in ConfigLoader.Parse(ConfigKit.Full, file).Descendants().OfType<JArray>().Where(list => list.Count > 0).ToArray())
            {
                if (Rows.Contains(list.Path)) continue;
                for (int i = 0; i < list.Count; i++)
                    if (!Notices(before, file, list.Path + "[" + i + "]", null)) unread.Add(Name(list.Path));
            }

            Assert.True(count > 5);
            string[] expected = NotForTheFight[file];
            bool IsFor(string known, string name) => name == known || name.StartsWith(known + ".", StringComparison.Ordinal);
            Assert.Equal("", string.Join(", ", unread.Where(name => !expected.Any(known => IsFor(known, name))).Distinct()));
            // The list stays true too.
            Assert.Equal("", string.Join(", ", expected.Where(known => !unread.Any(name => IsFor(known, name)))));
        }

        private static readonly string[] Rows = { "effects", "skills", "equipment", "units", "enemies", "stages", "bosses" };

        private static string All(ConfigFiles files)
        {
            GameConfig config = ConfigLoader.Load(files);
            return ConfigKit.Text(RulesFromConfig.Make(config))
                + ConfigKit.Text(SetupFromConfig.Make(config, "s_one", ConfigKit.PartyWithRules)) + ConfigKit.Text(SetupFromConfig.Make(config, "s_hard", ConfigKit.Party))
                + ConfigKit.Text(SetupFromConfig.Make(config, "s_one", ConfigKit.Copies)) + ConfigKit.Text(SetupFromConfig.Make(config, "s_one", ConfigKit.State))
                + ConfigKit.Text(SetupFromConfig.Make(ConfigLoader.Load(WithoutHits(files)), "s_one", ConfigKit.Words))
                + ConfigKit.Text(SetupFromConfig.Make(config, "s_one", ConfigKit.Words)) + ConfigKit.Text(SetupFromConfig.Make(config, "s_raid", ConfigKit.Words))
                + ConfigKit.Text(SetupFromConfig.Make(config, "s_one", ConfigKit.Asks))
                + ConfigKit.Text(SetupFromConfig.Make(config, "s_one", ConfigKit.Grows));
        }

        /// <summary>One skill has none, so that the moment for such a skill is read too.</summary>
        private static ConfigFiles WithoutHits(ConfigFiles files) => ConfigKit.Changed(files, "skills", root =>
        {
            foreach (JObject row in root["skills"]!.OfType<JObject>().Where(row => (string?)row["id"] == "w_skill")) row.Remove("hits");
        });

        private static string Name(string path)
        {
            string text = System.Text.RegularExpressions.Regex.Replace(path, @"\[\d+\]", "");
            foreach (string row in Rows.Append("rules"))
                if (text.StartsWith(row + ".", StringComparison.Ordinal)) return text[(row.Length + 1)..];
            return text;
        }

        /// <summary>Null takes the entry out of its list.</summary>
        private static bool Notices(string before, string file, string path, JToken? other)
        {
            ConfigFiles changed = ConfigKit.Changed(ConfigKit.Full, file, root =>
            {
                JToken token = root.SelectToken(path)!;
                if (other == null) token.Remove();
                else token.Replace(other);
            });
            try
            {
                return All(changed) != before;
            }
            catch (ConfigToSimException)
            {
                return true; // refusing it is noticing it
            }
            catch (ConfigFormatException)
            {
                return false; // not a value of this kind
            }
        }

        private static IEnumerable<JToken> Others(JValue value)
        {
            if (value.Type == JTokenType.Boolean) return new JToken[] { !(bool)value };
            if (value.Type == JTokenType.Integer) return new JToken[] { (long)value + 1_000, 1, 0 };
            if (value.Type == JTokenType.Null) return new JToken[] { 1_000 };
            // One word out of every enum there is.
            return new[] { "atk", "off", "super_arts", "dark", "water", "demon", "magic", "physical", "ranged", "self", "enemies", "curse", "skill", "freeze", "star4", "independent", "single", "passive", "cleanse", "healer", "support", "enemy_count",
                "paralysis", "arts", "heal", "equipment", "ascended", "wave_number", "melee", "human", "ghost", "allies", "ally_fell", "own_health_under",
            }
                .Where(word => word != (string)value!).Select(word => (JToken)word);
        }

        [Fact]
        public void TheShippedRulesAreThoseOfTheTests()
        {
            // Two things come with the heroes: somebody of them lets items be ready sooner, and some of them are weaker while they save for true_arts (T-237). The tests of auto play save.
            BattleConfig tests = Kit.Config with { Flow = Kit.Config.Flow with { ItemSpeedUpMaxBp = SimInfo.FullBp }, Auto = Kit.Config.Auto with { NewUnitArts = AutoArts.Arts } };
            Assert.Equal(ConfigKit.Text(tests), ConfigKit.Text(ConfigKit.Rules(ConfigKit.Shipped)));
        }

        /// <summary>The two enums are cast by number, so the words must stand at the same places.</summary>
        [Fact]
        public void SameWordsInBothPlaces()
        {
            void Same<TConfig, TSim>() where TConfig : struct, Enum where TSim : struct, Enum => Assert.Equal(Enum.GetNames<TConfig>(), Enum.GetNames<TSim>());
            Same<Config.Element, Element>();
            Same<Config.Race, Race>();
            Same<Config.DamageType, DamageType>();
            Same<Config.Movement, MovementStyle>();
            Same<Config.AreaType, AreaShape>();
            Same<Config.StatusKind, StatusKind>();
            Same<Config.GaugeCategory, GaugeCategory>();
            Same<Config.DamageBucket, DamageBucket>();
            Same<Config.AutoArts, AutoArts>();
            Same<Config.PassiveMoment, Moment>();
            Same<Config.ConditionKind, ConditionKind>();
        }

        [Fact]
        public void AutoArtsAndBossStun()
        {
            foreach ((string word, AutoArts arts) in new[] { ("arts", AutoArts.Arts), ("true_arts", AutoArts.TrueArts), ("super_arts", AutoArts.SuperArts) })
                Assert.Equal(arts, ConfigKit.Rules(ConfigKit.Changed(ConfigKit.Shipped, "combat", root => root["rules"]!["auto"]!["newUnitArts"] = word)).Auto.NewUnitArts);
            Assert.Equal(AutoArts.Arts, ConfigKit.Rules(ConfigKit.Shipped).Auto.NewUnitArts); // T-237: who saves for more is weaker with some heroes
            // A battle from before the key still starts.
            ConfigFiles old = ConfigKit.Changed(ConfigKit.Shipped, "combat", root => ((JObject)root["rules"]!["auto"]!).Remove("newUnitArts"));
            Assert.Equal(AutoArts.Arts, ConfigKit.Rules(old).Auto.NewUnitArts);

            BattleConfig rules = ConfigKit.Rules(ConfigKit.Changed(ConfigKit.Shipped, "status", root =>
            {
                root["rules"]!["bossSameStunResistBp"] = 3_000;
                root["rules"]!["bossSameStunResistMs"] = 7_000;
                root["rules"]!["stuns"] = new JArray("freeze");
            }));
            Assert.Equal((3_000, 210), (rules.Status.BossSameStunResistBp, rules.Status.BossSameStunResistTicks));

            // In a fight: 30% more with each landing, for 7 seconds from the last one, and only for that stun.
            Battle battle = FightKit.Start(Kit.Setup(new[] { Kit.Unit }, Kit.Boss), config: rules);
            UnitState boss = battle.State.Units[1];
            foreach (int expected in new[] { 3_000, 6_000 })
            {
                battle.Give(FightKit.Ailment(1, StatusKind.Freeze, 100_000), 1, 0, rules);
                battle.Give(FightKit.Ailment(2, StatusKind.Faint, 100_000), 1, 0, rules);
                Assert.Equal((expected, 0), (boss.Status.StunResistBp(StatusKind.Freeze, 0), boss.Status.StunResistBp(StatusKind.Faint, 0)));
            }

            Assert.Equal((6_000, 0), (boss.Status.StunResistBp(StatusKind.Freeze, 209), boss.Status.StunResistBp(StatusKind.Freeze, 210)));
        }

        /// <summary>Ruling R29: Arts damage up counts for all three Arts, and critical damage up on a super critical. Both are switches in the config.</summary>
        [Fact]
        public void TheTwoSwitchesOfR29()
        {
            DamageRules shipped = ConfigKit.Rules(ConfigKit.Shipped).Damage;
            Assert.True(shipped.CriticalDamageUpOnSuper);
            Assert.Equal(new[] { ActionSlot.Arts, ActionSlot.TrueArts, ActionSlot.SuperArts }, shipped.ArtsDamageUpSlots);

            ConfigFiles Other(Action<JObject> change) => ConfigKit.Changed(ConfigKit.Shipped, "combat", root => change((JObject)root["rules"]!["damage"]!));
            Assert.False(ConfigKit.Rules(Other(damage => damage["criticalDamageUpOnSuper"] = false)).Damage.CriticalDamageUpOnSuper);
            foreach ((string word, ActionSlot slot) in new[] { ("arts", ActionSlot.Arts), ("true_arts", ActionSlot.TrueArts), ("super_arts", ActionSlot.SuperArts) })
                Assert.Equal(new[] { slot }, ConfigKit.Rules(Other(damage => damage["artsDamageUpOn"] = new JArray(word))).Damage.ArtsDamageUpSlots);
            // A battle from before the keys still plays as it did.
            DamageRules old = ConfigKit.Rules(Other(damage => { damage.Remove("criticalDamageUpOnSuper"); damage.Remove("artsDamageUpOn"); })).Damage;
            Assert.Equal(ConfigKit.Text(shipped), ConfigKit.Text(old));
        }

        /// <summary>Ruling R48: each kind of slot has its own setting on a new unit. What the player has set himself stays.</summary>
        [Fact]
        public void WhatANewUnitDoesOnAuto()
        {
            AutoMode[] Modes(Action<JObject> change, params AutoMode[] own)
            {
                GameConfig config = ConfigLoader.Load(ConfigKit.Changed(ConfigKit.Full, "combat", root => change((JObject)root["rules"]!["auto"]!)));
                return SetupFromConfig.Make(config, "s_one", new[] { ConfigKit.Party[0] with { Auto = new AutoSetup { Modes = own } } }).Players[0].Auto.Modes;
            }

            const AutoMode On = AutoMode.On, Boss = AutoMode.BossOnly, Off = AutoMode.Off;
            Assert.Equal(new[] { On, On, On, On, On }, Modes(_ => { }));
            Assert.Equal(new[] { Boss, Off, On, On, On }, Modes(auto => auto["newUnitSlots"] = JObject.Parse("{ \"skill\": \"boss_only\", \"arts\": \"off\", \"equipment\": \"on\" }")));
            Assert.Equal(new[] { Off, On, Off, On, On }, Modes(_ => { }, Off, On, Off));
            // A battle from before the key: one setting for all.
            Assert.Equal(new[] { Boss, Boss, Boss, Boss, Boss }, Modes(auto => auto.Remove("newUnitSlots")));
        }

        // ---- Content

        [Fact]
        public void WhoAnEffectIsFor()
        {
            EffectConfig[] passives = ConfigKit.Setup(ConfigKit.Full).Players[0].Unit.Passives;
            Assert.Equal((Element.Fire, Race.Demon), (passives[0].OnlyElement, passives[0].OnlyRace));
            Assert.All(passives.Skip(1), effect => Assert.Equal((null, null), (effect.OnlyElement, effect.OnlyRace)));

            // A killer against an element would do nothing, so loading refuses it.
            foreach (bool withRace in new[] { true, false })
            {
                ConfigFiles files = ConfigKit.Changed(ConfigKit.Full, "effects", root =>
                {
                    root["effects"]![18]!["element"] = "dark";
                    if (!withRace) ((JObject)root["effects"]![18]!).Remove("race");
                });
                Assert.Contains("never against an element", Assert.Throws<ConfigToSimException>(() => All(files)).Message);
            }
        }

        /// <summary>T-128: the words that the fight knew before the config did, each in a real fight.</summary>
        [Fact]
        public void EveryKindArrives()
        {
            GameConfig config = ConfigLoader.Load(ConfigKit.Full);
            Battle battle = Battle.Create(RulesFromConfig.Make(config), SetupFromConfig.Make(config, "s_hard", ConfigKit.Words), 3);
            UnitState hero = battle.State.Units[0], friend = battle.State.Units[1], boss = battle.State.Units[2];
            // From the first moment: the bar is 9,100 less 20.02%.
            Assert.Equal((7_279L, 9_100L), (boss.Break.Bar, boss.Break.BarMax));
            Assert.Equal((1_501L, 2_001L, 1_004L, 1_004L), (hero.Stats[StatKind.BreakDamageUp], hero.Stats[StatKind.HealingUp], hero.Stats[StatKind.MagicResistUp], friend.Stats[StatKind.MagicResistUp]));
            Assert.Equal((0L, 0L), (friend.Stats[StatKind.BreakDamageUp], friend.Stats[StatKind.HealingUp]));

            List<BattleEvent> events = battle.Play(9, new BattleInput(1, 0, 0, InputAction.Skill));
            // 801, then 15.01% more from the one who does it, then 10.01% more for the one who takes it.
            Assert.Equal((0, 2, 1_013L), events.Where(e => e.Type == BattleEventType.BreakDamaged).Select(e => (e.Source, e.Target, e.Amount)).Single());
            Assert.Equal((1_002L, 1_001L), (boss.Stats[StatKind.PhysicalResistDown], boss.Stats[StatKind.BreakDamageTakenUp]));
            Assert.Equal((0, 0, 2_250L), events.Where(e => e.Type == BattleEventType.HealthSpent).Select(e => (e.Source, e.Target, e.Amount)).Single());
            Assert.Equal((0, 0, 150L), events.Where(e => e.Type == BattleEventType.TauntStarted).Select(e => (e.Source, e.Target, e.Amount)).Single());
            Assert.True(hero.Status.IsTaunting);

            // Two seconds sooner for the others, not for the one who does it.
            int own = hero.Action.ReadyAt(ActionSlot.Skill);
            friend.Action.SetReadyAt(ActionSlot.Skill, 500);
            hero.Gauge.Milli = 100_000;
            events = battle.Play(38, new BattleInput(15, 0, 0, InputAction.Arts));
            Assert.Equal((own, 440), (hero.Action.ReadyAt(ActionSlot.Skill), friend.Action.ReadyAt(ActionSlot.Skill)));
            Assert.DoesNotContain(events, e => e.Type == BattleEventType.UnitRevived);

            friend.Health = 0;
            battle.Step();
            Assert.False(friend.Alive);
            hero.Gauge.Milli = 100_000;
            events = battle.Play(60, new BattleInput(battle.State.Tick + 2, 0, 0, InputAction.Arts));
            Assert.Equal((1, 2_480L), events.Where(e => e.Type == BattleEventType.UnitRevived).Select(e => (e.Target, e.Amount)).Single());
        }

        /// <summary>T-132: how fast, for which items and at most how fast, and the item knows its own type.</summary>
        [Fact]
        public void FasterItemsArrive()
        {
            GameConfig config = ConfigLoader.Load(ConfigKit.Full);
            PlayerUnit[] party = { ConfigKit.Words[0] with { Equipment = new[] { "eq_potion", "eq_knife" } }, ConfigKit.Words[1] with { Equipment = new[] { "eq_potion", "eq_knife" } } };
            BattleConfig rules = RulesFromConfig.Make(config);
            Assert.Equal(10_000, rules.Flow.ItemSpeedUpMaxBp);
            Battle battle = Battle.Create(rules, SetupFromConfig.Make(config, "s_hard", party), 3);
            UnitState hero = battle.State.Units[0], friend = battle.State.Units[1];
            Assert.Equal((ItemType.Heal, ItemType.Physical), (hero.Config.ActionIn(ActionSlot.Equip1)!.ItemType, hero.Config.ActionIn(ActionSlot.Equip2)!.ItemType));
            long Of(UnitState unit, ActionSlot slot) => ItemClock.FasterBp(rules.Flow, unit, slot);
            Assert.Equal((3_501L, 3_501L, 0L, 0L), (Of(hero, ActionSlot.Equip1), Of(hero, ActionSlot.Equip2), Of(friend, ActionSlot.Equip1), Of(friend, ActionSlot.Equip2)));

            // His Arts: healing items of both 20.03% faster, and his own ready again.
            battle.Play(15, new BattleInput(1, 0, 0, InputAction.Equip1));
            Assert.True(hero.Action.ReadyAt(ActionSlot.Equip1) > 600);
            hero.Gauge.Milli = 100_000;
            List<BattleEvent> events = battle.Play(40, new BattleInput(16, 0, 0, InputAction.Arts));
            Assert.Equal((int)ActionSlot.Equip1, Assert.Single(events, e => e.Type == BattleEventType.CooldownReady && e.Source == 0).Kind);
            Assert.Equal((5_504L, 3_501L, 2_003L, 0L), (Of(hero, ActionSlot.Equip1), Of(hero, ActionSlot.Equip2), Of(friend, ActionSlot.Equip1), Of(friend, ActionSlot.Equip2)));
        }

        /// <summary>Every type of the config is the same one in the fight, and the bonus for it is for it alone.</summary>
        [Fact]
        public void EveryTypeOfItem()
        {
            foreach (SlotType type in Enum.GetValues<SlotType>())
            {
                string word = type.ToString().ToLowerInvariant();
                ConfigFiles files = ConfigKit.Changed(ConfigKit.Changed(ConfigKit.Full, "equipment", root => root["equipment"]![1]!["type"] = word),
                    "effects", root => root["effects"]!.Single(row => (string?)row["id"] == "w_fast")["equipmentType"] = word);
                UnitConfig hero = SetupFromConfig.Make(ConfigLoader.Load(files), "s_one", new[] { ConfigKit.Words[0] with { Equipment = new[] { "eq_potion" } } }).Players[0].Unit;
                ItemType item = hero.ActionIn(ActionSlot.Equip1)!.ItemType;
                Assert.Equal(word, item.ToString().ToLowerInvariant());
                Assert.Equal(item + "ItemSpeedUp", Assert.Single(hero.Passives, effect => effect.RateBp == 3_501).StatKind.ToString());
                Assert.Equal(StatKinds.ItemSpeedUp(item), hero.Passives.Single(effect => effect.RateBp == 3_501).StatKind);
            }
        }

        /// <summary>A config that makes no item faster gives the very fight that it gave before there was a word for it, with the same start number.</summary>
        [Fact]
        public void WithoutFasterItemsNothingIsNew()
        {
            ConfigFiles without = ConfigKit.Changed(ConfigKit.Changed(ConfigKit.Full, "effects", root =>
            {
                foreach (JToken row in root["effects"]!.Where(row => (string?)row["id"] is "w_fast" or "w_fast_heal" or "w_items").ToArray()) row.Remove();
            }), "skills", root =>
            {
                foreach (JToken given in root["skills"]!.SelectMany(row => row["effects"] ?? new JArray()).Where(given => (string?)given["effect"] is "w_fast" or "w_fast_heal" or "w_items").ToArray()) given.Remove();
            });
            Assert.Equal(0, ConfigKit.Rules(without).Flow.ItemSpeedUpMaxBp);
            Assert.All(ConfigKit.Setup(without).Players.SelectMany(unit => unit.Unit.Actions), action => Assert.Equal(ItemType.None, action.ItemType));
            ConfigFiles withoutKey = ConfigKit.Changed(without, "combat", root => ((JObject)root["rules"]!["actions"]!).Remove("equipmentSpeedUpMaxBp"));
            Assert.Equal(BattleFingerprint.Of(ConfigKit.Rules(withoutKey), ConfigKit.Setup(withoutKey), 1), BattleFingerprint.Of(ConfigKit.Rules(without), ConfigKit.Setup(without), 1));
        }

        /// <summary>A tick pays every second, also a share that would be too small at once, with the bonus of the healer.</summary>
        [Fact]
        public void HealEachSecond()
        {
            GameConfig config = ConfigLoader.Load(ConfigKit.Full);
            BattleSetup setup = SetupFromConfig.Make(config, "s_hard", ConfigKit.Words);
            EffectConfig heal = setup.Players[0].Unit.ActionIn(ActionSlot.Arts)!.Effects[2];
            Assert.Equal((EffectKind.Heal, 200L, AmountBasis.TargetMaxHealth, 600, EffectTarget.AllAllies), (heal.Kind, heal.RateBp, heal.Basis, heal.DurationTicks, heal.Target));
            // Nobody hits here.
            setup = setup with { Waves = new[] { Kit.Wave(Kit.Unit) } };
            Battle battle = Battle.Create(RulesFromConfig.Make(config), setup, 3);
            battle.State.Units[0].Gauge.Milli = 100_000;
            battle.State.Units[0].Health = 1_000;
            battle.State.Units[1].Health = 1_000;
            BattleEvent[] healed = battle.Play(700, new BattleInput(1, 0, 0, InputAction.Arts)).Where(e => e.Type == BattleEventType.Healed).ToArray();
            // 20 seconds, 20 times 2% of 9,000 and of 8,000, with 20.01% more.
            Assert.Equal(Enumerable.Repeat(216L, 20), healed.Where(e => e.Target == 0).Select(e => e.Amount));
            Assert.Equal(Enumerable.Repeat(192L, 20), healed.Where(e => e.Target == 1).Select(e => e.Amount));
        }

        [Fact]
        public void OtherShareInARaid()
        {
            GameConfig config = ConfigLoader.Load(ConfigKit.Full);
            long Bar(GameConfig of, string stage) => Battle.Create(RulesFromConfig.Make(of), SetupFromConfig.Make(of, stage, ConfigKit.Words), 1).State.Units[^1].Break.Bar;
            Assert.Equal((9_100 - 1_821L, 9_200 - 922L), (Bar(config, "s_hard"), Bar(config, "s_raid")));
            GameConfig giant = ConfigLoader.Load(ConfigKit.Changed(ConfigKit.Full, "enemies", root => root["enemies"]!.Last!["kind"] = "giant_boss_pro"));
            Assert.Equal(9_200 - 1_841, Bar(giant, "s_raid"));
        }

        /// <summary>What would do nothing, or help the wrong side, is refused and not left out in silence.</summary>
        [Theory]
        [InlineData("w_skill", 3, "hit", "with its own health")]
        [InlineData("w_skill", 3, "allies", "with its own health")]
        [InlineData("w_skill", 4, "enemies", "not for the enemies")]
        [InlineData("w_skill", 4, "hit", "not for the enemies")]
        [InlineData("w_skill", 2, "allies", "nobody else has a break bar")]
        [InlineData("w_arts", 0, "self", "nobody calls himself back")]
        [InlineData("w_arts", 0, "enemies", "nobody calls himself back")]
        [InlineData("w_arts", 1, "enemies", "help an enemy")]
        [InlineData("w_skill", 1, "self", "nobody else has a break bar")]
        [InlineData("w_skill", 1, "allies", "nobody else has a break bar")]
        [InlineData("w_skill", 3, "w_break_up:enemies", "it would help an enemy")]
        [InlineData("w_skill", 3, "w_break_up:hit", "it would help an enemy")]
        [InlineData("w_passive", 1, "enemies", "it would help an enemy")]
        [InlineData("w_passive", 2, "enemies", "it would help an enemy")]
        [InlineData("w_passive", 0, "allies", "only a passive")]
        [InlineData("w_passive", 0, "w_revive", "start of the fight")]
        [InlineData("w_passive", 0, "w_spend", "start of the fight")]
        [InlineData("w_passive", 0, "w_cut", "start of the fight")]
        [InlineData("w_passive", 0, "w_break", "start of the fight")]
        [InlineData("w_skill", 3, "w_bar", "only a passive")]
        [InlineData("w_passive", 4, "enemies", "it would help an enemy")]
        [InlineData("w_arts", 3, "enemies", "it would help an enemy")]
        [InlineData("w_arts", 4, "allies", "only its own items")]
        [InlineData("w_arts", 4, "enemies", "only its own items")]
        [InlineData("w_passive", 4, "w_items", "start of the fight")]
        [InlineData("w_arts", 3, "w_fast", "durationMs")]
        public void AWordInTheWrongPlace(string skill, int place, string other, string reason)
        {
            // An effect, or for whom it is, or both.
            ConfigFiles files = ConfigKit.Changed(ConfigKit.Full, "skills", root =>
            {
                JToken given = root["skills"]!.Single(row => (string?)row["id"] == skill)["effects"]![place]!;
                foreach (string part in other.Split(':')) given[part.StartsWith("w_", StringComparison.Ordinal) ? "effect" : "target"] = part;
            });
            Assert.Contains(reason, Assert.Throws<ConfigToSimException>(() => SetupFromConfig.Make(ConfigLoader.Load(files), "s_one", ConfigKit.Words)).Message);
        }

        /// <summary>A passive with a moment is none of those that are always there, and arrives with everything it says.</summary>
        [Fact]
        public void AMomentArrives()
        {
            UnitConfig hero = SetupFromConfig.Make(ConfigLoader.Load(ConfigKit.Full), "s_hard", ConfigKit.Words).Players[0].Unit;
            Assert.Equal(5, hero.Passives.Length);
            MomentConfig moment = Assert.Single(hero.Moments);
            Assert.Equal((Moment.WasHit, true), (moment.When, moment.OncePerFight));
            EffectConfig gift = Assert.Single(moment.Effects);
            Assert.Equal((EffectKind.GaugeGift, EffectTarget.Self, 25_000L, 0), (gift.Kind, gift.Target, gift.Amount, gift.DurationTicks));
            Assert.All(ConfigKit.Setup(ConfigKit.Full).Players, unit => Assert.Empty(unit.Unit.Moments));
        }

        /// <summary>What would do nothing, and what would never let a team lose.</summary>
        [Theory]
        [InlineData("ally_fell", true, "w_revive:ally", null)]
        [InlineData("ally_fell", true, "w_revive:allies", null)]
        [InlineData("ally_fell", false, "w_revive:ally", "would never fall")]
        [InlineData("self_fell", true, "w_revive:other_allies", null)]
        [InlineData("self_fell", false, "w_revive:other_allies", "would never fall")]
        [InlineData("self_fell", true, "w_revive:allies", "nobody calls himself back")]
        [InlineData("self_fell", true, "w_revive:ally", "nobody calls himself back")]
        [InlineData("ally_fell", true, "w_revive:self", "nobody calls himself back")]
        [InlineData("self_fell", false, "gift:self", "who fell gets nothing")]
        [InlineData("self_fell", false, "cover:other_allies", "covers nobody")]
        [InlineData("self_fell", false, "gift:other_allies", null)]
        [InlineData("was_hit", false, "gift:self", null)]
        [InlineData("was_hit", false, "burn:hit", "hits nobody")]
        [InlineData("was_hit", false, "def_up:self", "durationMs")]
        [InlineData("was_hit", false, "w_bar:enemies", "only a passive")]
        [InlineData("was_hit", false, "", "brings nothing")]
        [InlineData(null, true, "gift:self", "needs \"when\"")]
        public void WhatAMomentMayBring(string? when, bool once, string effect, string? reason)
        {
            ConfigFiles files = ConfigKit.Changed(ConfigKit.Full, "skills", root =>
            {
                var row = (JObject)root["skills"]!.Single(one => (string?)one["id"] == "w_moment");
                if (when == null) row.Remove("when");
                else row["when"] = when;
                row["oncePerFight"] = once;
                row["effects"] = new JArray(effect.Split(':') is { Length: 2 } parts
                    ? new object[] { new JObject { ["effect"] = parts[0], ["chanceBp"] = 10_000, ["target"] = parts[1] } } : Array.Empty<object>());
            });
            Exception? refused = Record.Exception(() => SetupFromConfig.Make(ConfigLoader.Load(files), "s_one", ConfigKit.Words));
            if (reason == null) Assert.Null(refused);
            else Assert.Contains(reason, Assert.IsType<ConfigToSimException>(refused).Message);
        }

        /// <summary>T-129: what the kits of the first ten ask for, out of the config and in a fight.</summary>
        [Fact]
        public void AQuestionArrives()
        {
            GameConfig config = ConfigLoader.Load(ConfigKit.Full);
            BattleSetup setup = SetupFromConfig.Make(config, "s_hard", ConfigKit.Asks);
            EffectCondition Is(ConditionKind kind, int share = 0, StatusKind status = default, int level = 0) => new EffectCondition { Kind = kind, ShareBp = share, StatusKind = status, Level = level };
            UnitConfig hero = setup.Players[0].Unit;
            Assert.Equal(new[] { Is(ConditionKind.EnemyHealthUnder, 5_001), Is(ConditionKind.EnemyHasStatus, 0, StatusKind.Bleed, 2), Is(ConditionKind.OwnHealthAtLeast, 8_001) }, hero.Passives.Select(effect => effect.OnlyIf));
            ActionConfig skill = hero.ActionIn(ActionSlot.Skill)!;
            Assert.Equal(new[] { Is(ConditionKind.EnemyBroken), Is(ConditionKind.FirstUse) }, skill.Effects.Select(effect => effect.OnlyIf));
            Assert.Equal(Is(ConditionKind.Critical), skill.Hits[^1].Effects.Single().OnlyIf);
            Assert.All(ConfigKit.Setup(ConfigKit.Full).Players.SelectMany(unit => unit.Unit.Passives), effect => Assert.Null(effect.OnlyIf));

            Battle battle = Battle.Create(RulesFromConfig.Make(config), setup, 3);
            Assert.Equal(new[] { (1_004L, true, 3), (1_004L, true, 2) }, battle.State.Units.Take(2).Select(unit => (unit.Stats[StatKind.MagicResistUp], unit.Status.Against != 0, unit.Status.Running.Count)));
            battle.Play(9, new BattleInput(1, 0, 0, InputAction.Skill));
            Assert.All(battle.State.Units.Take(2), unit => Assert.True(unit.Status.Barrier > 0));
            battle.State.Units[0].Health = 1;
            battle.Step();
            Assert.Equal(new[] { 0L, 0 }, battle.State.Units.Take(2).Select(unit => unit.Stats[StatKind.MagicResistUp]));
        }

        /// <summary>T-133: what grows, what is paid each second, layers, this action only and what heals by damage, out of the config and in a fight.</summary>
        [Fact]
        public void WhatGrowsArrives()
        {
            // His blow is physical, and the dragon takes only magic.
            GameConfig config = ConfigLoader.Load(ConfigKit.Changed(ConfigKit.Full, "bosses", root => ((JObject)root["bosses"]![0]!).Remove("damageOnlyFrom")));
            BattleSetup setup = SetupFromConfig.Make(config, "s_hard", ConfigKit.Grows);
            UnitConfig hero = setup.Players[0].Unit;
            Assert.Equal(new[] { (StatKind.AttackUp, 6_001L, 3_001), (StatKind.HealByDamage, 101L, 0) }, hero.Passives.Select(effect => (effect.StatKind, effect.RateBp, effect.MostAtHealthBp)));
            ActionConfig skill = hero.ActionIn(ActionSlot.Skill)!;
            EffectConfig drain = Assert.Single(skill.Effects), layers = Assert.Single(skill.Hits[^1].Effects), sure = Assert.Single(skill.Bonuses);
            Assert.Equal((EffectKind.Drain, 203L, AmountBasis.TargetMaxHealth, 750), (drain.Kind, drain.RateBp, drain.Basis, drain.DurationTicks));
            Assert.Equal((StatKind.PhysicalResistDown, 2, true), (layers.StatKind, layers.MaxStacks, layers.CanStack));
            Assert.Equal((StatKind.CriticalRate, 10_001L, ConditionKind.EnemyHealthUnder), (sure.StatKind, sure.RateBp, sure.OnlyIf!.Kind));
            BattleConfig rules = RulesFromConfig.Make(config);
            Assert.Equal(500, rules.Status.HealByDamageMaxBp);

            Battle battle = Battle.Create(rules, setup, 3);
            UnitState me = battle.State.Units[0], boss = battle.State.Units[2];
            me.Health = 5_000;
            battle.Step();
            // 4,444 of 6,999: 44.44% of the health is missing.
            Assert.Equal(6_001 * 4_444 / 6_999, me.Stats[StatKind.AttackUp]);
            boss.Health = boss.MaxHealth / 2;
            battle.Give(FightKit.Ailment(9, StatusKind.Bleed, 100_000) with { Level = 2 }, 2, 0, rules);
            var events = battle.Play(8, new BattleInput(2, 0, 0, InputAction.Skill));
            BattleEvent blow = Assert.Single(events, e => e.Type == BattleEventType.Hit && e.Source == 0 && e.ActionId == skill.Id);
            Assert.NotEqual(HitFlags.None, blow.Flags & HitFlags.Critical);
            Assert.Equal(blow.Amount * 101 / 10_000, events.Where(e => e.Type == BattleEventType.Healed && e.Source == 0).Sum(e => e.Extra));
            Assert.Equal(1_501, boss.Stats[StatKind.PhysicalResistDown]);
            Assert.Contains(battle.Play(battle.State.Tick + 30), e => e.Type == BattleEventType.HealthSpent && e.Source == 0 && e.Amount == 182);
        }

        /// <summary>A config in which nothing heals by damage gives the very rules that it gave before there was a word for it.</summary>
        [Fact]
        public void WithoutHealByDamageNothingIsNew()
        {
            Assert.Equal(0, ConfigKit.Rules(ConfigKit.Shipped).Status.HealByDamageMaxBp);
            ConfigFiles without = ConfigKit.Changed(ConfigKit.Full, "combat", root => ((JObject)root["rules"]!["actions"]!).Remove("healByDamageMaxBp"));
            Assert.Contains("effect y_back heals by damage", Assert.Throws<ConfigToSimException>(() => ConfigKit.Rules(without)).Message);
            ConfigFiles old = ConfigKit.Changed(ConfigKit.Shipped, "combat", root => ((JObject)root["rules"]!["actions"]!).Remove("healByDamageMaxBp"));
            Assert.Equal(ConfigKit.Text(ConfigKit.Rules(ConfigKit.Shipped)), ConfigKit.Text(ConfigKit.Rules(old)));
        }

        /// <summary>A weaker copy of an item: what it gives is smaller, what one pays is not, and neither the line nor the number of layers changes.</summary>
        [Fact]
        public void OnAnItem()
        {
            ConfigFiles files = ConfigKit.Changed(ConfigKit.Full, "skills", root =>
            {
                var knife = (JObject)root["skills"]!.Single(one => (string?)one["id"] == "q_knife");
                (knife["element"], knife["damageType"], knife["powerBp"], knife["area"], knife["hits"]) = ("fire", "physical", 1_000, JObject.Parse("{ type: 'all' }"), JArray.Parse("[{ atTick: 4, shareBp: 10000 }]"));
                knife["effects"] = new JArray(new[] { "y_sure:self", "y_drain:self", "y_layers:hit" }.Select(one => new JObject { ["effect"] = one.Split(':')[0], ["target"] = one.Split(':')[1], ["chanceBp"] = 10_000 }));
            });
            PlayerUnit wearer = ConfigKit.Words[0] with { Equipment = new[] { "eq_knife" }, Worn = new[] { new ItemPower(6_000, 600, 20_000) } };
            ActionConfig knife = SetupFromConfig.Make(ConfigLoader.Load(files), "s_one", new[] { wearer }).Players[0].Unit.ActionIn(ActionSlot.Equip1)!;
            Assert.Equal((6_000L, 203L, 900L, 2), (Assert.Single(knife.Bonuses).RateBp, Assert.Single(knife.Effects).RateBp, knife.Hits[0].Effects.Single().RateBp, knife.Hits[0].Effects.Single().MaxStacks));
        }

        /// <summary>What would do nothing, or something else than it says. "p" is a passive that is always there, "m" one with a moment, "f" its last breath, "e" an enemy, "n" an action without damage.</summary>
        [Theory]
        [InlineData("s", "self", "kind: 'atk_up', amountBp: 5, durationMs: 5000, mostAtHealthBp: 3000", null)]
        [InlineData("p", "allies", "kind: 'heal_by_damage', amountBp: 5, mostAtHealthBp: 3000", null)]
        [InlineData("m", "allies", "kind: 'atk_up', amountBp: 5, durationMs: 5000, mostAtHealthBp: 3000", null)]
        [InlineData("f", "allies", "kind: 'atk_up', amountBp: 5, durationMs: 5000, mostAtHealthBp: 3000", "for who fell nothing grows")]
        [InlineData("s", "self", "kind: 'heal', amountBp: 5, mostAtHealthBp: 3000", "is for a bonus")]
        [InlineData("s", "self", "kind: 'super_critical', durationMs: 5000, mostAtHealthBp: 3000", "is for a bonus")]
        [InlineData("s", "hit", "kind: 'def_down', amountBp: 5, stacks: true, maxStacks: 2, durationMs: 5000", null)]
        [InlineData("s", "allies", "kind: 'barrier', amountBp: 5, stacks: true, maxStacks: 2, durationMs: 5000", null)]
        [InlineData("s", "allies", "kind: 'heal', amountBp: 5, stacks: true, maxStacks: 2, durationMs: 5000", null)]
        [InlineData("p", "allies", "kind: 'heal', amountBp: 5, stacks: true, maxStacks: 2", null)]
        [InlineData("s", "self", "kind: 'spend_health', amountBp: 5, stacks: true, maxStacks: 2, durationMs: 5000", null)]
        [InlineData("s", "self", "kind: 'spend_health', amountBp: 5, stacks: true, maxStacks: 2", "has no layers")]
        [InlineData("s", "allies", "kind: 'heal', amountBp: 5, stacks: true, maxStacks: 2", "comes at once")]
        [InlineData("s", "hit", "kind: 'def_down', amountBp: 5, maxStacks: 2, durationMs: 5000", "needs \"stacks\"")]
        [InlineData("s", "hit", "kind: 'status', status: 'burn', stacks: true, maxStacks: 2", "has no layers")]
        [InlineData("s", "self", "kind: 'gauge_per_second', category: 'a', gaugeMilliPerSecond: 5, durationMs: 5000, stacks: true, maxStacks: 2", "has no layers")]
        [InlineData("s", "self", "kind: 'super_critical', durationMs: 5000, stacks: true, maxStacks: 2", "has no layers")]
        [InlineData("s", "self", "kind: 'super_critical', thisAction: true", null)]
        [InlineData("s", "self", "kind: 'heal_by_damage', amountBp: 5, thisAction: true", null)]
        [InlineData("e", "self", "kind: 'critical_up', amountBp: 5, thisAction: true", null)]
        [InlineData("s", "allies", "kind: 'critical_up', amountBp: 5, thisAction: true", "is for whoever strikes")]
        [InlineData("s", "hit", "kind: 'critical_up', amountBp: 5, thisAction: true", "is for whoever strikes")]
        [InlineData("s", "self:5000", "kind: 'critical_up', amountBp: 5, thisAction: true", "is there or not")]
        [InlineData("p", "self", "kind: 'critical_up', amountBp: 5, thisAction: true", "a passive has no action")]
        [InlineData("m", "self", "kind: 'critical_up', amountBp: 5, thisAction: true", "a passive has no action")]
        [InlineData("n", "self", "kind: 'critical_up', amountBp: 5, thisAction: true", "this one does none")]
        [InlineData("s", "self", "kind: 'def_up', amountBp: 5, thisAction: true", "makes hits stronger")]
        [InlineData("s", "self", "kind: 'heal', amountBp: 5, thisAction: true", "makes hits stronger")]
        [InlineData("s", "self", "kind: 'critical_up', amountBp: 5, thisAction: true, durationMs: 5000", "lasts as long as the action")]
        [InlineData("s", "self", "kind: 'critical_up', amountBp: 5, thisAction: true, mostAtHealthBp: 3000", "neither grows")]
        [InlineData("s", "self", "kind: 'critical_up', amountBp: 5, thisAction: true, stacks: true, maxStacks: 2", "neither grows")]
        [InlineData("s", "self?own_health_under", "kind: 'critical_up', amountBp: 5, thisAction: true", "about the enemy only")]
        [InlineData("s", "self?enemy_health_under", "kind: 'critical_up', amountBp: 5, thisAction: true", null)]
        [InlineData("s", "hit", "kind: 'heal_by_damage', amountBp: 5, durationMs: 5000", "would help an enemy")]
        [InlineData("p", "enemies", "kind: 'heal_by_damage', amountBp: 5", "would help an enemy")]
        [InlineData("s", "self", "kind: 'heal_by_damage', amountBp: 10001, durationMs: 5000", "no more than all of the damage")]
        [InlineData("s", "self", "kind: 'spend_health', amountBp: 5, durationMs: 900", "never paid")]
        [InlineData("s", "hit", "kind: 'spend_health', amountBp: 5, durationMs: 5000", "its own health only")]
        [InlineData("p", "self", "kind: 'spend_health', amountBp: 5, durationMs: 5000", "of no use")]
        [InlineData("m", "self", "kind: 'spend_health', amountBp: 5, durationMs: 5000", null)]
        [InlineData("p", "enemies", "kind: 'atk_down', amountBp: 5", null)]
        public void WhatMayGrow(string where, string who, string effect, string? reason)
        {
            ConfigFiles files = ConfigKit.Changed(ConfigKit.Full, "effects", root =>
            {
                var row = JObject.Parse("{ id: 'z_new', " + effect + " }");
                row["stacks"] ??= false;
                ((JArray)root["effects"]!).Add(row);
            });
            files = ConfigKit.Changed(files, "skills", root =>
            {
                var row = (JObject)root["skills"]!.Single(one => (string?)one["id"] == where switch { "s" => "y_skill", "e" => "n_basic", "n" => "h_arts", _ => "y_passive" });
                string[] asks = who.Split('?'), rolls = asks[0].Split(':');
                var given = new JObject { ["effect"] = "z_new", ["target"] = rolls[0], ["chanceBp"] = rolls.Length > 1 ? int.Parse(rolls[1], null) : 10_000 };
                if (asks.Length > 1) given["onlyIf"] = new JObject { ["is"] = asks[1], ["healthBp"] = 5_000 };
                row["effects"] = new JArray(given);
                if (where is "m" or "f") (row["when"], row["oncePerFight"]) = (where == "m" ? "ally_fell" : "self_fell", true);
                if (where == "n") (row["hits"], row["powerBp"]) = (new JArray(), 0);
            });
            Exception? refused = Record.Exception(() => SetupFromConfig.Make(ConfigLoader.Load(files), "s_one", ConfigKit.Grows));
            if (reason == null) Assert.Null(refused);
            else Assert.Contains(reason, Assert.IsType<ConfigToSimException>(refused).Message);
        }

        /// <summary>What could never hold, or would be asked when it means nothing, is refused and not left out in silence.</summary>
        [Theory]
        [InlineData("x_skill", "gift:self", "{ is: 'own_health_under', healthBp: 10000 }", null)]
        [InlineData("x_skill", "gift:self", "{ is: 'own_health_under' }", "about health")]
        [InlineData("x_skill", "gift:self", "{ is: 'enemy_broken', healthBp: 5000 }", "about health")]
        [InlineData("x_skill", "gift:self", "{ is: 'enemy_has_status', status: 'poison' }", null)]
        [InlineData("x_skill", "gift:self", "{ is: 'enemy_has_status' }", "belong to")]
        [InlineData("x_skill", "gift:self", "{ is: 'no_ailment', status: 'poison' }", "belong to")]
        [InlineData("x_skill", "gift:self", "{ is: 'no_ailment', level: 1 }", "belong to")]
        [InlineData("x_skill", "gift:self", "{ is: 'enemy_has_status', status: 'poison', level: 2 }", "never gets to level 2")]
        [InlineData("x_skill", "gift:self", "{ is: 'enemy_has_status', status: 'bleed', level: 3 }", null)]
        [InlineData("x_skill", "gift:self", "{ is: 'enemy_has_status', status: 'bleed', level: 4 }", "never gets to level 4")]
        [InlineData("x_skill", "taken_up:hit", "{ is: 'enemy_broken' }", null)]
        [InlineData("x_skill", "taken_up:enemies", "{ is: 'enemy_broken' }", null)]
        [InlineData("x_skill", "arts_up:allies", "{ is: 'enemy_broken' }", null)]
        [InlineData("x_skill", "w_heal_time:self", "{ is: 'enemy_broken' }", "makes hits stronger")]
        [InlineData("x_arts", "gift:self", "{ is: 'critical' }", "never critical")]
        [InlineData("x_arts", "gift:self", "{ is: 'first_use' }", null)]
        [InlineData("x_arts", "w_revive:other_allies", "{ is: 'first_use' }", "calls back asks nothing")]
        [InlineData("x_passive", "x_team:self", "{ is: 'no_ailment' }", null)]
        [InlineData("x_passive", "x_team:self", "{ is: 'critical' }", "only an action")]
        [InlineData("x_passive", "x_team:self", "{ is: 'first_use' }", "only an action")]
        [InlineData("x_passive", "w_magic_up:self", "{ is: 'enemy_broken' }", "makes hits stronger")]
        [InlineData("x_passive", "gauge_a:self", "{ is: 'no_ailment' }", "only a bonus")]
        [InlineData("x_passive", "atk_down:enemies", "{ is: 'enemy_broken' }", "at the start of the fight")]
        [InlineData("x_passive", "atk_down:enemies", "{ is: 'no_ailment' }", null)]
        [InlineData("x_moment", "gift:self", "{ is: 'own_health_under', healthBp: 5000 }", null)]
        [InlineData("x_moment", "gift:self", "{ is: 'enemy_broken' }", "aimed at no enemy")]
        [InlineData("x_moment", "gift:self", "{ is: 'first_use' }", "only an action")]
        [InlineData("x_breath", "gift:other_allies", "{ is: 'own_health_under', healthBp: 5000 }", "who fell")]
        [InlineData("x_breath", "gift:other_allies", "{ is: 'no_ailment' }", "who fell")]
        [InlineData("x_breath", "atk_down:enemies", "{ is: 'enemy_broken' }", null)]
        [InlineData("x_moment", "arts_up:self", "{ is: 'enemy_broken' }", null)]
        [InlineData("x_moment", "atk_down:enemies", "{ is: 'enemy_broken' }", null)]
        [InlineData("x_moment", "w_revive:ally", "{ is: 'no_ailment' }", "calls back asks nothing")]
        public void WhatAQuestionMayBe(string where, string effect, string onlyIf, string? reason)
        {
            ConfigFiles files = ConfigKit.Changed(ConfigKit.Full, "skills", root =>
            {
                JObject Row(string id) => (JObject)root["skills"]!.Single(one => (string?)one["id"] == id);
                string[] parts = effect.Split(':');
                var effects = new JArray(new JObject { ["effect"] = parts[0], ["chanceBp"] = 10_000, ["target"] = parts[1], ["onlyIf"] = JObject.Parse(onlyIf) });
                JObject row = Row(where is "x_moment" or "x_breath" ? "x_passive" : where == "x_arts" ? "h_arts" : where);
                row["effects"] = effects;
                if (where is "x_moment" or "x_breath") (row["when"], row["oncePerFight"]) = (where == "x_moment" ? "ally_fell" : "self_fell", true);
                if (where == "x_arts") (row["hits"], row["powerBp"]) = (new JArray(), 0);
            });
            files = ConfigKit.Changed(files, "effects", root => ((JArray)root["effects"]!).Add(JObject.Parse("{ id: 'w_heal_time', kind: 'healing_up', stacks: false, amountBp: 100, durationMs: 5000 }")));
            Exception? refused = Record.Exception(() => SetupFromConfig.Make(ConfigLoader.Load(files), "s_one", ConfigKit.Asks));
            if (reason == null) Assert.Null(refused);
            else Assert.Contains(reason, Assert.IsType<ConfigToSimException>(refused).Message);
        }

        [Theory]
        [InlineData("when", "\"was_hit\"")]
        [InlineData("oncePerFight", "true")]
        public void OnlyAPassiveHasAMoment(string key, string value)
        {
            ConfigFiles files = ConfigKit.Changed(ConfigKit.Full, "skills", root => root["skills"]!.Single(one => (string?)one["id"] == "w_skill")[key] = JToken.Parse(value));
            Assert.Contains("only a passive has a moment", Assert.Throws<ConfigToSimException>(() => SetupFromConfig.Make(ConfigLoader.Load(files), "s_one", ConfigKit.Words)).Message);
        }

        /// <summary>The fight has room for 64 on one unit. More would load and then throw at its first fight.</summary>
        [Fact]
        public void TooManyMoments()
        {
            UnitConfig Hero(int count) => SetupFromConfig.Make(
                ConfigLoader.Load(ConfigKit.Changed(ConfigKit.Full, "units", root =>
                {
                    // Only an awakened one has more than the first of its passives.
                    (root["units"]![2]!["tier"], root["units"]![2]!["passives"]) = ("awakened", new JArray(Enumerable.Repeat("w_moment", count)));
                })), "s_one", ConfigKit.Words).Players[0].Unit;
            Assert.Equal(MomentState.Most, Hero(MomentState.Most).Moments.Length);
            ConfigToSimException refused = Assert.Throws<ConfigToSimException>(() => Hero(MomentState.Most + 1));
            Assert.Equal("unit u_words", refused.Where);
        }

        /// <summary>T-131: both actions of one button, the asked stages, and a fight in which they do what the config says.</summary>
        [Fact]
        public void AStateArrives()
        {
            GameConfig config = ConfigLoader.Load(ConfigKit.Full);
            UnitConfig hero = SetupFromConfig.Make(config, "s_hard", ConfigKit.State).Players[0].Unit;
            ActionConfig[] both = hero.Actions.Where(action => action.Slot == ActionSlot.TrueArts).ToArray();
            Assert.Equal(new[] { false, true }, both.Select(action => action.InStance));
            Assert.Equal(both[0].GaugeCostMilli, both[1].GaugeCostMilli);
            EffectConfig light = Assert.Single(both[0].Effects);
            Assert.Equal((EffectKind.Stance, EffectTarget.Self, 180 * FightKit.Second, 0), (light.Kind, light.Target, light.DurationTicks, light.Stage));
            Assert.Equal(new[] { (EffectKind.StanceUp, 0), (EffectKind.Barrier, 2) }, hero.ActionIn(ActionSlot.Arts)!.Effects.Select(effect => (effect.Kind, effect.Stage)));
            Assert.Equal(new[] { 1, 2 }, hero.Passives.Select(effect => effect.Stage));

            Battle battle = FightKit.Start(SetupFromConfig.Make(config, "s_hard", ConfigKit.State), config: ConfigKit.Rules(ConfigKit.Full));
            UnitState her = battle.State.Units[0];
            List<BattleEvent> Use(InputAction action)
            {
                her.Gauge.Milli = 300_000;
                return battle.Play(battle.State.Tick + 15, new BattleInput(battle.State.Tick + 1, 0, 0, action));
            }

            Assert.DoesNotContain(Use(InputAction.TrueArts), e => e.Type == BattleEventType.Hit);
            Assert.Equal((1, 1_800, 0), (her.Stance.Stage, her.Stats[StatKind.DamageUp], her.Stats[StatKind.PhysicalDamageUp]));
            Assert.Contains(Use(InputAction.TrueArts), e => e.Type == BattleEventType.Hit && e.ActionId == both[1].Id);
            Assert.Contains(Use(InputAction.Arts), e => e.Type == BattleEventType.BarrierStarted);
            Assert.Equal((2, 1_800, 2_600), (her.Stance.Stage, her.Stats[StatKind.DamageUp], her.Stats[StatKind.PhysicalDamageUp]));
        }

        /// <summary>What would do nothing is refused, and it says why.</summary>
        [Theory]
        [InlineData("skills", "v_light.effects[0].target", "\"allies\"", "only itself")]
        [InlineData("skills", "v_light.effects[0].stage", "1", "nothing brings it there")]
        [InlineData("skills", "v_light.effects[0].effect", "\"gift\"", "nothing brings it there")]
        [InlineData("skills", "v_arts.effects[0].effect", "\"gift\"", "nothing lifts it there")]
        [InlineData("skills", "v_blow.inStance", "\"v_blow\"", "would never come")]
        [InlineData("skills", "v_light.inStance", "\"v_none\"", "no such row")]
        [InlineData("skills", "v_passive.effects[0].target", "\"allies\"", "is for \"self\"")]
        [InlineData("skills", "v_passive.effects[0].stage", "3", "no such stage")]
        [InlineData("skills", "v_passive.effects[0].stage", "0", "no such stage")]
        [InlineData("skills", "v_passive.effects[0].effect", "\"v_light\"", "not with the fight")]
        [InlineData("skills", "v_passive.inStance", "\"v_blow\"", "only an ability of a unit")]
        [InlineData("skills", "w_moment.inStance", "\"v_blow\"", "only an ability of a unit")]
        [InlineData("skills", "q_potion.inStance", "\"v_blow\"", "only an ability of a unit")]
        [InlineData("skills", "q_potion.effects[0].stage", "1", "only a unit has a state")]
        [InlineData("skills", "q_knife.effects[0].effect", "\"v_light\"", "only a unit has a state")]
        [InlineData("skills", "n_one.inStance", "\"n_two\"", "only an ability of a unit")]
        [InlineData("skills", "n_big.effects[0].stage", "1", "only a unit has a state")]
        [InlineData("skills", "h_super.effects[0].stage", "1", "unit u_hero")]
        [InlineData("skills", "h_arts.inStance", "\"v_arts\"", "unit u_hero")]
        [InlineData("effects", "v_light.durationMs", null, "durationMs")]
        [InlineData("effects", "v_light.durationMs", "30", "nothing brings it there")]
        [InlineData("effects", "v_light.onlyElement", "\"water\"", "nothing brings it there")]
        [InlineData("effects", "v_light.onlyRace", "\"god\"", "nothing brings it there")]
        [InlineData("skills", "v_light.effects[0].chanceBp", "0", "nothing brings it there")]
        [InlineData("effects", "v_lift.onlyElement", "\"water\"", "nothing lifts it there")]
        [InlineData("skills", "v_arts.effects[0].chanceBp", "0", "nothing lifts it there")]
        [InlineData("skills", "v_arts.effects[0].stage", "2", "nothing above the second stage")]
        [InlineData("skills", "v_light.effects[0].onlyIf", "{ \"is\": \"no_ailment\" }", "a state asks nothing")]
        [InlineData("skills", "v_arts.effects[0].onlyIf", "{ \"is\": \"critical\" }", "a state asks nothing")]
        public void AStateThatDoesNothing(string file, string path, string? value, string reason)
        {
            ConfigFiles files = ConfigKit.Changed(ConfigKit.Full, file, root =>
            {
                string[] parts = path.Split('.', 2);
                var row = (JObject)root[file]!.Single(one => (string?)one["id"] == parts[0]);
                int last = parts[1].LastIndexOf('.');
                var owner = (JObject)(last < 0 ? row : row.SelectToken(parts[1][..last])!);
                if (value == null) owner.Remove(parts[1][(last + 1)..]);
                else owner[parts[1][(last + 1)..]] = JToken.Parse(value);
            });
            string[] problems = SetupFromConfig.Refusals(ConfigLoader.Load(files)).Select(one => one.Problem.Message).ToArray();
            Assert.Contains(problems, problem => problem.Contains(reason, StringComparison.Ordinal));
        }

        /// <summary>Whoever falls loses the state before his last breath, so nothing in it can ask for one.</summary>
        [Fact]
        public void ALastBreathIsInNoState()
        {
            ConfigFiles With(string when) => ConfigKit.Changed(ConfigKit.Full, "skills", root =>
            {
                var row = (JObject)root["skills"]!.Single(one => (string?)one["id"] == "v_passive");
                (row["when"], row["effects"]) = (when, JArray.Parse("[{ 'effect': 'gift', 'chanceBp': 10000, 'target': 'other_allies', 'stage': 1 }]"));
            });
            string[] Problems(string when) => SetupFromConfig.Refusals(ConfigLoader.Load(With(when))).Select(one => one.Problem.Message).ToArray();
            Assert.Empty(Problems("ally_fell"));
            Assert.Contains(Problems("self_fell"), problem => problem.Contains("who fell is in no state", StringComparison.Ordinal));
        }

        /// <summary>One that has not grown to its true_arts has no state yet, and its passive waits.</summary>
        [Fact]
        public void BeforeAwakeningThereIsNoState()
        {
            BattleSetup setup = SetupFromConfig.Make(ConfigLoader.Load(ConfigKit.Full), "s_hard", new[] { ConfigKit.State[0] with { Tier = Config.Tier.Star5 } });
            Battle battle = FightKit.Start(setup, config: ConfigKit.Rules(ConfigKit.Full));
            battle.State.Units[0].Gauge.Milli = 100_000;
            battle.Play(15, new BattleInput(1, 0, 0, InputAction.Arts));
            Assert.Equal((0, 0L), (battle.State.Units[0].Stance.Stage, battle.State.Units[0].Stats[StatKind.DamageUp]));
        }

        /// <summary>A defender has his true_arts in another slot, and there too it is first the light and then the blow.</summary>
        [Fact]
        public void ADefenderHasItToo()
        {
            (UnitConfig hero, List<int> began) = Defend(ConfigKit.Full);
            Assert.Equal(new[] { (ActionSlot.EnemySkill2, false), (ActionSlot.EnemySkill2, true) }, hero.Actions.Where(action => action.Slot >= ActionSlot.EnemySkill2).Select(action => (action.Slot, action.InStance)));
            Assert.True(began.Count > 2);
            Assert.Equal(began.Skip(1).Select(_ => hero.ActionIn(ActionSlot.EnemySkill2, true)!.Id).Prepend(hero.ActionIn(ActionSlot.EnemySkill2)!.Id), began);

            // Without a blow in its place he keeps his gauge while he burns.
            Assert.Single(Defend(ConfigKit.Changed(ConfigKit.Full, "skills", root => ((JObject)root["skills"]!.Single(row => (string?)row["id"] == "v_light")).Remove("inStance"))).Began);
        }

        /// <summary>Ten seconds of a fight, and which Arts the defender began. Nobody falls, and his gauge is always full.</summary>
        private static (UnitConfig Hero, List<int> Began) Defend(ConfigFiles files)
        {
            GameConfig config = ConfigLoader.Load(files);
            PlayerUnit[] team = { ConfigKit.State[0] with { MaxHealth = 1_000_000_000, Auto = new AutoSetup { Arts = AutoArts.TrueArts } } };
            (BattleConfig rules, BattleSetup setup) = ArenaSetup.Make(config, team, team, SimInfo.FullBp, SimInfo.FullBp);
            UnitConfig hero = setup.Waves[0].Enemies[0].Unit;
            Battle battle = Battle.Create(rules, setup, 1);
            UnitState her = battle.State.Units[1];
            var began = new List<int>();
            for (int i = 0; i < 300; i++)
            {
                her.Gauge.Milli = 200_000;
                (battle.State.Units[0].Health, her.Health) = (battle.State.Units[0].MaxHealth, her.MaxHealth);
                battle.Step();
                began.AddRange(battle.Events.All(BattleEventType.ActionStarted).Where(e => e.Source == 1 && e.Kind == (int)ActionSlot.EnemySkill2).Select(e => e.ActionId));
            }

            return (hero, began);
        }

        [Fact]
        public void ATauntNeedsAnEnd()
        {
            ConfigFiles files = ConfigKit.Changed(ConfigKit.Full, "effects", root => ((JObject)root["effects"]!.Single(row => (string?)row["id"] == "w_taunt")).Remove("durationMs"));
            Assert.Contains("durationMs", Assert.Throws<ConfigToSimException>(() => SetupFromConfig.Make(ConfigLoader.Load(files), "s_one", ConfigKit.Words)).Message);
        }

        /// <summary>Auto play keeps such a one until somebody has fallen. What it costs does not count, everything else does.</summary>
        [Theory]
        [InlineData(true, "w_revive")]
        [InlineData(true, "w_revive", "w_spend")]
        [InlineData(false, "w_spend")]
        [InlineData(false, "w_revive", "w_regen")]
        [InlineData(false, "w_revive", "w_phys_down")]
        [InlineData(false)]
        public void WhatOnlyBringsBack(bool expected, params string[] effects)
        {
            Assert.Equal(expected, Arts(_ => { }).OnlyRevives);
            Assert.False(Arts(row => row["breakValue"] = 5).OnlyRevives);
            Assert.False(Arts(row =>
            {
                (row["element"], row["damageType"], row["powerBp"]) = ("fire", "magic", 1_000);
                row["area"] = new JObject { ["type"] = "all" };
                row["hits"] = new JArray(new JObject { ["atTick"] = 5, ["shareBp"] = 10_000 });
            }).OnlyRevives);

            ActionConfig Arts(Action<JObject> change) => SetupFromConfig.Make(ConfigLoader.Load(ConfigKit.Changed(ConfigKit.Full, "skills", root =>
            {
                var row = (JObject)root["skills"]!.Single(one => (string?)one["id"] == "w_arts");
                row["effects"] = new JArray(effects.Select(id => new JObject
                {
                    ["effect"] = id,
                    ["chanceBp"] = 10_000,
                    ["target"] = id == "w_revive" ? "allies" : id == "w_phys_down" ? "hit" : "self",
                }));
                change(row);
            })), "s_one", ConfigKit.Words).Players[0].Unit.ActionIn(ActionSlot.Arts)!;
        }

        /// <summary>An enemy fights units, and they have no break bar.</summary>
        [Theory]
        [InlineData("w_break", "hit", true)]
        [InlineData("w_break", "enemies", true)]
        [InlineData("w_break_taken", "hit", true)]
        [InlineData("w_break_taken", "enemies", true)]
        [InlineData("w_break_up", "self", true)]
        [InlineData("w_heal_up", "hit", true)]
        [InlineData("w_heal_up", "self", false)]
        [InlineData("w_taunt", "self", false)]
        [InlineData("w_fast", "self", true)]
        [InlineData("w_fast_heal", "allies", true)]
        [InlineData("w_items", "self", true)]
        public void AWordOfAnEnemy(string effect, string target, bool isRefused)
        {
            ConfigFiles files = ConfigKit.Changed(ConfigKit.Changed(ConfigKit.Full, "effects", root =>
            {
                foreach (JToken row in root["effects"]!.Where(row => (string?)row["id"] is "w_break_up" or "w_heal_up" or "w_fast")) row["durationMs"] = 5_000;
            }), "skills", root =>
            {
                var skill = (JObject)root["skills"]!.Single(row => (string?)row["id"] == "n_basic");
                skill["effects"] = new JArray(new JObject { ["effect"] = effect, ["chanceBp"] = 10_000, ["target"] = target });
            });
            Exception? refused = Record.Exception(() => SetupFromConfig.Make(ConfigLoader.Load(files), "s_one", ConfigKit.Words));
            if (!isRefused) Assert.Null(refused);
            else Assert.Contains("effect " + effect, Assert.IsType<ConfigToSimException>(refused).Where);
        }

        /// <summary>A weak item is weaker, not cheaper.</summary>
        [Fact]
        public void AWeakItemCostsAsMuchHealth()
        {
            ConfigFiles files = ConfigKit.Changed(ConfigKit.Full, "skills", root =>
            {
                var effects = (JArray)root["skills"]!.Single(row => (string?)row["id"] == "q_potion")["effects"]!;
                foreach (string id in new[] { "w_spend", "w_cut" }) effects.Add(new JObject { ["effect"] = id, ["chanceBp"] = 10_000, ["target"] = "self" });
            });
            UnitConfig hero = SetupFromConfig.Make(ConfigLoader.Load(files), "s_one", new[] { ConfigKit.Party[0] with { Worn = new[] { null, new ItemPower(5_000, 0, 30_000) } } }).Players[0].Unit;
            Assert.Equal(new[] { (EffectKind.SpendHealth, 2_501L, 0L), (EffectKind.CooldownCut, 0, 30) }, hero.ActionIn(ActionSlot.Equip2)!.Effects.TakeLast(2).Select(effect => (effect.Kind, effect.RateBp, effect.Amount)));
        }

        [Fact]
        public void HowFarAndHowWide()
        {
            BattleSetup setup = ConfigKit.Setup(ConfigKit.Full);
            Assert.Equal((3_300, 0), (setup.Players[0].Unit.ActionIn(ActionSlot.Skill)!.ReachMilli, setup.Players[0].Unit.ActionIn(ActionSlot.Arts)!.ReachMilli));
            Assert.Equal(new[] { 0, 0 }, setup.Players.Select(unit => unit.Unit.Movement.HalfWidthMilli));
            Assert.Equal((250, 750), (setup.Waves[0].Enemies[0].Unit.Movement.HalfWidthMilli, setup.Waves[1].Enemies[0].Unit.Movement.HalfWidthMilli));
        }

        /// <summary>A copy that is not grown yet has less: no true_arts, no super_arts, a smaller gauge and the first passives only, until it is awakened.</summary>
        [Fact]
        public void ACopyOnItsWay()
        {
            ConfigFiles one = ConfigKit.Changed(ConfigKit.Full, "combat", root => root["rules"]!["battle"]!["passivesBeforeAwakening"] = 1);
            UnitSetup[] copies = SetupFromConfig.Make(ConfigLoader.Load(one), "s_one", ConfigKit.Copies).Players;
            Assert.Equal(new[] { UnitTier.Base, UnitTier.Base, UnitTier.Awakened, UnitTier.Ascended }, copies.Select(unit => unit.Unit.Tier));
            Assert.Equal(new[] { false, false, true, true }, copies.Select(unit => unit.Unit.ActionIn(ActionSlot.TrueArts) != null));
            Assert.Equal(new[] { false, false, true, true }, copies.Select(unit => unit.Unit.ActionIn(ActionSlot.SuperArts) != null));
            Assert.Equal(new[] { 6, 6, 18, 18 }, copies.Select(unit => unit.Unit.Passives.Length));
            // Where they start, in the order of the party.
            Assert.Equal(new[] { (5_000, 1_500), (3_000, 500), (5_000, 2_500), (3_000, 3_500) }, copies.Select(unit => (unit.StartX, unit.StartY)));

            ConfigToSimException Refused(ConfigFiles files, PlayerUnit unit) => Assert.Throws<ConfigToSimException>(() => SetupFromConfig.Make(ConfigLoader.Load(files), "s_one", new[] { unit }));
            Assert.Contains("cannot grow", Refused(one, ConfigKit.Copies[1] with { UnitId = "u_plain" }).Message);
            ConfigFiles nowhere = ConfigKit.Changed(ConfigKit.Full, "combat", root => ((JObject)root["rules"]!["battle"]!).Remove("partyPlaces"));
            Assert.Contains("partyPlaces", Refused(nowhere, ConfigKit.Copies[0]).Message);
            Assert.Contains("partyPlaces", Refused(nowhere, ConfigKit.Copies[0] with { StartX = 1 }).Message);
        }

        /// <summary>An item is worth what the server worked out for it: strength, power and cooldown, not only the stats of its unit.</summary>
        [Fact]
        public void EnhancedItems()
        {
            ConfigFiles files = ConfigKit.Changed(ConfigKit.Full, "skills", root =>
            {
                JToken Row(string id) => root["skills"]!.Single(row => (string?)row["id"] == id);
                (Row("q_knife")["powerBp"], Row("q_knife")["element"], Row("q_knife")["damageType"]) = (90_000, "fire", "physical");
                Row("q_knife")["hits"] = JArray.Parse("""[{ "atTick": 3, "shareBp": 3333 }, { "atTick": 5, "shareBp": 6667 }]""");
                foreach (string effect in new[] { "gift", "super_crit", "atk_down" })
                    ((JArray)Row("q_potion")["effects"]!).Add(new JObject { ["effect"] = effect, ["chanceBp"] = 7_000, ["target"] = "allies" });
                ((JArray)Row("q_knife")["effects"]!).Add(new JObject { ["effect"] = "atk_down", ["chanceBp"] = 9_000, ["target"] = "hit" });
            });
            files = ConfigKit.Changed(files, "effects", root => root["effects"]!.Single(row => (string?)row["id"] == "super_crit")["durationMs"] = 3_000);
            UnitConfig Hero(params ItemPower?[] worn) =>
                SetupFromConfig.Make(ConfigLoader.Load(files), "s_one", new[] { ConfigKit.Party[0] with { Worn = worn } }).Players[0].Unit;

            UnitConfig written = Hero(), grown = Hero(null, new ItemPower(7_300, 0, 29_100), new ItemPower(8_555, 76_995, 14_000));
            ActionConfig potion = grown.ActionIn(ActionSlot.Equip2)!, knife = grown.ActionIn(ActionSlot.Equip3)!;
            // 73% of a heal of 2,100, a barrier of 1,500, 25 points of gauge and 1,100 of attack. Three have no size: a cleanse, a cover, a super critical.
            Assert.Equal(
                new[]
                {
                    (EffectKind.Heal, 1_533L, 0L), (EffectKind.Cleanse, 0, 0), (EffectKind.Cover, 0, 0), (EffectKind.Barrier, 1_095, 0),
                    (EffectKind.GaugeGift, 0, 18_250), (EffectKind.StatBuff, 10_000, 0), (EffectKind.StatBuff, 803, 0),
                },
                potion.Effects.Select(effect => (effect.Kind, effect.RateBp, effect.Amount)));
            Assert.Equal((873, 420), (potion.CooldownTicks, knife.CooldownTicks));
            // The power as it was worked out, and 85.55% of a break of 700. Both shared out without a rest.
            Assert.Equal(new[] { (3, 25_662L, 199), (5, 51_333L, 399) }, knife.Hits.Select(hit => (hit.AtTick, hit.RateBp, hit.BreakDamage)));
            // The bleeding keeps its strength, of the 1,100 of attack there is 85.55%.
            Assert.Equal(new[] { (EffectKind.Ailment, 0L), (EffectKind.StatBuff, 941L) }, knife.Hits[1].Effects.Select(effect => (effect.Kind, effect.RateBp)));
            Assert.Empty(knife.Hits[0].Effects);

            // Nothing else is different: how often, how long, on whom, and which ailment.
            static object Rest(ActionConfig action) => (action.DurationTicks, action.EffectsAtTick, action.GaugeCostMilli, string.Join(" ",
                action.Hits.SelectMany(hit => hit.Effects).Concat(action.Effects).Select(e => $"{e.Id} {e.ChanceBp} {e.DurationTicks} {e.Target} {e.StatusKind} {e.Level} {e.StackGroup}")));
            foreach (ActionSlot slot in new[] { ActionSlot.Equip2, ActionSlot.Equip3 }) Assert.Equal(Rest(written.ActionIn(slot)!), Rest(grown.ActionIn(slot)!));
            foreach (ActionConfig own in written.Actions.Where(action => action.Slot < ActionSlot.Equip1)) Assert.Equal(ConfigKit.Text(own), ConfigKit.Text(grown.ActionIn(own.Slot)!));

            // At 100% it is what the config says, and so it is when nobody says anything.
            Assert.Equal(ConfigKit.Text(written), ConfigKit.Text(Hero(null, new ItemPower(10_000, 0, 30_000), new ItemPower(10_000, 90_000, 20_000))));
            foreach (ItemPower broken in new[] { new ItemPower(0, 1, 1), new ItemPower(1, -1, 1), new ItemPower(1, 1, 0) })
                Assert.Contains("eq_potion", Assert.Throws<ConfigToSimException>(() => Hero(null, broken)).Message);

            // Without hits there is one moment for all of it, like the Yoke Hammer: 73% of a break of 1,500.
            files = ConfigKit.Changed(files, "skills", root =>
            {
                var hammer = (JObject)root["skills"]!.Single(row => (string?)row["id"] == "q_knife");
                foreach (string key in new[] { "hits", "powerBp", "element", "damageType" }) hammer.Remove(key);
                hammer["breakValue"] = 1_500;
            });
            Assert.Equal(1_500, Assert.Single(Hero().ActionIn(ActionSlot.Equip3)!.Hits).BreakDamage);
            Assert.Equal(1_095, Assert.Single(Hero(null, null, new ItemPower(7_300, 0, 14_000)).ActionIn(ActionSlot.Equip3)!.Hits).BreakDamage);
        }

        /// <summary>How far each unit has grown, and the place that belongs to its place in the party, not to the unit.</summary>
        [Fact]
        public void TierAndPlaces()
        {
            GameConfig config = ConfigLoader.Load(ConfigKit.Full);
            var places = config.Combat.Battle.PartyPlaces!.Select(place => (place.XMilli, place.DepthMilli)).ToArray();
            Assert.Equal(places.Length, places.Distinct().Count());
            foreach (PlayerUnit[] party in new[] { ConfigKit.Copies, ConfigKit.Copies.Reverse().ToArray(), ConfigKit.Copies.Skip(2).ToArray() })
            {
                UnitSetup[] units = SetupFromConfig.Make(config, "s_one", party).Players;
                Assert.Equal(places.Take(party.Length), units.Select(unit => (unit.StartX, unit.StartY)));
                Assert.Equal(party.Select(unit => unit.Tier switch { Tier.Ascended => UnitTier.Ascended, Tier.Awakened => UnitTier.Awakened, _ => UnitTier.Base }), units.Select(unit => unit.Unit.Tier));
                Assert.Equal(party.Select(unit => unit.Tier >= Tier.Awakened), units.Select(unit => unit.Unit.ActionIn(ActionSlot.TrueArts) != null));
                Assert.Equal(party.Select(unit => unit.Tier >= Tier.Awakened), units.Select(unit => unit.Unit.ActionIn(ActionSlot.SuperArts) != null));
            }
        }

        /// <summary>
        /// T-143, done when 1: with the config of the game and in a real fight. An awakened hero gets to 300 of gauge and lets its
        /// super_arts go; the same hero with 5 stars stops at 100 and has none.
        /// </summary>
        [Theory]
        [InlineData("u01")]
        [InlineData("u02")]
        [InlineData("u04")]
        [InlineData("u05")]
        [InlineData("u06")]
        public void AwakenedHasSuperArts(string id)
        {
            GameConfig config = ConfigLoader.Load(ConfigKit.Shipped);
            Assert.Equal((Tier.Awakened, true), (config.Tables.UnitTable.FindById(id).Tier, config.Tables.UnitTable.FindById(id).SuperArts != null));
            var awakened = Fight(Tier.Awakened);
            Assert.Equal((300_000L, true, true), (awakened.Most, awakened.Has, awakened.Used));
            var star5 = Fight(Tier.Star5);
            Assert.Equal((100_000L, false, false), (star5.Most, star5.Has, star5.Used));

            (long Most, bool Has, bool Used) Fight(Tier tier)
            {
                var hero = new PlayerUnit { UnitId = id, Tier = tier, MaxHealth = 1_000_000_000, Attack = 1, Defense = 10_000, Auto = new AutoSetup { Modes = Enumerable.Repeat(AutoMode.On, 5).ToArray(), Arts = AutoArts.SuperArts } };
                BattleSetup setup = SetupFromConfig.Make(config, "fire_giant_advanced", new[] { hero });
                Battle battle = Battle.Create(RulesFromConfig.Make(config), setup, 7);
                UnitState unit = battle.State.Units[0];
                bool used = false;
                for (int i = 0; i < 900; i++)
                {
                    unit.Gauge.Milli = Math.Min(unit.Gauge.MaxMilli, unit.Gauge.Milli + 2_000);
                    battle.Step();
                    used |= battle.Events.All(BattleEventType.ActionStarted).Any(e => e.Source == 0 && (ActionSlot)e.Kind == ActionSlot.SuperArts);
                }

                return (unit.Gauge.MaxMilli, setup.Players[0].Unit.ActionIn(ActionSlot.SuperArts) != null, used);
            }
        }

        /// <summary>A copy that ascended while the config still let it, in the config of the launch: it fights with all it has. No other copy may be further than its unit.</summary>
        [Fact]
        public void OneThatAscendedBefore()
        {
            GameConfig config = ConfigLoader.Load(ConfigKit.Shipped);
            UnitConfig Hero(Tier tier) => SetupFromConfig.Make(config, "s1_1", new[] { new PlayerUnit { UnitId = "u01", Tier = tier, MaxHealth = 9_000, Attack = 900, Defense = 900 } }).Players[0].Unit;
            UnitConfig old = Hero(Tier.Ascended);
            Assert.Equal(UnitTier.Ascended, old.Tier);
            Assert.Equal(ConfigKit.Text(Hero(Tier.Awakened) with { Tier = UnitTier.Ascended }), ConfigKit.Text(old));
            ConfigFiles star5 = ConfigKit.Changed(ConfigKit.Shipped, "units", root =>
            {
                var row = (JObject)root["units"]![0]!;
                row["tier"] = "star5";
                row.Remove("superArts");
            });
            Assert.Contains("cannot grow", Assert.Throws<ConfigToSimException>(() => SetupFromConfig.Make(ConfigLoader.Load(star5), "s1_1", new[] { new PlayerUnit { UnitId = "u01", Tier = Tier.Ascended, MaxHealth = 1 } })).Message);
        }

        [Fact]
        public void AnActionKeepsItsSums()
        {
            ActionConfig skill = ConfigKit.Setup(ConfigKit.Full).Players[0].Unit.ActionIn(ActionSlot.Skill)!;
            Assert.Equal((360, 31, 0), (skill.CooldownTicks, skill.DurationTicks, skill.GaugeCostMilli));
            Assert.Equal((Element.Fire, DamageType.Physical), (skill.Element, skill.DamageType));
            Assert.Equal(new AreaSpec { Shape = AreaShape.Box, WidthMilli = 4_000, DepthMilli = 2_000, IsGround = true }, skill.Area);
            Assert.Equal(new[] { (10, 66_660L, 300), (14, 66_660L, 300), (20, 66_681L, 301) }, skill.Hits.Select(hit => (hit.AtTick, hit.RateBp, hit.BreakDamage)));
            Assert.Equal((200_001L, 901), (skill.Hits.Sum(hit => hit.RateBp), skill.Hits.Sum(hit => hit.BreakDamage)));
            // On whoever is hit once, with the last hit. The rest in the same moment.
            Assert.Equal(new[] { 0, 0, 2 }, skill.Hits.Select(hit => hit.Effects.Length));
            Assert.Equal((20, 2), (skill.EffectsAtTick, skill.Effects.Length));
            Assert.Equal((EffectTarget.Self, 9 * 30, true), (skill.Effects[0].Target, skill.Effects[0].DurationTicks, skill.Effects[0].CanStack));
            Assert.Equal(EffectTarget.AllEnemies, skill.Effects[1].Target);
        }

        [Fact]
        public void ActionsCostWhatTheRulesSay()
        {
            UnitConfig hero = ConfigKit.Setup(ConfigKit.Full).Players[0].Unit;
            Assert.Equal(
                new[]
                {
                    (ActionSlot.Basic, 0, 0), (ActionSlot.Skill, 0, 360), (ActionSlot.Arts, 100_000, 0), (ActionSlot.TrueArts, 200_000, 0), (ActionSlot.SuperArts, 300_000, 0),
                    (ActionSlot.Equip2, 0, 900), (ActionSlot.Equip3, 0, 600),
                },
                hero.Actions.Select(action => (action.Slot, action.GaugeCostMilli, action.CooldownTicks)));
        }

        [Fact]
        public void WithoutHitsItHappensHalfwayThrough()
        {
            UnitConfig hero = ConfigKit.Setup(ConfigKit.Full).Players[0].Unit;
            ActionConfig potion = hero.ActionIn(ActionSlot.Equip2)!, knife = hero.ActionIn(ActionSlot.Equip3)!;
            Assert.Equal((0, 5, 4), (potion.Hits.Length, potion.EffectsAtTick, potion.Effects.Length));
            Assert.All(potion.Effects.Take(3), effect => Assert.Equal(EffectTarget.LowestHealthAlly, effect.Target));
            // Something for whoever is hit needs a hit, even one that does no damage.
            HitConfig hit = Assert.Single(knife.Hits);
            Assert.Equal((4, 0L, 700, StatusKind.Bleed, 2), (hit.AtTick, hit.RateBp, hit.BreakDamage, hit.Effects[0].StatusKind, hit.Effects[0].Level));
        }

        [Fact]
        public void EachKindOfEffect()
        {
            BattleSetup setup = ConfigKit.Setup(ConfigKit.Full);
            UnitConfig hero = setup.Players[0].Unit;
            Assert.All(hero.Passives, effect => Assert.Equal(SimInfo.Forever, effect.DurationTicks));
            Assert.Equal(
                new[]
                {
                    (StatKind.AttackUp, 1_000L), (StatKind.CriticalDamageUp, 1_300), (StatKind.CriticalResist, 1_400), (StatKind.CriticalRate, 1_200), (StatKind.DefenseUp, 1_700),
                    (StatKind.DamageUp, 1_800), (StatKind.FireDamageUp, 1_900), (StatKind.GodKiller, 2_000), (StatKind.IgnoreDefense, 2_200), (StatKind.MagicDamageUp, 2_300),
                    (StatKind.DamageTakenDown, 2_400), (StatKind.DarkResistUp, 2_500), (StatKind.PhysicalDamageUp, 2_600), (StatKind.LightResistUp, 2_800),
                    (StatKind.SealResist, 2_900), (StatKind.SuperCritical, 10_000),
                },
                hero.Passives.Where(effect => effect.Kind == EffectKind.StatBuff).Select(effect => (effect.StatKind, effect.RateBp)));

            EffectConfig[] given = hero.Actions.SelectMany(action => action.Hits.SelectMany(hit => hit.Effects).Concat(action.Effects)).ToArray();
            Assert.Equal(
                new[]
                {
                    (EffectKind.Ailment, 0L, AmountBasis.None, 210), (EffectKind.StatBuff, 1_100, AmountBasis.None, 150), (EffectKind.StatBuff, 900, AmountBasis.None, 270),
                    (EffectKind.StatBuff, 3_000, AmountBasis.None, 150), (EffectKind.StatBuff, 1_600, AmountBasis.None, 150), (EffectKind.StatBuff, 2_700, AmountBasis.None, 150),
                    (EffectKind.GaugeGift, 0, AmountBasis.None, 0), (EffectKind.Heal, 2_100, AmountBasis.TargetMaxHealth, 0), (EffectKind.Cleanse, 0, AmountBasis.None, 0),
                    (EffectKind.Cover, 0, AmountBasis.None, 120), (EffectKind.Barrier, 1_500, AmountBasis.SourceMaxHealth, 300), (EffectKind.Ailment, 0, AmountBasis.None, 0),
                },
                given.Select(effect => (effect.Kind, effect.RateBp, effect.Basis, effect.DurationTicks)));
            Assert.Equal(new[] { StatKind.AttackDown, StatKind.ArtsDamageUp, StatKind.DamageTakenUp, StatKind.DefenseDown, StatKind.WaterResistDown }, given.Where(effect => effect.Kind == EffectKind.StatBuff).Select(effect => effect.StatKind));
            Assert.Equal(25_000, Assert.Single(given, effect => effect.Kind == EffectKind.GaugeGift).Amount);
            Assert.Equal((StatusKind.Burn, 5_000), (given[0].StatusKind, given[0].ChanceBp));
            Assert.All(given.Concat(hero.Passives), effect => Assert.Equal(effect.CanStack ? effect.Id : 0, effect.StackGroup));
        }

        [Fact]
        public void ABossAndItsWaves()
        {
            BattleSetup setup = ConfigKit.Setup(ConfigKit.Full);
            Assert.Equal(new[] { 2, 1 }, setup.Waves.Select(wave => wave.Enemies.Length));
            UnitSetup place = setup.Waves[1].Enemies[0];
            UnitConfig dragon = place.Unit;
            Assert.Equal((17_000, 2_501, 10_000), (place.StartX, place.StartY, place.ContentBp));
            Assert.Equal((true, 900_000L, 4_000L, 800L), (dragon.IsBoss, dragon.MaxHealth, dragon.Attack, dragon.Defense));
            Assert.Equal(new BreakSpec { BarMax = 9_100, OrbTicks = 120, DamageOnlyFrom = DamageType.Magic }, dragon.Break);
            Assert.Equal(new[] { ActionSlot.Basic, ActionSlot.Skill, ActionSlot.EnemySkill2, ActionSlot.BossAttack }, dragon.Actions.Select(action => action.Slot));
            // The boss gauge says when it comes. A cooldown in its row does not count.
            ConfigFiles slow = ConfigKit.Changed(ConfigKit.Full, "skills", root => root["skills"]!.Last!["cooldownMs"] = 9_000);
            ActionConfig big = ConfigKit.Setup(slow).Waves[1].Enemies[0].Unit.ActionIn(ActionSlot.BossAttack)!;
            Assert.Equal((0, AreaShape.All), (big.CooldownTicks, big.Area.Shape));
            Assert.Empty(big.Hits[0].Effects);
            Assert.Equal(new[] { (EffectKind.Ailment, 0L), (EffectKind.Push, 2_500L) }, big.Hits[1].Effects.Select(effect => (effect.Kind, effect.Amount)));

            Assert.Equal((false, 0L), (setup.Waves[0].Enemies[0].Unit.IsBoss, setup.Waves[0].Enemies[0].Unit.Break.BarMax));
            BattleSetup hard = ConfigKit.Setup(ConfigKit.Full, "s_hard");
            Assert.All(hard.Players.Concat(hard.Waves[0].Enemies), unit => Assert.Equal(15_000, unit.ContentBp));
        }

        [Fact]
        public void SpeedsAndTiers()
        {
            BattleSetup setup = ConfigKit.Setup(ConfigKit.Full);
            Assert.Equal(new[] { (MovementStyle.Dash, 800), (MovementStyle.Ranged, 200) }, setup.Players.Select(unit => (unit.Unit.Movement.Style, unit.Unit.Movement.SpeedMilli)));
            Assert.Equal((MovementStyle.Melee, 200), (setup.Waves[1].Enemies[0].Unit.Movement.Style, setup.Waves[1].Enemies[0].Unit.Movement.SpeedMilli));
            Assert.Equal(new[] { UnitTier.Ascended, UnitTier.Base }, setup.Players.Select(unit => unit.Unit.Tier));
            Assert.Null(setup.Players[1].Unit.ActionIn(ActionSlot.TrueArts));
            Assert.Null(setup.Players[1].Unit.ActionIn(ActionSlot.Basic));
        }

        /// <summary>All of it as a fight, twice.</summary>
        [Fact]
        public void AFightFromTheConfig()
        {
            ulong Play()
            {
                Battle battle = Battle.Create(ConfigKit.Rules(ConfigKit.Full), ConfigKit.Setup(ConfigKit.Full), 7);
                foreach (UnitState unit in battle.State.Units.Take(2)) unit.Gauge.Milli = unit.Gauge.MaxMilli;
                foreach (UnitState unit in battle.State.Units.Take(2))
                {
                    foreach (AutoSlot slot in Enum.GetValues<AutoSlot>()) unit.Auto[slot] = AutoMode.On;
                    unit.Auto.Arts = AutoArts.TrueArts;
                }

                var started = new HashSet<ActionSlot>();
                foreach (BattleEvent e in battle.Play())
                    if (e.Type == BattleEventType.ActionStarted) started.Add((ActionSlot)e.Kind);
                Assert.NotEqual(BattleOutcome.Running, battle.State.Outcome);
                Assert.Equal(1, battle.State.Wave);
                foreach (ActionSlot slot in new[] { ActionSlot.Basic, ActionSlot.Skill, ActionSlot.Arts, ActionSlot.TrueArts, ActionSlot.Equip2, ActionSlot.EnemySkill2, ActionSlot.BossAttack })
                    Assert.Contains(slot, started);
                return battle.StateHash();
            }

            Assert.Equal(Play(), Play());
        }

        [Theory]
        [InlineData("effects", "effects[0].durationMs", null, "durationMs")] // a buff of a skill
        [InlineData("effects", "effects[3].durationMs", null, "durationMs")] // a barrier of an item
        [InlineData("effects", "effects[7].durationMs", null, "durationMs")] // a cover
        [InlineData("skills", "skills[4].effects[0].effect", "\"gauge_a\"", "durationMs")] // the row of a passive, used by Arts as well
        [InlineData("status", "effects[2].blocks", "[]", "blocks")]
        [InlineData("status", "effects[0].blocks", null, "blocks")]
        [InlineData("effects", "effects[18].race", null, "race")]
        [InlineData("skills", "skills[5].effects[0].target", "\"hit\"", "hits nobody")]
        [InlineData("units", "units[0].passives", "[\"nobody\"]", "no such row")]
        [InlineData("enemies", "enemies[0].skills", "[\"n_basic\", \"n_basic\"]", "without a cooldown")]
        [InlineData("skills", "skills[12].hits", "[]", null)]
        [InlineData("bosses", "bosses[0].bigAttack", "\"q_potion\"", "hits")]
        [InlineData("combat", "rules.battle.unitsPerParty", "1", "party")]
        [InlineData("combat", "rules.auto.conditions", "[\"wave_number\"]", "offer")]
        public void WhatTheSimCannotDoIsRefused(string file, string path, string? json, string? reason)
        {
            ConfigFiles files = ConfigKit.Changed(ConfigKit.Full, file, root =>
            {
                JToken? token = root.SelectToken(path);
                if (path == "effects[0].blocks") root["effects"]![0]!["blocks"] = new JArray("act");
                else if (json == null) token!.Parent!.Remove();
                else token!.Replace(JToken.Parse(json));
            });
            if (reason == null) All(files); // the row still puts a status on whoever is hit, so it gets a hit without power
            else Assert.Contains(reason, Assert.Throws<ConfigToSimException>(() => All(files)).Message);
        }
    }
}
