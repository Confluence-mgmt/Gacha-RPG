using Game.Contracts;
using Npgsql;

namespace Game.Server.Purchases;

/// <summary>Stored: never change a number.</summary>
public enum StartStep
{
    /// <summary>The window of the store may be open. It holds its part of the monthly limit.</summary>
    Open = 1,
    /// <summary>The store said that it waits for cash or a parent. The same.</summary>
    Waits = 2,
    /// <summary>Nothing came, and the limit is free again. Money that comes later is booked all the same.</summary>
    Over = 3,
    Paid = 4,
}

/// <summary>Stored: never change a number.</summary>
internal enum PaymentStep
{
    Given = 1,
    /// <summary>Nothing was given and nothing goes back. Each new delivery looks at it anew.</summary>
    Held = 2,
    MoneyBack = 3,
}

/// <summary>Why a payment gave nothing. Stored: never change a number.</summary>
internal enum WhyHeld
{
    /// <summary>Our id is in it, and we never gave it to anybody.</summary>
    UnknownStart = 1,
    UnknownProduct = 2,
    /// <summary>Another offer was started than the one that was paid.</summary>
    OtherProduct = 3,
    AccountGone = 4,
    /// <summary>Nothing gives this kind of offer yet.</summary>
    NoGoods = 5,
    /// <summary>Not started with us, and the player may not have it.</summary>
    NotAllowed = 6,
    /// <summary>The player has it, and nobody can have two.</summary>
    OnlyOnce = 7,
    /// <summary>The same, but only because the player has not said an age or a country yet.</summary>
    NotKnownYet = 8,
    /// <summary>Not started with us, while buying is paused after too many refunds. It is given when that is over.</summary>
    Paused = 9,
}

/// <summary>What the store said when support put a held one away. Stored: never change a number.</summary>
internal enum WhyClosed
{
    /// <summary>The money went back.</summary>
    StoreOver = 1,
    /// <summary>It does not know the purchase any more. Nobody has said that money went back.</summary>
    StoreForgot = 2,
}

public sealed record StartRow(Guid Id, Guid Player, string Offer, long Cents, StartStep Step, DateTimeOffset StartedAt, DateTimeOffset? WaitsSince)
{
    public bool IsHeld => Step is StartStep.Open or StartStep.Waits;
}

internal sealed record PaymentRow(
    StoreKey Key, Guid Player, Guid? Start, Guid? CountId, string Product, string? Offer, int Pieces, PaymentStep Step, WhyHeld? Why,
    long Cents, long Crystals, bool Doubled, DateTimeOffset PaidAt)
{
    /// <summary>The start whose id came with it, whatever became of the payment. <see cref="Start"/> is only the one that it paid.</summary>
    public Guid? NamedStart { get; init; }

    /// <summary>Support put it away: the store says that the money went back, or does not know it any more. If it is paid after all it is judged anew.</summary>
    public bool IsClosed { get; init; }
}

/// <summary>A purchase that waits for its money, as the store told it.</summary>
/// <param name="CountId">Its number in the monthly count. Two that wait for one start have one each.</param>
/// <param name="Counts">False: its time to wait is over, or it never had one.</param>
internal sealed record WaitRow(Guid Start, Guid CountId, bool Counts);

/// <summary>The tables of 0026_purchases.sql and purchase_waits, but for what the jobs do.</summary>
internal static class PurchaseRows
{
    private const string StartColumns = "SELECT id, player_id, offer, cents, step, started_at, waits_since FROM purchase_starts";

    public static async Task<StartRow?> StartAsync(Func<string, NpgsqlCommand> command, Guid id, CancellationToken cancel)
    {
        await using var read = command(StartColumns + " WHERE id = @id");
        read.Parameters.AddWithValue("id", id);
        return (await StartsAsync(read, cancel)).SingleOrDefault();
    }

    /// <summary>Those of the player that hold a part of the limit.</summary>
    public static async Task<List<StartRow>> HeldStartsAsync(Func<string, NpgsqlCommand> command, CancellationToken cancel)
    {
        await using var read = command(StartColumns + " WHERE player_id = @me AND step IN (1, 2) ORDER BY started_at, id");
        return await StartsAsync(read, cancel);
    }

