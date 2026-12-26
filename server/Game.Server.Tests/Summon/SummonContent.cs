using System.Collections.Concurrent;
using Game.Config;
using Game.Contracts;
using Game.Server.Box;
using Game.Server.Configs;
using Game.Server.Hosting;
using Game.Server.Summon;
using Game.Server.Tests.Box;
using Grpc.Core;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Newtonsoft.Json.Linq;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Summon;

/// <summary>What a test can turn on its own server: the times and the choice of a banner, and the dice.</summary>
public sealed class SummonKnobs
{
    public ConcurrentDictionary<string, BannerTerms> Terms { get; init; } = new();

    /// <summary>Banners that end before they start, which no check of the config lets through.</summary>
    public Func<Banner, bool> IsBroken { get; set; } = _ => false;

    /// <summary>For servers that are only being started: the setting SummonTest:Terms names one of these.</summary>
    public static ConcurrentDictionary<string, ConcurrentDictionary<string, BannerTerms>> Named { get; } = new();

    public static (string Name, string Value) Start(params (string Banner, BannerTerms Terms)[] terms)
    {
        var name = Guid.NewGuid().ToString();
        Named[name] = new(terms.Select(one => KeyValuePair.Create(one.Banner, one.Terms)));
        return ("SummonTest:Terms", name);
    }

    /// <summary>Null: the real ones.</summary>
    public Func<int, int>? Dice { get; set; }
}

internal sealed class SummonKnobsFeature : IFeature
{
    public void AddServices(IServiceCollection services)
    {
        services.AddSingleton(s => new SummonKnobs { Terms = s.GetRequiredService<IConfiguration>()["SummonTest:Terms"] is { } name ? SummonKnobs.Named[name] : new() });
        services.AddScoped(s =>
        {
            var real = SummonTerms.From(s.GetRequiredService<GameConfig>());
            var knobs = s.GetRequiredService<SummonKnobs>();
            return real with { Of = banner => knobs.IsBroken(banner) ? new(DateTimeOffset.MaxValue, DateTimeOffset.MinValue, null) : knobs.Terms.TryGetValue(banner.Id, out var terms) ? terms : real.Of(banner) };
        });
        services.AddSingleton(s => new SummonDice(limit =>
            (s.GetRequiredService<SummonKnobs>().Dice ?? System.Security.Cryptography.RandomNumberGenerator.GetInt32)(limit)));
    }
}

/// <summary>
/// Banners with numbers that are neither those of the spec nor equal to each other. The equipment banner has the same name of
/// a group as the limited ones. All with an end or a guarantee begin far away, so only a test opens them.
/// </summary>
internal static class SummonContent
{
    public const string Banners = """
        { "banners": [
          { "id": "lim_a", "kind": "limited", "startsAt": "2999-01-01T04:00:00Z", "endsAt": "2999-02-01T04:00:00Z", "featured": "ua", "pool": ["ub", "u5", "uw", "u4"], "ratesBp": { "ascended": 1100, "star5": 2300, "star4": 6600 },
            "softFrom": 4, "softStepBp": 1700, "hardAt": 7, "featuredShareBp": 4500, "carryGroup": "lim", "crystalsSingle": 7, "crystalsMulti": 40, "multiCount": 6, "multiFloor": "star5" },
          { "id": "lim_b", "kind": "limited", "startsAt": "2999-01-01T04:00:00Z", "endsAt": "2999-02-01T04:00:00Z", "featured": "ub", "pool": ["ua", "u5", "u4"], "ratesBp": { "ascended": 900, "star5": 2100, "star4": 7000 },
            "softFrom": 5, "softStepBp": 1900, "hardAt": 9, "featuredShareBp": 5500, "carryGroup": "lim", "crystalsSingle": 8, "crystalsMulti": 47, "multiCount": 7, "multiFloor": "star5" },
          { "id": "lim_far", "kind": "limited", "startsAt": "2999-01-01T04:00:00Z", "endsAt": "2999-02-01T04:00:00Z", "featured": "ua", "pool": ["ub", "u4"], "ratesBp": { "ascended": 800, "star4": 9200 },
            "softFrom": 6, "softStepBp": 1000, "hardAt": 12, "featuredShareBp": 3500, "carryGroup": "far", "crystalsSingle": 4, "crystalsMulti": 19, "multiCount": 5, "multiFloor": "star4" },
          { "id": "std_a", "kind": "standard", "pool": ["u5", "uw", "u4"], "ratesBp": { "star5": 1300, "star4": 8700 },
            "softFrom": 0, "softStepBp": 0, "featuredShareBp": 0, "carryGroup": "std", "crystalsSingle": 3, "crystalsMulti": 29, "multiCount": 11, "multiFloor": "star5" },
          { "id": "std_b", "kind": "standard", "pool": ["ua", "u4"], "ratesBp": { "ascended": 1400, "star4": 8600 },
            "softFrom": 0, "softStepBp": 0, "featuredShareBp": 0, "carryGroup": "std_two", "crystalsSingle": 2, "crystalsMulti": 9, "multiCount": 5, "multiFloor": "star4" },
          { "id": "gear", "kind": "equipment", "startsAt": "2999-01-01T04:00:00Z", "featured": "eq_1", "pool": ["eq_2", "eq_4", "eq_3"], "ratesBp": { "star5": 1500, "star4": 2500, "star3": 6000 },
            "softFrom": 5, "softStepBp": 1200, "hardAt": 8, "featuredShareBp": 6500, "carryGroup": "lim", "crystalsSingle": 6, "crystalsMulti": 21, "multiCount": 4, "multiFloor": "star4" }
        ] }
        """;

