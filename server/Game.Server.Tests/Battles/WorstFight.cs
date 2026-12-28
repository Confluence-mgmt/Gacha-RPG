using Game.Contracts;

namespace Game.Server.Tests.Battles;

/// <summary>
/// The dearest fight that we know, for measuring: four units with three items and three passives each, that use
/// skills and items by themselves as new units do, effects that stack and tick, five enemies a
/// wave and twenty in the last, and it lasts for most of the ten minutes. Stacking effects are on skills. On a basic attack that
/// hits everybody they pile up to thousands, and one replay took 35 seconds: README.md.
/// </summary>
internal static class WorstFight
{
    private const string Art = """ "art": { "placeholder": true } """;

    /// <summary>Arts wait for a boss, and there is none: with them the fight is over after two minutes, and it would measure something else (T-134 made them On for new units).</summary>
    private static string Combat => TestConfig.Shipped.Text("combat")!.Replace("\"skill\": \"on\", \"arts\": \"on\"", "\"skill\": \"on\", \"arts\": \"boss_only\"", StringComparison.Ordinal);

    public static (string Name, string Value) Content { get; } = TestConfig.With(
        ("combat", Combat),
        ("effects", """
            { "effects": [
              { "id": "w_arts", "kind": "arts_damage_up", "stacks": true, "amountBp": 90, "durationMs": 30000 },
              { "id": "w_burn", "kind": "status", "stacks": false, "status": "burn", "durationMs": 20000 },
              { "id": "w_bleed", "kind": "status", "stacks": false, "status": "bleed", "level": 2 },
              { "id": "w_def", "kind": "def_down", "stacks": false, "amountBp": 1600, "durationMs": 20000 },
              { "id": "w_taken", "kind": "damage_taken_up", "stacks": true, "amountBp": 30, "durationMs": 30000 },
              { "id": "w_atk", "kind": "atk_up", "stacks": true, "amountBp": 10, "durationMs": 30000 },
              { "id": "w_heal", "kind": "heal", "stacks": false, "amountBp": 2100 },
              { "id": "w_barrier", "kind": "barrier", "stacks": false, "durationMs": 10000, "amountBp": 1500 },
              { "id": "w_gauge", "kind": "gauge_per_second", "stacks": false, "gaugeMilliPerSecond": 1500, "category": "no_ailment" },
              { "id": "w_strong", "kind": "atk_up", "stacks": false, "amountBp": 10 },
              { "id": "w_sharp", "kind": "critical_up", "stacks": false, "amountBp": 10 }] }
            """),
        ("skills", $$"""
            { "skills": [
              { "id": "w_basic", "kind": "basic", "element": "fire", "damageType": "physical", "powerBp": 10000, "durationTicks": 20, "area": { "type": "all" }, "hits": [{ "atTick": 8, "shareBp": 10000 }], {{Art}} },
              { "id": "w_skill", "kind": "skill", "element": "fire", "damageType": "physical", "powerBp": 200000, "breakValue": 900, "cooldownMs": 10000, "durationTicks": 30, "area": { "type": "all" },
                "hits": [{ "atTick": 10, "shareBp": 3333 }, { "atTick": 14, "shareBp": 3333 }, { "atTick": 20, "shareBp": 3334 }],
                "effects": [{ "effect": "w_burn", "chanceBp": 10000, "target": "hit" }, { "effect": "w_def", "chanceBp": 10000, "target": "hit" }, { "effect": "w_arts", "chanceBp": 10000, "target": "allies" },
                            { "effect": "w_taken", "chanceBp": 10000, "target": "hit" }, { "effect": "w_atk", "chanceBp": 10000, "target": "allies" }], {{Art}} },
              { "id": "w_arts", "kind": "arts", "element": "fire", "damageType": "physical", "powerBp": 1500000, "breakValue": 2000, "durationTicks": 30, "area": { "type": "all" }, "hits": [{ "atTick": 10, "shareBp": 10000 }],
                "effects": [{ "effect": "w_bleed", "chanceBp": 10000, "target": "hit" }], {{Art}} },
              { "id": "w_true", "kind": "true_arts", "element": "fire", "damageType": "physical", "powerBp": 3000000, "breakValue": 3000, "durationTicks": 30, "area": { "type": "all" }, "hits": [{ "atTick": 10, "shareBp": 10000 }], {{Art}} },
              { "id": "w_super", "kind": "super_arts", "element": "fire", "damageType": "physical", "powerBp": 11000000, "breakValue": 3000, "durationTicks": 30, "area": { "type": "all" }, "hits": [{ "atTick": 10, "shareBp": 10000 }], {{Art}} },
              { "id": "w_passive", "kind": "passive", "effects": [{ "effect": "w_gauge", "chanceBp": 10000, "target": "allies" }], {{Art}} },
              { "id": "w_strong", "kind": "passive", "effects": [{ "effect": "w_strong", "chanceBp": 10000, "target": "allies" }], {{Art}} },
              { "id": "w_sharp", "kind": "passive", "effects": [{ "effect": "w_sharp", "chanceBp": 10000, "target": "allies" }], {{Art}} },
              { "id": "w_item", "kind": "equipment", "cooldownMs": 30000, "durationTicks": 10, "effects": [{ "effect": "w_heal", "chanceBp": 10000, "target": "allies" }, { "effect": "w_barrier", "chanceBp": 10000, "target": "allies" }], {{Art}} },
              { "id": "w_bite", "kind": "enemy", "element": "neutral", "damageType": "physical", "powerBp": 9000, "durationTicks": 25, "area": { "type": "all" }, "hits": [{ "atTick": 9, "shareBp": 5000 }, { "atTick": 14, "shareBp": 5000 }],
                "effects": [{ "effect": "w_burn", "chanceBp": 10000, "target": "hit" }], {{Art}} }] }
            """),
        ("equipment", """
            { "equipment": [{ "id": "w_eq", "stars": 5, "type": "heal", "stats": { "hp": 0, "atk": 10, "def": 0 }, "skill": "w_item", "unearnable": "test" }] }
            """),
        ("units", $$"""{ "units": [{{string.Join(", ", Enumerable.Range(1, 4).Select(Unit))}}] }"""),
        ("enemies", """
            { "enemies": [{ "id": "w_enemy", "element": "neutral", "race": "beast", "movement": "melee", "halfWidthMilli": 500, "stats": { "hp": 2800000, "atk": 90, "def": 100 }, "skills": ["w_bite"] }] }
            """),
        ("stages", $$"""{ "stages": [{ "id": "w_stage", "energy": 1, "waves": [{{Wave(5)}}, {{Wave(5)}}, {{Wave(20)}}] }] }"""),
        ("shop", """{ "currencies": [{ "id": "crystals" }, { "id": "dupe_token" }], "shops": [] }"""));