    public static async Task<long> StartsSinceAsync(Func<string, NpgsqlCommand> command, DateTimeOffset since, CancellationToken cancel)
    {
        await using var read = command("SELECT count(*) FROM purchase_starts WHERE player_id = @me AND started_at > @since");
        read.Parameters.AddWithValue("since", since.ToUniversalTime());
        return (long)(await read.ExecuteScalarAsync(cancel))!;
    }

    public static async Task AddAsync(Func<string, NpgsqlCommand> command, StartRow start, CancellationToken cancel)
    {
        await using var write = command("INSERT INTO purchase_starts (id, player_id, offer, cents, step, started_at) VALUES (@id, @me, @offer, @cents, @step, @at)");
        write.Parameters.AddWithValue("id", start.Id);
        write.Parameters.AddWithValue("offer", start.Offer);
        write.Parameters.AddWithValue("cents", start.Cents);
        write.Parameters.AddWithValue("step", (short)start.Step);
        write.Parameters.AddWithValue("at", start.StartedAt.ToUniversalTime());
        await write.ExecuteNonQueryAsync(cancel);
    }

    /// <param name="waitsSince">Null: as it was.</param>
    public static async Task MoveAsync(Func<string, NpgsqlCommand> command, Guid start, StartStep step, CancellationToken cancel, DateTimeOffset? waitsSince = null)
    {
        await using var write = command("UPDATE purchase_starts SET step = @step, waits_since = coalesce(waits_since, @since) WHERE id = @id AND player_id = @me");
        write.Parameters.AddWithValue("id", start);
        write.Parameters.AddWithValue("step", (short)step);
        write.Parameters.Add(new("since", NpgsqlTypes.NpgsqlDbType.TimestampTz) { Value = (object?)waitsSince?.ToUniversalTime() ?? DBNull.Value });
        if (await write.ExecuteNonQueryAsync(cancel) != 1) throw new InvalidOperationException("A start that was just read is gone");
    }

    public static async Task<HashSet<string>> DoubledAsync(Func<string, NpgsqlCommand> command, CancellationToken cancel)
    {
        await using var read = command("SELECT offer FROM purchase_payments WHERE player_id = @me AND doubled");
        var offers = new HashSet<string>(StringComparer.Ordinal);
        await using var row = await read.ExecuteReaderAsync(cancel);
        while (await row.ReadAsync(cancel)) offers.Add(row.GetString(0));
        return offers;
    }

    /// <summary>Marked on the admin page. Those in the settings are beside it.</summary>
    public static async Task<bool> IsTesterAsync(Func<string, NpgsqlCommand> command, CancellationToken cancel)
    {
        await using var look = command("SELECT EXISTS (SELECT FROM purchase_testers WHERE player_id = @me)");
        return (bool)(await look.ExecuteScalarAsync(cancel))!;
    }

    public static async Task<PaymentRow?> PaymentAsync(Func<string, NpgsqlCommand> command, StoreKey key, CancellationToken cancel)
    {
        await using var read = command(
            """
            SELECT player_id, start_id, count_id, product, offer, pieces, step, reason, cents, crystals, doubled, paid_at, named_start, closed_at IS NOT NULL
            FROM purchase_payments WHERE store = @store AND sandbox = @sandbox AND key = @key
            """);
        AddKey(read, key);
        await using var row = await read.ExecuteReaderAsync(cancel);
        if (!await row.ReadAsync(cancel)) return null;
        return new(key, row.GetGuid(0), row.IsDBNull(1) ? null : row.GetGuid(1), row.IsDBNull(2) ? null : row.GetGuid(2), row.GetString(3),
            row.IsDBNull(4) ? null : row.GetString(4), row.GetInt32(5), (PaymentStep)row.GetInt16(6), row.IsDBNull(7) ? null : (WhyHeld)row.GetInt16(7),
            row.GetInt64(8), row.GetInt64(9), row.GetBoolean(10), row.GetFieldValue<DateTimeOffset>(11))
        { NamedStart = row.IsDBNull(12) ? null : row.GetGuid(12), IsClosed = row.GetBoolean(13) };
    }

