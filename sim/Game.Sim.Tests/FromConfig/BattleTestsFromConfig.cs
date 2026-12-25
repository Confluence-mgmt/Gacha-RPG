using System;
using System.Collections.Generic;
using System.Linq;
using Game.Config;
using Game.Sim.FromConfig;
using Newtonsoft.Json.Linq;
using Xunit;
using static Game.Sim.Tests.FightKit;

namespace Game.Sim.Tests
{
    public partial class BattleTests
    {
        /// <summary>The shipped rules with some values that no spec has, so a copied number would show.</summary>
        private static BattleConfig Odd(string file, Action<JToken> change) => ConfigKit.Rules(ConfigKit.Changed(ConfigKit.Shipped, file, root => change(root["rules"]!)));

        [Fact]
        public void GaugeFromConfig()
        {
            GaugeRules gauge = Odd("combat", rules =>
            {
                rules["gauge"] = new JObject(((JObject)rules["gauge"]!).Properties()) { ["max"] = 90, ["maxAwakened"] = 170, ["maxAscended"] = 310, ["hp50ThresholdBp"] = 4_000 };
                rules["ether"] = new JObject { ["gaugePerOrb"] = 7, ["powerPerOrbBp"] = 1_234, ["maxOrbsPerAction"] = 3, ["brokenTargetsDrop"] = true };
            }).Gauge;
            Assert.Equal(
                new GaugeRules
                {
                    MaxMilli = 90_000,
                    MaxAwakenedMilli = 170_000,
                    MaxAscendedMilli = 310_000,
                    Hp50ThresholdBp = 4_000,
                    OrbMilli = 7_000,
                    PowerPerOrbBp = 1_234,
                    MaxOrbsPerAction = 3,
                    BrokenTargetsDrop = true,
                },
                gauge);

            // Two effects of one unit in one category stay two: they have ids of their own, also with the same numbers in them.
            EffectConfig[] generators = ConfigKit.Setup(ConfigKit.Full).Players[0].Unit.Passives.Where(effect => effect.Kind == EffectKind.GaugePerSecond).ToArray();
            Assert.Equal(new[] { (1_500L, GaugeCategory.NoAilment), (1_500L, GaugeCategory.NoAilment) }, generators.Select(effect => (effect.Amount, effect.GaugeCategory)));
            Assert.Equal(2, generators.Select(effect => effect.Id).Distinct().Count());
            Assert.DoesNotContain(generators, effect => effect.Id == 0);
            Battle battle = Battle.Create(ConfigKit.Rules(ConfigKit.Full), ConfigKit.Setup(ConfigKit.Full), 1);
            Assert.Equal(2, battle.State.Units[0].Gauge.Generators.Count);
            Assert.Equal(1_500, battle.State.Units[0].Gauge.PerSecondMilli); // and only one of them pays
        }

        [Fact]
        public void BreakFromConfig()
        {
            BreakRules all = ConfigKit.Rules(ConfigKit.Shipped).Break;
            Assert.True(all.BrokenCancelsCast);
            Assert.Equal(new[] { StatusKind.Paralysis, StatusKind.Freeze, StatusKind.Faint }, all.CastCancelledBy);
            BreakRules odd = Odd("bosses", rules =>
            {
                rules["brokenMs"] = 9_000;
                rules["orbsToCast"] = 3;
                rules["orbMs"] = 1_500;
                rules["bigAttackWarningMs"] = 700;
                rules["castCancelledBy"] = new JArray("faint");
            }).Break;
            Assert.Equal((270, 3, 45, 21, false), (odd.BrokenTicks, odd.OrbsToCast, odd.OrbTicks, odd.WarningTicks, odd.BrokenCancelsCast));
            Assert.Equal(new[] { StatusKind.Faint }, odd.CastCancelledBy);

            // Each of the four stops the big attack of a boss that is warning.
            foreach (string canceller in new[] { "broken", "paralysis", "freeze", "faint" })
                foreach (bool listed in new[] { true, false })
                {
                    BattleConfig config = Odd("bosses", rules =>
                        rules["castCancelledBy"] = listed ? new JArray(canceller) : new JArray(new[] { "broken", "paralysis", "freeze", "faint" }.Where(word => word != canceller)));
                    Battle battle = Start(Kit.Setup(new[] { Quiet() }, Kit.Boss with { Actions = new[] { Kit.Action(ActionSlot.BossAttack) } }), config: config);
                    battle.Play((5 * 5 * SimInfo.TicksPerSecond) + 1);
                    Assert.Equal(5, battle.State.Units[1].Break.Orbs);
                    EffectConfig stop = canceller == "broken"
                        ? new EffectConfig { Kind = EffectKind.BreakDamage, Amount = 1_000 }
                        : Ailment(1, Enum.Parse<StatusKind>(canceller, ignoreCase: true), 100_000);
                    Give(battle, stop, 1, 0);
                    List<BattleEvent> events = battle.Play(battle.State.Tick + 2);
                    Assert.Equal(listed ? 0 : 5, battle.State.Units[1].Break.Orbs);
                    Assert.Equal(listed, events.Any(e => e.Type == BattleEventType.BossOrbsEmptied));
                }
        }

