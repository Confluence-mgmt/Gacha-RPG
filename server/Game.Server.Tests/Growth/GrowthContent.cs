using System.Text.Json.Nodes;
using Game.Config;
using Game.Contracts;
using Game.Server.Box;
using Game.Server.Daily;
using Game.Server.Drops;
using Game.Server.Growth;
using Game.Server.Hosting;
using Game.Server.Tests.Box;
using Game.Server.Tests.Daily;
using Game.Server.Tests.Drops;
using Grpc.Core;
using MessagePack;
using Microsoft.Extensions.DependencyInjection;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Growth;

/// <summary>What a test can turn on its own server: other values than those of /config.</summary>
public sealed class GrowthKnobs
{
    /// <summary>Null: the real ones.</summary>
    public GrowthTerms? Terms { get; set; }
}

internal sealed class GrowthKnobsFeature : IFeature
{
    public void AddServices(IServiceCollection services)
    {
        services.AddSingleton<GrowthKnobs>();
        services.AddScoped(s =>
        {
            var config = s.GetRequiredService<GameConfig>();
            return s.GetRequiredService<GrowthKnobs>().Terms is { } terms ? new GrowthBook(terms, config) : GrowthBook.Of(config);
        });
    }
}

/// <summary>Two servers on one database, as during a deploy: one with the numbers of the spec, one where every number is another one.</summary>
public sealed class GrowthServers(PostgresFixture postgres) : IAsyncLifetime
{
    public TestServer Spec { get; private set; } = null!;

    public TestServer Odd { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        var database = await postgres.NewDatabaseAsync();
        Spec = await TestServer.StartAsync(database, GrowthContent.Config);
        Odd = await TestServer.StartAsync(database, GrowthContent.Config);
        Odd.Services.GetRequiredService<GrowthKnobs>().Terms = GrowthContent.OddTerms;
        GrowthContent.CountGrowing(Spec);
        GrowthContent.CountGrowing(Odd);
    }

    public async Task DisposeAsync()
    {
        await Spec.DisposeAsync();
        await Odd.DisposeAsync();
    }
}

internal static class GrowthContent
{
    public static string[] OddItems { get; } =
    [
        "crumb", "loaf", "hot_loaf", "bun", "rye", "odd_stone", "leaf", "ghost", "root", .. GrowthSamples.Each("pebble").Values, .. GrowthSamples.Each("rock").Values, "scale_ua", "scale_ub", "scale_uw",
    ];

    public static string[] SpecItems { get; } =
    [
        "xp_small", "xp_big", .. GrowthSamples.Each("xp").Values, .. GrowthSamples.Each("small").Values, .. GrowthSamples.Each("medium").Values, .. GrowthSamples.Each("large").Values,
        "raid_core", "break_stone", "boost_hp", "boost_atk", "boost_def", "boost_hp_king", "boost_atk_king", "boost_def_king",
        "giant_fire_fragment", "giant_water_fragment", "giant_dark_fragment",
    ];

    public static ConfigFiles Files { get; } = ToTheEndOfTheSpec(TestConfig.Complete(MakeFiles()));

    /// <summary>These tests climb the whole ladder of the spec. The cap of /config is the one of the launch and gets to 90 with the chapters (R82): EconomyConfigTests.GrowthNumbers holds it.</summary>
    private static ConfigFiles ToTheEndOfTheSpec(ConfigFiles files)
    {
        // Written as TestConfig.Complete writes it: other tests look for lines of this file.
        var growth = Newtonsoft.Json.Linq.JObject.Parse(files.Text("growth")!);
        growth["rules"]!["tiers"]!.Single(line => (string?)line["tier"] == "awakened")["levelCap"] = 90;
        return files.With("growth", growth.ToString());
    }

    public static (string Name, string Value) Config { get; } = TestConfig.With(
        ("units", Files.Text("units")!), ("skills", Files.Text("skills")!), ("effects", Files.Text("effects")!), ("equipment", Files.Text("equipment")!),
        ("growth", Files.Text("growth")!), ("shop", Files.Text("shop")!), ("banners", Files.Text("banners")!),
        ("events", Files.Text("events")!), ("stages", Files.Text("stages")!), ("enemies", Files.Text("enemies")!));

