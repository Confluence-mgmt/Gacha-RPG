using System.Buffers;
using Game.Contracts;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Tests.Linking;
using Grpc.Core;
using MessagePack;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static Game.Server.Tests.AccountChoice.ChoicePhones;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.AccountChoice;

/// <summary>A change with the locks of two players: ChangeHandler.RunWithOtherAsync.</summary>
[Collection(ServerTests.Name)]
public sealed class TwoPlayersTests(LinkServer world) : IClassFixture<LinkServer>
{
    [Fact]
    public async Task NoDeadlock()
    {
        await using var server = await world.StartAsync(("Linking:TriesPerMinutePerPlayer", "100000"), ("Linking:MostPhones", "1000"));
        var (one, ones) = await world.LinkedAsync(on: server);
        var (two, twos) = await world.LinkedAsync(on: server);
        LinkPhone[] mine = [one, await world.SignInAsync(Apple, ones, server), await world.SignInAsync(Apple, ones, server)];
        LinkPhone[] theirs = [two, await world.SignInAsync(Apple, twos, server), await world.SignInAsync(Apple, twos, server)];
        (LinkPhone Phone, string To)[] crossing = [.. mine.Select(phone => (phone, twos)), .. theirs.Select(phone => (phone, ones))];
        for (var round = 0; round < 25; round++)
        {
            // Six looks at one moment, then six switches. Nobody is refused, so nobody was ended by the database for waiting in a circle.
            var requests = new List<ChoiceLookRequest>();
            foreach (var (phone, to) in crossing) requests.Add(await phone.LookRequestAsync(to));
            var shown = await Task.WhenAll(crossing.Select(async (at, i) => await at.Phone.Choices().Look(requests[i])));
            var replies = await Task.WhenAll(crossing.Select(async (at, i) => await at.Phone.Choices().GoOn(GoOnRequest(shown[i].ChoiceId))));
            Assert.All(replies.Zip(crossing), pair => Assert.Equal(pair.Second.To == ones ? one.Id : two.Id, pair.First.PlayerId));
        }
        foreach (var phone in mine.Concat(theirs)) phone.Dispose();
    }

    /// <summary>Why there is no circle: whoever asks, the lower id comes first, and while one waits there it holds nothing of the higher one.</summary>
    [Fact]
    public async Task TheLowerIdFirst()
    {
        using var one = await world.PlayerAsync();
        using var two = await world.PlayerAsync();
        var (low, high) = (one, two);
        if (await ScalarAsync<bool>(world.Server.Database, "SELECT @a::uuid > @b::uuid", ("a", one.Id), ("b", two.Id))) (low, high) = (two, one);
        var changes = world.Server.Services.GetRequiredService<ChangeHandler>();
        foreach (var (asks, other) in new[] { (low, high), (high, low) })
        {
            await using var held = await HoldAsync(world.Server.Database, low.Id);
            var change = changes.RunWithOtherAsync(asks.Id, "Test.Two", Sent(), _ => Task.FromResult<Guid?>(other.Id),
                (mine, theirs) => Task.FromResult(((string[])[mine.PlayerId.ToString(), theirs!.PlayerId.ToString()])), default);
            await held.UntilWaitingAsync(1);
            await using (var free = await HoldAsync(world.Server.Database))
                await free.RunAsync("SELECT FROM players WHERE id = @me FOR NO KEY UPDATE NOWAIT", ("me", high.Id));
            Assert.False(change.IsCompleted);
            await held.CommitAsync();
            Assert.Equal([asks.Id.ToString(), other.Id.ToString()], await change);
        }
    }

    [Fact]
    public async Task BothAreHeldAndOneAnswerIsKept()
    {
        using var asks = await world.PlayerAsync();
        using var other = await world.PlayerAsync();
        var changes = world.Server.Services.GetRequiredService<ChangeHandler>();
        var (request, runs) = (Sent(), 0);
        async Task<string> RunAsync(Guid? with, BeginProofRequest what) => await changes.RunWithOtherAsync(asks.Id, "Test.Two", what, _ => Task.FromResult(with), async (mine, theirs) =>
        {
            runs++;
            await using var look = await HoldAsync(world.Server.Database);
            foreach (var player in new[] { asks, other })
            {
                var end = await Record.ExceptionAsync(() => look.RunAsync("SAVEPOINT s; SELECT FROM players WHERE id = @me FOR NO KEY UPDATE NOWAIT", ("me", player.Id)));
                Assert.Equal(player == asks || theirs != null, end is PostgresException { SqlState: PostgresErrorCodes.LockNotAvailable });
                if (end != null) await look.RunAsync("ROLLBACK TO SAVEPOINT s");
            }
            return theirs == null ? "alone" : "two";
        }, default);

        Assert.Equal("two", await RunAsync(other.Id, request));
        // A repeat gets the first answer, also when the other one cannot be found any more.
        Assert.Equal("two", await RunAsync(null, request));
        Assert.Equal(1, runs);
        Assert.Equal("alone", await RunAsync(null, Sent()));
        Assert.Equal("alone", await RunAsync(asks.Id, Sent()));
        Assert.Equal(0L, await ScalarAsync<long>(world.Server.Database, "SELECT count(*) FROM requests WHERE player_id = @me AND call = 'Test.Two'", ("me", other.Id)));
    }

    /// <summary>What the other one's part forgets or fails at undoes everything, as with one player.</summary>
    [Fact]
    public async Task TheOtherPartIsWaitedForToo()
    {
        using var asks = await world.PlayerAsync();
        using var other = await world.PlayerAsync();
        var changes = world.Server.Services.GetRequiredService<ChangeHandler>();
        await Assert.ThrowsAsync<RefusedException>(() => changes.RunWithOtherAsync(asks.Id, "Test.Two", Sent(), _ => Task.FromResult<Guid?>(other.Id), async (mine, theirs) =>
        {
            await using (var write = mine.Command("UPDATE players SET rank = 99 WHERE id = @me")) await write.ExecuteNonQueryAsync();
            await Record.ExceptionAsync(() => theirs!.MustSucceedAsync<int>(() => throw RefusedException.NotFound())); // caught, and still not forgiven
            return 1;
        }, default));
        Assert.Equal(1, await ScalarAsync<int>(world.Server.Database, "SELECT rank FROM players WHERE id = @me", ("me", asks.Id)));
    }

    /// <summary>As it comes in: the handler wants the bytes too.</summary>
    private static BeginProofRequest Sent() => new Wire().Create(MethodType.Unary, null).Deserialize<BeginProofRequest>(
        new ReadOnlySequence<byte>(MessagePackSerializer.Serialize(new BeginProofRequest { RequestId = Guid.NewGuid() })))!;
}