    private static readonly ConfigFiles Files = TestConfig.Complete(ConfigFiles.FromFolder(BoxSamples.Content.Value).With("banners", Banners).With("equipment", """
        { "equipment": [
          { "id": "eq_1", "stars": 5, "type": "physical", "stats": { "hp": 0, "atk": 10, "def": 0 }, "skill": "q_1", "unearnable": "test" },
          { "id": "eq_2", "stars": 5, "type": "magic", "stats": { "hp": 0, "atk": 10, "def": 0 }, "skill": "q_1", "unearnable": "test" },
          { "id": "eq_4", "stars": 4, "type": "magic", "stats": { "hp": 0, "atk": 8, "def": 0 }, "skill": "q_1", "unearnable": "test" },
          { "id": "eq_3", "stars": 3, "type": "magic", "stats": { "hp": 0, "atk": 6, "def": 0 }, "skill": "q_1", "unearnable": "test" }] }
        """));

    /// <summary>With one banner changed. Null takes it out.</summary>
    public static ConfigFiles Changed(string banner, Action<JObject>? change)
    {
        var root = JObject.Parse(Banners);
        var row = (JObject)root["banners"]!.Single(b => (string?)b["id"] == banner);
        if (change is null) row.Remove();
        else change(row);
        return Files.With("banners", root.ToString());
    }

    public static ConfigFiles AsItIs => Files;

    public static (string Name, string Value) Setting(ConfigFiles files) => TestConfig.With([.. files.Present.Select(name => (name, files.Text(name)!))]);

    /// <summary>What happens when another config goes live under players who are pulling.</summary>
    public static void GoLive(TestServer server, ConfigFiles files) =>
        Assert.Empty(server.Services.GetRequiredService<ServerConfig>().Store.Upload(TestConfig.Complete(files)));

    public static SummonKnobs Knobs(this TestServer server) => server.Services.GetRequiredService<SummonKnobs>();

    /// <summary>All open for a day, as if /config said so. The choice comes after 13 pulls on one and 4 on the other.</summary>
    public static void OpenAll(TestServer server)
    {
        var knobs = server.Knobs();
        knobs.Dice = null;
        foreach (var id in new[] { "lim_a", "lim_b", "lim_far", "gear" }) knobs.Terms[id] = new(Hours(-1), Hours(24), null);
        knobs.Terms["std_a"] = new(null, null, 13);
        knobs.Terms["std_b"] = new(null, null, 4);
    }

    /// <summary>Another server on the same database, with the same config: also the times, or its versions would be others.</summary>
    public static async Task<TestServer> TwinAsync(TestServer server)
    {
        var twin = await TestServer.StartAsync(server.Database, Setting(AsItIs));
        foreach (var (id, terms) in server.Knobs().Terms) twin.Knobs().Terms[id] = terms;
        return twin;
    }

    public static DateTimeOffset Hours(double hours) => DateTimeOffset.UtcNow.AddHours(hours);

