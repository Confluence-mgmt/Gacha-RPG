using Game.Contracts;
using Game.Server.Data;
using Grpc.Core;
using MessagePack;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.DependencyInjection;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests;

/// <summary>Must-hold 4: a repeated request id never grants or charges twice.</summary>
[Collection(ServerTests.Name)]
public sealed class RequestIdTests(PostgresFixture postgres)
{
    private readonly TestServer _server = postgres.Server;

    [Fact]
    public async Task RepeatReturnsFirstAnswer()
    {
        // Two servers on one database: a lock inside one process would not be enough.
        await using var second = await TestServer.StartAsync(_server.Database);
        var player = await _server.NewPlayerAsync();
        var request = Add(5);
        request.Trouble = Trouble.Slow; // so that the others surely come while the first is at work
        var runs = TestService.Runs;

        var clients = Enumerable.Range(0, 20).Select(i => (i % 2 == 0 ? _server : second).Connect(player.Token)).ToArray();
        await Task.WhenAll(clients.Select(async c => await c.Player.GetState())); // connected before the race begins
        var answers = await Task.WhenAll(clients.Select(async c => (await c.Test.AddRank(request)).Rank));

        Assert.All(answers, rank => Assert.Equal(6, rank));
        Assert.Equal(1, TestService.Runs - runs);
        Assert.Equal(6, await Rank(player));

        // The first answer, not the state of today.
        Assert.Equal(7, (await clients[0].Test.AddRank(Add(1))).Rank);
        Assert.Equal(6, (await clients[1].Test.AddRank(request)).Rank);
        Assert.Equal(7, await Rank(player));
        foreach (var client in clients) client.Dispose();
    }

    [Fact]
    public async Task DifferentRequestsAtTheSameMomentAllCount()
    {
        var player = await _server.NewPlayerAsync();
        using var phone = _server.Connect(player.Token);
        var answers = await Task.WhenAll(Enumerable.Range(0, 20).Select(async _ => (await phone.Test.AddRank(Add(1))).Rank));

        Assert.Equal(Enumerable.Range(2, 20), answers.Order());
        Assert.Equal(21, await Rank(player));
    }

    [Theory]
    [InlineData(Trouble.Refused, StatusCode.NotFound, ErrorCodes.NotFound)]
    [InlineData(Trouble.Bug, StatusCode.Internal, ErrorCodes.Internal)]
    [InlineData(Trouble.ConnectionLost, StatusCode.Unavailable, ErrorCodes.TryAgain)]
    public async Task FailureRollsBack(Trouble trouble, StatusCode status, string code)
    {
        var player = await _server.NewPlayerAsync();
        using var phone = _server.Connect(player.Token);
        var request = Add(5);
        request.Trouble = trouble;
        var runs = TestService.Runs;

        await Refusal.IsAsync(status, code, async () => await phone.Test.AddRank(request));
        Assert.Equal(1, TestService.Runs - runs); // it did get as far as the change
        Assert.Equal(1, await Rank(player));
        Assert.Equal(0, await Remembered(player, request.RequestId));

        // The id was not used up, and no lock stayed behind.
        request.Trouble = Trouble.None;
        Assert.Equal(6, (await phone.Test.AddRank(request)).Rank);
        Assert.Equal(6, await Rank(player));
    }

    [Fact]
    public async Task FailureToRememberTheAnswerRollsBack()
    {
        await using var server = await TestServer.StartAsync(await postgres.NewDatabaseAsync());
        var player = await server.NewPlayerAsync();
        using var phone = server.Connect(player.Token);
        await ExecuteAsync(server.Database, "ALTER TABLE requests ADD CHECK (call <> 'Test.AddRank')");

        await Refusal.IsAsync(StatusCode.Internal, ErrorCodes.Internal, async () => await phone.Test.AddRank(Add(5)));
        Assert.Equal(1, (await phone.Player.GetState()).PlayerRank);
    }

    [Fact]
    public async Task AnswerSurvivesARestart()
    {
        var database = await postgres.NewDatabaseAsync();
        var request = Add(5);
        TestPlayer player;
        await using (var server = await TestServer.StartAsync(database))
        {
            player = await server.NewPlayerAsync();
            using var phone = server.Connect(player.Token);
            await phone.Test.AddRank(request); // done, but say the answer never reached the phone
        }

        await using var next = await TestServer.StartAsync(database);
        using var again = next.Connect(player.Token);
        Assert.Equal(6, (await again.Test.AddRank(request)).Rank);
        Assert.Equal(6, (await again.Player.GetState()).PlayerRank);
    }