    /// <summary>One mission that counts all growing and never ends, so that a test can see what was reported.</summary>
    public static void CountGrowing(TestServer server) => server.Services.GetRequiredService<DailyKnobs>().Rules = ServerSamples.Odd with
    {
        Missions = [new(MissionKinds.UnitGrown, MissionPeriod.Once, MissionKinds.UnitGrown, 1_000_000, [new("gold", 1)])],
    };

    /// <summary>What CountGrowing has counted for this player.</summary>
    public static Task<int> GrownAsync(string database, Guid player) =>
        ScalarAsync<int>(database, "SELECT coalesce(sum(done), 0)::int FROM missions WHERE player_id = @me AND mission = @kind", ("me", player), ("kind", MissionKinds.UnitGrown));

    /// <summary>From level 1 a level needs 7, 9, 12, 14, 15, 17, 18, 19, 21, 22, 23.</summary>
    public static GrowthTerms OddTerms { get; } = new()
    {
        Rules = new()
        {
            XpFactor = 7,
            XpPowerTenths = 5,
            XpItems = [new("crumb", 5, null), new("loaf", 10, null), new("hot_loaf", 10, UnitElement.Fire)],
            SameElementBp = 27_000,
            ItemLevelCap = 8,
            Tiers =
            [
                new(UnitTier.Star3, 3, 1, 0, [[new(3, ByElement: GrowthSamples.Each("pebble")), new(40, "gold")]]),
                new(UnitTier.Star4, 5, 1, 100, [[new(2, ByElement: GrowthSamples.Each("rock")), new(6, "leaf")]]),
                new(UnitTier.Star5, 6, 2, 200, [[new(8, "ghost"), new(4, OfUnit: true), new(110, "gold")], [new(8, "ghost"), new(17, "ghost"), new(130, "gold")]]),
                new(UnitTier.Awakened, 9, 3, 300, [[new(9, "root"), new(210, "gold")]]),
                new(UnitTier.Ascended, 12, 4, 700, []),
            ],
            Types = [new(UnitTier.Star4, UnitTier.Star5, 19), new(UnitTier.Star5, UnitTier.Star5, 14), new(UnitTier.Awakened, UnitTier.Awakened, 16), new(UnitTier.Ascended, UnitTier.Ascended, 23)],
            StatLevel = 11,
            StatStartBp = 3_000,
            StatPerBreakBp = 250,
            BoostItems = [new("bun", new(11, 2, 0)), new("rye", new(0, 0, 4))],
            BoostRoom = new(200, 40, 60),
            BoostStartBp = 5_000,
            BoostPerBreakBp = 1_000,
            MostBreaksAtOnce = 3,
            BreakStone = "odd_stone",
            DupeToken = "dupe_token",
        },
        Luck = DropSamples.Luck with { Caps = [new(Stars: 3, Summoned: 13, Farmed: 12), new(4, 19, 18), new(5, 31, 27)] },
        Fragment = unit => unit.Tier is Tier.Star4 or Tier.Star5 ? null : "scale_" + unit.Id,
        Farmed = unit => unit.Id == "ub",
    };