        [Fact]
        public void AutoFromConfig()
        {
            foreach ((string word, AutoMode mode) in new[] { ("on", AutoMode.On), ("boss_only", AutoMode.BossOnly), ("off", AutoMode.Off) })
            {
                AutoRules auto = Odd("combat", rules => rules["auto"]!["newUnitSetting"] = word).Auto;
                Assert.Equal((mode, 5), (auto.NewUnitMode, auto.MaxRulesPerUnit));
                Battle battle = Start(config: Kit.Config with { Auto = auto }, setup: Kit.Setup(new[] { Kit.Unit }, Kit.Boss));
                Assert.Equal(mode, battle.State.Units[0].Auto[AutoSlot.Skill]);
            }

            Assert.Equal(2, Odd("combat", rules => rules["auto"]!["maxRulesPerUnit"] = 2).Auto.MaxRulesPerUnit);

            // By name for every setting and every condition there is.
            foreach (AutoSetting setting in Enum.GetValues<AutoSetting>()) Assert.Equal(setting.ToString(), FromConfig.AutoFromConfig.ModeOf(setting).ToString());
            Assert.Equal(
                Enum.GetValues<AutoCondition>().OrderBy(condition => condition),
                Enum.GetValues<Config.AutoCondition>().Select(FromConfig.AutoFromConfig.ConditionOf).OrderBy(condition => condition));
            Assert.Equal(AutoCondition.WaveIs, FromConfig.AutoFromConfig.ConditionOf(Config.AutoCondition.WaveNumber));
            Assert.Equal(AutoCondition.EnemiesAtLeast, FromConfig.AutoFromConfig.ConditionOf(Config.AutoCondition.EnemyCount));
            Assert.Equal(AutoCondition.BossOrbsAtLeast, FromConfig.AutoFromConfig.ConditionOf(Config.AutoCondition.OrbsAtLeast));
        }

        [Fact]
        public void StatusFromConfig()
        {
            StatusRules rules = ConfigKit.Rules(ConfigKit.Changed(ConfigKit.Shipped, "status", root =>
            {
                JToken poison = root["effects"]!.Single(effect => (string)effect["id"]! == "poison");
                poison["durationMs"] = 8_500;
                poison["unitsCanResist"] = false;
                poison["maxHealthPerSecondBp"] = 123;
                poison["bossCasterAttackPerSecondBp"] = 456;
                root["effects"]!.Single(effect => (string)effect["id"]! == "burn")["casterAttackPerSecondBp"] = 789;
                root["effects"]!.Single(effect => (string)effect["id"]! == "blind")["missBp"] = 1_011;
                root["effects"]!.Single(effect => (string)effect["id"]! == "disease")["healingReceivedBp"] = 1_213;
                root["effects"]!.Single(effect => (string)effect["id"]! == "bleed")["damageTakenByLevelBp"] = new JArray(14, 15);
            })).Status;
            Assert.Equal(StatusState.Kinds, rules.Effects.Length);
            Assert.Equal(
                (255, false, 123, 0, 456),
                (rules.Of(StatusKind.Poison).DurationTicks, rules.Of(StatusKind.Poison).UnitsCanResist, rules.Of(StatusKind.Poison).MaxHealthPerSecondBp,
                    rules.Of(StatusKind.Poison).CasterAttackPerSecondBp, rules.Of(StatusKind.Poison).BossCasterAttackPerSecondBp));
            Assert.Equal((789, 1_011, 1_213), (rules.Of(StatusKind.Burn).CasterAttackPerSecondBp, rules.Of(StatusKind.Blind).MissBp, rules.Of(StatusKind.Disease).HealingReceivedBp));
            Assert.Equal(new[] { 14, 15 }, rules.Of(StatusKind.Bleed).DamageTakenByLevelBp);
            // Null in the file: until it is cleansed.
            Assert.Equal(SimInfo.Forever, rules.Of(StatusKind.Bleed).DurationTicks);
        }
    }
}
