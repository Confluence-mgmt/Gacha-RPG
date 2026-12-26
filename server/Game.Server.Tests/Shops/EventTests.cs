using Game.Contracts;
using Game.Server.Box;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Shops;
using Game.Server.Tests.Box;
using Grpc.Core;
using Microsoft.Extensions.DependencyInjection;
using static Game.Server.Tests.PostgresFixture;
using static Game.Server.Tests.Shops.ShopContents;
using static Game.Server.Tests.Shops.ShopSamples;

namespace Game.Server.Tests.Shops;

/// <summary>The events page, and what fights earn: written down when they begin, given when they are won.</summary>
[Collection(ServerTests.Name)]
public sealed class EventTests : IClassFixture<ShopServer>, IDisposable
{
    private readonly TestServer _server;

    private readonly PostgresFixture postgres;

    public EventTests(ShopServer shops, PostgresFixture postgres) => (_server, this.postgres) = (shops.Server, postgres);

    private DateTimeOffset Now
    {
        set => _server.Clock().Now = value;
    }

    public void Dispose()
    {
        Now = Noon;
        GoLive(_server, Normal);
    }

    [Fact]
    public async Task EveryFieldOfTheAnswer()
    {
        using var player = await _server.PlayerAsync(("kaeda_token", 21), ("snowflake", 34));
        var reply = await player.Shops.GetEvents();
        Assert.Equal(Noon.ToUnixTimeMilliseconds(), reply.NowMs);
        Assert.Equal(2, reply.Events.Length);
        Assert.Equivalent(new EventInfo
        {
            Id = "kaeda_farm",
            Kind = EventKind.Unit,
            Earning = true,
            Shop = "kaeda_shop",
            Currency = "kaeda_token",
            Held = 21,
            LeftoverGold = 17,
            CurrencyPerEnergy = 0,
            Unit = "u4",
            StartsAtMs = Ms("2027-01-05T04:00Z"),
            EndsAtMs = Ms("2027-01-19T04:00Z"),
            ShopClosesAtMs = Ms(LastOfKaeda),
            Stages = [new() { Stage = "kx_1", Currency = 3 }, new() { Stage = "kx_2", Currency = 4 }, new() { Stage = "kx_boss", Currency = 11, CoopBoss = true }],
        }, reply.Events[0], strict: true);
        Assert.Equivalent(new EventInfo
        {
            Id = "snow",
            Kind = EventKind.Collection,
            Earning = true,
            Shop = "snow_shop",
            Currency = "snowflake",
            Held = 34,
            LeftoverGold = 23,
            CurrencyPerEnergy = 2,
            Unit = null,
            StartsAtMs = Ms("2027-01-06T10:30Z"),
            EndsAtMs = Ms("2027-01-20T10:30Z"),
            ShopClosesAtMs = Ms("2027-01-26T15:30Z"),
            Stages = [],
        }, reply.Events[1], strict: true);
        using var stranger = await _server.PlayerAsync();
        Assert.Equal([0L, 0L], (await stranger.Shops.GetEvents()).Events.Select(e => e.Held));
    }

    /// <summary>One tick before and at each edge.</summary>
    [Theory]
    [InlineData("2027-01-05T04:00Z", "", "kaeda_farm True")]
    [InlineData("2027-01-19T04:00Z", "kaeda_farm True, snow True", "kaeda_farm False, snow True")]
    [InlineData("2027-01-25T09:00Z", "kaeda_farm False, snow False", "snow False")]
    [InlineData("2027-02-01T09:00Z", "", "ice_fest True")]
    public async Task ItComesAndGoesAtItsMoment(string edge, string before, string after)
    {
        using var player = await _server.PlayerAsync();
        Now = At(edge).AddTicks(-1);
        Assert.Equal(before, await ShownAsync());
        Now = At(edge);
        Assert.Equal(after, await ShownAsync());

        async Task<string> ShownAsync() => string.Join(", ", (await player.Shops.GetEvents()).Events.Select(e => $"{e.Id} {e.Earning}"));
    }

