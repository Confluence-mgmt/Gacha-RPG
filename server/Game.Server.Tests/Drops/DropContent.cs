using System.Collections.Concurrent;
using Game.Config;
using Game.Contracts;
using Game.Server.Box;
using Game.Server.Configs;
using Game.Server.Data;
using Game.Server.Drops;
using Game.Server.Hosting;
using Game.Server.Tests.Box;
using MagicOnion;
using MessagePack;
using Microsoft.Extensions.DependencyInjection;
using Newtonsoft.Json.Linq;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Drops;

/// <summary>What a test can turn on its own server: the values that /config does not have yet, the dice, and the config of a fight.</summary>
public sealed class DropKnobs
{
    /// <summary>Null: what the server really does.</summary>
    public Func<GameConfig, DropTerms>? Terms { get; set; }

    /// <summary>From when on players may know a stage. One that is not here: always.</summary>
    public ConcurrentDictionary<string, DateTimeOffset?> OutFrom { get; } = new();

    /// <summary>Null: the real ones.</summary>
    public Func<int, int>? Dice { get; set; }

    /// <summary>Of fights that began before another config went live. Null: the live one.</summary>
    public GameConfig? FightConfig { get; set; }
}

internal sealed class KnobRelease(DropKnobs knobs) : IStageRelease
{
    public DateTimeOffset? OutFrom(GameConfig config, Stage stage) =>
        knobs.Terms is null ? new NoEventTimes().OutFrom(config, stage) : knobs.OutFrom.GetValueOrDefault(stage.Id, DateTimeOffset.MinValue);
}

internal sealed class DropKnobsFeature : IFeature
{
    public void AddServices(IServiceCollection services)
    {
        // A server that takes its first knobs before it starts: the check at the start reads them.
        services.AddSingleton(s => new DropKnobs { Terms = s.GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>()[DropContent.Test] is null ? null : DropContent.Terms });
        services.AddSingleton<IStageRelease, KnobRelease>();
        services.AddSingleton(s => new DropTermsOf(config => (s.GetRequiredService<DropKnobs>().Terms ?? DropTerms.From)(config)));
        services.AddSingleton(s => new DropDice(limit =>
            (s.GetRequiredService<DropKnobs>().Dice ?? System.Security.Cryptography.RandomNumberGenerator.GetInt32)(limit)));
    }
}

/// <summary>The end of a won fight, as a battle and a room will do it.</summary>
public interface ITestFightService : IService<ITestFightService>
{
    UnaryResult<WinReply> Win(WinRequest request);
}

[MessagePackObject]
public sealed class WinRequest : IChangeRequest
{
    [Key(0)] public Guid RequestId { get; set; }
    [Key(1)] public Guid Fight { get; set; }
    [Key(2)] public string Stage { get; set; } = "";

    /// <summary>The host first.</summary>
    [Key(3)] public Guid[] Players { get; set; } = [];
    [Key(4)] public int[][] Luck { get; set; } = [];
    [Key(5)] public bool FailsAtTheEnd { get; set; }

    /// <summary>Only rolls, catches a refusal and goes on.</summary>
    [Key(6)] public bool Catches { get; set; }

    /// <summary>Empty: the first of Players.</summary>
    [Key(7)] public Guid Payer { get; set; }

    /// <summary>The player whose reward is halved.</summary>
    [Key(8)] public Guid Halved { get; set; }
}

[MessagePackObject]
public sealed class WinReply
{
    [Key(0)] public Received Received { get; set; } = new();
    [Key(1)] public StageLoot Loot { get; set; } = new();
}

public sealed class TestFightService(ChangeHandler changes, StageLooter looter, GameConfig live, DropKnobs knobs)
    : PlayerServiceBase<ITestFightService>(changes), ITestFightService
{
    public async UnaryResult<WinReply> Win(WinRequest request) => await ChangeAsync("Test.Win", request, async change =>
    {
        var won = new WonFight(request.Fight, request.Stage, knobs.FightConfig ?? live, request.Payer == default ? request.Players[0] : request.Payer,
            [.. request.Players.Zip(request.Luck, (player, luck) => new WonSeat(player, luck, player == request.Halved))]);
        if (request.Catches)
        {
            try
            {
                await looter.RollAsync(change, won);
            }
            catch (RefusedException)
            {
                // As if nothing had been refused.
            }
            return new WinReply();
        }
        var (received, loot) = await looter.GiveAsync(change, request, "Test.Win", won);
        if (request.FailsAtTheEnd) throw RefusedException.NotFound();
        return new WinReply { Received = received, Loot = loot };
    });
}

/// <summary>Stages with numbers that are neither those of the spec nor equal to each other.</summary>
internal static class DropContent
{
    public const string Test = "Test:Drops";

