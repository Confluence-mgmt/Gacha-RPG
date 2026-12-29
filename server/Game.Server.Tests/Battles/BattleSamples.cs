using Game.Config;
using Game.Contracts;
using Game.Server.Box;
using Game.Server.Growth;
using Game.Server.Tests.Box;
using Game.Sim;
using Game.Sim.FromConfig;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Battles;

/// <summary>A config with stages to fight in, a player with a team, and what a phone does.</summary>
internal static class BattleSamples
{
    public const int Energy = 7;

    /// <summary>What a new player gets, so more than one battle costs.</summary>
    public const int Purse = 100;

    public static (string File, string Text)[] Files { get; } = FilesWith(ratHealth: 400_000);

    public static (string Name, string Value) Content { get; } = TestConfig.With(Files);

    /// <summary>In which the same taps come to another end: the rats have more health.</summary>
    public static (string Name, string Value) Newer { get; } = TestConfig.With(FilesWith(ratHealth: 470_000));

    public static GameConfig Load((string Name, string Value) config) => ConfigLoader.Load(ConfigFiles.FromFolder(config.Value));

    /// <summary>
    /// A new unit does nothing by itself here. With the settings of the game its skill is "on" and always faster than a tap: the sim
    /// refuses nearly all taps then, and a changed list of taps comes to the very same battle. And without the spans of R92.
    /// </summary>
    public static string Combat => CombatWithoutAuto();

    private static string CombatWithoutAuto()
    {
        var combat = System.Text.Json.Nodes.JsonNode.Parse(TestConfig.Shipped.Text("combat")!)!;
        var auto = combat["rules"]!["auto"]!.AsObject();
        Assert.True(auto.ContainsKey("newUnitSlots"));
        auto["newUnitSlots"] = new System.Text.Json.Nodes.JsonObject { ["skill"] = "boss_only", ["arts"] = "boss_only", ["equipment"] = "boss_only" };
        // Who says nothing saved for True Arts until T-237. Fights that were written down before that are played again here (ArenaTests.OldFights), so it stays so in these samples.
        auto["newUnitArts"] = "true_arts";
        // The abilities below are made up: short, with one hit each, and the fights of these tests are counted on that. So the spans of ruling R92,
        // which are for the heroes of the game, do not stand here. ConfigValidatorTests.TimesOfAbilities holds them.
        var actions = combat["rules"]!["actions"]!.AsObject();
        Assert.True(actions.Remove("basic"));
        foreach (var kind in new[] { "skill", "arts", "trueArts", "superArts" })
            foreach (var span in new[] { "durationTicks", "hits" }) Assert.True(actions[kind]!.AsObject().Remove(span));
        return combat.ToJsonString(new() { WriteIndented = true });
    }