    [Fact]
    public async Task AFightThatBeganInTimeIsPaidAfterTheEnd()
    {
        using var player = await _server.PlayerAsync();
        using var friend = await _server.PlayerAsync();
        using var stranger = await _server.PlayerAsync();
        var (first, room, both) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        Now = At("2027-01-19T04:00Z").AddTicks(-1);
        Assert.Equal("kaeda_farm/kaeda_token 4, snow/snowflake 18", await player.BeginAsync(first, "kx_2")); // 9 energy, 2 for each
        Assert.Equal("kaeda_farm/kaeda_token 11, snow/snowflake 30", await player.BeginAsync(room, "kx_boss", friend.Id));
        Assert.Equal("snow/snowflake 12", await player.BeginAsync(both, "farm"));

        // Another config, both events over, its shop closed: what was promised is given.
        GoLive(_server, With(SnowPlan with { LeftoverGold = 24 }));
        Now = At("2027-01-25T12:00Z");
        Assert.Equal("Goods kaeda_token 4, Goods snowflake 18", await player.WinAsync(first));
        Assert.Equal("Goods kaeda_token 11, Goods snowflake 30", await friend.WinAsync(room));
        Assert.Equal(("kaeda_token 4, snowflake 18", "kaeda_token 11, snowflake 30", ""), (await player.HasAsync(), await friend.HasAsync(), await stranger.HasAsync()));
        Assert.Equal("Test.EventWin", await ScalarAsync<string>(_server.Database, "SELECT DISTINCT reason FROM wallet_ledger WHERE player_id = @me", ("me", friend.Id)));

        // Once for each player and fight.
        await BoxSamples.RefusedAsync("events_already_paid", () => player.WinAsync(first));
        await BoxSamples.RefusedAsync("events_already_paid", () => friend.WinAsync(room));
        Assert.Equal("Goods kaeda_token 11, Goods snowflake 30", await player.WinAsync(room));
        // Somebody else's fight, and one that nobody began.
        Assert.Equal(("", ""), (await stranger.WinAsync(first), await stranger.WinAsync(Guid.NewGuid())));
        Assert.Equal("", await stranger.HasAsync());
    }

    /// <summary>Two free battles that both began before the first win: whichever is won first is it, and the other one gives nothing.</summary>
    [Fact]
    public async Task OnlyTheFirstWinOfAFreeStagePays()
    {
        using var player = await _server.PlayerAsync();
        var (one, other, paid, room) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        Assert.Equal("first snow/snowflake 12", await player.BeginAloneAsync(one, "farm", 0));
        await player.BeginAloneAsync(other, "farm", 0);
        Assert.Equal("snow/snowflake 12", await player.BeginAloneAsync(paid, "farm", 6));
        Assert.Equal("snow/snowflake 12", await player.BeginAsync(room, "farm"));

        Assert.Equal("Goods snowflake 12", await player.WinAsync(other));
        await ExecuteAsync(_server.Database, "INSERT INTO progress_stages (player_id, stage, won_at) VALUES (@me, 'farm', now()), (@me, 'story', now())", ("me", player.Id)); // as Progress/ does in that change
        Assert.Equal("", await player.WinAsync(one));
        await BoxSamples.RefusedAsync("events_already_paid", () => player.WinAsync(one));
        Assert.Equal(("Goods snowflake 12", "Goods snowflake 12"), (await player.WinAsync(paid), await player.WinAsync(room)));

        // Open and not won, another stage, or the win of somebody else: that is no win of this stage.
        using var friend = await _server.PlayerAsync();
        await ExecuteAsync(_server.Database, "INSERT INTO progress_stages (player_id, stage, won_at) VALUES (@me, 'farm', NULL), (@me, 'story', now())", ("me", friend.Id));
        var fight = Guid.NewGuid();
        await friend.BeginAloneAsync(fight, "farm", 0);
        Assert.Equal("Goods snowflake 12", await friend.WinAsync(fight));
    }