    public static async Task<(TestPlayer Player, TestClient Phone)> PlayerAsync(this TestServer server, long crystals)
    {
        var player = await server.NewPlayerAsync();
        var phone = server.Connect(player.Token);
        await phone.GiveAsync(Gift.Goods("crystals", crystals));
        return (player, phone);
    }

    public static async Task<BannerPage> PageAsync(this TestClient phone, string banner) =>
        await phone.Service<ISummonService>().GetBanner(new() { BannerId = banner });

    /// <summary>As the app does it: with what the page said.</summary>
    public static async Task<PullRequest> RequestAsync(this TestClient phone, string banner, bool multi = false) =>
        Request((await phone.PageAsync(banner)).Info, multi);

    public static PullRequest Request(BannerInfo seen, bool multi = false) =>
        new() { RequestId = Guid.NewGuid(), BannerId = seen.Id, Version = seen.Version, Multi = multi, SeenPulls = seen.Counters.Pulls };

    public static async Task<PullReply> PullAsync(this TestClient phone, PullRequest request) => await phone.Service<ISummonService>().Pull(request);

    public static async Task<PullReply> PullAsync(this TestClient phone, string banner, bool multi = false) => await phone.PullAsync(await phone.RequestAsync(banner, multi));

    public static async Task<ChooseReply> ChooseAsync(this TestClient phone, string banner, string id, Guid? request = null) =>
        await phone.Service<ISummonService>().Choose(new() { RequestId = request ?? Guid.NewGuid(), BannerId = banner, Id = id });

    public static async Task<GetPullsReply> PullsAsync(this TestClient phone, long before = 0) => await phone.Service<ISummonService>().GetPulls(new() { Before = before });

    public static async Task<long> CrystalsAsync(this TestClient phone)
    {
        var wallet = await phone.Service<IWalletService>().GetWallet();
        return wallet.CrystalsPaid + wallet.CrystalsFree;
    }

    public static string Show(PullCounters c) => $"since {c.SinceBest}, sure {c.FeaturedSure}, pulls {c.Pulls}";

    public static string Show(IEnumerable<PulledOne> pulls) => string.Join(", ", pulls.Select(p => $"{p.Id} {p.Tier}{(p.Featured ? "!" : "")}"));

    /// <summary>
    /// Everything a refusal could have touched: crystals, counters, pulls, choices, units, equipment, mail and stored answers.
    /// </summary>
    public static Task<string> EverythingAsync(TestServer server, Guid player) => ScalarAsync<string>(server.Database,
        """
        SELECT concat_ws(' | ',
            (SELECT string_agg(item || ' ' || amount, ',' ORDER BY item) FROM wallet WHERE player_id = @me),
            (SELECT count(*) FROM wallet_ledger WHERE player_id = @me),
            (SELECT string_agg(c::text, ',' ORDER BY kind, carry_group) FROM summon_counters c WHERE player_id = @me),
            (SELECT count(*) FROM pulls WHERE player_id = @me),
            (SELECT count(*) FROM summon_choices WHERE player_id = @me),
            (SELECT count(*) FROM units WHERE player_id = @me),
            (SELECT count(*) FROM equipment WHERE player_id = @me),
            (SELECT count(*) FROM mail WHERE player_id = @me),
            (SELECT count(*) FROM requests WHERE player_id = @me))
        """, ("me", player));

    /// <summary>Runs all at once and says how each ended: "ok" or the code of the refusal.</summary>
    public static async Task<string[]> TogetherAsync(IEnumerable<Func<Task>> calls)
    {
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var all = calls.Select(async call =>
        {
            await start.Task;
            try
            {
                await call();
                return "ok";
            }
            catch (RpcException e)
            {
                return e.Status.Detail;
            }
        }).ToArray();
        start.SetResult();
        return await Task.WhenAll(all);
    }
}

/// <summary>One server with these banners for a class of tests.</summary>
public sealed class SummonServer(PostgresFixture postgres) : IAsyncLifetime
{
    public TestServer Server { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        Server = await TestServer.StartAsync(await postgres.NewDatabaseAsync(), SummonContent.Setting(SummonContent.AsItIs));
        SummonContent.OpenAll(Server);
    }

    public async Task DisposeAsync() => await Server.DisposeAsync();
}