    [Fact]
    public async Task ReusedIdWithOtherContentIsRefused()
    {
        var player = await _server.NewPlayerAsync();
        using var phone = _server.Connect(player.Token);
        var request = Add(5);
        await phone.Test.AddRank(request);

        await Refusal.IsAsync(StatusCode.AlreadyExists, ErrorCodes.RequestIdReused, async () =>
            await phone.Test.AddRank(new AddRankRequest { RequestId = request.RequestId, Amount = 6 }));
        await Refusal.IsAsync(StatusCode.AlreadyExists, ErrorCodes.RequestIdReused, async () =>
            await phone.Test.TouchLogin(new TouchLoginRequest { RequestId = request.RequestId, LoginId = 5 }));
        Assert.Equal(6, await Rank(player));
    }

    [Fact]
    public async Task ReusedIdForAnotherCallIsRefused()
    {
        var player = await _server.NewPlayerAsync();
        using var hostile = _server.Raw();
        var bytes = MessagePackSerializer.Serialize(new TouchLoginRequest { RequestId = Guid.NewGuid(), LoginId = 5 });

        // The very same bytes, sent to another call.
        Assert.Equal("0", await hostile.SendAsync(RawCall.AddRank, bytes, player.Token));
        Assert.Equal("6 request_id_reused", await hostile.SendAsync("/ITestService/TouchLogin", bytes, player.Token));
    }

    [Fact]
    public async Task EmptyIdIsRefused()
    {
        var player = await _server.NewPlayerAsync();
        using var phone = _server.Connect(player.Token);
        await Refusal.IsAsync(StatusCode.InvalidArgument, ErrorCodes.BadRequest, async () =>
            await phone.Test.AddRank(new AddRankRequest { Amount = 5 }));
        Assert.Equal(1, await Rank(player));
    }

    [Fact]
    public async Task IdsAreKeptForSevenDays()
    {
        var player = await _server.NewPlayerAsync();
        using var phone = _server.Connect(player.Token);
        AddRankRequest young = Add(1), old = Add(1);
        await phone.Test.AddRank(young);
        await phone.Test.AddRank(old);
        await Age(young, "6 days 23 hours");
        await Age(old, "7 days 1 hour");

        await _server.Services.GetServices<IHostedService>().OfType<RequestCleanup>().Single().RunOnceAsync(default);

        Assert.Equal(1, await Remembered(player, young.RequestId));
        Assert.Equal(0, await Remembered(player, old.RequestId));

        // More than fit into one bite.
        await ExecuteAsync(_server.Database,
            """
            INSERT INTO requests (player_id, request_id, call, fingerprint, answer, created_at)
            SELECT @id, gen_random_uuid(), 'Test.Old', sha256(''), '', now() - interval '8 days' FROM generate_series(1, 5500)
            """, ("id", player.Id));
        await _server.Services.GetServices<IHostedService>().OfType<RequestCleanup>().Single().RunOnceAsync(default);
        Assert.Equal(0, await ScalarAsync<long>(_server.Database, "SELECT count(*) FROM requests WHERE call = 'Test.Old'"));
        Assert.Equal(1, await Remembered(player, young.RequestId));

        Task Age(AddRankRequest request, string age) => ExecuteAsync(_server.Database,
            "UPDATE requests SET created_at = now() - @age::interval WHERE request_id = @id", ("age", age), ("id", request.RequestId));
    }

    private static AddRankRequest Add(int amount) => new() { RequestId = Guid.NewGuid(), Amount = amount };

    private Task<int> Rank(TestPlayer player) =>
        ScalarAsync<int>(_server.Database, "SELECT rank FROM players WHERE id = @id", ("id", player.Id));

    private Task<long> Remembered(TestPlayer player, Guid request) => ScalarAsync<long>(_server.Database,
        "SELECT count(*) FROM requests WHERE player_id = @id AND request_id = @request", ("id", player.Id), ("request", request));
}