    /// <summary>The units of the box tests with stats of their own. "ub" is of another element, and farmed.</summary>
    private static ConfigFiles MakeFiles()
    {
        var files = ConfigFiles.FromFolder(BoxSamples.Content.Value);
        var units = JsonNode.Parse(files.Text("units")!)!;
        foreach (var unit in units["units"]!.AsArray())
        {
            unit!["stats90"] = JsonNode.Parse("""{ "hp": 5900, "atk": 3070, "def": 2130 }""");
            var id = (string)unit["id"]!;
            if (id == "ub") (unit["element"], unit["fragment"], unit["farmed"]) = ("water", "giant_water_fragment", true);
            if (id is "u5" or "u4") unit.AsObject().Remove("unearnable");
        }
        var skills = JsonNode.Parse(files.Text("skills")!)!;
        skills["skills"]!.AsArray().Add(JsonNode.Parse("""
            { "id": "k_bite", "kind": "enemy", "element": "neutral", "damageType": "physical", "powerBp": 9000, "durationTicks": 25,
              "area": { "type": "single" }, "hits": [{ "atTick": 9, "shareBp": 10000 }], "art": { "placeholder": true } }
            """));
        return files.With("units", units.ToJsonString())
            .With("skills", skills.ToJsonString())
            .With("enemies", """
                { "enemies": [{ "id": "e_rat", "element": "neutral", "race": "beast", "movement": "melee", "halfWidthMilli": 500, "stats": { "hp": 400, "atk": 90, "def": 100 }, "skills": ["k_bite"] }] }
                """)
            .With("events", """{ "events": [{ "id": "ev_ub", "closed": "a test", "stages": [{ "stage": "st_ub" }] }] }""")
            .With("stages", """
                { "stages": [{ "id": "st_ub", "energy": 6, "waves": [{ "enemies": [{ "enemy": "e_rat", "xMilli": 9000, "depthMilli": 2000 }] }] }] }
                """)
            .With("banners", """
                { "banners": [{ "id": "std", "kind": "standard", "pool": ["u5", "u4"], "ratesBp": { "star5": 1300, "star4": 8700 }, "softFrom": 0, "softStepBp": 0, "hardAt": 1,
                  "featuredShareBp": 0, "carryGroup": "std", "crystalsSingle": 3, "crystalsMulti": 29, "multiCount": 10, "multiFloor": "star5" }] }
                """)
            .With("growth", $$"""{ "materials": [{{string.Join(", ", SpecItems.Concat(OddItems).Append("ma_1").Select(id => $$"""{ "id": "{{id}}", "unearnable": "test" }"""))}}], "steps": [] }""");
    }
}

/// <summary>
/// A player who grows units, and a neighbour with the same things who must never notice. Every step is checked for what always
/// holds: the answer shows the same as asking anew, and after a refusal nothing at all is different.
/// </summary>
internal sealed class Grower : IDisposable
{
    private readonly TestServer server;
    private readonly TestClient theirPhone;
    private readonly Guid them;
    private readonly string theirState;

    private Grower(TestServer server, Guid me, TestClient phone, Guid them, TestClient theirPhone, long theirUnit, string theirState) =>
        (this.server, Me, Phone, this.them, this.theirPhone, TheirUnit, this.theirState) = (server, me, phone, them, theirPhone, theirUnit, theirState);

    public Guid Me { get; }

    public TestClient Phone { get; }

    /// <summary>A "ua" of the neighbour.</summary>
    public long TheirUnit { get; }

    public IGrowthService Growth => Phone.Service<IGrowthService>();

    public static async Task<Grower> NewAsync(TestServer server, params (string Item, long Count)[] goods)
    {
        var (me, them) = (await server.NewPlayerAsync(), await server.NewPlayerAsync());
        var (phone, theirPhone) = (server.Connect(me.Token), server.Connect(them.Token));
        Gift[] gifts = [.. goods.Select(line => Gift.Goods(line.Item, line.Count))];
        await phone.GiveAsync(gifts);
        var theirs = await theirPhone.GiveAsync([Gift.Unit("ua", 4), .. gifts]);
        return new(server, me.Id, phone, them.Id, theirPhone, theirs.Lines[0].Unit!.Id, await StateAsync(server, them.Id, theirPhone));
    }

    /// <summary>All that the player has, and how often anything was written down for them.</summary>
    public Task<string> StateAsync() => StateAsync(server, Me, Phone);

    public async Task<long> UnitAsync(string kind, GrowthState state)
    {
        var id = (await Phone.GiveAsync(Gift.Unit(kind, 1))).Lines.Single().Unit!.Id;
        await SetAsync(id, state);
        return id;
    }

    public Task SetAsync(long unit, GrowthState state) => BoxSamples.ChangeAsync(server, Me, (box, change, request) => box.SaveAsync(change, request, "Test", unit, state));

    public async Task<GrowthInfo> LookAsync(long unit) => await Growth.GetGrowth(new() { UnitId = unit });

    /// <param name="duplicate">The one that the step uses up. 0: none.</param>
    public async Task<string> SeenAsync(long unit, long duplicate = 0) =>
        duplicate == 0 ? (await LookAsync(unit)).Seen : (await Growth.GetLimitBreakPreview(Break(unit, "", BreakWith.Duplicate, duplicate))).Seen;

    public async Task<long> HasAsync(string item) => (await Phone.Service<IWalletService>().GetWallet()).Items.SingleOrDefault(line => line.Item == item)?.Count ?? 0;

