using System.Diagnostics;
using System.Net;
using Game.Contracts;
using Game.Server.Hosting;
using Grpc.Core;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests;

[Collection(ServerTests.Name)]
public sealed class FloodTests(PostgresFixture postgres)
{
    [Fact]
    public async Task LoginFloodIsRefused()
    {
        // Counts, does not time: the window is a minute long.
        const int limit = 5, sent = 40;
        await using var server = await TestServer.StartAsync(
            await postgres.NewDatabaseAsync(), ("Game:LoginsPerMinutePerAddress", limit.ToString()));
        var player = await server.NewPlayerAsync();
        using var phone = server.Connect(player.Token);

        var results = await Task.WhenAll(Enumerable.Range(0, sent).Select(async _ =>
        {
            try
            {
                await phone.Account.Login(new LoginRequest { RequestId = Guid.NewGuid(), DeviceSecret = TestServer.NewSecret() });
                return "";
            }
            catch (RpcException e)
            {
                return $"{e.StatusCode} {e.Status.Detail}";
            }
        }));

        var refused = results.Count(r => r == $"{StatusCode.ResourceExhausted} {ErrorCodes.TooManyRequests}");
        var made = results.Count(r => r == "");
        Assert.Equal(sent, refused + made);
        Assert.InRange(made, 1, 2 * limit); // two, in case a minute ends in the middle
        Assert.Equal(1 + made, await ScalarAsync<long>(server.Database, "SELECT count(*) FROM players"));

        // Whoever is playing notices nothing.
        Assert.Equal(player.Id, (await phone.Player.GetState()).PlayerId);
    }

    [Fact]
    public async Task OnePlayerCannotUseUpTheServer()
    {
        await using var server = await TestServer.StartAsync(await postgres.NewDatabaseAsync(), ("Game:ChangesAtOncePerPlayer", "1"));
        var (a, b) = (await server.NewPlayerAsync(), await server.NewPlayerAsync());
        using var phoneA = server.Connect(a.Token);
        using var phoneB = server.Connect(b.Token);

        // Somebody holds A's lock, so A's calls pile up: 1 runs, 4 wait, the rest are refused at once.
        await using var source = Npgsql.NpgsqlDataSource.Create(server.Database);
        await using var holder = await source.OpenConnectionAsync();
        await using var hold = await holder.BeginTransactionAsync();
        await using (var take = holder.CreateCommand())
        {
            take.CommandText = "SELECT 1 FROM players WHERE id = @id FOR UPDATE";
            take.Parameters.AddWithValue("id", a.Id);
            await take.ExecuteNonQueryAsync();
        }
        var calls = Enumerable.Range(0, 10).Select(_ => Try(phoneA)).ToList();
        for (var i = 0; i < 5; i++)
        {
            var refused = await Task.WhenAny(calls);
            Assert.Equal(StatusCode.ResourceExhausted, await refused);
            calls.Remove(refused);
        }
        Assert.Equal(StatusCode.OK, await Try(phoneB));

        await hold.RollbackAsync();
        Assert.All(await Task.WhenAll(calls), status => Assert.Equal(StatusCode.OK, status));
        Assert.Equal(6, (await phoneA.Player.GetState()).PlayerRank);

        static async Task<StatusCode> Try(TestClient phone)
        {
            try
            {
                await phone.Test.AddRank(new AddRankRequest { RequestId = Guid.NewGuid(), Amount = 1 });
                return StatusCode.OK;
            }
            catch (RpcException e)
            {
                return e.StatusCode;
            }
        }
    }

    [Fact]
    public async Task ManyCallsOfOnePlayerAreRefused()
    {
        await using var server = await TestServer.StartAsync(await postgres.NewDatabaseAsync(), ("Game:CallsPerSecondPerPlayer", "5"));
        var (a, b) = (await server.NewPlayerAsync(), await server.NewPlayerAsync());
        using var hostile = server.Raw();
        var clock = Stopwatch.StartNew();
        // Unreadable ones count too.
        var answers = await Task.WhenAll(Enumerable.Range(0, 200).Select(_ => hostile.SendAsync(RawCall.GetState, [1], a.Token)));

        var let = answers.Count(answer => answer == "3 bad_request");
        Assert.Equal(200, let + answers.Count(answer => answer == "8 too_many_requests"));
        Assert.InRange(let, 10, 10 + 5 * ((int)clock.Elapsed.TotalSeconds + 1)); // ten at once, then five a second
        using var phone = server.Connect(b.Token);
        Assert.Equal(b.Id, (await phone.Player.GetState()).PlayerId);
    }

