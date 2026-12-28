using Game.Contracts;
using Game.Server.Data;
using Npgsql;

namespace Game.Server.Wallet;

/// <summary>What became of crystals that were taken back or came back again.</summary>
/// <param name="Owed">So much more is owed, or so much less after an undo.</param>
/// <param name="IsNew">False: it was done before, and nothing changed now. The numbers are those of the first time, or zero for an undo.</param>
/// <param name="Now">For the reply.</param>
internal sealed record TakenBack(long Paid, long Free, long Owed, bool IsNew, Balances Now);

/// <summary>What is owed after a refund (18.2, docs/PURCHASES_AND_LINKING.md 3.3). Only the code of purchases may take back, a test sees to that.</summary>
public sealed partial class PlayerWallet
{
    // In the ledger of the wallet. The replay leaves these lines out, so no feature may use one as its reason.
    private const string Ours = "Wallet.";
    private const string TakenBackLine = Ours + "TakenBack";
    private const string DebtPaidLine = Ours + "DebtPaid";
    private const string ComesBackLine = Ours + "ComesBack";

    /// <summary>
    /// Is anything still owed of these that were taken back? Not of one that was undone, or for which the crystals were there, and not when the
    /// player owed nothing at any moment since: then that debt was paid, and one of now comes from something else. It only looks.
    /// </summary>
    /// <param name="command">Makes a command for the connection in use. @me is the player.</param>
    /// <param name="takenBack">The ids that TakeBackCrystalsAsync got.</param>
    internal static async Task<bool> IsStillOwedAsync(Func<string, NpgsqlCommand> command, IReadOnlyCollection<Guid> takenBack, CancellationToken cancel)
    {
        await using var read = command(
            """
            SELECT EXISTS (
                SELECT FROM crystals_taken_back t WHERE t.player_id = @me AND t.id = ANY(@ids) AND t.undone_at IS NULL AND t.owed > 0
                    AND NOT EXISTS (SELECT FROM crystals_owed_ledger l WHERE l.player_id = @me AND l.balance_after = 0
                        AND l.id > (SELECT max(o.id) FROM crystals_owed_ledger o WHERE o.player_id = @me AND o.request_id = t.request_id AND o.change > 0)))
            """);
        read.Parameters.AddWithValue("ids", takenBack.ToArray());
        return (bool)(await read.ExecuteScalarAsync(cancel))!;
    }

