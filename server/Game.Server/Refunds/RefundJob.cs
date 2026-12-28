using System.Threading.Channels;
using Game.Contracts;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Purchases;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Game.Server.Refunds;

/// <summary>
/// Keeps what a store says about money that went back, and then settles it with the player: at once, or as soon as the purchase is booked.
/// Whoever told it can forget it when <see cref="SayAsync"/> is through.
/// </summary>
[WritingJob("It writes down the newest word of a store, which can come twice without harm. What is taken goes through ChangeHandler, in RefundDesk.")]
public sealed class RefundJob(
    NpgsqlDataSource database, IServiceScopeFactory scopes, ChangeHandler changes, IOptions<PurchasesSettings> settings, StoreMoments moments, TimeProvider clock, ILogger<RefundJob> log) : BackgroundService
{
    /// <summary>With the pauses below that is half an hour. A fault that passes by itself is over by then.</summary>
    private const int CallSomebodyAt = 6;

    /// <summary>More of the money is back than before. A word of the other kind, pieces and not a share, counts as more.</summary>
    private const string More = "coalesce(excluded.share > r.share, excluded.pieces_left < r.pieces_left, excluded.back_since IS NOT NULL)";

    private readonly Channel<bool> wake = Channel.CreateBounded<bool>(new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });

    /// <summary>A purchase was booked, and what the store said before can wait for it. Costs nothing.</summary>
    public void Wake() => wake.Writer.TryWrite(true);

    /// <summary>For whatever hears of a refund: a notice, the nightly job. Not inside a change. Only what is newer than the last word counts.</summary>
    public async Task SayAsync(StoreRefund refund, CancellationToken cancel)
    {
        var (now, latest) = (clock.GetUtcNow(), await moments.NowAsync(cancel));
        await WriteAsync(
            $"""
            INSERT INTO refunds AS r (store, sandbox, key, id, player_id, share, pieces_left, said_at, turn, next_at, back_since)
            VALUES (@store, @sandbox, @key, @id, (SELECT player_id FROM purchase_payments WHERE store = @store AND sandbox = @sandbox AND key = @key), @share, @left, @at, 1, @now,
                CASE WHEN @share = 0 THEN NULL ELSE @now END)
            ON CONFLICT (store, sandbox, key) DO UPDATE SET
                share = excluded.share, pieces_left = excluded.pieces_left, said_at = excluded.said_at,
                turn = r.turn + CASE WHEN (r.share, r.pieces_left) IS DISTINCT FROM (excluded.share, excluded.pieces_left) THEN 1 ELSE 0 END,
                tries = CASE WHEN (r.share, r.pieces_left) IS DISTINCT FROM (excluded.share, excluded.pieces_left) THEN 0 ELSE r.tries END,
                next_at = CASE WHEN (r.share, r.pieces_left) IS DISTINCT FROM (excluded.share, excluded.pieces_left) THEN excluded.next_at ELSE r.next_at END,
                -- The day of the first word stays: the store is asked about each refund again and again, and one that is taken back counts no longer.
                -- What excused a part of the money does not excuse more of it: that counts anew, from now on.
                back_since = CASE WHEN excluded.back_since IS NOT NULL THEN
                    CASE WHEN {More} AND (r.spared_at IS NOT NULL OR r.asked IS FALSE) THEN excluded.back_since ELSE coalesce(r.back_since, excluded.back_since) END END,
                spared_at = CASE WHEN {More} THEN NULL ELSE r.spared_at END,
                asked = CASE WHEN {More} AND r.asked IS FALSE THEN NULL ELSE r.asked END
            -- Of two at the same moment always the same one, whichever comes first.
            WHERE (excluded.said_at, coalesce(excluded.share, 101001 - excluded.pieces_left)) > (r.said_at, coalesce(r.share, 101001 - r.pieces_left))
            """, cancel, write =>
            {
                PurchaseRows.AddKey(write, refund.Key);
                write.Parameters.AddWithValue("id", Guid.NewGuid());
                write.Parameters.Add(new("share", NpgsqlTypes.NpgsqlDbType.Integer) { Value = (object?)refund.Share ?? DBNull.Value });
                write.Parameters.Add(new("left", NpgsqlTypes.NpgsqlDbType.Integer) { Value = (object?)refund.PiecesLeft ?? DBNull.Value });
                // From a clock that is ahead it would shut out everything that is said until then.
                write.Parameters.AddWithValue("at", (refund.AsOf > latest ? latest : refund.AsOf).ToUniversalTime());
                write.Parameters.AddWithValue("now", now.ToUniversalTime());
            });
        Wake();
    }

    /// <summary>
    /// For whoever asked a store about a whole purchase: says what of it is paid back now. Before the booking, so that no crash in between gives
    /// something away. A purchase of which nothing was ever paid back gets no row.
    /// </summary>
    /// <param name="asked">The moment before the store was asked, from <see cref="StoreMoments"/>.</param>
    /// <param name="always">
    /// Someone told us that money went back, or came again. Then also "nothing is paid back" is kept: an older word may still be on its way. Else
    /// only a part that is paid back is news, and that a refund which we know of stands no longer.
    /// </param>
    /// <returns>False: something else counts as newer: another server began to ask later and was quicker. Ask the store once more.</returns>
    public async Task<bool> HearAsync(StorePurchase purchase, DateTimeOffset asked, bool always, CancellationToken cancel)
    {
        if (purchase.State == StoreState.Waits) return true; // nobody paid yet
        var isOver = purchase.State == StoreState.Over;
        var isPart = purchase.PiecesLeft != null || purchase.PaidBack > 0;
        if (!always && !isPart && (isOver || !(await KnownAsync(purchase.Key, cancel)).IsSaid)) return true;
        var word = purchase.PiecesLeft is { } left ? StoreRefund.OfPiecesLeft(purchase.Key, left, asked)
            : StoreRefund.OfShare(purchase.Key, isOver ? StoreRefund.Whole : purchase.PaidBack, asked);
        await SayAsync(word, cancel);
        var now = await KnownAsync(purchase.Key, cancel);
        return (now.Share, now.PiecesLeft) == (word.Share, word.PiecesLeft);
    }

    /// <summary>
    /// Google's list says who gave the money back. What nobody says counts as asked for (<see cref="RefundPause"/>). Of several parts of one purchase
    /// one that was asked for is enough, in whatever order they are heard.
    /// </summary>
    public Task WhoAskedAsync(StoreKey purchase, bool asked, CancellationToken cancel) => WriteAsync(
        "UPDATE refunds SET asked = @asked OR coalesce(asked, false) WHERE store = @store AND sandbox = @sandbox AND key = @key", cancel, write =>
        {
            PurchaseRows.AddKey(write, purchase);
            write.Parameters.AddWithValue("asked", asked);
        });

    private async Task<(bool IsSaid, int? Share, int? PiecesLeft)> KnownAsync(StoreKey key, CancellationToken cancel)
    {
        await using var read = database.CreateCommand("SELECT share, pieces_left FROM refunds WHERE store = @store AND sandbox = @sandbox AND key = @key");
        PurchaseRows.AddKey(read, key);
        await using var row = await read.ExecuteReaderAsync(cancel);
        return await row.ReadAsync(cancel) ? (true, row.IsDBNull(0) ? null : row.GetInt32(0), row.IsDBNull(1) ? null : row.GetInt32(1)) : default;
    }

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        try
        {
            while (true)
            {
                try
                {
                    await RunOnceAsync(stop);
                }
                catch (Exception e) when (!stop.IsCancellationRequested)
                {
                    log.LogError(e, "The refunds were not all settled. It goes on at the next look");
                }
                await PauseAsync(stop);
            }
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
            // The server is stopping.
        }
    }

    /// <returns>How many were settled.</returns>
    public async Task<int> RunOnceAsync(CancellationToken cancel)
    {
        // Once a purchase is booked or held, it is known whose the word of the store is: for the export.
        await WriteAsync(
            """
            UPDATE refunds r SET player_id = found.player_id
            FROM (SELECT f.id, p.player_id FROM refunds f JOIN purchase_payments p USING (store, sandbox, key) WHERE f.player_id IS NULL FOR UPDATE OF f SKIP LOCKED) found
            WHERE r.id = found.id
            """, cancel);

        await using var scope = scopes.CreateAsyncScope(); // the config of now
        var desk = scope.ServiceProvider.GetRequiredService<RefundDesk>();
        var settled = 0;
        while (await NextAsync(cancel) is { } next)
        {
            try
            {
                if (next.IsGone) await OnlyNoteAsync(next, cancel);
                // Named after what was said, so a second server gets the first answer. On another day the row itself says that it is done.
                else await changes.RunForJobAsync($"Refunds.{next.Id}.{next.Turn}", DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime), next.Player,
                    (change, request) => desk.SettleAsync(change, request, next.Key), cancel);
                settled++;
            }
            catch (Exception e) when (!cancel.IsCancellationRequested)
            {
                log.Log(next.Tries >= CallSomebodyAt ? LogLevel.Critical : LogLevel.Error, e,
                    "A refund at {Store} could not be settled with {Player}, try {Tries}. The others go on, this one is tried again", next.Key, next.Player, next.Tries);
            }
        }
        return settled;
    }

    /// <summary>
    /// The first that is due and whose purchase was given, and what failed least often before the rest. The next try is set before this one, so
    /// another server leaves it alone meanwhile, and one that breaks everything is not tried all the time.
    /// </summary>
    private async Task<Open?> NextAsync(CancellationToken cancel)
    {
        await using var connection = await database.OpenConnectionAsync(cancel);
        await using var transaction = await connection.BeginWriteAsync(cancel);
        await using var take = new NpgsqlCommand(
            """
            UPDATE refunds r SET player_id = due.player_id, tries = r.tries + 1, next_at = @now + least(60, power(2, least(r.tries, 6))) * interval '1 minute'
            FROM (
                SELECT f.id, p.player_id FROM refunds f JOIN purchase_payments p USING (store, sandbox, key)
                WHERE f.turn > f.done_turn AND f.next_at <= @now AND p.step = 1 ORDER BY f.tries, f.next_at LIMIT 1 FOR UPDATE OF f SKIP LOCKED) due
            WHERE r.id = due.id
            RETURNING r.store, r.sandbox, r.key, r.id, due.player_id, r.turn, r.tries,
                EXISTS (SELECT FROM privacy_deletions d WHERE d.player_id = due.player_id AND d.gone_at IS NOT NULL)
            """, connection, transaction);
        take.Parameters.AddWithValue("now", clock.GetUtcNow().ToUniversalTime());
        Open? next = null;
        await using (var row = await take.ExecuteReaderAsync(cancel))
            if (await row.ReadAsync(cancel))
                next = new(new((PurchaseStore)row.GetInt16(0), row.GetBoolean(1), row.GetString(2)), row.GetGuid(3), row.GetGuid(4), row.GetInt32(5), row.GetInt32(6), row.GetBoolean(7));
        await transaction.CommitAsync(cancel);
        return next;
    }

    /// <summary>The account was deleted. Nobody has a wallet, a limit or a mailbox there any more, and nothing may be written for it.</summary>
    private Task OnlyNoteAsync(Open next, CancellationToken cancel) => WriteAsync("UPDATE refunds SET done_turn = @turn, tries = 0 WHERE id = @id AND done_turn < @turn", cancel, write =>
    {
        write.Parameters.AddWithValue("id", next.Id);
        write.Parameters.AddWithValue("turn", next.Turn);
    });

    private async Task WriteAsync(string sql, CancellationToken cancel, Action<NpgsqlCommand>? values = null)
    {
        await using var connection = await database.OpenConnectionAsync(cancel);
        await using var transaction = await connection.BeginWriteAsync(cancel);
        await using var write = new NpgsqlCommand(sql, connection, transaction);
        values?.Invoke(write);
        await write.ExecuteNonQueryAsync(cancel);
        await transaction.CommitAsync(cancel);
    }

    private async Task PauseAsync(CancellationToken stop)
    {
        using var time = new CancellationTokenSource(TimeSpan.FromSeconds(settings.Value.LookEverySeconds), clock);
        using var either = CancellationTokenSource.CreateLinkedTokenSource(stop, time.Token);
        try
        {
            await wake.Reader.ReadAsync(either.Token);
        }
        catch (OperationCanceledException) when (!stop.IsCancellationRequested)
        {
            // Nothing was said meanwhile. There may be something to try again.
        }
    }

    private sealed record Open(StoreKey Key, Guid Id, Guid Player, int Turn, int Tries, bool IsGone);
}
