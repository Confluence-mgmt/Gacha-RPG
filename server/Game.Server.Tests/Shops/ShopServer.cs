using System.Collections.Concurrent;
using Game.Config;
using Game.Contracts;
using Game.Server.Box;
using Game.Server.Configs;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Shops;
using Game.Server.Tests.Box;
using Game.Server.Tests.Daily;
using Grpc.Core;
using MagicOnion;
using MessagePack;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using static Game.Server.Tests.PostgresFixture;
using static Game.Server.Tests.Shops.ShopSamples;

namespace Game.Server.Tests.Shops;

/// <summary>What a test can turn on its own server: the shops and events that /config does not have yet. The time: DailyKnobs.</summary>
public sealed class ShopKnobs
{
    /// <summary>For servers that are only being started: the setting ShopsTest:Content names one of these.</summary>
    public static ConcurrentDictionary<string, ShopContent> Named { get; } = new();

    /// <summary>Null: the real ones.</summary>
    public ShopContent? Content { get; set; }

    public static (string Name, string Value) Start(ShopContent content)
    {
        var name = Guid.NewGuid().ToString();
        Named[name] = content;
        return ("ShopsTest:Content", name);
    }
}

internal sealed class ShopKnobsFeature : IFeature
{
    public void AddServices(IServiceCollection services)
    {
        services.AddSingleton(s => new ShopKnobs { Content = s.GetRequiredService<IConfiguration>()["ShopsTest:Content"] is { } name ? ShopKnobs.Named[name] : null });
        services.AddSingleton(s => new ShopContentOf(config => s.GetRequiredService<ShopKnobs>().Content ?? ShopContent.From(config)));
    }
}

/// <summary>A battle and a room that call the entrance in their own change, the way README.md of Shops/ says.</summary>
public interface ITestEventFightService : IService<ITestEventFightService>
{
    UnaryResult<ItemCount[]> Begin(EventFightRequest request);

    UnaryResult<Received> Win(EventFightRequest request);
}

[MessagePackObject]
public sealed class EventFightRequest : IChangeRequest
{
    [Key(0)] public Guid RequestId { get; set; } = Guid.NewGuid();
    [Key(1)] public Guid Fight { get; set; }
    [Key(2)] public string Stage { get; set; } = "";
    [Key(3)] public Guid[] Others { get; set; } = [];

    /// <summary>The caller goes on after a refusal, as if nothing had happened.</summary>
    [Key(4)] public bool CatchesTheRefusal { get; set; }

    /// <summary>The energy, for a battle alone. Null: a room.</summary>
    [Key(5)] public int? Paid { get; set; }
}

public sealed class TestEventFightService(ChangeHandler changes, EventEarnings events) : PlayerServiceBase<ITestEventFightService>(changes), ITestEventFightService
{
    public async UnaryResult<ItemCount[]> Begin(EventFightRequest request) => await ChangeAsync("Test.EventBegin", request, async change =>
    {
        try
        {
            var earns = request.Paid is { } paid ? await events.BeginAsync(change, request.Fight, request.Stage, paid) : await events.BeginAsync(change, request.Fight, request.Stage, request.Others);
            return earns.Select(earning => new ItemCount { Item = $"{(earning.OnlyFirstWin ? "first " : "")}{earning.Event}/{earning.Gives.Item}", Count = earning.Gives.Count }).ToArray();
        }
        catch (RefusedException) when (request.CatchesTheRefusal)
        {
            return [];
        }
    });

    public async UnaryResult<Received> Win(EventFightRequest request) =>
        await ChangeAsync("Test.EventWin", request, change => events.GiveAsync(change, request, "Test.EventWin", request.Fight));
}

/// <summary>
/// Shops and events in which no number is one of the spec or of ShopContent.From, and none is there twice where it could be
/// taken for another. Days start at four and weeks on Monday, as in Daily.
/// </summary>
internal static class ShopContents
{
    public const string LastOfKaeda = "2027-01-25T09:00Z"; // its end and 6 days and 5 hours