    public static (string File, string Text)[] FilesWith(int ratHealth) =>
    [
        ("combat", Combat),
        ("effects", """{ "effects": [{ "id": "ef_heal", "kind": "heal", "stacks": false, "amountBp": 2100 }] }"""),
        ("skills", """
            { "skills": [
              { "id": "k_basic", "kind": "basic", "element": "fire", "damageType": "physical", "powerBp": 10000, "durationTicks": 20, "area": { "type": "single" }, "hits": [{ "atTick": 8, "shareBp": 10000 }], "art": { "placeholder": true } },
              { "id": "k_skill", "kind": "skill", "element": "fire", "damageType": "physical", "powerBp": 200000, "breakValue": 900, "cooldownMs": 10000, "durationTicks": 30, "area": { "type": "single" }, "hits": [{ "atTick": 10, "shareBp": 10000 }], "art": { "placeholder": true } },
              { "id": "k_arts", "kind": "arts", "element": "fire", "damageType": "physical", "powerBp": 1500000, "breakValue": 2000, "durationTicks": 30, "area": { "type": "all" }, "hits": [{ "atTick": 10, "shareBp": 10000 }], "art": { "placeholder": true } },
              { "id": "k_true", "kind": "true_arts", "element": "fire", "damageType": "physical", "powerBp": 3000000, "breakValue": 3000, "durationTicks": 30, "area": { "type": "all" }, "hits": [{ "atTick": 10, "shareBp": 10000 }], "art": { "placeholder": true } },
              { "id": "k_super", "kind": "super_arts", "element": "fire", "damageType": "physical", "powerBp": 11000000, "breakValue": 3000, "durationTicks": 30, "area": { "type": "all" }, "hits": [{ "atTick": 10, "shareBp": 10000 }], "art": { "placeholder": true } },
              { "id": "k_item", "kind": "equipment", "cooldownMs": 30000, "durationTicks": 10, "effects": [{ "effect": "ef_heal", "chanceBp": 10000, "target": "ally" }], "art": { "placeholder": true } },
              { "id": "k_bite", "kind": "enemy", "element": "neutral", "damageType": "physical", "powerBp": 9000, "durationTicks": 25, "area": { "type": "single" }, "hits": [{ "atTick": 9, "shareBp": 10000 }], "art": { "placeholder": true } }
            ] }
            """),
        ("equipment", """
            { "equipment": [
              { "id": "eq_sword", "stars": 5, "type": "physical", "stats": { "hp": 0, "atk": 10, "def": 0 }, "skill": "k_item", "unearnable": "test" },
              { "id": "eq_shield", "stars": 5, "type": "heal", "stats": { "hp": 0, "atk": 10, "def": 0 }, "skill": "k_item", "unearnable": "test" }] }
            """),
        ("units", $$"""{ "units": [{{Unit("u_ace")}}, {{Unit("u_mate")}}, {{Unit("u_three")}}, {{Unit("u_four")}}, {{Unit("u_five")}}] }"""),
        ("enemies", $$"""
            { "enemies": [
              { "id": "e_rat", "element": "neutral", "race": "beast", "movement": "melee", "halfWidthMilli": 500, "stats": { "hp": {{ratHealth}}, "atk": 90, "def": 100 }, "skills": ["k_bite"] },
              { "id": "e_giant", "element": "neutral", "race": "beast", "movement": "melee", "halfWidthMilli": 500, "stats": { "hp": 90000000, "atk": 60000, "def": 100 }, "skills": ["k_bite"] }] }
            """),
        ("stages", $$"""
            { "stages": [
              { "id": "st_rats", "energy": {{Energy}}, "waves": [{ "enemies": [{ "enemy": "e_rat", "xMilli": 9000, "depthMilli": 2000 }, { "enemy": "e_rat", "xMilli": 11000, "depthMilli": 1000 }] }] },
              { "id": "st_more", "energy": 9, "waves": [{ "enemies": [{ "enemy": "e_rat", "xMilli": 9000, "depthMilli": 2000 }] }] },
              { "id": "st_giant", "energy": 11, "waves": [{ "enemies": [{ "enemy": "e_giant", "xMilli": 9000, "depthMilli": 2000 }] }] }] }
            """),
        ("shop", """{ "currencies": [{ "id": "crystals" }, { "id": "dupe_token" }], "shops": [] }"""),
        ("growth", """{ "materials": [{ "id": "ma_tooth", "unearnable": "test" }], "steps": [] }"""),
    ];

    private static string Unit(string id) => $$"""
        { "id": "{{id}}", "stars": 5, "tier": "awakened", "element": "fire", "race": "human", "damageType": "physical", "role": "attacker", "movement": "melee",
          "stats90": { "hp": 1, "atk": 1, "def": 1 }, "basic": "k_basic", "skill": "k_skill", "arts": "k_arts", "trueArts": "k_true", "superArts": "k_super", "passives": [], "unearnable": "test",
          "slots": [{ "type": "physical", "start": 5, "max": 5 }, { "type": "heal", "start": 3, "max": 5 }, { "type": "support", "start": 2, "max": 4 }] }
        """;

    /// <summary>With energy for some battles, u_ace that wears a shield in its second slot, and u_mate.</summary>
    public static async Task<Fighter> NewFighterAsync(this TestServer server)
    {
        var player = await server.NewPlayerAsync();
        await BoxSamples.ChangeAsync(server, player.Id, (box, change, request) => box.GiveAsync(change, request, "Test.New",
            [Gift.Goods("gold", Purse), Gift.Unit("u_ace", 4), Gift.Unit("u_mate", 6), Gift.Item("eq_shield"), Gift.Item("eq_sword")]));
        var units = await IdsAsync(server, player.Id, "units", "unit");
        var items = await IdsAsync(server, player.Id, "equipment", "item");
        await WearAsync(server, items["eq_shield"], units["u_ace"], 1);
        return new(server, player, units["u_ace"], units["u_mate"], items);
    }