    /// <summary>In d_boss 4,321 is the first number of the main item, eq_1, and 4,938 the first after it. In d_luck they are 5,900 and 7,200.</summary>
    private const string Tables = """
        { "drops": [
          { "id": "d_boss", "entries": [
            { "reward": { "kind": "nothing", "count": 0 }, "chanceBp": 4321 }, { "reward": { "kind": "equipment", "id": "eq_1", "count": 1 }, "chanceBp": 617 },
            { "reward": { "kind": "material", "id": "ma_1", "count": 3 }, "chanceBp": 5000 }, { "reward": { "kind": "unit", "id": "u4", "count": 2 }, "chanceBp": 62 }] },
          { "id": "d_side", "entries": [
            { "reward": { "kind": "currency", "id": "dupe_token", "count": 7 }, "chanceBp": 3705 }, { "reward": { "kind": "material", "id": "ma_2", "count": 5 }, "chanceBp": 6295 }] },
          { "id": "d_luck", "entries": [
            { "reward": { "kind": "material", "id": "ma_2", "count": 11 }, "chanceBp": 5900 }, { "reward": { "kind": "equipment", "id": "eq_1", "count": 1 }, "chanceBp": 1300 },
            { "reward": { "kind": "nothing", "count": 0 }, "chanceBp": 2100 }, { "reward": { "kind": "unit", "id": "u5", "count": 1 }, "chanceBp": 700 }] }
        ] }
        """;

    private const string Stages = """
        { "stages": [
          { "id": "st_boss", "energy": 3, "drops": ["d_side", "d_boss"], "luckTable": "d_luck", "waves": [{ "enemies": [{ "boss": "b_rat", "xMilli": 9000, "depthMilli": 2000 }] }] },
          { "id": "st_twin", "energy": 3, "drops": ["d_side", "d_boss"], "luckTable": "d_luck", "waves": [{ "enemies": [{ "boss": "b_rat", "xMilli": 9000, "depthMilli": 2000 }] }] },
          { "id": "st_plain", "energy": 4, "drops": ["d_side"], "luckTable": "d_luck", "waves": [{ "enemies": [{ "enemy": "e_rat", "xMilli": 9000, "depthMilli": 2000 }] }] },
          { "id": "st_event", "energy": 5, "drops": ["d_side"], "luckTable": "d_luck", "waves": [{ "enemies": [{ "enemy": "e_rat", "xMilli": 9000, "depthMilli": 2000 }] }] },
          { "id": "st_bare", "energy": 6, "waves": [{ "enemies": [{ "enemy": "e_rat", "xMilli": 9000, "depthMilli": 2000 }] }] }
        ] }
        """;

    public static ConfigFiles Files { get; } = TestConfig.Complete(Make());

    public static LuckRules Numbers { get; } = new()
    {
        ChancePerLuckBp = 130,
        SureFrom = 61,
        Steps = [new(150, 3), new(70, 2), new(210, 5)], // not in order, the page puts them right
        HostCounts = 220,
        GuestCounts = 95,
        MostGuests = 3,
        RoomSlots = 8,
        Caps = [new(3, 50, 40), new(4, 75, 65), new(5, 280, 130)],
        StartLowest = 33,
        StartHighest = 36,
        PerGem = 1,
    };

    /// <summary>As if /config said so. After 4 clears the fifth is sure.</summary>
    public static DropTerms Terms(GameConfig config) => new()
    {
        Luck = Numbers,
        MainAfterClears = 4,
        HalvedKeepsBp = 4_100,
        Of = stage => stage.Drops.Count == 0 ? new(null, null) : new("d_luck", stage.Drops.Contains("d_boss") ? "eq_1" : null),
    };

    /// <summary>With the rows of some files changed.</summary>
    public static ConfigFiles Changed(string file, Action<JArray> change, ConfigFiles? files = null)
    {
        var root = JObject.Parse((files ?? Files).Text(file)!);
        change((JArray)root[file]!);
        return (files ?? Files).With(file, root.ToString());
    }

    public static JObject Row(this JArray rows, string id) => (JObject)rows.Single(row => (string?)row["id"] == id);

    public static GameConfig Load(ConfigFiles files) => ConfigLoader.Load(TestConfig.Complete(files));

    public static (string Name, string Value) Setting(ConfigFiles files) => TestConfig.With([.. files.Present.Select(name => (name, files.Text(name)!))]);

    public static void GoLive(TestServer server, ConfigFiles files) =>
        Assert.Empty(server.Services.GetRequiredService<ServerConfig>().Store.Upload(TestConfig.Complete(files)));

