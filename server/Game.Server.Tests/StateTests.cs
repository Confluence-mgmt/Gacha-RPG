using Game.Contracts;
using Game.Server.Configs;
using Game.Server.Players;
using Grpc.Core;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests;

[Collection(ServerTests.Name)]
public sealed class StateTests(PostgresFixture postgres)
{
    private readonly TestServer _server = postgres.Server;

    [Fact]
    public async Task ReturnsServerValue()
    {
        var player = await _server.NewPlayerAsync();
        using var phone = _server.Connect(player.Token);
        Assert.Equal(1, (await phone.Player.GetState()).PlayerRank);

        await ExecuteAsync(_server.Database, "UPDATE players SET rank = 37 WHERE id = @id", ("id", player.Id));
        var before = await Now();
        var state = await phone.Player.GetState();

        Assert.Equal((player.Id, 37), (state.PlayerId, state.PlayerRank));
        Assert.InRange(state.ServerTimeMs, before, await Now());
    }

    /// <summary>Not with the newest row: that may be of a server that runs something else.</summary>
    [Fact]
    public async Task AnswersWithTheConfigItRuns()
    {
        await using var server = await TestServer.StartAsync(await postgres.NewDatabaseAsync());
        using var phone = server.Connect((await server.NewPlayerAsync()).Token);
        await ExecuteAsync(server.Database, "INSERT INTO config_versions (version, content_hash) VALUES (3, sha256('two')), (2, sha256('one'))");

        var answer = await phone.Player.GetConfigVersion();

        Assert.Equal((1, Convert.ToHexStringLower(ServerConfig.Hash(TestConfig.Shipped))), (answer.Version, answer.ContentHash));
    }

    [Fact]
    public async Task AnswersZeroWhenNothingWasPublished()
    {
        var answer = await new PlayerService(null!, null!, ServerConfig.Load("config")).GetConfigVersion();
        Assert.Equal((0, ""), (answer.Version, answer.ContentHash));
    }

    [Fact]
    public async Task DatabaseAwayMeansTryAgain()
    {
        await using var server = await TestServer.StartAsync(await postgres.NewDatabaseAsync());
        var player = await server.NewPlayerAsync();
        using var phone = server.Connect(player.Token);
        var name = await ScalarAsync<string>(server.Database, "SELECT current_database()");
        await ExecuteAsync(postgres.Shared, $"ALTER DATABASE {name} ALLOW_CONNECTIONS false");
        await ExecuteAsync(postgres.Shared, "SELECT pg_terminate_backend(pid) FROM pg_stat_activity WHERE datname = @name", ("name", name));

        // Not "log in again": the app would throw its session away because the database was busy.
        // Twice, because the first only finds out that its old connection is gone.
        for (var i = 0; i < 2; i++)
        {
            var refusal = await Assert.ThrowsAsync<RpcException>(async () => await phone.Player.GetState());
            Assert.Equal((StatusCode.Unavailable, ErrorCodes.TryAgain), (refusal.StatusCode, refusal.Status.Detail));
        }
    }

    private Task<long> Now() => ScalarAsync<long>(_server.Database, "SELECT floor(extract(epoch FROM clock_timestamp()) * 1000)::bigint");
}
