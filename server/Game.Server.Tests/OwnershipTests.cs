using System.Reflection;
using Game.Contracts;
using Grpc.Core;
using MagicOnion;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests;

[Collection(ServerTests.Name)]
public sealed class OwnershipTests(PostgresFixture postgres)
{
    private readonly TestServer _server = postgres.Server;

    [Fact]
    public async Task OtherPlayerIsRefused()
    {
        var (a, b) = (await _server.NewPlayerAsync(), await _server.NewPlayerAsync());
        using var phoneA = _server.Connect(a.Token);
        using var phoneB = _server.Connect(b.Token);
        var loginOfB = await ScalarAsync<long>(_server.Database, "SELECT id FROM logins WHERE player_id = @id", ("id", b.Id));

        // A names a row of B. The answer is the same as for a row that does not exist.
        foreach (var id in new[] { loginOfB, long.MaxValue })
            await Refusal.IsAsync(StatusCode.NotFound, ErrorCodes.NotFound, async () =>
                await phoneA.Test.TouchLogin(new TouchLoginRequest { RequestId = Guid.NewGuid(), LoginId = id }));
        Assert.True(await ScalarAsync<bool>(_server.Database,
            "SELECT created_at > '2001-01-01Z' FROM logins WHERE id = @id", ("id", loginOfB)));
        await phoneB.Test.TouchLogin(new TouchLoginRequest { RequestId = Guid.NewGuid(), LoginId = loginOfB });

        Assert.Equal(a.Id, (await phoneA.Player.GetState()).PlayerId);
        Assert.Equal(b.Id, (await phoneB.Player.GetState()).PlayerId);
    }

    [Fact]
    public async Task SameRequestIdOfTwoPlayersIsTwoRequests()
    {
        var (a, b) = (await _server.NewPlayerAsync(), await _server.NewPlayerAsync());
        using var phoneA = _server.Connect(a.Token);
        using var phoneB = _server.Connect(b.Token);
        var id = Guid.NewGuid();

        // B can neither read A's answer through the id nor block A by using it first.
        Assert.Equal(6, (await phoneA.Test.AddRank(new AddRankRequest { RequestId = id, Amount = 5 })).Rank);
        Assert.Equal(3, (await phoneB.Test.AddRank(new AddRankRequest { RequestId = id, Amount = 2 })).Rank);
        Assert.Equal(6, (await phoneA.Player.GetState()).PlayerRank);
        Assert.Equal(3, (await phoneB.Player.GetState()).PlayerRank);
    }

    [Fact]
    public async Task EveryCallButLoginNeedsASession()
    {
        var player = await _server.NewPlayerAsync();
        var changed = (player.Token[0] == 'A' ? 'B' : 'A') + player.Token[1..];
        foreach (var token in new[] { null, "", "x", new string('A', 43), changed, player.Id.ToString() })
        {
            using var stranger = _server.Connect(token);
            await Refused(async () => await stranger.Player.GetState());
            await Refused(async () => await stranger.Player.GetConfigVersion());
            await Refused(async () => await stranger.Test.AddRank(new AddRankRequest { RequestId = Guid.NewGuid(), Amount = 5 }));
        }

        static Task Refused(Func<Task> call) => Refusal.IsAsync(StatusCode.Unauthenticated, ErrorCodes.NotLoggedIn, call);
    }

    /// <summary>Also holds for the calls of later tickets.</summary>
    [Fact]
    public void ContractsFollowTheRules()
    {
        var calls = typeof(IAccountService).Assembly.GetTypes()
            .Where(t => t.IsInterface && typeof(IServiceMarker).IsAssignableFrom(t))
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)).ToArray();
        Assert.NotEmpty(calls);
        foreach (var call in calls)
        {
            var name = $"{call.DeclaringType!.Name}.{call.Name}";
            var takes = call.GetParameters().Select(p => p.ParameterType).ToArray();
            var reads = call.Name.StartsWith("Get", StringComparison.Ordinal) || call.Name.StartsWith("List", StringComparison.Ordinal);
            Assert.True(reads || takes is [var only] && typeof(IChangeRequest).IsAssignableFrom(only),
                $"{name} must take one IChangeRequest, or be named Get... or List... if it changes nothing");
            Assert.True(takes.Length <= 1, $"{name}: put everything into one request class, so that a missing one is noticed");
            Assert.False(takes.SelectMany(t => t.GetProperties()).Any(p => p.Name == "PlayerId"),
                $"{name} asks for a PlayerId. The player comes from the session. Another player is called what it is, such as FriendId");
        }
    }
}