    public static DropKnobs Knobs(this TestServer server) => server.Services.GetRequiredService<DropKnobs>();

    public static Task<TestServer> StartAsync(string database, LogCatcher? log = null) => TestServer.StartAsync(database, log, Setting(Files), (Test, "yes"));

    public static async Task<Winner> WinnerAsync(this TestServer server)
    {
        var player = await server.NewPlayerAsync();
        return new(server, player, server.Connect(player.Token));
    }

    /// <summary>All that a win can change for this player.</summary>
    public static Task<string> EverythingAsync(TestServer server, Guid player) => ScalarAsync<string>(server.Database,
        """
        SELECT concat_ws(' | ',
            (SELECT string_agg(item || ' ' || amount, ',' ORDER BY item) FROM wallet WHERE player_id = @me),
            (SELECT count(*) FROM wallet_ledger WHERE player_id = @me),
            (SELECT string_agg(concat(stage, ' ', clears, ' ', without_main), ',' ORDER BY stage) FROM drop_counters WHERE player_id = @me),
            (SELECT count(*) FROM drop_clears WHERE player_id = @me),
            (SELECT count(*) FROM drop_fights WHERE @me = ANY(players)),
            (SELECT count(*) FROM units WHERE player_id = @me),
            (SELECT count(*) FROM equipment WHERE player_id = @me),
            (SELECT count(*) FROM mail WHERE player_id = @me),
            (SELECT count(*) FROM requests WHERE player_id = @me AND call = 'Test.Win'))
        """, ("me", player));

    public static string Show(IEnumerable<DropThing> things) => string.Join(", ", things.Select(thing => $"{thing.Kind} {thing.Id} {thing.Count}"));

    private static ConfigFiles Make()
    {
        var box = ConfigFiles.FromFolder(BoxSamples.Content.Value);
        var skills = JObject.Parse(box.Text("skills")!);
        ((JArray)skills["skills"]!).Add(JObject.Parse("""
            { "id": "k_bite", "kind": "enemy", "element": "neutral", "damageType": "physical", "powerBp": 9000, "durationTicks": 25,
              "area": { "type": "single" }, "hits": [{ "atTick": 9, "shareBp": 10000 }], "art": { "placeholder": true } }
            """));
        var bosses = JObject.Parse(box.Text("bosses")!);
        ((JArray)bosses["bosses"]!).Add(JObject.Parse("""{ "id": "b_rat", "enemy": "e_rat", "breakBar": 100, "bigAttack": "k_bite" }"""));
        // The box had no stage and so no Arena. Here is a field again.
        return box.With("arena", TestConfig.Shipped.Text("arena")!).With("drops", Tables).With("stages", Stages).With("skills", skills.ToString()).With("bosses", bosses.ToString())
            .With("events", """{ "events": [{ "id": "ev_one", "closed": "a test", "stages": [{ "stage": "st_event" }] }] }""")
            .With("growth", """{ "materials": [{ "id": "ma_1" }, { "id": "ma_2" }], "steps": [] }""")
            .With("enemies", """
                { "enemies": [{ "id": "e_rat", "element": "neutral", "race": "beast", "movement": "melee", "halfWidthMilli": 500, "stats": { "hp": 400, "atk": 90, "def": 100 }, "skills": ["k_bite"] }] }
                """);
    }
}

/// <summary>Somebody who wins fights.</summary>
internal sealed record Winner(TestServer Server, TestPlayer Player, TestClient Phone) : IDisposable
{
    public Guid Id => Player.Id;

    /// <summary>Alone, with a party of this Luck.</summary>
    public WinRequest Alone(string stage, params int[] luck) =>
        new() { RequestId = Guid.NewGuid(), Fight = Guid.NewGuid(), Stage = stage, Players = [Id], Luck = [luck] };

    public async Task<WinReply> WinAsync(WinRequest request) => await Phone.Service<ITestFightService>().Win(request);

    public Task<WinReply> WinAsync(string stage, params int[] luck) => WinAsync(Alone(stage, luck));

    public async Task<StageDropsPage> PageAsync(string? stage) => await Phone.Service<IDropService>().GetStageDrops(new() { StageId = stage! });

    public Task<string> EverythingAsync() => DropContent.EverythingAsync(Server, Id);

    public void Dispose() => Phone.Dispose();
}

/// <summary>One server with these stages for a class of tests.</summary>
public sealed class DropServer(PostgresFixture postgres) : IAsyncLifetime
{
    public TestServer Server { get; private set; } = null!;

    public LogCatcher Log { get; } = new();

    public async Task InitializeAsync() => Server = await DropContent.StartAsync(await postgres.NewDatabaseAsync(), Log);

    public async Task DisposeAsync() => await Server.DisposeAsync();
}