    /// <summary>
    /// The one gate through which everything goes that a payment gives. Whoever brings the same one at the same moment waits here until the
    /// first has committed, and then finds it.
    /// </summary>
    /// <remarks>What was held is written anew, with its pieces: one can be paid back meanwhile, and a refund counts from what was given.</remarks>
    /// <returns>False: somebody else was first, or what is there is final.</returns>
    public static async Task<bool> ClaimAsync(Func<string, NpgsqlCommand> command, PaymentRow payment, DateTimeOffset now, CancellationToken cancel)
    {
        await using var write = command(
            """
            INSERT INTO purchase_payments AS p (store, sandbox, key, player_id, start_id, count_id, product, offer, pieces, step, reason, cents, crystals, doubled, paid_at, booked_at, named_start)
            VALUES (@store, @sandbox, @key, @me, @start, @count, @product, @offer, @pieces, @step, @reason, @cents, @crystals, @doubled, @paid, @now, @named)
            ON CONFLICT (store, sandbox, key) DO UPDATE SET
                start_id = excluded.start_id, count_id = excluded.count_id, offer = excluded.offer, pieces = excluded.pieces, step = excluded.step, reason = excluded.reason,
                cents = excluded.cents, crystals = excluded.crystals, doubled = excluded.doubled, booked_at = excluded.booked_at,
                named_start = coalesce(excluded.named_start, p.named_start), closed_at = NULL, closed_why = NULL
            WHERE p.step = 2 AND p.player_id = excluded.player_id
            """);
        AddKey(write, payment.Key);
        write.Parameters.AddWithValue("start", (object?)payment.Start ?? DBNull.Value);
        write.Parameters.AddWithValue("count", (object?)payment.CountId ?? DBNull.Value);
        write.Parameters.AddWithValue("named", (object?)payment.NamedStart ?? DBNull.Value);
        write.Parameters.AddWithValue("product", payment.Product);
        write.Parameters.AddWithValue("offer", (object?)payment.Offer ?? DBNull.Value);
        write.Parameters.AddWithValue("pieces", payment.Pieces);
        write.Parameters.AddWithValue("step", (short)payment.Step);
        write.Parameters.AddWithValue("reason", (object?)(short?)payment.Why ?? DBNull.Value);
        write.Parameters.AddWithValue("cents", payment.Cents);
        write.Parameters.AddWithValue("crystals", payment.Crystals);
        write.Parameters.AddWithValue("doubled", payment.Doubled);
        write.Parameters.AddWithValue("paid", payment.PaidAt.ToUniversalTime());
        write.Parameters.AddWithValue("now", now.ToUniversalTime());
        return await write.ExecuteNonQueryAsync(cancel) == 1;
    }

    /// <summary>In the same change as the payment, so that the store is told in the end whatever happens.</summary>
    public static async Task TellLaterAsync(Func<string, NpgsqlCommand> command, PaymentRow payment, DateTimeOffset now, CancellationToken cancel)
    {
        await using var write = command(
            """
            INSERT INTO purchase_closings (store, sandbox, key, player_id, product, money_back, paid_at, next_at)
            VALUES (@store, @sandbox, @key, @me, @product, @back, @paid, @now)
            """);
        AddKey(write, payment.Key);
        write.Parameters.AddWithValue("product", payment.Product);
        write.Parameters.AddWithValue("back", payment.Step == PaymentStep.MoneyBack);
        write.Parameters.AddWithValue("paid", payment.PaidAt.ToUniversalTime());
        write.Parameters.AddWithValue("now", now.ToUniversalTime());
        await write.ExecuteNonQueryAsync(cancel);
    }

    public static async Task<WaitRow?> WaitAsync(Func<string, NpgsqlCommand> command, StoreKey key, CancellationToken cancel)
    {
        await using var read = command("SELECT start_id, count_id, counts FROM purchase_waits WHERE store = @store AND sandbox = @sandbox AND key = @key AND player_id = @me");
        AddKey(read, key);
        await using var row = await read.ExecuteReaderAsync(cancel);
        return await row.ReadAsync(cancel) ? new(row.GetGuid(0), row.GetGuid(1), row.GetBoolean(2)) : null;
    }

