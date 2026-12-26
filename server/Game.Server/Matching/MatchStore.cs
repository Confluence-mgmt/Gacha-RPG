using System.Text.Json;
using Game.Contracts;
using Game.Server.Configs;
using Game.Server.Data;
using Npgsql;

namespace Game.Server.Matching;

/// <param name="Unit">BattleUnit as JSON.</param>
internal sealed record Lender(Guid Player, int Power, DateTimeOffset SavedAt, string Unit);

/// <summary>The only SQL for match_lenders, and the blocks among many players at once.</summary>
internal static class MatchStore
{
    /// <summary>The newest of those who fit. One group needs three of them at most, and chance picks.</summary>
    private const int MostLenders = 100;

    /// <summary>Whom these players have blocked, each on their own side.</summary>
    /// <param name="command">Makes a command for the connection in use.</param>
    /// <param name="among">Only blocks of these. Null: all.</param>
    public static async Task<ILookup<Guid, Guid>> BlocksAsync(
        Func<string, NpgsqlCommand> command, IReadOnlyCollection<Guid> players, IReadOnlyCollection<Guid>? among, CancellationToken cancel)
    {
        await using var read = command("SELECT player_id, other_id FROM friend_blocks WHERE player_id = ANY(@players) AND (@all OR other_id = ANY(@among))");
        read.Parameters.AddWithValue("players", players.ToArray());
        read.Parameters.AddWithValue("all", among is null);
        read.Parameters.AddWithValue("among", (among ?? []).ToArray());
        await using var row = await read.ExecuteReaderAsync(cancel);
        var blocks = new List<(Guid One, Guid Other)>();
        while (await row.ReadAsync(cancel)) blocks.Add((row.GetGuid(0), row.GetGuid(1)));
        return blocks.ToLookup(block => block.One, block => block.Other);
    }

    /// <summary>In the change of the player whose unit it is. The newest one counts, there is never a second.</summary>
    public static async Task LendAsync(Change change, BattleUnit unit, int power, ContentHash config, DateTimeOffset now)
    {
        await using var save = change.Command(
            """
            INSERT INTO match_lenders (player_id, unit, power, config_hash, saved_at) VALUES (@me, @unit::jsonb, @power, @config, @now)
            ON CONFLICT (player_id) DO UPDATE SET unit = excluded.unit, power = excluded.power, config_hash = excluded.config_hash, saved_at = excluded.saved_at
            """);
        save.Parameters.AddWithValue("unit", JsonSerializer.Serialize(unit));
        save.Parameters.AddWithValue("power", power);
        save.Parameters.AddWithValue("config", config.ToArray());
        save.Parameters.AddWithValue("now", now.ToUniversalTime());
        await save.ExecuteNonQueryAsync(change.Cancel);
    }

    /// <summary>In the change of a player who may not play with strangers any more.</summary>
    public static async Task TakeBackAsync(Change change)
    {
        await using var remove = change.Command("DELETE FROM match_lenders WHERE player_id = @me");
        await remove.ExecuteNonQueryAsync(change.Cancel);
    }

    /// <summary>Whose unit fits by its power and its config, newest first. Who blocks whom is asked here too, or a hundred who may not could hide one who may.</summary>
    public static async Task<IReadOnlyList<Lender>> LendersAsync(
        Func<string, NpgsqlCommand> command, IReadOnlyCollection<Guid> group, long low, long high, ContentHash config, DateTimeOffset since, CancellationToken cancel)
    {
        await using var read = command(
            """
            SELECT player_id, power, saved_at, unit::text FROM match_lenders l
            WHERE config_hash = @config AND saved_at >= @since AND power BETWEEN @low AND @high AND player_id <> ALL(@group)
                AND EXISTS (SELECT FROM logins WHERE player_id = l.player_id)
                AND NOT EXISTS (SELECT FROM friend_blocks WHERE (player_id = l.player_id AND other_id = ANY(@group)) OR (other_id = l.player_id AND player_id = ANY(@group)))
            ORDER BY saved_at DESC LIMIT @most
            """);
        read.Parameters.AddWithValue("config", config.ToArray());
        read.Parameters.AddWithValue("since", since.ToUniversalTime());
        read.Parameters.AddWithValue("low", low);
        read.Parameters.AddWithValue("high", high);
        read.Parameters.AddWithValue("group", group.ToArray());
        read.Parameters.AddWithValue("most", MostLenders);
        await using var row = await read.ExecuteReaderAsync(cancel);
        var found = new List<Lender>();
        while (await row.ReadAsync(cancel)) found.Add(new(row.GetGuid(0), row.GetInt32(1), row.GetFieldValue<DateTimeOffset>(2), row.GetString(3)));
        return found;
    }
}
