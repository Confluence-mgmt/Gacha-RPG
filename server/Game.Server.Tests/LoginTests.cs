using System.Security.Cryptography;
using System.Text;
using Game.Contracts;
using Grpc.Core;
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
        var token = Convert.FromBase64String(reply.SessionToken.Replace('-', '+').Replace('_', '/') + "=");

        Assert.Equal(SHA256.HashData(request.DeviceSecret), await ScalarAsync<byte[]>(_server.Database,
            "SELECT secret_hash FROM logins WHERE player_id = @id", ("id", reply.PlayerId)));

        // Every row of every table as text: neither the secret nor the token may be in any of them, in any form.
        var dump = await ScalarAsync<string>(_server.Database,
            """
            SELECT string_agg(query_to_xml(format('SELECT * FROM %I.%I', schemaname, tablename), true, false, '')::text, '')
            FROM pg_tables WHERE schemaname = 'public'
            """);
        Assert.Contains(reply.PlayerId.ToString(), dump);
        foreach (var bytes in new[] { request.DeviceSecret, token, Encoding.UTF8.GetBytes(reply.SessionToken) })
        {
            Assert.DoesNotContain(Convert.ToHexString(bytes), dump, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(Convert.ToBase64String(bytes), dump);
        }
        Assert.DoesNotContain(reply.SessionToken, dump);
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