    public async Task<GrowthReply> LevelUpAsync(long unit, params (string Item, long Count)[] items) => await DoneAsync(Growth.LevelUp(LevelUp(unit, await SeenAsync(unit), items)));

    public async Task<GrowthReply> BreakAsync(long unit, BreakWith with, long duplicate = 0) => await DoneAsync(Growth.LimitBreak(Break(unit, await SeenAsync(unit, duplicate), with, duplicate)));

    /// <summary>The mark of the preview of this same request goes into it.</summary>
    public async Task<LimitBreakRequest> SeeAsync(LimitBreakRequest request)
    {
        request.Seen = (await Growth.GetLimitBreakPreview(request)).Seen;
        return request;
    }

    public Task<int> GrownAsync() => GrowthContent.GrownAsync(server.Database, Me);

    public async Task<GrowthReply> BoostAsync(long unit, string item, int count) => await DoneAsync(Growth.Boost(Boost(unit, await SeenAsync(unit), item, count)));

    public async Task<GrowthPreview> PreviewAsync(IGrowthRequest step) => step switch
    {
        LevelUpRequest request => await Growth.GetLevelUpPreview(request),
        EvolveRequest request => await Growth.GetEvolvePreview(request),
        AwakenRequest request => await Growth.GetAwakenPreview(request),
        AscendRequest request => await Growth.GetAscendPreview(request),
        LimitBreakRequest request => await Growth.GetLimitBreakPreview(request),
        BoostRequest request => await Growth.GetBoostPreview(request),
        _ => throw new ArgumentOutOfRangeException(nameof(step)),
    };

    public async Task<GrowthReply> RunAsync(IGrowthRequest step) => step switch
    {
        LevelUpRequest request => await Growth.LevelUp(request),
        EvolveRequest request => await Growth.Evolve(request),
        AwakenRequest request => await Growth.Awaken(request),
        AscendRequest request => await Growth.Ascend(request),
        LimitBreakRequest request => await Growth.LimitBreak(request),
        BoostRequest request => await Growth.Boost(request),
        _ => throw new ArgumentOutOfRangeException(nameof(step)),
    };

    /// <summary>
    /// Looks at a step, which changes nothing, and then takes it with the mark that the preview gave. Both say the same, a
    /// refusal too. Returns the code of the refusal, or null.
    /// </summary>
    public async Task<string?> LookThenStepAsync(Func<string, IGrowthRequest> make)
    {
        var before = await StateAsync();
        var look = await PreviewAsync(make("not looked at"));
        Assert.Equal(before, await StateAsync());
        var unit = make("").UnitId;
        Assert.Equal(Text(await LookAsync(unit)), Text(look.Now));
        try
        {
            var done = await RunAsync(make(look.Seen));
            Assert.Null(look.Refused);
            Assert.Empty(look.Missing);
            Assert.Equal(Text(done), Text(look.After));
            Assert.Equal(Text(await LookAsync(unit)), Text(done.Now));
            return null;
        }
        catch (RpcException refusal)
        {
            Assert.Equal(refusal.Status.Detail, look.Refused);
            Assert.Null(look.After);
            var more = GrowthRefused.Of(refusal)!;
            Assert.Equal((Show(more.Missing), Text(more.Now)), (Show(look.Missing), Text(look.Now)));
            Assert.Equal(before, await StateAsync());
            return look.Refused;
        }
    }

    public static LevelUpRequest LevelUp(long unit, string seen, params (string Item, long Count)[] items) =>
        new() { RequestId = Guid.NewGuid(), UnitId = unit, Seen = seen, Items = [.. items.Select(line => new ItemCount { Item = line.Item, Count = line.Count })] };

    public static LimitBreakRequest Break(long unit, string seen, BreakWith with, long duplicate = 0) =>
        new() { RequestId = Guid.NewGuid(), UnitId = unit, Seen = seen, With = with, DuplicateId = duplicate };

    /// <summary>Several duplicates, and stones after them.</summary>
    public static LimitBreakRequest Breaks(long unit, string seen, long[] duplicates, int stones = 0, BreakWith with = BreakWith.Duplicate) =>
        new() { RequestId = Guid.NewGuid(), UnitId = unit, Seen = seen, With = with, Duplicates = duplicates, Stones = stones };