    public static (string Name, string Value) Setting { get; } = BoxSamples.With("""
        { "currencies": [{ "id": "crystals" }, { "id": "dupe_token" }, { "id": "medal" }, { "id": "mark" }, { "id": "break_stone" }, { "id": "soul" },
          { "id": "kaeda_token" }, { "id": "snowflake" }, { "id": "ice" }, { "id": "late_token" }], "items": [] }
        """);

    public static GameConfig Config { get; } = ConfigLoader.Load(ConfigFiles.FromFolder(Setting.Value));

    /// <summary>2027-01-05 04:00 to 01-19 04:00, its shop to 01-25 09:00.</summary>
    public static EventPlan KaedaPlan { get; } = new(
        "kaeda_farm", EventTemplate.Unit, At("2027-01-05T04:00Z"), At("2027-01-19T04:00Z"), "kaeda_shop", "kaeda_token", 17,
        [new("kx_1", 3), new("kx_2", 4), new("kx_boss", 11, CoopBoss: true)], Unit: "u4");

    /// <summary>2027-01-06 10:30 to 01-20 10:30, its shop to 01-26 15:30.</summary>
    public static EventPlan SnowPlan { get; } = new(
        "snow", EventTemplate.Collection, At("2027-01-06T10:30Z"), At("2027-01-20T10:30Z"), "snow_shop", "snowflake", 23, [], CurrencyPerEnergy: 2);

    /// <summary>Two that nobody may hear of yet. The second has a stage of its own and one of Kaeda's again.</summary>
    public static EventPlan IcePlan { get; } = new(
        "ice_fest", EventTemplate.Collection, At("2027-02-01T09:00Z"), At("2027-02-11T09:00Z"), "ice_shop", "ice", 19, [], CurrencyPerEnergy: 1);

    public static EventPlan LatePlan { get; } = new(
        "late_farm", EventTemplate.Unit, At("2027-02-10T04:00Z"), At("2027-02-20T04:00Z"), "late_shop", "late_token", 13,
        [new("kx_new", 5), new("kx_1", 6), new("kx_boss", 7, CoopBoss: true)], Unit: "u5");

    public static ShopContent Normal { get; } = new()
    {
        Rules = new(37, new Dictionary<string, long> { [ShopsItems.UnitPlaces] = 23, [ShopsItems.ItemPlaces] = 19 }),
        Shops =
        [
            new("arena",
            [
                new("a_week", [new("break_stone", 2)], [new("medal", 30), new("mark", 7)], new(3, StockPer.Week)),
                new("a_day", [new("gold", 11)], [new("medal", 4)], new(5, StockPer.Day)),
                new("a_month", [new("crystals", 3)], [new("medal", 90)], new(2, StockPer.Month)),
                new("a_ever", [new("eq_1", 2)], [new("medal", 60)], new(4, StockPer.Ever)),
                new("a_gold", [new("gold", 13)], [new("medal", 5)]),
            ]),
            new("space", [new("s_units", [new(ShopsItems.UnitPlaces, 5)], [new("crystals", 2)]), new("s_items", [new(ShopsItems.ItemPlaces, 3), new("soul", 1)], [new("crystals", 8)])]),
            new("kaeda_shop", [new("k_copy", [new("u4", 1)], [new("kaeda_token", 40)], new(6, StockPer.Event)), new("k_soul", [new("soul", 9)], [new("kaeda_token", 12)], new(1, StockPer.Day))]),
            new("snow_shop", [new("w_stone", [new("break_stone", 1)], [new("snowflake", 70)], new(8, StockPer.Event)), new("w_gold", [new("gold", 120)], [new("snowflake", 5)])]),
            new("ice_shop", [new("ice_gold", [new("gold", 99)], [new("ice", 5)])]),
            new("late_shop", [new("late_copy", [new("u5", 3)], [new("late_token", 2)], new(1, StockPer.Event))]),
            new("soon", [new("soon_soul", [new("soul", 1)], [new("medal", 1)])], Opens: At("2027-01-09T09:30Z"), Closes: At("2027-01-12T21:15Z")),
            new("gone", [new("gone_soul", [new("soul", 1)], [new("medal", 1)])], Closes: At("2027-01-02T00:00Z")),
        ],
        EventRules = new(new TimeSpan(6, 5, 0, 0), "gold", UnitLevels: 2, UnitBosses: 1, UnitCopies: 3),
        Events = [KaedaPlan, SnowPlan, IcePlan, LatePlan],
        Stages =
        [
            new("story", 0, 100), new("farm", 6, 800),
            new("kx_1", 7, 900, EventOnly: true), new("kx_2", 9, 1_100, EventOnly: true), new("kx_boss", 15, 4_000, EventOnly: true),
            new("kx_new", 8, 1_000, EventOnly: true), new("kx_none", 8, 1_000, EventOnly: true),
        ],
        UnitLuck = 4,
    };

