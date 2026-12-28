using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Config;
using Game.Sim.FromConfig;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Game.Sim.Tests
{
    /// <summary>
    /// What Game.Sim.FromConfig makes of a config that never changes, SampleConfig.json: made on 28 December 2026, with every key of the fight in it. The live one would be of no use
    /// here: each new number in it would look like a changed rule (T-199).
    /// </summary>
    internal static class SampleStarts
    {
        private static readonly string Text = File.ReadAllText(Path.Combine(ConfigKit.Root(), "sim/Game.Sim.Tests/Core/SampleConfig.json")).Replace("\r\n", "\n");
        private static readonly JObject Sample = JObject.Parse(Text);

        /// <summary>Stands for the file: another file makes other starts, and says nothing about the code.</summary>
        public static ulong Given
        {
            get
            {
                var hash = new StateHasher();
                foreach (char letter in Text) hash.Add(letter);
                return hash.Value;
            }
        }

        /// <summary>New ones go to the end: SimVersionTests knows them by their place.</summary>
        public static IReadOnlyList<(string Name, ulong Start)> All()
        {
            GameConfig config = Load(_ => { });
            // From before several keys and kinds of effects were there. Such a config is still read, for its open fights.
            GameConfig old = Load(files =>
            {
                JToken rules = files["combat"]!["rules"]!;
                Remove(rules["battle"]!, "passivesBeforeAwakening");
                Remove(rules["damage"]!, "criticalDamageUpOnSuper", "artsDamageUpOn");
                Remove(rules["auto"]!, "newUnitSlots", "newUnitArts");
                foreach (JToken row in files["effects"]!["effects"]!.Where(row => (string?)row["kind"] is "equipment_speed_up" or "heal_by_damage").ToArray()) row.Remove();
            });
            // The same with "odd" in it: numbers that differ from each other and leave a rest when they are divided, and rows that ask for what no row above has. What stands above keeps its starts (T-201).
            GameConfig odd = Load(files => ((JObject)files).Merge(Sample["odd"]!));
            BattleSetup raid = SetupFromConfig.Make(config, "s_raid", Party("words"));
            PlayerUnit[] defenders = Party("rules");
            PlayerUnit[] withModes = defenders.Select(unit => unit with { Auto = unit.Auto with { Modes = ArenaSetup.WithModes(config, unit.Auto.Modes) } }).ToArray();
            return new[]
            {
                Stage("a stage", config, "s_one", "party"),
                Stage("a stage with a share of the content", config, "s_hard", "party"),
                Stage("items with their worth, places and settings of the config", config, "s_one", "worn"),
                Stage("auto rules", config, "s_one", "rules"),
                Stage("a unit with moments, revives and taunts", config, "s_one", "words"),
                Stage("a unit whose effects ask something", config, "s_one", "asks"),
                Stage("a unit whose effects grow", config, "s_one", "grows"),
                Stage("a unit with a state", config, "s_one", "state"),
                Stage("four tiers", config, "s_one", "grown"),
                Stage("a config from before", old, "s_one", "party"),
                Stage("four tiers in a config from before", old, "s_one", "grown"),
                ("the Weekly Raid", Of(RulesFromConfig.Make(config), raid)),
                ("the Weekly Raid with a rule", Of(RulesFromConfig.Make(config), RaidSetup.With(raid, new[] { RaidSetup.RuleOf(config, "hard") }))),
                ("the Arena", Arena(withModes)),
                ("the Arena from before T-070", Arena(defenders)),
                Stage("odd numbers, and walkers who hardly move", odd, "s_one", "party"),
                Stage("abilities that only revive, and some that nearly do", odd, "s_one", "revives"),
                ("the Arena with odd numbers", Arena(Party("three"), odd)),
                ("the Arena from before T-070 with three items and dear Arts", Arena(Party("three").Select(unit => unit with { Auto = unit.Auto with { Modes = Array.Empty<AutoMode>() } }).ToArray(), odd)),
            };

            ulong Arena(PlayerUnit[] against, GameConfig? of = null)
            {
                (BattleConfig rules, BattleSetup setup) = ArenaSetup.Make(of ?? config, Party("worn"), against, 6_100, 8_300);
                return Of(rules, setup);
            }
        }

        private static (string, ulong) Stage(string name, GameConfig config, string stage, string party) => (name, Of(RulesFromConfig.Make(config), SetupFromConfig.Make(config, stage, Party(party))));

        private static ulong Of(BattleConfig rules, BattleSetup setup) => BattleFingerprint.Of(rules, setup, 1);

        private static PlayerUnit[] Party(string name) => Sample["parties"]![name]!.ToObject<PlayerUnit[]>(JsonSerializer.Create(new JsonSerializerSettings { MissingMemberHandling = MissingMemberHandling.Error }))!;

        private static GameConfig Load(Action<JToken> change)
        {
            JToken files = Sample["config"]!.DeepClone();
            change(files);
            return ConfigLoader.Load(new ConfigFiles(files.Children<JProperty>().Select(file => new KeyValuePair<string, string>(file.Name, file.Value.ToString()))));
        }

        /// <summary>A key that is not there any more would leave the start as it is, and nobody would know.</summary>
        private static void Remove(JToken from, params string[] keys)
        {
            foreach (string key in keys)
                if (!((JObject)from).Remove(key)) throw new InvalidOperationException($"SampleConfig.json has no {key}");
        }
    }
}