    public static BoostRequest Boost(long unit, string seen, string item, int count) => new() { RequestId = Guid.NewGuid(), UnitId = unit, Seen = seen, Item = item, Count = count };

    /// <summary>What it answers is what one sees when looking again.</summary>
    public async Task<GrowthReply> DoneAsync(MagicOnion.UnaryResult<GrowthReply> step)
    {
        var reply = await step;
        Assert.Equal(Text(await LookAsync(reply.Now.Unit.Id)), Text(reply.Now));
        return reply;
    }

    public async Task<GrowthReply> StepAsync(long unit, TierCall call, int way = 0) => await StepAsync(unit, await SeenAsync(unit), call, way);

    public async Task<GrowthReply> StepAsync(long unit, string seen, TierCall call, int way = 0) => await DoneAsync(TierUp(unit, seen, call, way));

    public MagicOnion.UnaryResult<GrowthReply> TierUp(long unit, string seen, TierCall call, int way = 0) => call switch
    {
        TierCall.Evolve => Growth.Evolve(new() { RequestId = Guid.NewGuid(), UnitId = unit, Seen = seen, Way = way }),
        TierCall.Awaken => Growth.Awaken(new() { RequestId = Guid.NewGuid(), UnitId = unit, Seen = seen, Way = way }),
        _ => Growth.Ascend(new() { RequestId = Guid.NewGuid(), UnitId = unit, Seen = seen, Way = way }),
    };

    /// <summary>With this code, nothing changed, and what comes along is what one sees when looking.</summary>
    /// <param name="missing">For example "loaf 2, gold 1".</param>
    public async Task RefusedAsync(string code, long unit, Func<string, Task> step, string missing = "", string? seen = null)
    {
        var before = await StateAsync();
        var look = await LookAsync(unit);
        var refusal = await Assert.ThrowsAsync<RpcException>(() => step(seen ?? look.Seen));
        Assert.Equal((StatusCode.FailedPrecondition, code), (refusal.StatusCode, refusal.Status.Detail));
        var more = GrowthRefused.Of(refusal)!;
        Assert.Equal(missing, Show(more.Missing));
        Assert.Equal(Text(look), Text(more.Now));
        Assert.Equal(before, await StateAsync());
    }

    /// <summary>A malformed or impossible request, which brings nothing along.</summary>
    public async Task NonsenseAsync(StatusCode status, string code, Func<Task> step)
    {
        var before = await StateAsync();
        var refusal = await Assert.ThrowsAsync<RpcException>(step);
        Assert.Equal((status, code), (refusal.StatusCode, refusal.Status.Detail));
        Assert.Null(GrowthRefused.Of(refusal));
        Assert.Equal(before, await StateAsync());
    }

    /// <summary>At the end of a test: the neighbour is as before, every balance has its ledger, and every unit its history.</summary>
    public async Task AllIsWellAsync()
    {
        Assert.Equal(theirState, await StateAsync(server, them, theirPhone));
        Assert.Equal(0, await BoxSamples.WrongAsync(server));
        Assert.Equal(0, await ScalarAsync<long>(server.Database,
            """
            SELECT count(*) FROM (SELECT player_id, item, sum(change) AS sum FROM wallet_ledger GROUP BY 1, 2) l FULL JOIN wallet w USING (player_id, item)
            WHERE l.sum IS DISTINCT FROM w.amount AND player_id IN (@me, @them)
            """, ("me", Me), ("them", them)));
    }

    public static string Show(IEnumerable<ItemCount> items) => string.Join(", ", items.Select(line => $"{line.Item} {line.Count}"));

    public static string Text<T>(T message) => MessagePackSerializer.SerializeToJson(message);

    public void Dispose()
    {
        Phone.Dispose();
        theirPhone.Dispose();
    }

    private static async Task<string> StateAsync(TestServer server, Guid player, TestClient phone) =>
        Text(await phone.BoxAsync()) + Text(await phone.Service<IWalletService>().GetWallet()) + await ScalarAsync<string>(server.Database,
            """
            SELECT concat_ws(' ', (SELECT count(*) FROM wallet_ledger WHERE player_id = @id), (SELECT count(*) FROM box_history WHERE player_id = @id), (SELECT count(*) FROM requests WHERE player_id = @id))
            """, ("id", player));
}
