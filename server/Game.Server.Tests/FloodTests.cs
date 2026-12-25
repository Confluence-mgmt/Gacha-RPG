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
        await using var server = await TestServer.StartAsync(await postgres.NewDatabaseAsync(), ("Game:CallsAtOncePerPlayer", "1"));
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

    [Theory]
    [InlineData("203.0.113.7", "203.0.113.7")]
    [InlineData("::ffff:203.0.113.7", "203.0.113.7")]
    [InlineData("2001:db8:1:2:3:4:5:6", "20010DB800010002")]
    public void OneHomeIsOneAddress(string address, string key) => Assert.Equal(key, RateLimits.AddressKey(IPAddress.Parse(address)));
}