    /// <summary>
    /// What began before the switch is given, also while it is off. What begins while it is off gets nothing from it, also when it is
    /// won after. A stage that is only there for the event is closed with it, and with the whole game each is.
    /// </summary>
    [Theory]
    [InlineData("event", "snow", "kx_1", "kaeda_farm/kaeda_token 3", "Goods kaeda_token 3")]
    [InlineData("event", "snow", "farm", "", "")]
    [InlineData("event", "kaeda_farm", "farm", "snow/snowflake 12", "Goods snowflake 12")]
    [InlineData("event", "kaeda_farm", "kx_1", null, "switches_off")]
    [InlineData("event", "ice_fest", "kx_1", "kaeda_farm/kaeda_token 3, snow/snowflake 14", "Goods kaeda_token 3, Goods snowflake 14")]
    [InlineData("shop", "snow", "kx_1", "kaeda_farm/kaeda_token 3, snow/snowflake 14", "Goods kaeda_token 3, Goods snowflake 14")]
    [InlineData("all", "", "kx_1", null, "switches_maintenance")]
    [InlineData("all", "", "farm", null, "switches_maintenance")]
    public async Task AnEventThatIsOffPromisesNothing(string kind, string name, string stage, string? promised, string given)
    {
        await using var server = await StartAsync(await postgres.NewDatabaseAsync(), Noon);
        using var player = await server.PlayerAsync();
        var (before, during, after) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        await player.BeginAsync(before, "kx_1");
        await ExecuteAsync(server.Database, "INSERT INTO switches (kind, name, text) VALUES (@kind, @name, 'x')", ("kind", kind), ("name", name));

        // As a job, because that asks no gate: so this is the look of the events alone.
        IReadOnlyList<EventEarning> earns = [];
        Task BeginAsync() => FightsAsync(async (events, change) => earns = await events.BeginAsync(change, during, stage));
        if (promised is null) Assert.Equal(given, (await Assert.ThrowsAsync<RefusedException>(BeginAsync)).Message);
        else await BeginAsync();
        Assert.Equal(promised is null ? 0L : 1L, await ScalarAsync<long>(server.Database, "SELECT count(*) FROM event_fights WHERE fight_id = @fight", ("fight", during)));
        Assert.Equal(promised ?? "", Show(earns.Select(earning => new ItemCount { Item = $"{earning.Event}/{earning.Gives.Item}", Count = earning.Gives.Count })));
        IReadOnlyList<Gift> won = [];
        await FightsAsync(async (events, change) => won = await events.WonAsync(change, before));
        Assert.Equal([Gift.Goods("kaeda_token", 3), Gift.Goods("snowflake", 14)], won);

        await ExecuteAsync(server.Database, "UPDATE switches SET on_at = clock_timestamp() WHERE on_at IS NULL");
        if (promised is not null) Assert.Equal(given, await player.WinAsync(during));
        Assert.Equal("kaeda_farm/kaeda_token 3, snow/snowflake 14", await player.BeginAsync(after, "kx_1"));

        async Task FightsAsync(Func<EventEarnings, Change, Task> work)
        {
            await using var scope = server.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<ChangeHandler>().RunForJobAsync($"Test.{Guid.NewGuid()}", DateOnly.FromDateTime(Noon.UtcDateTime), player.Id, async (change, _) =>
            {
                await work(scope.ServiceProvider.GetRequiredService<EventEarnings>(), change);
                return 0;
            }, default);
        }
    }

