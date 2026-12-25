using Game.Contracts;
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

    [Fact]
    public async Task ReturnsNewestConfigVersion()
    {
        await using var server = await TestServer.StartAsync(await postgres.NewDatabaseAsync());
        using var phone = server.Connect((await server.NewPlayerAsync()).Token);
        await ExecuteAsync(server.Database, "DELETE FROM config_versions"); // the server published its own when it started
        var none = await phone.Player.GetConfigVersion();
        Assert.Equal((0, ""), (none.Version, none.ContentHash));

        await ExecuteAsync(server.Database,
            "INSERT INTO config_versions (version, content_hash) VALUES (2, sha256('two')), (1, sha256('one'))");
        var newest = await phone.Player.GetConfigVersion();
        Assert.Equal((2, "3fc4ccfe745870e2c0d99f71f30ff0656c8dedd41cc1d7d3d376b0dbe685e2f3"), (newest.Version, newest.ContentHash));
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