    [Fact]
    public async Task LoginsCannotUseUpTheDatabase()
    {
        await using var server = await TestServer.StartAsync(await postgres.NewDatabaseAsync(), ("Game:LoginsAtOnce", "1"));
        var player = await server.NewPlayerAsync();
        using var phone = server.Connect(player.Token);
        await using var hold = await LockLoginsAsync(server, "SHARE"); // logins wait, reading goes on

        var calls = Enumerable.Range(0, 10).Select(async _ =>
        {
            try
            {
                await server.NewPlayerAsync();
                return StatusCode.OK;
            }
            catch (RpcException e)
            {
                return e.StatusCode;
            }
        }).ToList();
        await RefusedAtOnce(calls, 5, StatusCode.ResourceExhausted); // 1 runs, 4 wait
        Assert.Equal(player.Id, (await phone.Player.GetState()).PlayerId);

        await hold.DisposeAsync();
        Assert.All(await Task.WhenAll(calls), status => Assert.Equal(StatusCode.OK, status));
    }

    [Fact]
    public async Task MadeUpTokensCannotUseUpTheDatabase()
    {
        await using var server = await TestServer.StartAsync(await postgres.NewDatabaseAsync(), ("Game:SessionLookupsAtOnce", "1"));
        using var hostile = server.Raw();
        await using var hold = await LockLoginsAsync(server, "ACCESS EXCLUSIVE");
        var calls = Enumerable.Range(0, 70).Select(_ => hostile.SendAsync(RawCall.GetState, [0xc0], new string('A', 43))).ToList();

        await RefusedAtOnce(calls, 5, "8 too_many_requests"); // 1 runs, 64 wait
        while (await Waiting() == 0) await Task.Delay(20); // the refusals can be quicker than the first one
        await Task.Delay(200);
        Assert.Equal(1, await Waiting());

        await hold.DisposeAsync();
        Assert.All(await Task.WhenAll(calls), answer => Assert.Equal("16 not_logged_in", answer));

        // By pg_locks: World.WaitingAsync says why.
        Task<long> Waiting() => ScalarAsync<long>(postgres.Shared,
            "SELECT count(DISTINCT pid) FROM pg_locks JOIN pg_stat_activity USING (pid) WHERE NOT granted AND datname = @name",
            ("name", new Npgsql.NpgsqlConnectionStringBuilder(server.Database).Database!));
    }

    private static async Task RefusedAtOnce<T>(List<Task<T>> calls, int count, T answer)
    {
        for (var i = 0; i < count; i++)
        {
            var refused = await Task.WhenAny(calls);
            Assert.Equal(answer, await refused);
            calls.Remove(refused);
        }
    }

    /// <summary>Held until it is disposed.</summary>
    private static async Task<Npgsql.NpgsqlConnection> LockLoginsAsync(TestServer server, string mode)
    {
        var connection = new Npgsql.NpgsqlConnection(server.Database + ";Pooling=false");
        await connection.OpenAsync();
        await using var take = connection.CreateCommand();
        take.CommandText = $"BEGIN; LOCK TABLE logins IN {mode} MODE";
        await take.ExecuteNonQueryAsync();
        return connection;
    }

    [Theory]
    [InlineData("203.0.113.7", "203.0.113.7")]
    [InlineData("::ffff:203.0.113.7", "203.0.113.7")]
    [InlineData("2001:db8:1:2:3:4:5:6", "20010DB800010002")]
    public void OneHomeIsOneAddress(string address, string key) => Assert.Equal(key, RateLimits.AddressKey(IPAddress.Parse(address)));
}
