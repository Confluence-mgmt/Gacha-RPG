using System.Threading.Channels;
using Game.Config;
using Game.Contracts;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Purchases;
using Game.Server.Refunds;
using Grpc.Core;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Game.Server.StoreNotices;

/// <summary>
/// Keeps what the stores tell us, and then asks the store about each purchase that was named. What it says goes the same way as when the app
/// brings the purchase: Refunds/ first, then <see cref="PurchaseDesk"/>. So it does not matter what a notice says, how often it comes or in
/// which order. Everything here can stop anywhere and be done again.
/// </summary>
[WritingJob("It keeps each notice once and notes when it was handled. What a player gets goes through ChangeHandler, in PurchaseDesk and RefundDesk. For an account that is gone it writes the book of purchases, which takes each payment once.")]
internal sealed class NoticeJob(
    NpgsqlDataSource database, IServiceScopeFactory scopes, ChangeHandler changes, Stores stores, RefundJob refunds, StoreMoments moments, ClosingJob closings,
    IOptions<PurchasesSettings> settings, TimeProvider clock, ILogger<NoticeJob> log) : BackgroundService
{
    /// <summary>In one look at one store. With one that is away, one after the other would wait for nothing.</summary>
    private const int MostFailures = 5;

    /// <summary>Apple's history has a notice for as long. After that nobody can bring it again.</summary>
    private const int KeptDays = 180;

    /// <summary>Tests without money, of which the store no longer knows.</summary>
    private const int SandboxDays = 30;

    /// <summary>
    /// Whose notice n is: by the payment, or by our id. Null: nobody is known yet, or the account is gone. A deleted account never comes back
    /// into this table, also when the store tells of its purchase once more.
    /// </summary>
    private const string Owner =
        """
        (SELECT found.player_id FROM (
            SELECT p.player_id FROM purchase_payments p WHERE p.store = n.store AND p.key = n.key AND p.sandbox = coalesce(n.sandbox, p.sandbox)
            UNION ALL SELECT s.player_id FROM purchase_starts s WHERE s.id = n.start_id) found
        WHERE NOT EXISTS (SELECT FROM privacy_deletions d WHERE d.player_id = found.player_id AND d.gone_at IS NOT NULL) LIMIT 1)
        """;

    private static readonly TimeSpan AlarmAgain = TimeSpan.FromHours(1), TidyAgain = TimeSpan.FromHours(24);

    private readonly Dictionary<PurchaseStore, Channel<bool>> wake = Enum.GetValues<PurchaseStore>().Where(store => store != PurchaseStore.None)
        .ToDictionary(store => store, _ => Channel.CreateBounded<bool>(new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite }));

    private readonly Lock gate = new();
    private readonly Dictionary<PurchaseStore, DateTimeOffset> rang = [];
    private DateTimeOffset tidied = DateTimeOffset.MinValue;

    /// <summary>When this is through, whoever told it can forget it. Not inside a change. The same one again does nothing.</summary>
    /// <returns>How many are new.</returns>
    public async Task<int> KeepAsync(IReadOnlyCollection<StoreNotice> notices, CancellationToken cancel)
    {
        if (notices.Count == 0) return 0;
        var now = clock.GetUtcNow().ToUniversalTime();
        var fresh = 0;
        await using (var connection = await database.OpenConnectionAsync(cancel))
        {
            await using var transaction = await connection.BeginWriteAsync(cancel);
            // In one order, so that two servers that bring the same ones do not wait for each other in a circle.
            foreach (var one in notices.OrderBy(one => one.Id, StringComparer.Ordinal))
            {
                await using var write = new NpgsqlCommand(
                    """
                    INSERT INTO store_notices (store, id, kind, detail, sandbox, key, start_id, is_question, said_at, kept_at, next_at)
                    VALUES (@store, @id, @kind, @detail, @sandbox, @key, @start, @question, @said, @now, @now) ON CONFLICT (store, id) DO NOTHING
                    """, connection, transaction);
                write.Parameters.AddWithValue("store", (short)one.Store);
                write.Parameters.AddWithValue("id", one.Id);
                write.Parameters.AddWithValue("kind", one.Kind);
                write.Parameters.AddWithValue("detail", one.Detail);
                write.Parameters.Add(new("sandbox", NpgsqlTypes.NpgsqlDbType.Boolean) { Value = (object?)one.Sandbox ?? DBNull.Value });
                write.Parameters.Add(new("key", NpgsqlTypes.NpgsqlDbType.Text) { Value = (object?)one.Key ?? DBNull.Value });
                write.Parameters.Add(new("start", NpgsqlTypes.NpgsqlDbType.Uuid) { Value = (object?)one.Start ?? DBNull.Value });
                write.Parameters.AddWithValue("question", one.IsQuestion);
                write.Parameters.AddWithValue("said", one.SaidAt.ToUniversalTime());
                write.Parameters.AddWithValue("now", now);
                fresh += await write.ExecuteNonQueryAsync(cancel);
            }
            await transaction.CommitAsync(cancel);
        }
        if (fresh > 0)
            foreach (var store in notices.Select(one => one.Store).Distinct()) wake[store].Writer.TryWrite(true);
        return fresh;
    }

    protected override Task ExecuteAsync(CancellationToken stop) => Task.WhenAll(
        [.. wake.Select(one => LookAgainAsync(() => HandleAllAsync(one.Key, stop), one.Value, stop)), LookAgainAsync(() => WatchAsync(stop), null, stop)]);

    /// <summary>One look at every store, at the alarm and at what is old.</summary>
    /// <returns>How many were handled.</returns>
    public async Task<int> RunOnceAsync(CancellationToken cancel)
    {
        var handled = await Task.WhenAll(wake.Keys.Select(store => HandleAllAsync(store, cancel)));
        await WatchAsync(cancel);
        return handled.Sum();
    }

    private async Task LookAgainAsync(Func<Task> look, Channel<bool>? woken, CancellationToken stop)
    {
        try
        {
            while (true)
            {
                try
                {
                    await look();
                }
                catch (Exception e) when (!stop.IsCancellationRequested)
                {
                    log.LogError(e, "The notices of the stores were not all handled. It goes on at the next look");
                }
                using var time = new CancellationTokenSource(TimeSpan.FromSeconds(settings.Value.LookEverySeconds), clock);
                using var either = CancellationTokenSource.CreateLinkedTokenSource(stop, time.Token);
                try
                {
                    if (woken == null) await Task.Delay(Timeout.Infinite, either.Token);
                    else await woken.Reader.ReadAsync(either.Token);
                }
                catch (OperationCanceledException) when (!stop.IsCancellationRequested)
                {
                    // Nothing came meanwhile. There may be something to try again.
                }
            }
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
            // The server is stopping.
        }
    }

    private async Task<int> HandleAllAsync(PurchaseStore store, CancellationToken cancel)
    {
        // Asked for first, so that each store is a part of its own for the watch of the tests (OneConnection.BeginPart): the others run beside it.
        await using var scope = scopes.CreateAsyncScope(); // the config of now
        var desk = scope.ServiceProvider.GetRequiredService<PurchaseDesk>();
        var canAsk = stores.Find(store) != null; // else another server does. What is about no purchase needs nobody
        var (handled, failed) = (0, 0);
        while (failed < MostFailures && await NextAsync(store, canAsk, cancel) is { } next)
        {
            try
            {
                await HandleAsync(next, desk, cancel);
                handled++;
            }
            catch (Exception e) when (!cancel.IsCancellationRequested)
            {
                failed++;
                log.Log(e is StoreAwayException || Faults.IsPassing(e) ? LogLevel.Warning : LogLevel.Error, e,
                    "Notice {Number} of {Store}, {Kind}, could not be handled, try {Tries}. It is tried again until it works", next.Number, store, next.Kind, next.Tries);
            }
        }
        return handled;
    }

    private async Task HandleAsync(Notice next, PurchaseDesk desk, CancellationToken cancel)
    {
        if (next.IsQuestion || next.Key == null)
        {
            if (next.IsQuestion) log.LogWarning("{Store} asks something about a purchase ({Kind}). We give no answer. The admin page shows it with the player. Notice {Number}", next.Store, next.Kind, next.Number);
            await DoneAsync([next.Number], cancel);
            return;
        }

        // All that is there before the store is asked is answered by it. What comes meanwhile is asked about anew.
        var open = await OpenAsync(next, cancel);
        var asked = await moments.NowAsync(cancel);
        var said = await stores.AskAsync(next.Store, (store, limit) => store.LookAsync(next.Key, next.Sandbox ?? false, limit), cancel);
        if (said != null && (!said.IsSane(next.Store) || said.Key.Key != next.Key || (next.Sandbox is { } side && side != said.Key.Sandbox))) throw new StoreAwayException($"{next.Store} said something that makes no sense");
        if (said == null)
        {
            if (await IsBookedAsync(next, cancel)) throw new StoreAwayException($"{next.Store} no longer knows a purchase that we booked"); // money: never dropped in silence
            log.LogWarning("{Store} told us of something that is no purchase in this app. Notice {Number}", next.Store, next.Number);
            await DoneAsync(open, cancel);
            return;
        }

        // Before the booking, as in PurchasesService.
        if (!await refunds.HearAsync(said, asked, StoreNotice.IsAboutMoneyBack(next.Kind) || said.State == StoreState.Over, cancel))
            throw new StoreAwayException("Another server asked about this purchase meanwhile, and its word counts. The store is asked once more");
        // Before it is done, or a crash would lose it. With all that are done here, also when another one of them was the one to be handled.
        if (await WhoAskedAsync(open, cancel) is { } player) await refunds.WhoAskedAsync(said.Key, player, cancel);
        await BookAsync(next, said, desk, cancel);
        await DoneAsync(open, cancel);
    }

    private async Task BookAsync(Notice next, StorePurchase said, PurchaseDesk desk, CancellationToken cancel)
    {
        Guid? owner;
        bool isOpen, isGone;
        await using (var connection = await database.OpenConnectionAsync(cancel))
        {
            owner = await PurchaseDesk.OwnerAsync(Command, said, cancel);
            isOpen = await PurchaseRows.PaymentAsync(Command, said.Key, cancel) is null or { Step: PaymentStep.Held };
            await using var read = Command("SELECT EXISTS (SELECT FROM privacy_deletions WHERE player_id = @player AND gone_at IS NOT NULL)");
            read.Parameters.AddWithValue("player", owner ?? Guid.Empty);
            isGone = (bool)(await read.ExecuteScalarAsync(cancel))!;

            NpgsqlCommand Command(string sql) => new(sql, connection);
        }
        if (!isOpen) return;
        if (owner is not { } player)
        {
            // Only the app of the player can say whose it is. Google pays back by itself what nobody brings in three days.
            if (said.State == StoreState.Paid) log.LogWarning("A purchase at {Store} without an id of ours waits for the app of whoever paid it. Notice {Number}", next.Store, next.Number);
            return;
        }
        if (isGone)
        {
            if (await BookForGoneAsync(player, said, desk, cancel)) closings.Wake();
            return;
        }
        try
        {
            // The name is new for each try: what was held or waiting a minute ago can be good now. That it comes only once is the work of the
            // book, by the number of the purchase, and not that of the request.
            var receipt = await changes.RunForJobAsync($"StoreNotices.{next.Number}.{next.Tries}", DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime), player,
                (change, request) => desk.BookAsync(change, null, request, said, isHere: false), cancel);
            if (receipt.Finish || receipt.Outcome == PurchaseOutcome.MoneyBack) closings.Wake();
            if (receipt.Finish) refunds.Wake();
        }
        catch (RefusedException e) when (e.Message == PurchasesErrorCodes.NotGood)
        {
            // In the sandbox, and not by a tester. The desk has said so in the log. Any other no is ours, and it is tried again.
        }
    }

    private async Task<bool> BookForGoneAsync(Guid gone, StorePurchase said, PurchaseDesk desk, CancellationToken cancel)
    {
        await using var connection = await database.OpenConnectionAsync(cancel);
        await using var transaction = await connection.BeginWriteAsync(cancel);
        var isToTell = await desk.BookForGoneAsync(sql => new(sql, connection, transaction) { Parameters = { new("me", gone) } }, gone, said, cancel);
        await transaction.CommitAsync(cancel);
        return isToTell;
    }

    /// <summary>
    /// The first that is due, and what failed least often before the rest. The next try is set before this one, so another server leaves it alone
    /// meanwhile, and a crash only delays it.
    /// </summary>
    private async Task<Notice?> NextAsync(PurchaseStore store, bool canAsk, CancellationToken cancel)
    {
        await using var connection = await database.OpenConnectionAsync(cancel);
        await using var transaction = await connection.BeginWriteAsync(cancel);
        await using var take = new NpgsqlCommand(
            """
            UPDATE store_notices SET tries = tries + 1, next_at = @now + least(60, power(2, least(tries, 6))) * interval '1 minute'
            WHERE number = (SELECT number FROM store_notices WHERE done_at IS NULL AND store = @store AND next_at <= @now AND (@ask OR is_question OR key IS NULL)
                ORDER BY tries, next_at, number LIMIT 1 FOR UPDATE SKIP LOCKED)
            RETURNING number, kind, sandbox, key, start_id, is_question, tries
            """, connection, transaction);
        take.Parameters.AddWithValue("store", (short)store);
        take.Parameters.AddWithValue("ask", canAsk);
        take.Parameters.AddWithValue("now", clock.GetUtcNow().ToUniversalTime());
        Notice? next = null;
        await using (var row = await take.ExecuteReaderAsync(cancel))
            if (await row.ReadAsync(cancel))
                next = new(row.GetInt64(0), store, row.GetString(1), row.IsDBNull(2) ? null : row.GetBoolean(2), row.IsDBNull(3) ? null : row.GetString(3),
                    row.IsDBNull(4) ? null : row.GetGuid(4), row.GetBoolean(5), row.GetInt32(6));
        await transaction.CommitAsync(cancel);
        return next;
    }

    /// <summary>
    /// This one and the others about the same purchase that one answer settles. One about money that went back stays, unless this is one too: it
    /// is heard in another way (RefundJob.HearAsync).
    /// </summary>
    private async Task<long[]> OpenAsync(Notice next, CancellationToken cancel)
    {
        await using var read = database.CreateCommand(
            "SELECT number, kind FROM store_notices WHERE done_at IS NULL AND NOT is_question AND store = @store AND key = @key AND sandbox IS NOT DISTINCT FROM @sandbox");
        read.Parameters.AddWithValue("store", (short)next.Store);
        read.Parameters.AddWithValue("key", next.Key!);
        read.Parameters.Add(new("sandbox", NpgsqlTypes.NpgsqlDbType.Boolean) { Value = (object?)next.Sandbox ?? DBNull.Value });
        var open = new List<long> { next.Number };
        await using var row = await read.ExecuteReaderAsync(cancel);
        while (await row.ReadAsync(cancel))
            if (row.GetInt64(0) != next.Number && (StoreNotice.IsAboutMoneyBack(next.Kind) || !StoreNotice.IsAboutMoneyBack(row.GetString(1)))) open.Add(row.GetInt64(0));
        return [.. open];
    }

    /// <returns>Null: none of them is out of the list of Google, or it does not say it.</returns>
    private async Task<bool?> WhoAskedAsync(long[] numbers, CancellationToken cancel)
    {
        await using var read = database.CreateCommand("SELECT bool_or(detail = @asked) FROM store_notices WHERE number = ANY(@numbers) AND kind = @list AND detail IN (@asked, @not)");
        read.Parameters.AddWithValue("numbers", numbers);
        read.Parameters.AddWithValue("list", StoreNotice.VoidedList);
        read.Parameters.AddWithValue("asked", StoreNotice.PlayerAsked);
        read.Parameters.AddWithValue("not", StoreNotice.NotAsked);
        return await read.ExecuteScalarAsync(cancel) as bool?;
    }

    private async Task<bool> IsBookedAsync(Notice next, CancellationToken cancel)
    {
        await using var read = database.CreateCommand("SELECT EXISTS (SELECT FROM purchase_payments WHERE store = @store AND key = @key AND step = 1)");
        read.Parameters.AddWithValue("store", (short)next.Store);
        read.Parameters.AddWithValue("key", next.Key!);
        return (bool)(await read.ExecuteScalarAsync(cancel))!;
    }

    /// <summary>The last step. If the server dies before it, all of it is done again, which changes nothing.</summary>
    private Task DoneAsync(long[] numbers, CancellationToken cancel) => WriteAsync(
        $"UPDATE store_notices n SET done_at = @now, player_id = {Owner} WHERE number = ANY(@numbers) AND done_at IS NULL", cancel, write =>
        {
            write.Parameters.AddWithValue("numbers", numbers);
            write.Parameters.AddWithValue("now", clock.GetUtcNow().ToUniversalTime());
        });

    private async Task WatchAsync(CancellationToken cancel)
    {
        // As above: the stores run beside this, and it is a part of its own from here to its end.
        await using var scope = scopes.CreateAsyncScope();
        await AlarmAsync(TimeSpan.FromHours(scope.ServiceProvider.GetRequiredService<GameConfig>().Money?.ClosingAlarmHours ?? 0), cancel);
        // The app can bring the purchase long after the notice was handled: then it is known whose that was. For the export and for support.
        await WriteAsync(
            $"""
            UPDATE store_notices one SET player_id = known.player_id
            FROM (
                SELECT number, {Owner} AS player_id FROM store_notices n -- only these are locked, not each one of which nobody knows the player
                WHERE player_id IS NULL AND done_at IS NOT NULL AND key IS NOT NULL AND {Owner} IS NOT NULL FOR UPDATE OF n SKIP LOCKED) known
            WHERE one.number = known.number
            """, cancel);
        var now = clock.GetUtcNow();
        if (now - tidied < TidyAgain && now >= tidied) return;
        // An account that went at the very moment at which its notice was handled.
        await WriteAsync("UPDATE store_notices n SET player_id = NULL WHERE EXISTS (SELECT FROM privacy_deletions d WHERE d.player_id = n.player_id AND d.gone_at IS NOT NULL)", cancel);
        await WriteAsync("DELETE FROM store_notices WHERE done_at <= @old OR (done_at IS NULL AND sandbox AND kept_at <= @test)", cancel, write =>
        {
            write.Parameters.AddWithValue("old", now.AddDays(-KeptDays).ToUniversalTime());
            write.Parameters.AddWithValue("test", now.AddDays(-SandboxDays).ToUniversalTime());
        });
        tidied = now;
    }

    /// <summary>Somebody is called for what is still open long after it came, whether it was tried or not. One line for each store, again each hour.</summary>
    private async Task AlarmAsync(TimeSpan alarm, CancellationToken cancel)
    {
        var now = clock.GetUtcNow();
        await using var read = database.CreateCommand("SELECT store, count(*), min(kept_at) FROM store_notices WHERE done_at IS NULL AND sandbox IS NOT TRUE AND kept_at <= @old GROUP BY store");
        read.Parameters.AddWithValue("old", (now - alarm).ToUniversalTime());
        await using var row = await read.ExecuteReaderAsync(cancel);
        while (await row.ReadAsync(cancel))
        {
            var store = (PurchaseStore)row.GetInt16(0);
            lock (gate)
            {
                if (rang.TryGetValue(store, out var last) && now >= last && now - last < AlarmAgain) continue;
                rang[store] = now;
            }
            log.LogCritical("{Count} notices of {Store} could not be handled for too long, the oldest for {Hours} hours. A purchase may not have arrived, or a refund may not be settled",
                row.GetInt64(1), store, (long)(now - row.GetFieldValue<DateTimeOffset>(2)).TotalHours);
        }
    }

    private async Task WriteAsync(string sql, CancellationToken cancel, Action<NpgsqlCommand>? values = null)
    {
        await using var connection = await database.OpenConnectionAsync(cancel);
        await using var transaction = await connection.BeginWriteAsync(cancel);
        await using var write = new NpgsqlCommand(sql, connection, transaction);
        values?.Invoke(write);
        await write.ExecuteNonQueryAsync(cancel);
        await transaction.CommitAsync(cancel);
    }

    private sealed record Notice(long Number, PurchaseStore Store, string Kind, bool? Sandbox, string? Key, Guid? Start, bool IsQuestion, int Tries);
}
