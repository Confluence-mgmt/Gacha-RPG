using System.Text.Json;
using Game.Contracts;
using Game.Server.Box;
using Game.Server.Data;
using Game.Server.Growth;
using Game.Server.Wallet;
using Npgsql;

namespace Game.Server.Shops;

/// <summary>What the rules ask about a player.</summary>
/// <param name="Bought">For each line and day one row.</param>
/// <param name="Grown">Of each unit in the box how far its copies are.</param>
public sealed record ShopState(IReadOnlyDictionary<string, long> Things, IReadOnlyList<Bought> Bought, IReadOnlyDictionary<string, Grown> Grown)
{
    /// <summary>"held" of the rules: of everything that is counted, and the places in the box that were bought.</summary>
    public long Held(string item) => Things.GetValueOrDefault(item);
}

/// <summary>The only SQL that writes purchases, leftovers, and the places in the box that a player bought.</summary>
internal static class ShopStore
{
    // One statement, so that the page sees one moment: never the purchase without what it cost.
    private const string State =
        """
        SELECT 0, item, NULL::date, amount, 0 FROM wallet WHERE player_id = @me
        UNION ALL SELECT 1, line, day, sum(count)::bigint, 0 FROM shop_purchases WHERE player_id = @me GROUP BY line, day
        UNION ALL SELECT 2, unit, NULL, max(breaks), max(tier) FROM units WHERE player_id = @me GROUP BY unit
        UNION ALL SELECT 0, @units, NULL, unit_places_bought, 0 FROM players WHERE id = @me
        UNION ALL SELECT 0, @items, NULL, item_places_bought, 0 FROM players WHERE id = @me
        """;

    /// <summary>Under the player's lock.</summary>
    public static async Task<ShopState> LoadAsync(Change change)
    {
        await using var read = change.Command(State);
        return await ReadAsync(read, change.Cancel);
    }

    /// <summary>Only to show it.</summary>
    public static async Task<ShopState> LookAsync(NpgsqlDataSource database, Guid player, CancellationToken cancel)
    {
        await using var read = database.CreateCommand(State);
        read.Parameters.AddWithValue("me", player);
        return await ReadAsync(read, cancel);
    }

    /// <param name="before">How many of this line the player bought before, ever. Two purchases with the same number break a key of the table.</param>
    public static async Task SaveAsync(Change change, IChangeRequest request, ShopOrder order, ShopChange done, long before)
    {
        await using (var save = change.Command(
            """
            INSERT INTO shop_purchases (player_id, id, request_id, shop, line, seen, day, count, bought_before, costs, gives)
            SELECT @me, coalesce(max(id), 0) + 1, @request, @shop, @line, @seen, @day, @count, @before, @costs::jsonb, @gives::jsonb FROM shop_purchases WHERE player_id = @me
            """))
        {
            save.Parameters.AddWithValue("request", request.RequestId);
            save.Parameters.AddWithValue("shop", order.Shop);
            save.Parameters.AddWithValue("line", done.Bought.Line);
            save.Parameters.AddWithValue("seen", order.Mark);
            save.Parameters.AddWithValue("day", done.Bought.Day);
            save.Parameters.AddWithValue("count", done.Bought.Count);
            save.Parameters.AddWithValue("before", before);
            save.Parameters.AddWithValue("costs", JsonSerializer.Serialize(done.Costs));
            save.Parameters.AddWithValue("gives", JsonSerializer.Serialize(done.Gives));
            await save.ExecuteNonQueryAsync(change.Cancel);
        }

        var (units, items) = (Places(ShopsItems.UnitPlaces), Places(ShopsItems.ItemPlaces));
        if (units + items == 0) return;
        await using var more = change.Command(
            "UPDATE players SET unit_places_bought = unit_places_bought + @units, item_places_bought = item_places_bought + @items WHERE id = @me");
        more.Parameters.AddWithValue("units", units);
        more.Parameters.AddWithValue("items", items);
        await more.ExecuteNonQueryAsync(change.Cancel);

        int Places(string item) => checked((int)done.Gives.Where(gain => gain.Item == item).Sum(gain => gain.Count));
    }

