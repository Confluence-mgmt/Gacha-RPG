using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Game.Config;
using Game.Sim.FromConfig;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Game.Sim.Tests
{
    /// <summary>
    /// That each value lands in its own place, not only somewhere. Every number in here stands once, so two that change places show.
    /// A switch has only two values: each is on alone once.
    /// </summary>
    public class WholeConfigTests
    {
        private const string Combat = """
            {
              "battle": { "unitsPerParty": 4, "wavesUsual": 3, "wavesMin": 1, "wavesMax": 5, "skillsReadyAtWaveStart": false, "continueCostCrystals": 18, "continueCostStepCrystals": 7,
                "continueHealBp": 8001, "continueFailsBonusGoals": false, "timeLimitMs": 500000, "partyPlaces": [{ "xMilli": 127, "depthMilli": 128 }], "passivesBeforeAwakening": 129 },
              "movement": { "fieldWidthMilli": 21001, "fieldDepthMilli": 5002, "depthMatters": false, "rangedHoldMinMilli": 7003, "rangedHoldMaxMilli": 11004, "lineAreaDepthMilli": 1105,
                "floatIgnoresGroundAreas": false, "pushRecoverMs": 1200, "meleeReachMilli": 1606, "walkMilliPerSecond": 3000, "dashMilliPerSecond": 9000 },
              "actions": { "basicPowerBp": 10007, "skillCancelsBasic": false, "healBp": { "min": 146, "max": 147 }, "healPerSecondBp": { "min": 151, "max": 152 }, "equipmentSpeedUpMaxBp": 177, "healByDamageMaxBp": 178,
                "basic": { "durationTicks": { "min": 153, "max": 154 }, "hits": { "min": 155, "max": 156 } },
                "skill": { "effectsAtTick": 173, "durationTicks": { "min": 157, "max": 158 }, "hits": { "min": 159, "max": 160 }, "gaugeCost": 11, "powerBp": { "min": 101, "max": 102 }, "cooldownMs": { "min": 103, "max": 104 }, "breakValue": { "min": 105, "max": 106 } },
                "arts": { "effectsAtTick": 174, "durationTicks": { "min": 161, "max": 162 }, "hits": { "min": 163, "max": 164 }, "gaugeCost": 12, "powerBp": { "min": 107, "max": 108 }, "breakValue": { "min": 109, "max": 110 } },
                "trueArts": { "durationTicks": { "min": 165, "max": 166 }, "hits": { "min": 167, "max": 168 }, "gaugeCost": 13, "powerBp": { "min": 111, "max": 112 }, "breakValue": { "min": 113, "max": 114 } },
                "superArts": { "durationTicks": { "min": 175, "max": 176 }, "hits": { "min": 169, "max": 170 }, "gaugeCost": 14, "powerBp": { "min": 115, "max": 116 }, "breakValue": { "min": 149, "max": 150 } },
                "equipment": { "gaugeCost": 15, "cooldownMs": { "min": 117, "max": 118 }, "breakValue": { "min": 119, "max": 120 } } },
              "cutIn": { "artsMs": 900, "trueArtsMs": 1300, "superArtsMs": 2100, "pausesSolo": false, "pausesCoop": false, "coopOnlyCasterSeesFull": false },
              "gauge": { "max": 91, "maxAwakened": 171, "maxAscended": 311, "hp50ThresholdBp": 4008,
                "targetMilliPerSecond": { "newTeam": { "min": 121, "max": 122 }, "endOfStory": { "min": 123, "max": 124 }, "raidReady": { "min": 125, "max": 126 } } },
              "ether": { "gaugePerOrb": 9, "powerPerOrbBp": 66009, "maxOrbsPerAction": 8, "brokenTargetsDrop": false },
              "damage": { "attackScale": 710, "attackHalf": 3510, "defenseHalf": 5010, "minimumDamage": 2, "criticalBp": 12511, "superCriticalBp": 30012, "criticalIgnoresDefense": false,
                "criticalChanceMinBp": 213, "criticalChanceMaxBp": 9014, "criticalDamageUpAdds": false, "killerBucket": "damage_taken", "brokenBp": 13015, "contentBp": 12345,
                "criticalDamageUpOnSuper": false, "artsDamageUpOn": ["super_arts", "arts"] },
              "elements": { "advantageBp": 12016, "disadvantageBp": 8017, "neutralBp": 10018, "beats": [{ "attacker": "dark", "target": "water" }, { "attacker": "light", "target": "earth" }] },
              "auto": { "maxRulesPerUnit": 10, "newUnitSetting": "off", "newUnitSlots": { "skill": "boss_only", "arts": "on", "equipment": "off" }, "newUnitArts": "super_arts", "conditions": ["wave_number"], "soloSpeeds": [16], "coopSpeeds": [17] },
              "difficulty": { "points": [{ "level": 131, "unitAtk": 132, "unitHp": 133, "partyDamagePerSecond": 134, "gauge": "raid_ready" }],
                "targets": [{ "kind": "elite", "perWave": 135, "seconds": 136, "hitMinBp": 137, "hitMaxBp": 138, "bigBp": 139 }],
                "limits": { "timeBp": 140, "shareBp": 141, "stunShareBp": 142, "workPerTick": 143, "autoWinBp": 144, "carefulWinBp": 145, "lowerWinBp": 148 } }
            }
            """;

        private const string Bosses = """
            { "brokenMs": 9100, "orbsToCast": 6, "orbMs": 4100, "bigAttackWarningMs": 1700, "castCancelledBy": ["freeze"] }
            """;

        private const string StatusRows = """
            {
              "rules": { "stuns": ["faint", "freeze"], "bossSameStunResistBp": 3019, "bossSameStunResistMs": 19000 },
              "effects": [
                { "id": "poison", "durationMs": 1000, "unitsCanResist": false, "maxHealthPerSecondBp": 21, "casterAttackPerSecondBp": 22, "bossCasterAttackPerSecondBp": 23 },
                { "id": "burn", "durationMs": 2000, "unitsCanResist": false, "maxHealthPerSecondBp": 24, "casterAttackPerSecondBp": 25, "bossCasterAttackPerSecondBp": 26 },
                { "id": "paralysis", "durationMs": 3100, "unitsCanResist": false, "blocks": ["act"] },
                { "id": "freeze", "durationMs": 4000, "unitsCanResist": false, "blocks": ["act"] },
                { "id": "faint", "durationMs": 5000, "unitsCanResist": false, "blocks": ["act"] },
                { "id": "seal", "durationMs": 6000, "unitsCanResist": false, "blocks": ["skill"] },
                { "id": "curse", "durationMs": 7000, "unitsCanResist": false, "blocks": ["equipment"] },
                { "id": "blind", "durationMs": 8000, "unitsCanResist": false, "missBp": 27, "healingReceivedBp": 28 },
                { "id": "disease", "durationMs": 8500, "unitsCanResist": false, "missBp": 29, "healingReceivedBp": 30 },
                { "id": "bleed", "durationMs": null, "unitsCanResist": false, "damageTakenByLevelBp": [31, 32] }
              ]
            }
            """;

        private static StatusSpec Status(StatusKind kind, int ticks) => new StatusSpec { Kind = kind, DurationTicks = ticks };

        private static BattleConfig Expected => new BattleConfig
        {
            Movement = new MovementRules
            {
                FieldWidthMilli = 21_001,
                FieldDepthMilli = 5_002,
                RangedHoldMinMilli = 7_003,
                RangedHoldMaxMilli = 11_004,
                LineAreaDepthMilli = 1_105,
                PushRecoverTicks = 36,
                MeleeReachMilli = 1_606,
            },
            Damage = new DamageRules
            {
                AttackScale = 710,
                AttackHalf = 3_510,
                DefenseHalf = 5_010,
                MinimumDamage = 2,
                CriticalBp = 12_511,
                SuperCriticalBp = 30_012,
                CriticalChanceMinBp = 213,
                CriticalChanceMaxBp = 9_014,
                CriticalDamageUpOnSuper = false,
                ArtsDamageUpSlots = new[] { ActionSlot.SuperArts, ActionSlot.Arts },
                KillerBucket = DamageBucket.DamageTaken,
                BrokenBp = 13_015,
                ElementAdvantageBp = 12_016,
                ElementDisadvantageBp = 8_017,
                ElementNeutralBp = 10_018,
                ElementBeats = new[] { new ElementPair(Element.Dark, Element.Water), new ElementPair(Element.Light, Element.Earth) },
            },
            Gauge = new GaugeRules
            {
                MaxMilli = 91_000,
                MaxAwakenedMilli = 171_000,
                MaxAscendedMilli = 311_000,
                Hp50ThresholdBp = 4_008,
                OrbMilli = 9_000,
                PowerPerOrbBp = 66_009,
                MaxOrbsPerAction = 8,
            },
            Break = new BreakRules { BrokenTicks = 273, OrbsToCast = 6, OrbTicks = 123, WarningTicks = 51, CastCancelledBy = new[] { StatusKind.Freeze } },
            Status = new StatusRules
            {
                Effects = new[]
                {
                    Status(StatusKind.Poison, 30) with { MaxHealthPerSecondBp = 21, CasterAttackPerSecondBp = 22, BossCasterAttackPerSecondBp = 23 },
                    Status(StatusKind.Burn, 60) with { MaxHealthPerSecondBp = 24, CasterAttackPerSecondBp = 25, BossCasterAttackPerSecondBp = 26 },
                    Status(StatusKind.Paralysis, 93),
                    Status(StatusKind.Freeze, 120),
                    Status(StatusKind.Faint, 150),
                    Status(StatusKind.Seal, 180),
                    Status(StatusKind.Curse, 210),
                    Status(StatusKind.Blind, 240) with { MissBp = 27, HealingReceivedBp = 28 },
                    Status(StatusKind.Disease, 255) with { MissBp = 29, HealingReceivedBp = 30 },
                    Status(StatusKind.Bleed, SimInfo.Forever) with { DamageTakenByLevelBp = new[] { 31, 32 } },
                },
                BossResists = new[] { StatusKind.Faint, StatusKind.Freeze },
                BossSameStunResistBp = 3_019,
                BossSameStunResistTicks = 570,
                HealByDamageMaxBp = 178,
            },
            Auto = new AutoRules { MaxRulesPerUnit = 10, NewUnitMode = AutoMode.Off, NewUnitArts = AutoArts.SuperArts },
            Flow = new FlowRules { TimeLimitTicks = 15_000, ContinueHealBp = 8_001, ItemSpeedUpMaxBp = 177 },
        };

        private static ConfigFiles Odd(Action<JObject>? combat = null, Action<JObject>? status = null) => ConfigKit.Full
            .With("combat", Made(new JObject { ["rules"] = JObject.Parse(Combat) }, combat))
            .With("bosses", Made(new JObject { ["rules"] = JObject.Parse(Bosses), ["bosses"] = ConfigLoader.Parse(ConfigKit.Full, "bosses")["bosses"] }, null))
            .With("status", Made(JObject.Parse(StatusRows), status));

        private static string Made(JObject root, Action<JObject>? change)
        {
            change?.Invoke(root);
            return root.ToString();
        }

        [Fact]
        public void EveryRuleLandsInItsPlace()
        {
            long[] numbers = new[] { Combat, Bosses, StatusRows }.SelectMany(text => JObject.Parse(text).Descendants().OfType<JValue>())
                .Where(value => value.Type == JTokenType.Integer).Select(value => (long)value).ToArray();
            Assert.Equal(numbers.Length, numbers.Distinct().Count());
            Assert.Equal(ConfigKit.Text(Expected), ConfigKit.Text(ConfigKit.Rules(Odd())));
        }

        public static IEnumerable<object[]> Switches => SwitchPaths.Select(path => new object[] { path });

        private static readonly string[] SwitchPaths =
        {
            "battle.skillsReadyAtWaveStart", "battle.continueFailsBonusGoals", "movement.depthMatters", "movement.floatIgnoresGroundAreas", "actions.skillCancelsBasic",
            "ether.brokenTargetsDrop", "damage.criticalIgnoresDefense", "damage.criticalDamageUpAdds", "damage.criticalDamageUpOnSuper", "cutIn.pausesSolo", "cutIn.pausesCoop", "cutIn.coopOnlyCasterSeesFull",
        };

        [Theory]
        [MemberData(nameof(Switches))]
        public void EverySwitchLandsInItsPlace(string path)
        {
            BattleConfig all = Expected;
            BattleConfig expected = path switch
            {
                "battle.skillsReadyAtWaveStart" => all with { Flow = all.Flow with { SkillsReadyAtWaveStart = true } },
                "battle.continueFailsBonusGoals" => all with { Flow = all.Flow with { ContinueFailsBonusGoals = true } },
                "movement.depthMatters" => all with { Movement = all.Movement with { DepthMatters = true } },
                "movement.floatIgnoresGroundAreas" => all with { Movement = all.Movement with { FloatIgnoresGroundAreas = true } },
                "actions.skillCancelsBasic" => all with { Flow = all.Flow with { SkillCancelsBasic = true } },
                "ether.brokenTargetsDrop" => all with { Gauge = all.Gauge with { BrokenTargetsDrop = true } },
                "damage.criticalIgnoresDefense" => all with { Damage = all.Damage with { CriticalIgnoresDefense = true } },
                "damage.criticalDamageUpAdds" => all with { Damage = all.Damage with { CriticalDamageUpAdds = true } },
                "damage.criticalDamageUpOnSuper" => all with { Damage = all.Damage with { CriticalDamageUpOnSuper = true } },
                _ => all, // the cut-in belongs to the display
            };
            Assert.Equal(ConfigKit.Text(expected), ConfigKit.Text(ConfigKit.Rules(Odd(combat: root => root.SelectToken("rules." + path)!.Replace(true)))));
        }

        /// <summary>A new switch in the config must join the list above.</summary>
        [Fact]
        public void NoSwitchIsForgotten()
        {
            JObject rules = JObject.Parse(Combat);
            Assert.Equal(
                SwitchPaths.OrderBy(path => path),
                rules.Descendants().OfType<JValue>().Where(value => value.Type == JTokenType.Boolean).Select(value => value.Path).OrderBy(path => path));
            // And the odd rules have every key of the shipped ones.
            Assert.Equal(Keys(ConfigLoader.Parse(ConfigKit.Shipped, "combat")["rules"]!), Keys(rules));
            Assert.Equal(Keys(ConfigLoader.Parse(ConfigKit.Shipped, "bosses")["rules"]!), Keys(JObject.Parse(Bosses)));
            Assert.Equal(Keys(ConfigLoader.Parse(ConfigKit.Shipped, "status")["rules"]!), Keys(JObject.Parse(StatusRows)["rules"]!));
        }

        private static IEnumerable<string> Keys(JToken root) =>
            ((JContainer)root).Descendants().OfType<JProperty>().Select(key => System.Text.RegularExpressions.Regex.Replace(key.Path, @"\[\d+\]|^rules\.", "")).Distinct().OrderBy(path => path);

        [Fact]
        public void EveryStatusKeepsItsOwnResistance()
        {
            for (int kind = 0; kind < StatusState.Kinds; kind++)
            {
                BattleConfig all = Expected;
                all.Status.Effects[kind] = all.Status.Effects[kind] with { UnitsCanResist = true };
                Assert.Equal(ConfigKit.Text(all), ConfigKit.Text(ConfigKit.Rules(Odd(status: root => root["effects"]![kind]!["unitsCanResist"] = true))));
            }
        }

        [Fact]
        public void EachCancellerAlone()
        {
            foreach ((string word, bool broken, StatusKind[] statuses) in new[]
            {
                ("broken", true, Array.Empty<StatusKind>()), ("paralysis", false, new[] { StatusKind.Paralysis }), ("freeze", false, new[] { StatusKind.Freeze }),
                ("faint", false, new[] { StatusKind.Faint }),
            })
            {
                BattleConfig expected = Expected with { Break = Expected.Break with { BrokenCancelsCast = broken, CastCancelledBy = statuses } };
                ConfigFiles files = ConfigKit.Changed(Odd(), "bosses", root => root["rules"]!["castCancelledBy"] = new JArray(word));
                Assert.Equal(ConfigKit.Text(expected), ConfigKit.Text(ConfigKit.Rules(files)));
            }
        }

        // ---- Who fights

        /// <summary>One player's unit, all of it, with another number in every field.</summary>
        [Fact]
        public void AUnitOfAPlayerLandsInItsPlace()
        {
            var auto = new AutoSetup
            {
                Modes = new[] { AutoMode.Off, AutoMode.On },
                Arts = AutoArts.SuperArts,
                Rules = new[] { new AutoRule { Condition = AutoCondition.WaveIs, Value = 3, Action = ActionSlot.Equip2 } },
            };
            var given = new PlayerUnit
            {
                UnitId = "u_hero",
                MaxHealth = 9_001,
                Attack = 5_002,
                Defense = 703,
                Equipment = new[] { "eq_knife", null, "eq_potion" },
                PlayerSlot = 2,
                UnitSlot = 1,
                StartX = 4_004,
                StartY = 1_505,
                Auto = auto,
            };
            UnitSetup unit = SetupFromConfig.Make(ConfigLoader.Load(Odd()), "s_one", new[] { given }).Players[0];
            var expected = new UnitSetup
            {
                Unit = new UnitConfig
                {
                    Id = 1,
                    Element = Element.Fire,
                    Race = Race.Demon,
                    Tier = UnitTier.Ascended,
                    MaxHealth = 9_001,
                    Attack = 5_002,
                    Defense = 703,
                    BaseStats = new[] { new StatValue(StatKind.CriticalRate, 506), new StatValue(StatKind.BlindResist, 3_100), new StatValue(StatKind.CurseResist, 3_200) },
                    Movement = new MovementSpec { Style = MovementStyle.Dash, SpeedMilli = 300 },
                    // Looked at one by one below and in ConfigToSimTests.
                    Actions = unit.Unit.Actions,
                    Passives = unit.Unit.Passives,
                },
                PlayerSlot = 2,
                UnitSlot = 1,
                StartX = 4_004,
                StartY = 1_505,
                ContentBp = 12_345,
                // Two of them are his own, the items are as on a new unit.
                Auto = auto with { Modes = new[] { AutoMode.Off, AutoMode.On, AutoMode.Off, AutoMode.Off, AutoMode.Off } },
            };
            Assert.Equal(ConfigKit.Text(expected), ConfigKit.Text(unit));
            Assert.Equal(
                new[]
                {
                    (ActionSlot.Basic, 2, 0, 20, 0), (ActionSlot.Skill, 3, 11_000, 31, 360), (ActionSlot.Arts, 1, 12_000, 40, 0), (ActionSlot.TrueArts, 5, 13_000, 50, 0),
                    (ActionSlot.SuperArts, 4, 14_000, 60, 0), (ActionSlot.Equip1, 12, 15_000, 9, 600), (ActionSlot.Equip3, 13, 15_000, 11, 900),
                },
                unit.Unit.Actions.Select(action => (action.Slot, action.Id, action.GaugeCostMilli, action.DurationTicks, action.CooldownTicks)));
        }

        [Fact]
        public void ABossLandsInItsPlace()
        {
            UnitSetup boss = SetupFromConfig.Make(ConfigLoader.Load(Odd()), "s_one", ConfigKit.Party).Waves[1].Enemies[0];
            var expected = new UnitSetup
            {
                Unit = new UnitConfig
                {
                    Id = 1,
                    Element = Element.Dark,
                    Race = Race.Demon,
                    IsBoss = true,
                    MaxHealth = 900_000,
                    Attack = 4_000,
                    Defense = 800,
                    BaseStats = new[] { new StatValue(StatKind.PoisonResist, 2_500) },
                    Movement = new MovementSpec { Style = MovementStyle.Melee, SpeedMilli = 100, HalfWidthMilli = 750 },
                    Break = new BreakSpec { BarMax = 9_100, OrbTicks = 120, DamageOnlyFrom = DamageType.Magic },
                    Actions = boss.Unit.Actions,
                },
                StartX = 17_000,
                StartY = 2_501,
                ContentBp = 12_345,
            };
            Assert.Equal(ConfigKit.Text(expected), ConfigKit.Text(boss));
        }

        public static TheoryData<string, Func<PlayerUnit[], PlayerUnit[]>> WrongParties => new()
        {
            { "no health", party => new[] { party[0] with { MaxHealth = 0 }, party[1] } },
            { "no health", party => new[] { party[0], party[1] with { MaxHealth = -5 } } },
            { "same slots", party => new[] { party[0], party[1] with { UnitSlot = party[0].UnitSlot } } },
            { "auto settings", party => new[] { party[0] with { Auto = new AutoSetup { Rules = null! } }, party[1] } },
            { "auto settings", party => new[] { party[0] with { Auto = null! }, party[1] } },
            { "auto settings", party => new[] { party[0] with { Auto = new AutoSetup { Modes = null! } }, party[1] } },
        };

        [Theory]
        [MemberData(nameof(WrongParties))]
        public void AWrongPartyIsRefused(string reason, Func<PlayerUnit[], PlayerUnit[]> wrong)
        {
            GameConfig config = ConfigLoader.Load(ConfigKit.Full);
            Assert.Contains(reason, Assert.Throws<ConfigToSimException>(() => SetupFromConfig.Make(config, "s_one", wrong(ConfigKit.Party))).Message);
            // The same unit slot for two players is right.
            SetupFromConfig.Make(config, "s_one", new[] { ConfigKit.Party[0], ConfigKit.Party[1] with { PlayerSlot = 1, UnitSlot = 0 } });
        }

        // ---- The sample

        /// <summary>
        /// EveryValueArrives can only change what stands in the sample. So the sample has every key that a record knows, and a new key
        /// that is not in it goes red here.
        /// </summary>
        [Fact]
        public void TheSampleHasEveryKey()
        {
            var known = new HashSet<string>();
            var filled = new HashSet<string>();
            void Look(string file, string key, Type type)
            {
                JToken token = ConfigLoader.Parse(ConfigKit.Full, file)[key]!;
                Know(type, known);
                foreach (JToken row in token is JArray rows ? rows.ToArray() : new[] { token }) Fill(type, row, filled);
            }

            Look("combat", "rules", typeof(CombatRules));
            Look("bosses", "rules", typeof(BossRules));
            Look("bosses", "bosses", typeof(Boss));
            Look("status", "rules", typeof(Config.StatusRules));
            Look("status", "effects", typeof(StatusEffect));
            Look("effects", "effects", typeof(Effect));
            Look("skills", "skills", typeof(Skill));
            Look("equipment", "equipment", typeof(Equipment));
            Look("units", "units", typeof(Unit));
            Look("enemies", "enemies", typeof(Enemy));
            Look("stages", "stages", typeof(Stage));
            Assert.True(known.Count > 100);
            // Tables with one row have an id that no file holds.
            Assert.Equal(new[] { "BossRules.id", "CombatRules.id", "StatusRules.id" }, known.Except(filled).OrderBy(name => name));
        }

        private static void Know(Type type, HashSet<string> known)
        {
            foreach (PropertyInfo property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
                if (known.Add(Key(type, property)) && Inner(property) is { } inner) Know(inner, known);
        }

        private static void Fill(Type type, JToken row, HashSet<string> filled)
        {
            foreach (PropertyInfo property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                JToken? value = row[Camel(property)];
                if (value == null || value.Type == JTokenType.Null || (value is JArray empty && empty.Count == 0)) continue;
                filled.Add(Key(type, property));
                if (Inner(property) is not { } inner) continue;
                foreach (JToken one in value is JArray list ? list.ToArray() : new[] { value }) Fill(inner, one, filled);
            }
        }

        /// <summary>The record inside a property or inside its list. Null for plain values.</summary>
        private static Type? Inner(PropertyInfo property)
        {
            Type type = property.PropertyType;
            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IReadOnlyList<>)) type = type.GetGenericArguments()[0];
            return type.IsClass && type != typeof(string) ? type : null;
        }

        private static string Camel(PropertyInfo property) => char.ToLowerInvariant(property.Name[0]) + property.Name[1..];

        private static string Key(Type type, PropertyInfo property) => type.Name + "." + Camel(property);
    }
}
