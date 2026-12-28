using Game.Server.Data;
using Game.Server.Purchases;
using Npgsql;

namespace Game.Server.Refunds;

/// <summary>The tables of 0036_refunds.sql inside a change. What the job does is in RefundJob.</summary>
internal static class RefundRows
{
    private const string OfKey = "WHERE store = @store AND sandbox = @sandbox AND key = @key";

    /// <summary>Held until the commit, so nothing newer can be said in between.</summary>
    public static async Task<(int? Share, int? PiecesLeft, int Turn, int DoneTurn)> HoldAsync(Change change, StoreKey key)
    {
        await using var read = Command(change, key, $"SELECT share, pieces_left, turn, done_turn FROM refunds {OfKey} FOR UPDATE");
        await using var row = await read.ExecuteReaderAsync(change.Cancel);
        if (!await row.ReadAsync(change.Cancel)) throw new InvalidOperationException("A refund that was just read is gone");
        return (row.IsDBNull(0) ? null : row.GetInt32(0), row.IsDBNull(1) ? null : row.GetInt32(1), row.GetInt32(2), row.GetInt32(3));
    }

    public static async Task DoneAsync(Change change, StoreKey key, int turn)
    {
        await using var write = Command(change, key, $"UPDATE refunds SET done_turn = @turn, tries = 0 {OfKey}");
        write.Parameters.AddWithValue("turn", turn);
        await OneAsync(change, write);
    }

    /// <summary>What was taken for this purchase and not undone, the oldest first.</summary>
    public static async Task<List<(Guid Id, long Crystals)>> StandingAsync(Change change, StoreKey key)
    {
        await using var read = Command(change, key, $"SELECT id, crystals FROM refund_parts {OfKey} AND player_id = @me AND undone_at IS NULL ORDER BY number");
        var parts = new List<(Guid, long)>();
        await using var row = await read.ExecuteReaderAsync(change.Cancel);
        while (await row.ReadAsync(change.Cancel)) parts.Add((row.GetGuid(0), row.GetInt64(1)));
        return parts;
    }

    public static async Task TakenAsync(Change change, StoreKey key, Guid id, long crystals, DateTimeOffset now)
    {
        await using var write = Command(change, key, "INSERT INTO refund_parts (id, player_id, store, sandbox, key, crystals, taken_at) VALUES (@id, @me, @store, @sandbox, @key, @crystals, @now)");
        write.Parameters.AddWithValue("id", id);
        write.Parameters.AddWithValue("crystals", crystals);
        write.Parameters.AddWithValue("now", now.ToUniversalTime());
        await OneAsync(change, write);
    }

    public static async Task UndoneAsync(Change change, Guid id, DateTimeOffset now)
    {
        await using var write = change.Command("UPDATE refund_parts SET undone_at = @now WHERE id = @id AND player_id = @me");
        write.Parameters.AddWithValue("id", id);
        write.Parameters.AddWithValue("now", now.ToUniversalTime());
        await OneAsync(change, write);
    }

    private static NpgsqlCommand Command(Change change, StoreKey key, string sql)
    {
        var command = change.Command(sql);
        PurchaseRows.AddKey(command, key);
        return command;
    }

    private static async Task OneAsync(Change change, NpgsqlCommand write)
    {
        if (await write.ExecuteNonQueryAsync(change.Cancel) != 1) throw new InvalidOperationException("A refund that was just read is gone");
    }
}