    public static BattleInfo Info { get; } = new()
    {
        Stage = "w_stage",
        Seed = 0x1357_9BDF_0246_8ACE,
        Units = [.. Enumerable.Range(0, 4).Select(i => new BattleUnit { Unit = $"w_unit{i + 1}", Tier = 3, MaxHealth = 900_000_000, Attack = 3_000 + i, Defense = 50, Items = ["w_eq", "w_eq", "w_eq"], UnitSlot = i })],
    };

    private static string Wave(int enemies) =>
        $$"""{ "enemies": [{{string.Join(", ", Enumerable.Range(0, enemies).Select(i => $$"""{ "enemy": "w_enemy", "xMilli": {{8_000 + (i * 500)}}, "depthMilli": {{1_000 + (i % 4 * 700)}} }"""))}}] }""";

    private static string Unit(int number) => $$"""
        { "id": "w_unit{{number}}", "stars": 5, "tier": "awakened", "element": "fire", "race": "human", "damageType": "physical", "role": "attacker", "movement": "melee",
          "stats90": { "hp": 1, "atk": 1, "def": 1 }, "basic": "w_basic", "skill": "w_skill", "arts": "w_arts", "trueArts": "w_true", "superArts": "w_super", "passives": ["w_passive", "w_strong", "w_sharp"], "unearnable": "test",
          "slots": [{ "type": "heal", "start": 5, "max": 5 }, { "type": "heal", "start": 3, "max": 5 }, { "type": "heal", "start": 2, "max": 4 }] }
        """;
}
