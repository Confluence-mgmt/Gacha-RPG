using Game.Config;
using Game.Contracts;
using Game.Server.Drops;
using Game.Server.Social;
using Npgsql;

namespace Game.Server.Rooms;

/// <summary>Who may be together in a room, and which raids there are. Reads only.</summary>
internal sealed class RoomDoor(NpgsqlDataSource database, GameConfig config, RoomRules rules, PlayerFriends friends, IGuildRooms guilds, IStageRelease release, TimeProvider clock)
{
    /// <returns>The stage of this raid, or null when nobody may fight it now.</returns>
    public Stage? StageOf(string? raid) =>
        config.Tables.RaidTable.TryFindById(raid ?? "", out var found) && config.Tables.StageTable.TryFindById(found.Stage, out var stage)
        && release.OutFrom(config, stage) <= clock.GetUtcNow() ? stage : null;

    public bool IsOpen(RoomKind kind) => kind switch
    {
        RoomKind.Code or RoomKind.Friends => true,
        RoomKind.Guild => guilds.AreOpen,
        _ => false, // Public: T-051
    };

    /// <summary>
    /// Whether this player may sit down with these people. It never says who or what stands in the way, and it asks the same number
    /// of questions for a room that is not there: else the time of the answer would give a block away.
    /// </summary>
    /// <param name="host">Null: there is no such room.</param>
    public async Task<bool> MayMeetAsync(Guid player, RoomKind kind, Guid? host, IReadOnlyCollection<Guid> people, CancellationToken cancel)
    {
        await using var connection = await database.OpenConnectionAsync(cancel);
        var command = Commands(connection, player);
        var isFine = host is not null;
        for (var i = 0; i < rules.Units - 1; i++)
            isFine &= !await friends.IsBlockedAsync(command, player, people.ElementAtOrDefault(i) is var other && other != default ? other : Guid.NewGuid(), cancel);
        if (!isFine) return false;
        return kind switch
        {
            RoomKind.Friends => await friends.AreFriendsAsync(command, player, host!.Value, cancel),
            RoomKind.Guild => await guilds.MayMeetAsync(command, host!.Value, player, cancel),
            RoomKind.Public => false,
            _ => true,
        };
    }

    /// <summary>
    /// Two of a room who must not fight together after all: one has blocked the other since they sat down. The answer is who has to
    /// go, never the host.
    /// </summary>
    public async Task<Guid?> ApartAsync(FightOrder order, CancellationToken cancel)
    {
        if (order.Fighters.Count < 2) return null;
        await using var connection = await database.OpenConnectionAsync(cancel);
        var command = Commands(connection, order.Payer);
        Guid[] people = [order.Payer, .. order.Fighters.Select(fighter => fighter.Player).Where(player => player != order.Payer)];
        for (var later = 1; later < people.Length; later++)
            for (var first = 0; first < later; first++)
                if (await friends.IsBlockedAsync(command, people[first], people[later], cancel)) return people[later];
        return null;
    }

    /// <summary>Which player this entry of the list of friends is. Null: none.</summary>
    public async Task<Guid?> FriendAsync(Guid player, Guid entry, CancellationToken cancel)
    {
        await using var connection = await database.OpenConnectionAsync(cancel);
        return (await friends.FriendsAsync(Commands(connection, player), player, cancel)).TryGetValue(entry, out var friend) ? friend : null;
    }

    private static Func<string, NpgsqlCommand> Commands(NpgsqlConnection connection, Guid me) => sql =>
    {
        var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("me", me);
        return command;
    };
}
