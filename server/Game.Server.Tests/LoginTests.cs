using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using Game.Contracts;
using Grpc.Core;
using Npgsql;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests;

[Collection(ServerTests.Name)]
public sealed class LoginTests(PostgresFixture postgres)
{
    private readonly TestServer _server = postgres.Server;

    [Fact]
    public async Task GuestIsStable()
    {
        var secret = TestServer.NewSecret();
        using var phone = _server.Connect();
        var first = await phone.Account.Login(Request(secret));
        var second = await phone.Account.Login(Request(secret));
        var other = await phone.Account.Login(Request(TestServer.NewSecret()));

        Assert.NotEqual(Guid.Empty, first.PlayerId);
        Assert.Equal(first.PlayerId, second.PlayerId);
        Assert.NotEqual(first.PlayerId, other.PlayerId);
    }

    [Fact]
    public async Task FirstLoginsAtTheSameMomentMakeOnePlayer()
    {
        var before = await ScalarAsync<long>(_server.Database, "SELECT count(*) FROM players");
        var secret = TestServer.NewSecret();
        var ids = await Task.WhenAll(Enumerable.Range(0, 20).Select(async _ =>
        {
            using var phone = _server.Connect();
            return (await phone.Account.Login(Request(secret))).PlayerId;
        }));

        Assert.Single(ids.Distinct());
        Assert.Equal(before + 1, await ScalarAsync<long>(_server.Database, "SELECT count(*) FROM players"));
    }

    [Fact]
    public async Task RepeatedLoginReturnsFirstAnswer()
    {
        var request = Request(TestServer.NewSecret());
        using var phone = _server.Connect();
        var first = await phone.Account.Login(request);
        var second = await phone.Account.Login(request);

        Assert.Equal((first.PlayerId, first.SessionToken, first.SessionExpiresAtMs),
            (second.PlayerId, second.SessionToken, second.SessionExpiresAtMs));
        using var loggedIn = _server.Connect(second.SessionToken);
        Assert.Equal(first.PlayerId, (await loggedIn.Player.GetState()).PlayerId);
    }

    [Fact]
    public async Task SecretIsHashed()
    {
        var request = Request(TestServer.NewSecret());
        using var phone = _server.Connect();
        var reply = await phone.Account.Login(request);
        var token = Base64Url.DecodeFromChars(reply.SessionToken);

        Assert.Equal(SHA256.HashData(request.DeviceSecret), await ScalarAsync<byte[]>(_server.Database,
            "SELECT secret_hash FROM logins WHERE player_id = @id", ("id", reply.PlayerId)));

        // Every row of every table as text, bytes as hex: neither the secret nor the token may be in any of them.
        await using var source = NpgsqlDataSource.Create(_server.Database);
        var tables = new List<string>();
        await using (var list = source.CreateCommand("SELECT format('%I', tablename) FROM pg_tables WHERE schemaname = 'public'"))
        await using (var row = await list.ExecuteReaderAsync())
            while (await row.ReadAsync()) tables.Add(row.GetString(0));
        var dump = "";
        foreach (var table in tables)
            dump += await ScalarAsync<string>(_server.Database, $"SELECT coalesce(string_agg(t::text, ' '), '') FROM {table} t");

        // The dump does show such things: the stored answer holds the player's id as text in bytes.
        Assert.Contains(Hex(Encoding.UTF8.GetBytes(reply.PlayerId.ToString())), dump);
        Assert.Contains(Hex(SHA256.HashData(token)), dump);
        foreach (var bytes in new[] { request.DeviceSecret, token })
        {
            Assert.DoesNotContain(Hex(bytes), dump);
            foreach (var text in new[] { Hex(bytes), Convert.ToHexString(bytes), Convert.ToBase64String(bytes).TrimEnd('='), Base64Url.EncodeToString(bytes) })
            {
                Assert.DoesNotContain(text, dump);
                Assert.DoesNotContain(Hex(Encoding.UTF8.GetBytes(text)), dump);
            }
        }

        static string Hex(byte[] bytes) => Convert.ToHexStringLower(bytes);
    }

    /// <summary>Whoever steals the database has the hash of the secret. That must not be enough to work out a token.</summary>
    [Fact]
    public async Task TokenFollowsFromTheSecretItself()
    {
        var request = Request(TestServer.NewSecret());
        using var phone = _server.Connect();
        var token = (await phone.Account.Login(request)).SessionToken;

        byte[] content = [.. "session"u8, .. request.RequestId.ToByteArray()];
        Assert.Equal(Base64Url.EncodeToString(HMACSHA256.HashData(request.DeviceSecret, content)), token);
        Assert.NotEqual(Base64Url.EncodeToString(HMACSHA256.HashData(SHA256.HashData(request.DeviceSecret), content)), token);
    }

    [Fact]
    public async Task NewLoginEndsTheOldSession()
    {
        var player = await _server.NewPlayerAsync();
        using var phone = _server.Connect();
        var next = await phone.Account.Login(Request(player.Secret));

        using var old = _server.Connect(player.Token);
        await Refusal.IsAsync(StatusCode.Unauthenticated, ErrorCodes.NotLoggedIn, async () => await old.Player.GetState());
        using var current = _server.Connect(next.SessionToken);
        Assert.Equal(player.Id, (await current.Player.GetState()).PlayerId);
    }

    [Fact]
    public async Task SessionEnds()
    {
        var player = await _server.NewPlayerAsync();
        using var phone = _server.Connect(player.Token);
        var hours = await ScalarAsync<double>(_server.Database,
            "SELECT extract(epoch FROM session_expires_at - now())::float8 / 3600 FROM logins WHERE player_id = @id", ("id", player.Id));
        Assert.InRange(hours, 23, 24);

        await ExecuteAsync(_server.Database,
            "UPDATE logins SET session_expires_at = now() - interval '1 second' WHERE player_id = @id", ("id", player.Id));
        await Refusal.IsAsync(StatusCode.Unauthenticated, ErrorCodes.NotLoggedIn, async () => await phone.Player.GetState());

        // An old token must not stand in the way of the next login.
        Assert.Equal(player.Id, (await phone.Account.Login(Request(player.Secret))).PlayerId);
    }

    [Fact]
    public async Task UnusableSecretsAreRefused()
    {
        using var phone = _server.Connect();
        foreach (var secret in new[] { null!, [], new byte[32], TestServer.NewSecret()[..31], [.. TestServer.NewSecret(), 1] })
            await Refusal.IsAsync(StatusCode.InvalidArgument, ErrorCodes.BadRequest, async () => await phone.Account.Login(Request(secret)));
        await Refusal.IsAsync(StatusCode.InvalidArgument, ErrorCodes.BadRequest, async () =>
            await phone.Account.Login(new LoginRequest { DeviceSecret = TestServer.NewSecret() }));
    }

    private static LoginRequest Request(byte[] secret) => new() { RequestId = Guid.NewGuid(), DeviceSecret = secret };
}
