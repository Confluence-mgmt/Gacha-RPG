using System;
using System.IO;
using System.Linq;
using Game.Config;
using Game.Sim.FromConfig;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Game.Sim.Tests
{
    /// <summary>The shipped rules, and on top of them made-up content that uses every key once.</summary>
    internal static class ConfigKit
    {
        public static readonly ConfigFiles Shipped = ConfigFiles.FromFolder(Path.Combine(Root(), "config"));

        /// <summary>
        /// The config with the kits of u01, u02, u04 and u05 as they were before T-134 (KitsBefore.json, the same as in the tests of the config). For tests that compare a kit
        /// with numbers of an earlier day: they are about the sim, so they must not move whenever a hero is balanced.
        /// </summary>
        public static readonly ConfigFiles Before = WithOldKits(Shipped);

        private static ConfigFiles WithOldKits(ConfigFiles files)
        {
            JObject old = JObject.Parse(File.ReadAllText(Path.Combine(Root(), "shared", "Game.Config.Tests", "KitsBefore.json")));
            string[] ids = old["units"]!.Select(row => (string)row["id"]!).ToArray();
            foreach (string file in new[] { "units", "skills", "effects" })
                files = Changed(files, file, root =>
                {
                    var rows = (JArray)root[file]!;
                    JToken[] others = rows.Where(row => !ids.Any(id => (string?)row["id"] == id || ((string)row["id"]!).StartsWith(id + "_", StringComparison.Ordinal))).ToArray();
                    rows.ReplaceAll(old[file]!.Concat(others));
                });
            return files;
        }

        public static readonly ConfigFiles Full = Shipped
            .With("effects", """
                { "effects": [
                  { "id": "arts_up", "kind": "arts_damage_up", "stacks": true, "amountBp": 900, "durationMs": 9000 },
                  { "id": "atk_down", "kind": "atk_down", "stacks": false, "amountBp": 1100, "durationMs": 5000 },
                  { "id": "atk_up", "kind": "atk_up", "stacks": false, "amountBp": 1000, "onlyElement": "fire", "onlyRace": "demon" },
                  { "id": "barrier", "kind": "barrier", "stacks": false, "durationMs": 10000, "amountBp": 1500 },
                  { "id": "bleed", "kind": "status", "stacks": false, "status": "bleed", "level": 2 },
                  { "id": "burn", "kind": "status", "stacks": false, "status": "burn", "durationMs": 7000 },
                  { "id": "cleanse", "kind": "cleanse", "stacks": false },
                  { "id": "cover", "kind": "cover", "stacks": false, "durationMs": 4000 },
                  { "id": "crit_dmg", "kind": "critical_damage_up", "stacks": false, "amountBp": 1300 },
                  { "id": "crit_res", "kind": "critical_resistance_up", "stacks": false, "amountBp": 1400 },
                  { "id": "crit_up", "kind": "critical_up", "stacks": false, "amountBp": 1200 },
                  { "id": "def_down", "kind": "def_down", "stacks": false, "amountBp": 1600, "durationMs": 5000 },
                  { "id": "def_up", "kind": "def_up", "stacks": false, "amountBp": 1700 },
                  { "id": "dmg_up", "kind": "damage_up", "stacks": false, "amountBp": 1800 },
                  { "id": "fire_up", "kind": "element_damage_up", "stacks": false, "amountBp": 1900, "element": "fire" },
                  { "id": "gauge_a", "kind": "gauge_per_second", "stacks": false, "gaugeMilliPerSecond": 1500, "category": "no_ailment" },
                  { "id": "gauge_b", "kind": "gauge_per_second", "stacks": false, "gaugeMilliPerSecond": 1500, "category": "no_ailment" },
                  { "id": "gift", "kind": "gauge_gift", "stacks": false, "gauge": 25 },
                  { "id": "god_killer", "kind": "killer", "stacks": false, "amountBp": 2000, "race": "god" },
                  { "id": "heal", "kind": "heal", "stacks": false, "amountBp": 2100 },
                  { "id": "ignore", "kind": "ignore_def", "stacks": false, "amountBp": 2200 },
                  { "id": "magic_up", "kind": "magic_damage_up", "stacks": false, "amountBp": 2300 },
                  { "id": "mitigate", "kind": "mitigation", "stacks": false, "amountBp": 2400 },
                  { "id": "mitigate_dark", "kind": "mitigation", "stacks": false, "amountBp": 2500, "element": "dark" },
                  { "id": "phys_up", "kind": "physical_damage_up", "stacks": false, "amountBp": 2600 },
                  { "id": "res_down", "kind": "resistance_down", "stacks": false, "amountBp": 2700, "element": "water", "durationMs": 5000 },
                  { "id": "res_up", "kind": "resistance_up", "stacks": false, "amountBp": 2800, "element": "light" },
                  { "id": "seal_res", "kind": "status_resistance_up", "stacks": false, "amountBp": 2900, "status": "seal" },
                  { "id": "super_crit", "kind": "super_critical", "stacks": false },
                  { "id": "taken_up", "kind": "damage_taken_up", "stacks": false, "amountBp": 3000, "durationMs": 5000 },
                  { "id": "x_team", "kind": "damage_up", "stacks": false, "amountBp": 1006 },
                  { "id": "v_light", "kind": "stance", "stacks": false, "durationMs": 180000 },
                  { "id": "v_lift", "kind": "stance_up", "stacks": false },
                  { "id": "w_bar", "kind": "break_bar_cut", "stacks": false, "amountBp": 2002, "raidAmountBp": 1003 },
                  { "id": "w_break", "kind": "break_damage", "stacks": false, "breakValue": 801 },
                  { "id": "w_break_taken", "kind": "break_damage_taken_up", "stacks": false, "amountBp": 1001, "durationMs": 7000 },
                  { "id": "w_break_up", "kind": "break_damage_up", "stacks": false, "amountBp": 1501 },
                  { "id": "w_cut", "kind": "cooldown_cut", "stacks": false, "cooldownMs": 2000 },
                  { "id": "w_fast", "kind": "equipment_speed_up", "stacks": false, "amountBp": 3501 },
                  { "id": "w_fast_heal", "kind": "equipment_speed_up", "stacks": false, "amountBp": 2003, "durationMs": 20000, "equipmentType": "heal" },
                  { "id": "w_heal_up", "kind": "healing_up", "stacks": false, "amountBp": 2001 },
                  { "id": "w_items", "kind": "equipment_ready", "stacks": false },
                  { "id": "w_magic_up", "kind": "resistance_up", "stacks": false, "amountBp": 1004, "damageType": "magic" },
                  { "id": "w_phys_down", "kind": "resistance_down", "stacks": false, "amountBp": 1002, "damageType": "physical", "durationMs": 10000 },
                  { "id": "w_regen", "kind": "heal", "stacks": false, "amountBp": 200, "durationMs": 20000 },
                  { "id": "w_revive", "kind": "revive", "stacks": false, "amountBp": 3100 },
                  { "id": "w_spend", "kind": "spend_health", "stacks": false, "amountBp": 2501 },
                  { "id": "w_taunt", "kind": "taunt", "stacks": false, "durationMs": 5000 },
                  { "id": "y_back", "kind": "heal_by_damage", "stacks": false, "amountBp": 101 },
                  { "id": "y_drain", "kind": "spend_health", "stacks": false, "amountBp": 203, "durationMs": 25000 },
                  { "id": "y_grows", "kind": "atk_up", "stacks": false, "amountBp": 6001, "mostAtHealthBp": 3001 },
                  { "id": "y_layers", "kind": "resistance_down", "stacks": true, "maxStacks": 2, "amountBp": 1501, "damageType": "physical", "durationMs": 30000 },
                  { "id": "y_sure", "kind": "critical_up", "stacks": false, "amountBp": 10001, "thisAction": true }
                ] }
                """)
            .With("skills", """
                { "skills": [
                  { "id": "h_basic", "kind": "basic", "element": "fire", "damageType": "magic", "powerBp": 10000, "durationTicks": 20, "hits": [{ "atTick": 8, "shareBp": 10000 }], "art": { "id": "h_basic_art", "placeholder": true } },
                  { "id": "h_skill", "kind": "skill", "element": "fire", "damageType": "physical", "powerBp": 200001, "breakValue": 901, "cooldownMs": 12000, "durationTicks": 31, "reachMilli": 3300,
                    "area": { "type": "box", "widthMilli": 4000, "depthMilli": 2000, "ground": true },
                    "hits": [{ "atTick": 10, "shareBp": 3333 }, { "atTick": 14, "shareBp": 3333 }, { "atTick": 20, "shareBp": 3334 }],
                    "effects": [{ "effect": "burn", "chanceBp": 5000, "target": "hit" }, { "effect": "atk_down", "chanceBp": 10000, "target": "hit" },
                                { "effect": "arts_up", "chanceBp": 10000, "target": "self" }, { "effect": "taken_up", "chanceBp": 10000, "target": "enemies" }] },
                  { "id": "h_arts", "kind": "arts", "element": "fire", "damageType": "physical", "powerBp": 2000000, "breakValue": 2000, "durationTicks": 40,
                    "area": { "type": "line" }, "hits": [{ "atTick": 12, "shareBp": 10000 }], "effects": [{ "effect": "def_down", "chanceBp": 10000, "target": "hit" }] },
                  { "id": "h_true", "kind": "true_arts", "element": "fire", "damageType": "physical", "powerBp": 5000000, "breakValue": 3000, "durationTicks": 50,
                    "area": { "type": "all" }, "hits": [{ "atTick": 30, "shareBp": 10000 }], "effects": [{ "effect": "res_down", "chanceBp": 10000, "target": "hit" }] },
                  { "id": "h_super", "kind": "super_arts", "element": "fire", "damageType": "physical", "powerBp": 15000000, "breakValue": 3000, "durationTicks": 60,
                    "area": { "type": "all" }, "hits": [{ "atTick": 45, "shareBp": 10000 }], "effects": [{ "effect": "gift", "chanceBp": 10000, "target": "allies" }] },
                  { "id": "p_one", "kind": "passive", "effects": [
                    { "effect": "atk_up", "chanceBp": 10000, "target": "allies" }, { "effect": "gauge_a", "chanceBp": 10000, "target": "allies" },
                    { "effect": "gauge_b", "chanceBp": 10000, "target": "self" }, { "effect": "crit_dmg", "chanceBp": 10000, "target": "self" },
                    { "effect": "crit_res", "chanceBp": 10000, "target": "self" }, { "effect": "crit_up", "chanceBp": 10000, "target": "self" }] },
                  { "id": "p_two", "kind": "passive", "effects": [
                    { "effect": "def_up", "chanceBp": 10000, "target": "self" }, { "effect": "dmg_up", "chanceBp": 10000, "target": "self" },
                    { "effect": "fire_up", "chanceBp": 10000, "target": "self" }, { "effect": "god_killer", "chanceBp": 10000, "target": "self" },
                    { "effect": "ignore", "chanceBp": 10000, "target": "self" }, { "effect": "magic_up", "chanceBp": 10000, "target": "self" },
                    { "effect": "mitigate", "chanceBp": 10000, "target": "self" }, { "effect": "mitigate_dark", "chanceBp": 10000, "target": "self" },
                    { "effect": "phys_up", "chanceBp": 10000, "target": "self" }, { "effect": "res_up", "chanceBp": 10000, "target": "self" },
                    { "effect": "seal_res", "chanceBp": 10000, "target": "self" }, { "effect": "super_crit", "chanceBp": 10000, "target": "self" }] },
                  { "id": "q_potion", "kind": "equipment", "cooldownMs": 30000, "durationTicks": 11, "effects": [
                    { "effect": "heal", "chanceBp": 10000, "target": "ally" }, { "effect": "cleanse", "chanceBp": 10000, "target": "ally" },
                    { "effect": "cover", "chanceBp": 10000, "target": "ally" }, { "effect": "barrier", "chanceBp": 10000, "target": "allies" }] },
                  { "id": "q_knife", "kind": "equipment", "cooldownMs": 20000, "breakValue": 700, "durationTicks": 9, "effects": [{ "effect": "bleed", "chanceBp": 6000, "target": "hit" }] },
                  { "id": "n_basic", "kind": "enemy", "element": "neutral", "damageType": "physical", "powerBp": 9000, "healthShareBp": 800, "durationTicks": 25, "hits": [{ "atTick": 9, "shareBp": 10000 }] },
                  { "id": "n_one", "kind": "enemy", "element": "dark", "damageType": "magic", "powerBp": 30000, "cooldownMs": 9000, "durationTicks": 30, "hits": [{ "atTick": 9, "shareBp": 10000 }] },
                  { "id": "n_two", "kind": "enemy", "element": "dark", "damageType": "magic", "powerBp": 40000, "cooldownMs": 15000, "durationTicks": 30, "hits": [{ "atTick": 9, "shareBp": 10000 }] },
                  { "id": "n_big", "kind": "enemy", "element": "dark", "damageType": "magic", "powerBp": 90000, "durationTicks": 45, "area": { "type": "all" },
                    "hits": [{ "atTick": 20, "shareBp": 5000 }, { "atTick": 30, "shareBp": 5000 }], "effects": [{ "effect": "burn", "chanceBp": 10000, "target": "hit" }] },
                  { "id": "w_arts", "kind": "arts", "durationTicks": 10, "effects": [
                    { "effect": "w_revive", "chanceBp": 10000, "target": "other_allies" }, { "effect": "w_cut", "chanceBp": 10000, "target": "other_allies" },
                    { "effect": "w_regen", "chanceBp": 10000, "target": "allies" }, { "effect": "w_fast_heal", "chanceBp": 10000, "target": "allies" },
                    { "effect": "w_items", "chanceBp": 10000, "target": "self" }] },
                  { "id": "w_skill", "kind": "skill", "element": "fire", "damageType": "physical", "powerBp": 1000, "cooldownMs": 12000, "durationTicks": 10,
                    "area": { "type": "all" }, "hits": [{ "atTick": 5, "shareBp": 10000 }], "effects": [
                    { "effect": "w_phys_down", "chanceBp": 10000, "target": "hit" }, { "effect": "w_break_taken", "chanceBp": 10000, "target": "hit" },
                    { "effect": "w_break", "chanceBp": 10000, "target": "hit" }, { "effect": "w_spend", "chanceBp": 10000, "target": "self" },
                    { "effect": "w_taunt", "chanceBp": 10000, "target": "self" }] },
                  { "id": "w_passive", "kind": "passive", "effects": [
                    { "effect": "w_bar", "chanceBp": 10000, "target": "enemies" }, { "effect": "w_break_up", "chanceBp": 10000, "target": "self" },
                    { "effect": "w_heal_up", "chanceBp": 10000, "target": "self" }, { "effect": "w_magic_up", "chanceBp": 10000, "target": "allies" },
                    { "effect": "w_fast", "chanceBp": 10000, "target": "self" }] },
                  { "id": "w_moment", "kind": "passive", "when": "was_hit", "oncePerFight": true, "effects": [{ "effect": "gift", "chanceBp": 10000, "target": "self" }] },
                  { "id": "x_skill", "kind": "skill", "element": "earth", "damageType": "physical", "powerBp": 1000, "cooldownMs": 12000, "durationTicks": 10,
                    "area": { "type": "all" }, "hits": [{ "atTick": 5, "shareBp": 10000 }], "effects": [
                    { "effect": "gift", "chanceBp": 10000, "target": "self", "onlyIf": { "is": "enemy_broken" } }, { "effect": "bleed", "chanceBp": 10000, "target": "hit", "onlyIf": { "is": "critical" } },
                    { "effect": "barrier", "chanceBp": 10000, "target": "allies", "onlyIf": { "is": "first_use" } }] },
                  { "id": "x_passive", "kind": "passive", "effects": [
                    { "effect": "x_team", "chanceBp": 10000, "target": "allies", "onlyIf": { "is": "enemy_health_under", "healthBp": 5001 } },
                    { "effect": "x_team", "chanceBp": 10000, "target": "self", "onlyIf": { "is": "enemy_has_status", "status": "bleed", "level": 2 } },
                    { "effect": "w_magic_up", "chanceBp": 10000, "target": "allies", "onlyIf": { "is": "own_health_at_least", "healthBp": 8001 } }] },
                  { "id": "y_skill", "kind": "skill", "element": "earth", "damageType": "physical", "powerBp": 1000, "cooldownMs": 12000, "durationTicks": 10,
                    "area": { "type": "all" }, "hits": [{ "atTick": 5, "shareBp": 10000 }], "effects": [
                    { "effect": "y_drain", "chanceBp": 10000, "target": "self" }, { "effect": "y_layers", "chanceBp": 10000, "target": "hit" },
                    { "effect": "y_sure", "chanceBp": 10000, "target": "self", "onlyIf": { "is": "enemy_health_under", "healthBp": 9001 } }] },
                  { "id": "y_passive", "kind": "passive", "effects": [
                    { "effect": "y_grows", "chanceBp": 10000, "target": "self" },
                    { "effect": "y_back", "chanceBp": 10000, "target": "self", "onlyIf": { "is": "enemy_has_status", "status": "bleed", "level": 2 } }] },
                  { "id": "v_arts", "kind": "arts", "element": "fire", "damageType": "physical", "powerBp": 2000000, "durationTicks": 10, "area": { "type": "all" }, "hits": [{ "atTick": 5, "shareBp": 10000 }],
                    "effects": [{ "effect": "v_lift", "chanceBp": 10000, "target": "self" }, { "effect": "barrier", "chanceBp": 10000, "target": "allies", "stage": 2 }] },
                  { "id": "v_light", "kind": "true_arts", "durationTicks": 10, "inStance": "v_blow", "effects": [{ "effect": "v_light", "chanceBp": 10000, "target": "self" }] },
                  { "id": "v_blow", "kind": "true_arts", "element": "fire", "damageType": "physical", "powerBp": 6000000, "durationTicks": 12, "area": { "type": "all" }, "hits": [{ "atTick": 6, "shareBp": 10000 }] },
                  { "id": "v_passive", "kind": "passive", "effects": [{ "effect": "dmg_up", "chanceBp": 10000, "target": "self", "stage": 1 }, { "effect": "phys_up", "chanceBp": 10000, "target": "self", "stage": 2 }] }
                ] }
                """)
            .With("equipment", """
                { "equipment": [
                  { "id": "eq_knife", "stars": 5, "type": "physical", "stats": { "hp": 0, "atk": 10, "def": 0 }, "skill": "q_knife" },
                  { "id": "eq_potion", "stars": 4, "type": "heal", "stats": { "hp": 1, "atk": 0, "def": 0 }, "skill": "q_potion", "smallerOf": "eq_knife", "ownPower": "of an old event", "unearnable": "of an old event" }] }
                """)
            .With("units", """
                { "units": [
                  { "id": "u_hero", "stars": 5, "tier": "ascended", "element": "fire", "race": "demon", "damageType": "physical", "role": "attacker", "movement": "dash", "starter": true, "fragment": "ma_hero",
                    "stats90": { "hp": 1, "atk": 1, "def": 1 }, "basic": "h_basic", "skill": "h_skill", "arts": "h_arts", "trueArts": "h_true", "superArts": "h_super",
                    "passives": ["p_one", "p_two"], "gauge": "no_ailment", "criticalChanceBp": 506, "resist": [{ "status": "blind", "bp": 3100 }, { "status": "curse", "bp": 3200 }],
                    "slots": [{ "type": "magic", "start": 5, "max": 5, "startAwakened": 5, "maxAwakened": 5 }] },
                  { "id": "u_plain", "stars": 4, "farmed": true, "unearnable": "left the banners", "standardFrom": "2027-09-13T04:00:00Z", "tier": "star4", "element": "water", "race": "spirit", "damageType": "magic", "role": "healer", "movement": "ranged",
                    "stats90": { "hp": 1, "atk": 1, "def": 1 }, "skill": "h_skill", "arts": "h_arts", "passives": [], "slots": [] },
                  { "id": "u_words", "stars": 5, "tier": "star5", "element": "earth", "race": "beast", "damageType": "physical", "role": "breaker", "movement": "melee",
                    "stats90": { "hp": 1, "atk": 1, "def": 1 }, "skill": "w_skill", "arts": "w_arts", "passives": ["w_passive", "w_moment"], "slots": [] },
                  { "id": "u_x_asks", "stars": 5, "tier": "star5", "element": "earth", "race": "beast", "damageType": "physical", "role": "breaker", "movement": "melee",
                    "stats90": { "hp": 1, "atk": 1, "def": 1 }, "skill": "x_skill", "arts": "h_arts", "passives": ["x_passive"], "slots": [] },
                  { "id": "u_y_grows", "stars": 5, "tier": "star5", "element": "earth", "race": "beast", "damageType": "physical", "role": "attacker", "movement": "melee",
                    "stats90": { "hp": 1, "atk": 1, "def": 1 }, "skill": "y_skill", "arts": "h_arts", "passives": ["y_passive"], "slots": [] },
                  { "id": "u_state", "stars": 5, "tier": "awakened", "element": "fire", "race": "human", "damageType": "physical", "role": "attacker", "movement": "dash",
                    "stats90": { "hp": 1, "atk": 1, "def": 1 }, "skill": "h_skill", "arts": "v_arts", "trueArts": "v_light", "superArts": "h_super", "passives": ["v_passive"], "slots": [] }] }
                """)
            .With("enemies", """
                { "enemies": [
                  { "id": "e_dragon", "kind": "giant_boss_pro", "level": 80, "element": "dark", "race": "demon", "movement": "melee", "halfWidthMilli": 750, "stats": { "hp": 900000, "atk": 4000, "def": 800 }, "skills": ["n_basic", "n_one", "n_two"],
                    "resist": [{ "status": "poison", "bp": 2500 }] },
                  { "id": "e_rat", "element": "neutral", "race": "beast", "movement": "float", "halfWidthMilli": 250, "stats": { "hp": 30000, "atk": 500, "def": 100 }, "skills": ["n_basic"] },
                  { "id": "e_hydra", "kind": "weekly_raid", "element": "dark", "race": "demon", "movement": "melee", "stats": { "hp": 900000, "atk": 4000, "def": 800 }, "skills": ["n_basic"] }] }
                """)
            .With("stages", """
                { "stages": [
                  { "id": "s_one", "energy": 1, "level": 80, "unitXp": 9, "drops": ["dr_one"], "luckTable": "dr_one", "mainItem": "eq_knife", "daily": { "element": "fire" },
                    "story": { "chapter": 1, "number": 2, "hardOf": "s_easy", "after": ["s_easy"], "first": [{ "kind": "currency", "id": "gold", "count": 6 }], "goals": [{ "id": "standing", "count": "falls", "most": 3, "gets": [{ "kind": "currency", "id": "gold", "count": 4 }] }] }, "waves": [
                    { "enemies": [{ "enemy": "e_rat", "xMilli": 15000, "depthMilli": 2000 }, { "enemy": "e_rat", "xMilli": 16000, "depthMilli": 1000 }] },
                    { "enemies": [{ "boss": "b_dragon", "xMilli": 17000, "depthMilli": 2501 }] }] },
                  { "id": "s_hard", "energy": 1, "contentBp": 15000, "waves": [{ "enemies": [{ "boss": "b_dragon", "xMilli": 17000, "depthMilli": 2500 }] }] },
                  { "id": "s_raid", "energy": 1, "waves": [{ "enemies": [{ "boss": "b_hydra", "xMilli": 17000, "depthMilli": 2500 }] }] }] }
                """)
            .With("bosses", new JObject(ConfigLoader.Parse(Shipped, "bosses"))
            {
                ["bosses"] = JArray.Parse("""
                    [{ "id": "b_dragon", "enemy": "e_dragon", "breakBar": 9100, "bigAttack": "n_big", "orbMs": 4000, "pushMilli": 2500, "damageOnlyWhileBroken": false, "damageOnlyFrom": "magic" },
                     { "id": "b_hydra", "enemy": "e_hydra", "breakBar": 9200, "bigAttack": "n_big" }]
                    """),
            }.ToString());

        public static PlayerUnit[] Party => new[]
        {
            new PlayerUnit
            {
                UnitId = "u_hero", MaxHealth = 9_000, Attack = 5_000, Defense = 700, Equipment = new[] { null, "eq_potion", "eq_knife" }, UnitSlot = 0, StartX = 4_000, StartY = 1_500,
            },
            new PlayerUnit { UnitId = "u_plain", MaxHealth = 8_000, Attack = 3_000, Defense = 900, UnitSlot = 1, StartX = 2_000, StartY = 2_500 },
        };

        /// <summary>One with everything that came with T-128, and a friend. They do only what they are told.</summary>
        public static PlayerUnit[] Words => new[] { "u_words", "u_plain" }.Select((id, i) => new PlayerUnit
        {
            UnitId = id,
            MaxHealth = 9_000 - (i * 1_000),
            Attack = 3_000,
            Defense = 900,
            UnitSlot = i,
            StartX = 4_000 - (i * 1_000),
            StartY = 1_500,
            Auto = new AutoSetup { Modes = AutoBench.AllOff },
        }).ToArray();

        /// <summary>One whose effects ask something (T-129), and a friend.</summary>
        public static PlayerUnit[] Asks => new[] { Words[0] with { UnitId = "u_x_asks" }, Words[1] };
        /// <summary>One with all that came with T-133, and a friend.</summary>
        public static PlayerUnit[] Grows => new[] { Words[0] with { UnitId = "u_y_grows" }, Words[1] };
        /// <summary>One who brings himself into a state (T-131), alone.</summary>
        public static PlayerUnit[] State => new[] { Words[0] with { UnitId = "u_state" } };

        /// <summary>The same with a rule for every condition there is.</summary>
        public static PlayerUnit[] PartyWithRules => Party.Select((unit, i) => unit with
        {
            Auto = new AutoSetup
            {
                Rules = Enum.GetValues<AutoCondition>().Where(condition => (int)condition / 5 == i)
                    .Select(condition => new AutoRule { Condition = condition, Value = 1, Action = ActionSlot.Skill }).ToArray(),
            },
        }).ToArray();

        /// <summary>Four of the same who start where the config says, each grown further than the one before.</summary>
        public static PlayerUnit[] Copies => new[] { Config.Tier.Star4, Config.Tier.Star5, Config.Tier.Awakened, Config.Tier.Ascended }
            .Select((tier, i) => new PlayerUnit { UnitId = "u_hero", MaxHealth = 9_000, Attack = 5_000, Defense = 700, UnitSlot = i, Tier = tier }).ToArray();

        public static BattleSetup Setup(ConfigFiles files, string stage = "s_one") => SetupFromConfig.Make(ConfigLoader.Load(files), stage, Party);

        public static BattleConfig Rules(ConfigFiles files) => RulesFromConfig.Make(ConfigLoader.Load(files));

        public static ConfigFiles Changed(ConfigFiles files, string file, Action<JObject> change)
        {
            JObject root = ConfigLoader.Parse(files, file);
            change(root);
            return files.With(file, root.ToString());
        }

        /// <summary>Everything in it as text, so that two of them can be compared.</summary>
        public static string Text(object anything) => JsonConvert.SerializeObject(anything, Formatting.Indented);

        internal static string Root()
        {
            string folder = AppContext.BaseDirectory;
            while (!File.Exists(Path.Combine(folder, "Directory.Packages.props"))) folder = Path.GetDirectoryName(folder.TrimEnd('/'))!;
            return folder;
        }
    }
}
