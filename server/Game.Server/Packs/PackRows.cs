using Game.Server.Data;
using Game.Server.Purchases;
using Npgsql;

namespace Game.Server.Packs;

/// <summary>A bought Starter Pack with its ticket.</summary>
internal sealed record StarterRow(string Offer, string? Unit, bool TakenBack)
{
    /// <summary>It can still be used.</summary>
    public bool HasTicket => this is { Unit: null, TakenBack: false };
}

/// <summary>The tables of 0038_packs.sql. The player's lock is held at every change.</summary>
internal static class PackRows
{
    private const string OfKey = "store = @store AND sandbox = @sandbox AND key = @key AND player_id = @me";

    /// <summary>All of @me, the oldest first.</summary>
    public static async Task<List<Card>> CardsAsync(Func<string, NpgsqlCommand> command, CancellationToken cancel)
    {
        await using var read = command("SELECT number, crystals, days, kept, reached, given, counted_to FROM monthly_cards WHERE player_id = @me ORDER BY number");
        var cards = new List<Card>();
        await using var row = await read.ExecuteReaderAsync(cancel);
        while (await row.ReadAsync(cancel))
            cards.Add(new(row.GetInt64(0), row.GetInt32(1), row.GetInt32(2), row.GetInt32(3), row.GetInt32(4), row.GetInt32(5), row.GetFieldValue<DateOnly>(6)));
        return cards;
    }

    public static async Task<long> CardOfAsync(Change change, StoreKey payment)
    {
        await using var read = change.Command($"SELECT number FROM monthly_cards WHERE {OfKey}");
        PurchaseRows.AddKey(read, payment);
        return await read.ExecuteScalarAsync(change.Cancel) as long? ?? throw new InvalidOperationException("A card was paid and is not there");
    }

    public static async Task AddCardAsync(Change change, StoreKey payment, int crystals, int days, DateOnly countedTo)
    {
        await using var write = change.Command(
            """
            INSERT INTO monthly_cards (player_id, store, sandbox, key, crystals, days, kept, reached, given, counted_to)
            VALUES (@me, @store, @sandbox, @key, @crystals, @days, @days, 0, 0, @to)
            """);
        PurchaseRows.AddKey(write, payment);
        write.Parameters.AddWithValue("crystals", crystals);
        write.Parameters.AddWithValue("days", days);
        write.Parameters.AddWithValue("to", countedTo);
        await OneAsync(change, write);
    }

    /// <summary>What can change of them.</summary>
    public static async Task SaveAsync(Change change, IReadOnlyList<Card> cards)
    {
        if (cards.Count == 0) return;
        await using var write = change.Command(
            """
            UPDATE monthly_cards c SET kept = n.kept, reached = n.reached, given = n.given, counted_to = @to
            FROM unnest(@numbers, @kept, @reached, @given) AS n (number, kept, reached, given) WHERE c.number = n.number AND c.player_id = @me
            """);
        write.Parameters.AddWithValue("numbers", cards.Select(card => card.Number).ToArray());
        write.Parameters.AddWithValue("kept", cards.Select(card => card.Kept).ToArray());
        write.Parameters.AddWithValue("reached", cards.Select(card => card.Reached).ToArray());
        write.Parameters.AddWithValue("given", cards.Select(card => card.Given).ToArray());
        write.Parameters.AddWithValue("to", cards[0].CountedTo);
        if (await write.ExecuteNonQueryAsync(change.Cancel) != cards.Count) throw new InvalidOperationException("A card that was just read is gone");
    }

    public static async Task<StarterRow?> StarterAsync(Func<string, NpgsqlCommand> command, CancellationToken cancel)
    {
        await using var read = command("SELECT offer, unit, taken_back FROM starter_packs WHERE player_id = @me");
        await using var row = await read.ExecuteReaderAsync(cancel);
        return await row.ReadAsync(cancel) ? new(row.GetString(0), row.IsDBNull(1) ? null : row.GetString(1), row.GetBoolean(2)) : null;
    }

    public static async Task AddStarterAsync(Change change, StoreKey payment, string offer)
    {
        await using var write = change.Command("INSERT INTO starter_packs (player_id, store, sandbox, key, offer) VALUES (@me, @store, @sandbox, @key, @offer)");
        PurchaseRows.AddKey(write, payment);
        write.Parameters.AddWithValue("offer", offer);
        await OneAsync(change, write);
    }

    public static async Task TakeBackStarterAsync(Change change, StoreKey payment, bool isBack)
    {
        await using var write = change.Command($"UPDATE starter_packs SET taken_back = @back WHERE {OfKey}");
        PurchaseRows.AddKey(write, payment);
        write.Parameters.AddWithValue("back", isBack);
        await OneAsync(change, write);
    }

    public static async Task UseTicketAsync(Change change, string unit, DateTimeOffset now)
    {
        await using var write = change.Command("UPDATE starter_packs SET unit = @unit, used_at = @now WHERE player_id = @me AND unit IS NULL AND NOT taken_back");
        write.Parameters.AddWithValue("unit", unit);
        write.Parameters.AddWithValue("now", now.ToUniversalTime());
        await OneAsync(change, write);
    }

    private static async Task OneAsync(Change change, NpgsqlCommand write)
    {
        if (await write.ExecuteNonQueryAsync(change.Cancel) != 1) throw new InvalidOperationException("A pack that was paid is not there");
    }
}