    public static async Task SaveAsync(Change change, IChangeRequest request, Leftover turned, DateOnly day, long mail, DateTimeOffset now)
    {
        await using var save = change.Command(
            """
            INSERT INTO event_leftovers (player_id, event, day, request_id, took, took_count, gave, gave_count, mail_id, created_at)
            VALUES (@me, @event, @day, @request, @took, @tookCount, @gave, @gaveCount, @mail, @now)
            """);
        save.Parameters.AddWithValue("event", turned.Event);
        save.Parameters.AddWithValue("day", day);
        save.Parameters.AddWithValue("request", request.RequestId);
        save.Parameters.AddWithValue("took", turned.Takes.Item);
        save.Parameters.AddWithValue("tookCount", turned.Takes.Count);
        save.Parameters.AddWithValue("gave", turned.Gives.Item);
        save.Parameters.AddWithValue("gaveCount", turned.Gives.Count);
        save.Parameters.AddWithValue("mail", mail);
        save.Parameters.AddWithValue("now", now.ToUniversalTime());
        await save.ExecuteNonQueryAsync(change.Cancel);
    }

    /// <summary>The newest first.</summary>
    public static async Task<LeftoverInfo[]> LeftoversAsync(NpgsqlDataSource database, Guid player, int most, CancellationToken cancel)
    {
        await using var read = database.CreateCommand(
            """
            SELECT event, took, took_count, gave, gave_count, mail_id, created_at FROM event_leftovers
            WHERE player_id = @me ORDER BY created_at DESC, mail_id DESC LIMIT @most
            """);
        read.Parameters.AddWithValue("me", player);
        read.Parameters.AddWithValue("most", most);
        await using var row = await read.ExecuteReaderAsync(cancel);
        var list = new List<LeftoverInfo>();
        while (await row.ReadAsync(cancel))
            list.Add(new()
            {
                Event = row.GetString(0),
                Took = new() { Item = row.GetString(1), Count = row.GetInt64(2) },
                Gave = new() { Item = row.GetString(3), Count = row.GetInt64(4) },
                MailId = row.GetInt64(5),
                AtMs = row.GetFieldValue<DateTimeOffset>(6).ToUnixTimeMilliseconds(),
            });
        return [.. list];
    }

    private static async Task<ShopState> ReadAsync(NpgsqlCommand read, CancellationToken cancel)
    {
        read.Parameters.AddWithValue("units", ShopsItems.UnitPlaces);
        read.Parameters.AddWithValue("items", ShopsItems.ItemPlaces);
        var (things, bought, grown) = (new Dictionary<string, long>(StringComparer.Ordinal), new List<Bought>(), new Dictionary<string, Grown>(StringComparer.Ordinal));
        await using var row = await read.ExecuteReaderAsync(cancel);
        while (await row.ReadAsync(cancel))
        {
            if (row.GetInt32(0) == 2) grown.Add(row.GetString(1), new((int)row.GetInt64(3), (UnitTier)row.GetInt32(4)));
            else if (row.GetInt32(0) == 1) bought.Add(new(row.GetString(1), row.GetFieldValue<DateOnly>(2), row.GetInt64(3)));
            else things.Add(row.GetString(1), row.GetInt64(3));
        }
        // Prices and goods say crystals and never which kind, as in PlayerBox.HeldAsync.
        var (paid, free) = (things.GetValueOrDefault(WalletItems.CrystalsPaid), things.GetValueOrDefault(WalletItems.CrystalsFree));
        things[WalletItems.Crystals] = paid > long.MaxValue - free ? long.MaxValue : paid + free;
        return new(things, bought, grown);
    }
}