    /// <summary>With one line changed, wherever it is.</summary>
    public static ShopContent With(string line, Func<ShopLine, ShopLine> change) => Normal with
    {
        Shops = [.. Normal.Shops.Select(shop => shop with { Lines = [.. shop.Lines.Select(old => old.Id == line ? change(old) : old)] })],
    };

    public static ShopContent With(EventPlan plan) => Normal with { Events = [.. Normal.Events.Select(old => old.Id == plan.Id ? plan : old)] };

    /// <summary>What happens when another config goes live under players who are buying.</summary>
    public static void GoLive(TestServer server, ShopContent content)
    {
        server.Services.GetRequiredService<ShopKnobs>().Content = content;
        Assert.Empty(server.Services.GetRequiredService<ServerConfig>().Store.Upload(ConfigFiles.FromFolder(Setting.Value)));
    }

    public static DailyKnobs Clock(this TestServer server) => server.Services.GetRequiredService<DailyKnobs>();

    /// <summary>A server that lives in the time of these samples. How far its clock may be from the database's is not checked.</summary>
    public static async Task<TestServer> StartAsync(string database, DateTimeOffset now, ShopContent? content = null, Microsoft.Extensions.Logging.ILoggerProvider? log = null)
    {
        var server = await TestServer.StartAsync(database, log, Setting, ShopKnobs.Start(content ?? Normal), DailyServer.AnyTime);
        server.Clock().Now = now;
        return server;
    }

    public static async Task<ShopPlayer> PlayerAsync(this TestServer server, params (string Item, long Count)[] has)
    {
        var player = new ShopPlayer(server, await server.NewPlayerAsync());
        await player.GiveAsync(has);
        return player;
    }

    /// <summary>For example "gold 5, medal 3".</summary>
    public static string Show(IEnumerable<ItemCount> amounts) => string.Join(", ", amounts.Select(amount => $"{amount.Item} {amount.Count}"));

    /// <summary>All that a player has or did, but not the stored answers.</summary>
    public static Task<string> EverythingAsync(TestServer server, Guid player) => ScalarAsync<string>(server.Database,
        """
        SELECT concat_ws(' | ',
            (SELECT string_agg(item || ' ' || amount, ',' ORDER BY item) FROM wallet WHERE player_id = @me),
            (SELECT count(*) FROM wallet_ledger WHERE player_id = @me), (SELECT p::text FROM players p WHERE id = @me),
            (SELECT string_agg(b::text, ',' ORDER BY id) FROM shop_purchases b WHERE player_id = @me),
            (SELECT string_agg(f::text, ',' ORDER BY fight_id) FROM event_fights f WHERE player_id = @me),
            (SELECT string_agg(l::text, ',' ORDER BY event, day) FROM event_leftovers l WHERE player_id = @me),
            (SELECT count(*) FROM units WHERE player_id = @me), (SELECT count(*) FROM equipment WHERE player_id = @me), (SELECT count(*) FROM mail WHERE player_id = @me))
        """, ("me", player));