    /// <summary>A stage of two events that are on stays open as long as one of them is.</summary>
    [Fact]
    public async Task AStageOfTwoEventsClosesWithTheLastOne()
    {
        var both = LatePlan with { Start = KaedaPlan.Start, End = KaedaPlan.End };
        await using var server = await StartAsync(await postgres.NewDatabaseAsync(), Noon, With(both));
        using var player = await server.PlayerAsync();
        Assert.Equal("kaeda_farm/kaeda_token 3, late_farm/late_token 6, snow/snowflake 14", string.Join(", ", (await player.BeginAsync(Guid.NewGuid(), "kx_1")).Split(", ").Order(StringComparer.Ordinal)));
        await OffAsync("kaeda_farm");
        Assert.Equal("late_farm/late_token 6, snow/snowflake 14", string.Join(", ", (await player.BeginAsync(Guid.NewGuid(), "kx_1")).Split(", ").Order(StringComparer.Ordinal)));
        await OffAsync("late_farm");
        await BoxSamples.RefusedAsync("switches_off", () => player.BeginAsync(Guid.NewGuid(), "kx_1"));

        Task OffAsync(string name) => ExecuteAsync(server.Database, "INSERT INTO switches (kind, name, text) VALUES ('event', @name, 'x')", ("name", name));
    }

    [Fact]
    public async Task ItIsPaidOnceWhenTwoServersHearOfTheWin()
    {
        await using var second = await StartAsync(_server.Database, Noon);
        using var player = await _server.PlayerAsync();
        using var there = player.On(second);
        var fight = Guid.NewGuid();
        await player.BeginAsync(fight, "kx_1");
        var ended = await TogetherAsync(Enumerable.Range(0, 12).Select(i => (Func<Task>)(() => (i % 2 == 0 ? player : there).WinAsync(fight))));
        Assert.Equal((1, 11), (ended.Count(how => how == "ok"), ended.Count(how => how == "events_already_paid")));
        Assert.Equal("kaeda_token 3, snowflake 14", await player.HasAsync());
    }

    /// <summary>Somebody forgot BeginAsync. The win goes through, but we must hear of it.</summary>
    [Fact]
    public async Task AWinThatNobodyBeganIsInTheLog()
    {
        var log = new LogCatcher();
        await using var server = await StartAsync(_server.Database, Noon, log: log);
        using var player = await server.PlayerAsync();
        var fight = Guid.NewGuid();
        Assert.Equal("", await player.WinAsync(fight));
        Assert.Contains(log.Lines, line => line.StartsWith("Error", StringComparison.Ordinal) && line.Contains(fight.ToString(), StringComparison.Ordinal) && line.Contains(player.Id.ToString(), StringComparison.Ordinal));
    }

    /// <summary>One that was on may say that it is over. That another one is coming, or that a stage exists at all, nobody hears.</summary>
    [Fact]
    public async Task AClosedStage()
    {
        using var player = await _server.PlayerAsync();
        var before = await EverythingAsync(_server, player.Id);
        await RefusedAsync(Noon, "not_found", "kx_new", "kx_none", "nowhere", "");
        await RefusedAsync(At("2027-01-05T04:00Z").AddTicks(-1), "not_found", "kx_1", "kx_2", "kx_boss");
        await RefusedAsync(At("2027-01-19T04:00Z"), "events_over", "kx_1", "kx_2", "kx_boss"); // the first comes back in February, the second never
        await RefusedAsync(At("2027-02-10T04:00Z").AddTicks(-1), "events_over", "kx_1");
        await RefusedAsync(At("2027-02-10T04:00Z").AddTicks(-1), "not_found", "kx_new");
        await RefusedAsync(At("2027-02-20T04:00Z"), "events_over", "kx_1", "kx_new");
        Assert.Equal(before, await EverythingAsync(_server, player.Id));

        Now = At("2027-02-10T04:00Z");
        Assert.Equal("ice_fest/ice 7, late_farm/late_token 6", await player.BeginAsync(Guid.NewGuid(), "kx_1"));
        Now = At("2027-03-01T04:00Z");
        Assert.Equal("", await player.BeginAsync(Guid.NewGuid(), "farm")); // open, but nothing is on

        async Task RefusedAsync(DateTimeOffset now, string code, params string[] stages)
        {
            Now = now;
            foreach (var stage in stages)
                await Refusal.IsAsync(code == "not_found" ? StatusCode.NotFound : StatusCode.FailedPrecondition, code, () => player.BeginAsync(Guid.NewGuid(), stage));
        }
    }