    /// <summary>
    /// Takes back crystals whose money was given back: bought ones, then free ones, and the rest is owed. It never refuses for want
    /// of crystals. The same id takes once, whatever became of it since.
    /// </summary>
    /// <param name="id">Of this refund, always the same one for the same refund. A part of a refund has its own.</param>
    /// <param name="reason">A fixed name. The player finds it beside the debt in the export.</param>
    internal Task<TakenBack> TakeBackCrystalsAsync(Change change, IChangeRequest request, string reason, Guid id, long count) =>
        change.MustSucceedAsync(async () =>
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
            NotOurs(reason);
            var rows = await ReadAsync(change, []);
            if (await FindAsync(change, id) is { } known)
                return known.Count == count ? new TakenBack(known.Paid, known.Free, known.Owed, false, ToReply(rows))
                    : throw new InvalidOperationException($"{id} took back {known.Count} crystals before, and now it is to take {count}");

            var (before, after) = (Crystals.Of(rows), Crystals.Of(rows).TakeBack(count));
            var (paid, free, owed) = (before.Paid - after.Paid, before.Free - after.Free, after.Owed - before.Owed);
            await using (var note = change.Command(
                """
                INSERT INTO crystals_taken_back (id, player_id, count, paid, free, owed, after_entry, reason, request_id)
                SELECT @id, @me, @count, @paid, @free, @owed, coalesce(max(id), 0), @reason, @request
                FROM wallet_ledger WHERE player_id = @me AND item IN ('crystals_paid', 'crystals_free')
                """))
            {
                note.Parameters.AddWithValue("id", id);
                note.Parameters.AddWithValue("count", count);
                note.Parameters.AddWithValue("paid", paid);
                note.Parameters.AddWithValue("free", free);
                note.Parameters.AddWithValue("owed", owed);
                note.Parameters.AddWithValue("reason", reason);
                note.Parameters.AddWithValue("request", request.RequestId);
                await note.ExecuteNonQueryAsync(change.Cancel);
            }
            await MoveCrystalsAsync(change, request, TakenBackLine, reason, before, after);
            return new TakenBack(paid, free, owed, true, ToReply(await ReadAsync(change, [])));
        });

    /// <summary>
    /// The refund itself was taken back: afterwards there is as much paid, free and owed as if it had never happened, whatever was
    /// earned, bought, spent or refunded in between. The same id comes back once.
    /// </summary>
    internal Task<TakenBack> UndoTakeBackAsync(Change change, IChangeRequest request, string reason, Guid id) =>
        change.MustSucceedAsync(async () =>
        {
            NotOurs(reason);
            var rows = await ReadAsync(change, []);
            var known = await FindAsync(change, id) ?? throw new InvalidOperationException($"{id} took nothing back from this player");
            if (known.IsUndone) return new TakenBack(0, 0, 0, false, ToReply(rows));

            var entries = await EntriesAsync(change);
            var taken = await StandingAsync(change);
            var before = Crystals.Of(rows);
            // Whoever changed a balance by hand has to look first: with a history that does not add up nobody knows what is right.
            if (Crystals.Replay(entries, taken.Select(one => (one.After, one.Count))) != before)
                throw new InvalidOperationException($"The crystals of {change.PlayerId} are not what their history says. {id} is not undone");
            var after = Crystals.Replay(entries, taken.Where(one => one.Id != id).Select(one => (one.After, one.Count)));

            await using (var note = change.Command("UPDATE crystals_taken_back SET undone_at = now() WHERE id = @id AND player_id = @me"))
            {
                note.Parameters.AddWithValue("id", id);
                await note.ExecuteNonQueryAsync(change.Cancel);
            }
            await MoveCrystalsAsync(change, request, ComesBackLine, reason, before, after);
            return new TakenBack(after.Paid - before.Paid, after.Free - before.Free, before.Owed - after.Owed, true, ToReply(await ReadAsync(change, [])));
        });

    /// <summary>After everything that gives. The new crystals stand in the ledger first, then what of them paid the debt.</summary>
    /// <param name="rows">As they are now.</param>
    /// <returns>As they are afterwards.</returns>
    private static async Task<Dictionary<string, long>> PayDebtAsync(Change change, IChangeRequest request, string reason, Dictionary<string, long> rows)
    {
        var (before, after) = (Crystals.Of(rows), Crystals.Of(rows).PayDebt());
        if (before == after) return rows;
        await MoveCrystalsAsync(change, request, DebtPaidLine, reason, before, after);
        (rows[WalletItems.CrystalsPaid], rows[WalletItems.CrystalsFree], rows[WalletItems.CrystalsOwed]) = (after.Paid, after.Free, after.Owed);
        return rows;
    }

    /// <param name="line">The reason in the ledger of the wallet.</param>
    /// <param name="reason">The reason in the history of the debt.</param>
    private static async Task MoveCrystalsAsync(Change change, IChangeRequest request, string line, string reason, Crystals before, Crystals after)
    {
        Amount[] moves = [new(WalletItems.CrystalsPaid, after.Paid - before.Paid), new(WalletItems.CrystalsFree, after.Free - before.Free)];
        await WriteAsync(change, request, line, TakeRows, [.. moves.Where(move => move.Count < 0)]);
        await WriteAsync(change, request, line, GiveRows, [.. moves.Where(move => move.Count > 0)]);
        if (after.Owed == before.Owed) return;

        // The row is there whenever less is owed than before. As in the wallet, an upsert would check the minus against zero.
        await using var write = change.Command(
            $"""
            WITH moved AS ({(after.Owed > before.Owed
                ? "INSERT INTO crystals_owed AS o (player_id, amount) VALUES (@me, @change) ON CONFLICT (player_id) DO UPDATE SET amount = o.amount + excluded.amount RETURNING amount"
                : "UPDATE crystals_owed SET amount = amount + @change WHERE player_id = @me RETURNING amount")})
            INSERT INTO crystals_owed_ledger (player_id, change, balance_after, reason, request_id) SELECT @me, @change, amount, @reason, @request FROM moved
            """);
        write.Parameters.AddWithValue("change", after.Owed - before.Owed);
        write.Parameters.AddWithValue("reason", reason);
        write.Parameters.AddWithValue("request", request.RequestId);
        if (await write.ExecuteNonQueryAsync(change.Cancel) != 1) throw new InvalidOperationException("A debt that was just read is gone");
    }

    private static void NotOurs(string reason)
    {
        if (reason.StartsWith(Ours, StringComparison.Ordinal)) throw new ArgumentException($"Only the wallet itself writes \"{Ours}...\" into the ledger", nameof(reason));
    }

    private static async Task<(long Count, long Paid, long Free, long Owed, bool IsUndone)?> FindAsync(Change change, Guid id)
    {
        await using var find = change.Command("SELECT count, paid, free, owed, undone_at IS NOT NULL FROM crystals_taken_back WHERE id = @id AND player_id = @me");
        find.Parameters.AddWithValue("id", id);
        await using var row = await find.ExecuteReaderAsync(change.Cancel);
        return await row.ReadAsync(change.Cancel) ? (row.GetInt64(0), row.GetInt64(1), row.GetInt64(2), row.GetInt64(3), row.GetBoolean(4)) : null;
    }

    /// <summary>What was taken back and not undone, in the order in which it happened. Two after the same entry are the same in any order.</summary>
    private static async Task<List<(Guid Id, long After, long Count)>> StandingAsync(Change change)
    {
        await using var read = change.Command("SELECT id, after_entry, count FROM crystals_taken_back WHERE player_id = @me AND undone_at IS NULL ORDER BY after_entry");
        var found = new List<(Guid, long, long)>();
        await using var row = await read.ExecuteReaderAsync(change.Cancel);
        while (await row.ReadAsync(change.Cancel)) found.Add((row.GetGuid(0), row.GetInt64(1), row.GetInt64(2)));
        return found;
    }

    /// <summary>All that was ever earned, bought and spent. The player's lock is held at each, so the numbers are in the order of what happened.</summary>
    private static async Task<List<CrystalEntry>> EntriesAsync(Change change)
    {
        await using var read = change.Command(
            """
            SELECT id, item = 'crystals_paid', change FROM wallet_ledger
            WHERE player_id = @me AND item IN ('crystals_paid', 'crystals_free') AND reason <> ALL(@ours) ORDER BY id
            """);
        read.Parameters.AddWithValue("ours", (string[])[TakenBackLine, DebtPaidLine, ComesBackLine]);
        var found = new List<CrystalEntry>();
        await using var row = await read.ExecuteReaderAsync(change.Cancel);
        while (await row.ReadAsync(change.Cancel)) found.Add(new(row.GetInt64(0), row.GetBoolean(1), row.GetInt64(2)));
        return found;
    }
}