    public static Task WearAsync(TestServer server, long item, long unit, int slot) => ExecuteAsync(server.Database,
        "UPDATE equipment SET worn_by = @unit, worn_slot = @slot WHERE id = @item", ("item", item), ("unit", unit), ("slot", (short)slot));

    public static async Task<Dictionary<string, long>> IdsAsync(TestServer server, Guid player, string table, string kind) =>
        (await ScalarAsync<string>(server.Database, $"SELECT string_agg({kind} || ' ' || id, ',') FROM {table} WHERE player_id = @me", ("me", player)))
            .Split(',').Select(one => one.Split(' ')).ToDictionary(one => one[0], one => long.Parse(one[1]));

    /// <summary>What a phone makes of the answer. Written out here and not taken from the server.</summary>
    public static (BattleConfig Rules, BattleSetup Setup) Begin((string Name, string Value) content, BattleInfo info)
    {
        var config = Load(content);
        return (RulesFromConfig.Make(config), SetupFromConfig.Make(config, info.Stage, [.. info.Units.Select(unit => new PlayerUnit
        {
            UnitId = unit.Unit, Tier = (Tier)unit.Tier, MaxHealth = unit.MaxHealth, Attack = unit.Attack, Defense = unit.Defense, Equipment = unit.Items,
            Worn = [.. unit.Worn.Select(item => item is null ? null : new ItemPower(item.StrengthBp, item.PowerBp, item.CooldownMs))],
            PlayerSlot = unit.PlayerSlot, UnitSlot = unit.UnitSlot,
            Auto = unit.Auto is not { } auto ? new() : new()
            {
                Modes = [.. auto.Modes.Select(mode => (AutoMode)mode)],
                Arts = (Sim.AutoArts?)auto.Arts,
                Rules = [.. auto.Rules.Select(rule => new AutoRule { Condition = (Sim.AutoCondition)rule.Condition, Value = rule.Value, Action = (ActionSlot)rule.Action })],
            },
        })]));
    }

    public static Battle Create((string Name, string Value) content, BattleInfo info)
    {
        var (rules, setup) = Begin(content, info);
        return Battle.Create(rules, setup, info.Seed);
    }

    /// <summary>Plays to the end. Both units use their skill as soon as they can, Arts now and then, and u_ace its shield, which heals.</summary>
    public static FinishBattleRequest Play(this BattleInfo info, (string Name, string Value)? content = null)
    {
        var battle = Create(content ?? Content, info);
        var taps = new List<BattleTap>();
        while (battle.State.Outcome == BattleOutcome.Running)
        {
            var tick = battle.State.Tick + 1;
            var now = new List<BattleTap>();
            if (tick % 40 == 5) now.Add(new() { Tick = tick, UnitSlot = 0, Action = (int)InputAction.Skill, Target = BattleInput.AnyTarget });
            if (tick % 50 == 7) now.Add(new() { Tick = tick, UnitSlot = 1, Action = (int)InputAction.Skill, Target = BattleInput.AnyTarget });
            if (tick % 90 == 7) now.Add(new() { Tick = tick, UnitSlot = 0, Action = (int)InputAction.Arts, Target = BattleInput.AnyTarget });
            if (tick % 300 == 95) now.Add(new() { Tick = tick, UnitSlot = 0, Action = (int)InputAction.Equip2, Target = BattleInput.AnyTarget });
            battle.Step([.. now.Where(tap => tap.UnitSlot < info.Units.Length).Select(tap => new BattleInput(tap.Tick, 0, tap.UnitSlot, (InputAction)tap.Action, tap.Target))]);
            taps.AddRange(now.Where(tap => tap.UnitSlot < info.Units.Length));
        }
        return new()
        {
            RequestId = Guid.NewGuid(),
            Token = info.Token,
            Taps = [.. taps],
            Won = battle.State.Outcome == BattleOutcome.Victory,
            Ticks = battle.State.Tick,
            EndHash = battle.StateHash(),
            AppVersion = "1.2.3-test",
        };
    }