    /// <summary>A call that goes on after a refusal would store a fight without its fee, or a win without its goods.</summary>
    [Fact]
    public async Task ARefusalCannotBeCaught()
    {
        using var player = await _server.PlayerAsync();
        await Refusal.IsAsync(StatusCode.NotFound, ErrorCodes.NotFound, async () =>
            await player.Phone.Service<ITestEventFightService>().Begin(new() { Fight = Guid.NewGuid(), Stage = "kx_none", CatchesTheRefusal = true }));
        var fight = Guid.NewGuid();
        await player.BeginAsync(fight, "kx_1");
        await Refusal.IsAsync(StatusCode.Internal, ErrorCodes.Internal, () => player.BeginAsync(fight, "kx_1"));
        await Refusal.IsAsync(StatusCode.Internal, ErrorCodes.Internal, () => player.BeginAsync(Guid.Empty, "kx_1"));
        await Refusal.IsAsync(StatusCode.Internal, ErrorCodes.Internal, () => player.BeginAsync(Guid.NewGuid(), "kx_1", player.Id)); // twice in one room
        Assert.Equal(1L, await ScalarAsync<long>(_server.Database, "SELECT count(*) FROM event_fights WHERE player_id = @me", ("me", player.Id)));
    }

    /// <summary>The table does not grow for ever, and nobody else's rows are touched. RequestDays is 7.</summary>
    [Fact]
    public async Task OldFightsAreDropped()
    {
        using var player = await _server.PlayerAsync();
        using var friend = await _server.PlayerAsync();
        var (old, young) = (Guid.NewGuid(), Guid.NewGuid());
        await player.BeginAsync(old, "kx_1", friend.Id);
        Now = Noon.AddMinutes(1);
        await player.BeginAsync(young, "kx_1");
        Now = Noon.AddDays(7).AddSeconds(1);
        await player.BeginAsync(Guid.NewGuid(), "farm");
        Assert.Equal((2L, 1L), (await RowsAsync(player), await RowsAsync(friend)));
        Assert.Equal("Goods kaeda_token 3, Goods snowflake 14", await player.WinAsync(young));
        await BoxSamples.RefusedAsync("events_already_paid", () => player.WinAsync(young));
        Assert.Equal("", await player.WinAsync(old));
        Now = Noon.AddDays(8);
        Assert.Equal("Goods kaeda_token 3, Goods snowflake 14", await friend.WinAsync(old)); // late, but it is there
        await BoxSamples.RefusedAsync("events_already_paid", () => friend.WinAsync(old)); // and it is still known what became of it
        Assert.Equal("kaeda_token 3, snowflake 14", await friend.HasAsync());

        // A win drops them too, a paid one as long after it was paid.
        await player.BeginAsync(old, "farm");
        await friend.BeginAsync(young, "farm");
        await friend.BeginAsync(Guid.NewGuid(), "farm");
        Assert.Equal(3L, await RowsAsync(friend));
        Now = Noon.AddDays(15).AddSeconds(-1);
        await BoxSamples.RefusedAsync("events_already_paid", () => friend.WinAsync(old));
        Now = Noon.AddDays(15).AddSeconds(1);
        await friend.WinAsync(young);
        Assert.Equal((1L, 3L), (await RowsAsync(friend), await RowsAsync(player)));

        Task<long> RowsAsync(ShopPlayer of) => ScalarAsync<long>(_server.Database, "SELECT count(*) FROM event_fights WHERE player_id = @me", ("me", of.Id));
    }

    private static long Ms(string time) => At(time).ToUnixTimeMilliseconds();
}
