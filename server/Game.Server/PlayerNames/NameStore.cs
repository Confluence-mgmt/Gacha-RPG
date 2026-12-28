using Game.Server.Data;
using Game.Server.Social;
using Npgsql;

namespace Game.Server.PlayerNames;

/// <param name="Name">Null: support took it away.</param>
/// <param name="ChangedAt">When one name was last put in the place of another. Null: never.</param>
/// <param name="TakenKeys">Of the names that support took away from this player.</param>
public sealed record NameRow(string? Name, Guid Mark, DateTimeOffset? ChangedAt, string[] TakenKeys);

/// <summary>player_names. Written only in a change of that player, or by support under the player's lock.</summary>
public sealed class NameStore(NpgsqlDataSource database)
{
    /// <param name="command">Makes a command for the connection in use.</param>
    public static async Task<NameRow?> FindAsync(Func<string, NpgsqlCommand> command, Guid player, CancellationToken cancel)
    {
        await using var read = command("SELECT name, mark, changed_at, taken_keys FROM player_names WHERE player_id = @player");
        read.Parameters.AddWithValue("player", player);
        await using var row = await read.ExecuteReaderAsync(cancel);
        return await row.ReadAsync(cancel) ? new(row.IsDBNull(0) ? null : row.GetString(0), row.GetGuid(1), row.IsDBNull(2) ? null : row.GetFieldValue<DateTimeOffset>(2), row.GetFieldValue<string[]>(3)) : null;
    }

    /// <summary>Only those who have one.</summary>
    public static async Task<Dictionary<Guid, string>> NamesAsync(Func<string, NpgsqlCommand> command, Guid[] players, CancellationToken cancel)
    {
        await using var read = command("SELECT player_id, name FROM player_names WHERE player_id = ANY(@players) AND name IS NOT NULL");
        read.Parameters.AddWithValue("players", players);
        var found = new Dictionary<Guid, string>();
        await using var row = await read.ExecuteReaderAsync(cancel);
        while (await row.ReadAsync(cancel)) found.Add(row.GetGuid(0), row.GetString(1));
        return found;
    }

    public static async Task SaveAsync(Change change, string name, string key, DateTimeOffset? changedAt, DateTimeOffset now)
    {
        await using var save = change.Command(
            """
            INSERT INTO player_names (player_id, name, key, tag, chosen_at, changed_at) VALUES (@me, @name, @key, @tag, @now, @changed)
            ON CONFLICT (player_id) DO UPDATE SET name = @name, key = @key, mark = gen_random_uuid(), chosen_at = @now, changed_at = @changed
            """);
        save.Parameters.AddWithValue("name", name);
        save.Parameters.AddWithValue("key", key);
        save.Parameters.AddWithValue("tag", FriendReplies.Tag(change.PlayerId));
        save.Parameters.AddWithValue("now", now);
        save.Parameters.Add(new("changed", NpgsqlTypes.NpgsqlDbType.TimestampTz) { Value = (object?)changedAt ?? DBNull.Value });
        await save.ExecuteNonQueryAsync(change.Cancel);
    }

    /// <summary>For support. When the last change was stays: the next name is free, the one after it has to wait as before.</summary>
    /// <param name="mark">Of the name that was on the page. With another one nothing happens.</param>
    public static async Task<bool> TakeAwayAsync(Func<string, NpgsqlCommand> command, Guid player, Guid mark, CancellationToken cancel)
    {
        await using var take = command("UPDATE player_names SET name = NULL, key = NULL, taken_keys = array_append(taken_keys, key), mark = gen_random_uuid() WHERE player_id = @player AND mark = @mark AND name IS NOT NULL");
        take.Parameters.AddWithValue("player", player);
        take.Parameters.AddWithValue("mark", mark);
        return await take.ExecuteNonQueryAsync(cancel) == 1;
    }

    /// <summary>Everybody whose name looks like this one, with this number behind it.</summary>
    public static async Task<IReadOnlyList<Guid>> WithAsync(Func<string, NpgsqlCommand> command, string key, int tag, CancellationToken cancel)
    {
        await using var find = command("SELECT player_id FROM player_names WHERE key = @key AND tag = @tag");
        find.Parameters.AddWithValue("key", key);
        find.Parameters.AddWithValue("tag", tag);
        var found = new List<Guid>();
        await using var row = await find.ExecuteReaderAsync(cancel);
        while (await row.ReadAsync(cancel)) found.Add(row.GetGuid(0));
        return found;
    }

    /// <param name="tag">The six digits. Null: then only a name that a single player has.</param>
    public async Task<Guid?> FindAsync(string key, int? tag, CancellationToken cancel)
    {
        await using var find = database.CreateCommand($"SELECT player_id FROM player_names WHERE key = @key {(tag is null ? "" : "AND tag = @tag")} LIMIT 2");
        find.Parameters.AddWithValue("key", key);
        if (tag is { } digits) find.Parameters.AddWithValue("tag", digits);
        var found = new List<Guid>();
        await using var row = await find.ExecuteReaderAsync(cancel);
        while (await row.ReadAsync(cancel)) found.Add(row.GetGuid(0));
        return found is [var only] ? only : null;
    }
}
