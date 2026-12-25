using System.Buffers;
using Game.Contracts;
using Game.Server.Data;
using Game.Server.Hosting;
using Grpc.Core;
using MessagePack;
using Microsoft.Extensions.DependencyInjection;

namespace Game.Server.Tests;

[Collection(ServerTests.Name)]
public sealed class WireTests(PostgresFixture postgres)
{
    /// <summary>A request class got a new key, and servers of both versions run. The phone repeats the same bytes.</summary>
    [Fact]
    public async Task RepeatIsKnownByServersOfBothVersions()
    {
        var id = Guid.NewGuid();
        var oldApp = MessagePackSerializer.Serialize(new OldRequest { RequestId = id, Amount = 5 });
        var newApp = MessagePackSerializer.Serialize(new NewRequest { RequestId = id, Amount = 5, Extra = 1 });
        foreach (var sent in new[] { oldApp, newApp })
        {
            await SameAsync(OnOldServer(sent), OnNewServer(sent));
            await SameAsync(OnNewServer(sent), OnOldServer(sent));
        }

        // Also when the server that sees it does not know the key that differs.
        var e = await Assert.ThrowsAsync<RefusedException>(() => SameAsync(OnNewServer(oldApp), OnOldServer(newApp)));
        Assert.Equal(ErrorCodes.RequestIdReused, e.Message);
    }

    [Fact]
    public void CopyOfARequestIsNotAccepted() =>
        Assert.Throws<InvalidOperationException>(() => Wire.ReceivedHash(new OldRequest { RequestId = Guid.NewGuid() }));

    /// <summary>Runs the first, then the second as its repeat, for a new player. Throws when it is not taken for one.</summary>
    private async Task SameAsync(Func<ChangeHandler, Guid, Task<int>> first, Func<ChangeHandler, Guid, Task<int>> second)
    {
        var player = await postgres.Server.NewPlayerAsync();
        var changes = postgres.Server.Services.GetRequiredService<ChangeHandler>();
        Assert.Equal(6, await first(changes, player.Id));
        Assert.Equal(6, await second(changes, player.Id));
        using var phone = postgres.Server.Connect(player.Token);
        Assert.Equal(6, (await phone.Player.GetState()).PlayerRank);
    }

    private static Func<ChangeHandler, Guid, Task<int>> OnOldServer(byte[] sent) => On<OldRequest>(sent);

    private static Func<ChangeHandler, Guid, Task<int>> OnNewServer(byte[] sent) => On<NewRequest>(sent);

    private static Func<ChangeHandler, Guid, Task<int>> On<T>(byte[] sent) where T : class, IChangeRequest => (changes, player) =>
        changes.RunAsync(player, "Test.Versions", new Wire().Create(MethodType.Unary, null).Deserialize<T>(new ReadOnlySequence<byte>(sent)),
            async change =>
            {
                await using var add = change.Command("UPDATE players SET rank = rank + 5 WHERE id = @me RETURNING rank");
                return (int)(await add.ExecuteScalarAsync())!;
            }, default);
}

[MessagePackObject]
public sealed class OldRequest : IChangeRequest
{
    [Key(0)] public Guid RequestId { get; set; }
    [Key(1)] public int Amount { get; set; }
}

[MessagePackObject]
public sealed class NewRequest : IChangeRequest
{
    [Key(0)] public Guid RequestId { get; set; }
    [Key(1)] public int Amount { get; set; }
    [Key(2)] public int Extra { get; set; }
}