    public static async Task AddWaitAsync(Func<string, NpgsqlCommand> command, StoreKey key, WaitRow wait, DateTimeOffset now, CancellationToken cancel)
    {
        await using var write = command(
            "INSERT INTO purchase_waits (store, sandbox, key, player_id, start_id, count_id, counts, since) VALUES (@store, @sandbox, @key, @me, @start, @count, @counts, @now)");
        AddKey(write, key);
        write.Parameters.AddWithValue("start", wait.Start);
        write.Parameters.AddWithValue("count", wait.CountId);
        write.Parameters.AddWithValue("counts", wait.Counts);
        write.Parameters.AddWithValue("now", now.ToUniversalTime());
        await write.ExecuteNonQueryAsync(cancel);
    }

    /// <summary>It was paid, or it never will be.</summary>
    public static async Task EndWaitAsync(Func<string, NpgsqlCommand> command, StoreKey key, CancellationToken cancel)
    {
        await using var write = command("DELETE FROM purchase_waits WHERE store = @store AND sandbox = @sandbox AND key = @key AND player_id = @me");
        AddKey(write, key);
        await write.ExecuteNonQueryAsync(cancel);
    }

    public static async Task<bool> OthersWaitAsync(Func<string, NpgsqlCommand> command, Guid start, CancellationToken cancel)
    {
        await using var read = command("SELECT EXISTS (SELECT FROM purchase_waits WHERE player_id = @me AND start_id = @start AND counts)");
        read.Parameters.AddWithValue("start", start);
        return (bool)(await read.ExecuteScalarAsync(cancel))!;
    }

    /// <summary>That of the start, as long as neither a payment nor another one that waits has it.</summary>
    public static async Task<Guid> FreeCountIdAsync(Func<string, NpgsqlCommand> command, Guid start, CancellationToken cancel)
    {
        await using var read = command(
            """
            SELECT EXISTS (SELECT FROM purchase_waits WHERE player_id = @me AND count_id = @start)
                OR EXISTS (SELECT FROM purchase_payments WHERE player_id = @me AND count_id = @start)
            """);
        read.Parameters.AddWithValue("start", start);
        return (bool)(await read.ExecuteScalarAsync(cancel))! ? Guid.NewGuid() : start;
    }

    /// <summary>Those whose time to wait is over count no longer. The row stays: the store is still asked about it.</summary>
    /// <param name="before">Since when they wait, at most.</param>
    /// <param name="start">This one's own number too, however long it waits.</param>
    /// <returns>The numbers in the monthly count that are free now.</returns>
    public static async Task<List<Guid>> StopWaitingAsync(Func<string, NpgsqlCommand> command, DateTimeOffset before, Guid? start, CancellationToken cancel)
    {
        await using var write = command("UPDATE purchase_waits SET counts = false WHERE player_id = @me AND counts AND (since <= @before OR count_id = @start) RETURNING count_id");
        write.Parameters.AddWithValue("before", before.ToUniversalTime());
        write.Parameters.Add(new("start", NpgsqlTypes.NpgsqlDbType.Uuid) { Value = (object?)start ?? DBNull.Value });
        var free = new List<Guid>();
        await using var row = await write.ExecuteReaderAsync(cancel);
        while (await row.ReadAsync(cancel)) free.Add(row.GetGuid(0));
        return free;
    }

    public static void AddKey(NpgsqlCommand command, StoreKey key)
    {
        command.Parameters.AddWithValue("store", (short)key.Store);
        command.Parameters.AddWithValue("sandbox", key.Sandbox);
        command.Parameters.AddWithValue("key", key.Key);
    }

    private static async Task<List<StartRow>> StartsAsync(NpgsqlCommand read, CancellationToken cancel)
    {
        var starts = new List<StartRow>();
        await using var row = await read.ExecuteReaderAsync(cancel);
        while (await row.ReadAsync(cancel))
            starts.Add(new(row.GetGuid(0), row.GetGuid(1), row.GetString(2), row.GetInt64(3), (StartStep)row.GetInt16(4), row.GetFieldValue<DateTimeOffset>(5),
                row.IsDBNull(6) ? null : row.GetFieldValue<DateTimeOffset>(6)));
        return starts;
    }
}
