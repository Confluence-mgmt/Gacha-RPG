using Game.Config;
using Game.Server.Rooms;
using Game.Sim;
using Game.Sim.FromConfig;
using Newtonsoft.Json.Linq;

namespace Game.Server.Tests.Rooms;

/// <summary>The numbers of the spec, a second set in which every number is another one, and a raid to fight in.</summary>
internal static class RoomSamples
{
    public static RoomRules Spec { get; } = new()
    {
        Units = 4,
        CountdownMs = 3_000,
        HoldSeatMs = 60_000,
        IdleMs = 900_000,
        LeavesPerRoom = 2,
        AutoAfterMs = 3_000,
        MostLagMs = 1_000,
        InputsPerSecond = 5,
        InputsAtOnce = 10,
        Phrases = 18,
        PhraseEveryMs = 1_000,
        IdleWinsInFull = 3,
        IdleShareBp = 5_000,
    };

    public static RoomRules Odd { get; } = new()
    {
        Units = 4,
        CountdownMs = 2_000,
        HoldSeatMs = 41_000,
        IdleMs = 130_000,
        LeavesPerRoom = 3,
        AutoAfterMs = 4_000,
        MostLagMs = 700,
        InputsPerSecond = 3,
        InputsAtOnce = 7,
        Phrases = 5,
        PhraseEveryMs = 1_700,
        IdleWinsInFull = 2,
        IdleShareBp = 3_500,
    };

    private static readonly ConfigFiles Files = TestConfig.Shipped
        .With("effects", """{ "effects": [{ "id": "burn", "kind": "status", "stacks": false, "status": "burn", "durationMs": 7000 }] }""")
        .With("skills", """
            { "skills": [
              { "id": "h_basic", "kind": "basic", "element": "fire", "damageType": "magic", "powerBp": 10000, "durationTicks": 20, "hits": [{ "atTick": 8, "shareBp": 10000 }], "art": { "id": "a", "placeholder": true } },
              { "id": "h_skill", "kind": "skill", "element": "fire", "damageType": "physical", "powerBp": 200000, "breakValue": 900, "cooldownMs": 12000, "durationTicks": 31,
                "hits": [{ "atTick": 10, "shareBp": 5000 }, { "atTick": 20, "shareBp": 5000 }], "effects": [{ "effect": "burn", "chanceBp": 5000, "target": "hit" }] },
              { "id": "h_arts", "kind": "arts", "element": "fire", "damageType": "physical", "powerBp": 2000000, "breakValue": 2000, "durationTicks": 40, "hits": [{ "atTick": 12, "shareBp": 10000 }] },
              { "id": "n_basic", "kind": "enemy", "element": "neutral", "damageType": "physical", "powerBp": 9000, "durationTicks": 25, "hits": [{ "atTick": 9, "shareBp": 10000 }] },
              { "id": "n_big", "kind": "enemy", "element": "dark", "damageType": "magic", "powerBp": 90000, "durationTicks": 45, "area": { "type": "all" }, "hits": [{ "atTick": 20, "shareBp": 10000 }] }
            ] }
            """)
        .With("units", """
            { "units": [
              { "id": "u_dash", "stars": 5, "tier": "star5", "element": "fire", "race": "demon", "damageType": "physical", "role": "attacker", "movement": "dash", "stats90": { "hp": 1, "atk": 1, "def": 1 },
                "basic": "h_basic", "skill": "h_skill", "arts": "h_arts", "passives": [], "criticalChanceBp": 900, "slots": [] },
              { "id": "u_far", "stars": 4, "tier": "star4", "element": "water", "race": "spirit", "damageType": "magic", "role": "healer", "movement": "ranged", "stats90": { "hp": 1, "atk": 1, "def": 1 },
                "basic": "h_basic", "skill": "h_skill", "arts": "h_arts", "passives": [], "criticalChanceBp": 400, "slots": [] }] }
            """)
        .With("enemies", """
            { "enemies": [{ "id": "e_dragon", "element": "dark", "race": "demon", "movement": "melee", "stats": { "hp": 60000, "atk": 900, "def": 800 }, "skills": ["n_basic"] }] }
            """)
        .With("stages", """
            { "stages": [{ "id": "s_raid", "energy": 1, "waves": [{ "enemies": [{ "boss": "b_dragon", "xMilli": 17000, "depthMilli": 2500 }] }] }] }
            """)
        .With("bosses", new JObject(ConfigLoader.Parse(TestConfig.Shipped, "bosses"))
        {
            ["bosses"] = JArray.Parse("""[{ "id": "b_dragon", "enemy": "e_dragon", "breakBar": 9100, "bigAttack": "n_big", "orbMs": 4000 }]"""),
        }.ToString());

    public static readonly BattleConfig Rules = RulesFromConfig.Make(ConfigLoader.Load(Files));

    /// <summary>A new setup each time, made from the text of the config: as every phone makes its own.</summary>
    public static BattleSetup Setup(FightOrder order, AutoMode mode = AutoMode.Off, long health = 9_000) =>
        SetupFromConfig.Make(ConfigLoader.Load(Files), "s_raid", RaidParty.Arrange(order, Units(order, mode, health)));

    /// <summary>What T-052 will make of the units of the players. Here the id decides: each has other numbers.</summary>
    private static Dictionary<long, PlayerUnit> Units(FightOrder order, AutoMode mode, long health) =>
        order.Fighters.SelectMany(fighter => fighter.Units).ToDictionary(id => id, id => new PlayerUnit
        {
            UnitId = id % 2 == 0 ? "u_dash" : "u_far",
            MaxHealth = health + id,
            Attack = 3_000 + id,
            Defense = 700,
            StartX = 2_000,
            StartY = (int)(500 + id % 7 * 400),
            Auto = new AutoSetup { Modes = [.. Enumerable.Repeat(mode, AutoState.Slots)] },
        });

    /// <summary>As many players as wanted, each with as many units as 13.1 says. Seat 0 is the host.</summary>
    public static FightOrder Order(int players) => new(Guid.NewGuid(), "r_dragon", Guid.NewGuid(),
        [.. Enumerable.Range(0, players).Select(seat => new Fighter(seat, Guid.NewGuid(),
            [.. Enumerable.Range(0, Spec.UnitsOf(players, seat == 0)).Select(slot => (long)(100 * (seat + 1) + slot))]))]);
}