    /// <summary>What a phone comes to with exactly these taps: how it ends, when, and with which state.</summary>
    public static (bool Won, int Ticks, ulong EndHash) Truth(this BattleInfo info, BattleTap[] taps)
    {
        var battle = Create(Content, info);
        while (battle.State.Outcome == BattleOutcome.Running)
            battle.Step([.. taps.Where(tap => tap.Tick == battle.State.Tick + 1).Select(tap => new BattleInput(tap.Tick, 0, tap.UnitSlot, (InputAction)tap.Action, tap.Target))]);
        return (battle.State.Outcome == BattleOutcome.Victory, battle.State.Tick, battle.StateHash());
    }

    /// <summary>The same from another phone, or as a new try.</summary>
    public static FinishBattleRequest Again(this FinishBattleRequest played) => new()
    {
        RequestId = Guid.NewGuid(),
        Token = played.Token,
        Taps = played.Taps,
        Won = played.Won,
        Ticks = played.Ticks,
        EndHash = played.EndHash,
        AppVersion = played.AppVersion,
    };

    /// <summary>As if the battle had begun that much earlier. Its start is fixed, so the guard has to look away.</summary>
    public static Task AgeAsync(TestServer server, Guid token, TimeSpan by) => ExecuteAsync(server.Database,
        """
        ALTER TABLE battles DISABLE TRIGGER guard_battle;
        UPDATE battles SET started_at = started_at - @by, seed_since = seed_since - @by, finish_by = finish_by - @by WHERE id = @token;
        ALTER TABLE battles ENABLE ALWAYS TRIGGER guard_battle;
        """, ("by", by), ("token", token));
}

/// <summary>A player with a team, and one phone.</summary>
internal sealed record Fighter(TestServer Server, TestPlayer Player, long Ace, long Mate, Dictionary<string, long> Items) : IDisposable
{
    private readonly TestClient _phone = Server.Connect(Player.Token);

    public IBattleService Battles => _phone.Service<IBattleService>();

    public Guid Id => Player.Id;

    public Fighter On(TestServer server) => new(server, Player, Ace, Mate, Items);

    public StartBattleRequest Start(string stage = "st_rats") => new()
    {
        RequestId = Guid.NewGuid(),
        Stage = stage,
        Units = [Ace, Mate],
        ConfigHash = BattleHash,
        SimVersion = Sim.SimInfo.Version,
    };

    public string BattleHash => ((Game.Server.Configs.ServerConfig)Server.Services.GetService(typeof(Game.Server.Configs.ServerConfig))!).LiveHash.ToString();

    /// <summary>As if the app had played since then: long enough for every sample battle.</summary>
    public static readonly TimeSpan Played = TimeSpan.FromMinutes(3);

    /// <summary>Begins, and lets the time pass that an app needs to play it.</summary>
    public Task<BattleInfo> StartAsync(string stage = "st_rats") => StartAsync(Start(stage));

    public async Task<BattleInfo> StartAsync(StartBattleRequest request)
    {
        var info = await Battles.StartBattle(request);
        await BattleSamples.AgeAsync(Server, info.Token, Played);
        return info;
    }

    public async Task<FinishBattleReply> FinishAsync(FinishBattleRequest request) => await Battles.FinishBattle(request);

    public async Task<int> GiveUpAsync(Guid token) => (await Battles.GiveUpBattle(new() { RequestId = Guid.NewGuid(), Token = token })).CostBack;

    public Task<long> GoldAsync() => HeldAsync("gold");

    public Task<long> HeldAsync(string item) => ScalarAsync<long>(Server.Database, "SELECT coalesce((SELECT amount FROM wallet WHERE player_id = @me AND item = @item), 0)", ("me", Id), ("item", item));

    public Task<string> EndAsync(Guid token) => ScalarAsync<string>(Server.Database, "SELECT coalesce(result, 'open') FROM battles WHERE id = @token", ("token", token));

    /// <summary>As if all that this player has ended had happened that much earlier.</summary>
    public Task LaterAsync(TimeSpan by) => ExecuteAsync(Server.Database,
        """
        ALTER TABLE battles DISABLE TRIGGER guard_battle;
        UPDATE battles SET started_at = started_at - @by, seed_since = seed_since - @by, finish_by = finish_by - @by, ended_at = ended_at - @by WHERE player_id = @me AND ended_at IS NOT NULL;
        ALTER TABLE battles ENABLE ALWAYS TRIGGER guard_battle;
        """, ("by", by), ("me", Id));

    public void Dispose() => _phone.Dispose();
}