    /// <summary>Runs all at once and says how each ended: "ok" or the code of the refusal.</summary>
    public static Task<string[]> TogetherAsync(IEnumerable<Func<Task>> calls) => Summon.SummonContent.TogetherAsync(calls);
}

/// <summary>A player with one phone.</summary>
public sealed class ShopPlayer(TestServer server, TestPlayer account) : IDisposable
{
    public Guid Id => account.Id;

    public TestPlayer Account => account;

    public TestClient Phone { get; } = server.Connect(account.Token);

    public IShopsService Shops => Phone.Service<IShopsService>();

    /// <summary>The same player on another phone or server.</summary>
    public ShopPlayer On(TestServer other) => new(other, account);

    public Task GiveAsync(params (string Item, long Count)[] has) => Phone.GiveAsync([.. has.Select(line => Gift.Goods(line.Item, line.Count))]);

    public async Task<ShopPageInfo> PageAsync(string shop) => await Shops.GetShop(new() { Shop = shop });

    public async Task<ShopLineInfo> LineAsync(string shop, string line) => (await PageAsync(shop)).Lines.Single(shown => shown.Id == line);

    /// <summary>As the app makes it: with what the page said.</summary>
    public async Task<BuyRequest> RequestAsync(string shop, string line, int count = 1) =>
        new() { RequestId = Guid.NewGuid(), Shop = shop, Line = line, Count = count, Seen = (await LineAsync(shop, line)).Seen };

    public async Task<BuyReply> BuyAsync(BuyRequest request) => await Shops.Buy(request);

    public async Task<BuyReply> BuyAsync(string shop, string line, int count = 1) => await BuyAsync(await RequestAsync(shop, line, count));

    /// <summary>Loads the page again as long as it is another one than it saw.</summary>
    public async Task KeepBuyingAsync(BuyRequest first)
    {
        for (var request = first; ; request = await RequestAsync(first.Shop, first.Line, first.Count))
        {
            try
            {
                await BuyAsync(request);
                return;
            }
            catch (RpcException e) when (e.Status.Detail == "shops_changed")
            {
                // Somebody else was faster.
            }
        }
    }

    /// <summary>What the refusal says beside its code.</summary>
    public async Task<ShopsRefused?> RefusedAsync(string code, BuyRequest request)
    {
        var refusal = await Assert.ThrowsAsync<RpcException>(() => BuyAsync(request));
        Assert.Equal((code == ErrorCodes.NotFound ? StatusCode.NotFound : StatusCode.FailedPrecondition, code), (refusal.StatusCode, refusal.Status.Detail));
        return ShopsRefused.Of(refusal);
    }

    /// <summary>For example "gold 5, medal 3". Crystals under their two names.</summary>
    public async Task<string> HasAsync() => await ScalarAsync<string>(server.Database,
        "SELECT coalesce(string_agg(item || ' ' || amount, ', ' ORDER BY item), '') FROM wallet WHERE player_id = @me AND amount > 0", ("me", Id));

    public async Task<string> BeginAsync(Guid fight, string stage, params Guid[] others) =>
        ShopContents.Show(await Phone.Service<ITestEventFightService>().Begin(new() { Fight = fight, Stage = stage, Others = others }));

    public async Task<string> BeginAloneAsync(Guid fight, string stage, int paid) =>
        ShopContents.Show(await Phone.Service<ITestEventFightService>().Begin(new() { Fight = fight, Stage = stage, Paid = paid }));

    public async Task<string> WinAsync(Guid fight) => BoxSamples.Show(await Phone.Service<ITestEventFightService>().Win(new() { Fight = fight }));

    public void Dispose() => Phone.Dispose();
}

/// <summary>One server with these shops for a class of tests. Its time stands still at Noon until a test moves it.</summary>
public sealed class ShopServer(PostgresFixture postgres) : IAsyncLifetime
{
    public TestServer Server { get; private set; } = null!;

    public async Task InitializeAsync() => Server = await ShopContents.StartAsync(await postgres.NewDatabaseAsync(), Noon);

    public async Task DisposeAsync() => await Server.DisposeAsync();
}
