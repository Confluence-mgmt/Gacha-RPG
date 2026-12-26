using Game.Contracts;
using Game.Server.Tests.Rooms;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Game.Server.Tests.Social;

/// <summary>The page of a guild never holds one connection to the database while it asks for another.</summary>
[Collection(ServerTests.Name)]
public sealed class GuildConnectionTests(PostgresFixture postgres)
{
    /// <summary>
    /// Everybody of a guild looks at its page at once, and the pool has one free connection. If a page needed a second one while it
    /// holds the first, no page would ever come. With many pages at once the same happens to a pool of any size.
    /// </summary>
    [Fact]
    public async Task PagesAtOnceWithASmallPool()
    {
        await using var server = await RoomServer.OnAsync(await postgres.NewDatabaseAsync() + ";Maximum Pool Size=4;Timeout=20", null);
        var players = await server.PlayersAsync(4);
        await server.GuildAsync(players);
        await players[0].DoAsync(hub => hub.Create(players[0].NewRoom("r_rats", RoomKind.Guild)));
        await server.UntilAsync(() => players[0].Room is not null);

        var pool = server.Server.Services.GetRequiredService<NpgsqlDataSource>();
        await using var first = await pool.OpenConnectionAsync();
        await using var second = await OtherAsync();
        await using var third = await OtherAsync();
        var pages = await Task.WhenAll(Enumerable.Range(0, 12).Select(i => server.GuildRoomsAsync(players[1 + i % 3])));
        Assert.All(pages, rooms => Assert.Equal(players[0].Room!.Code, Assert.Single(rooms).Code));

        ValueTask<NpgsqlConnection> OtherAsync() => server.Server.Services.GetRequiredService<NpgsqlDataSource>().OpenConnectionAsync();
    }
}
