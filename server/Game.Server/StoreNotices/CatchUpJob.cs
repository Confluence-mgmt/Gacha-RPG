using System.Security.Cryptography;
using System.Text;
using Game.Contracts;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Purchases;
using Game.Server.StoreApple;
using Game.Server.StoreGoogle;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Game.Server.StoreNotices;

/// <summary>
/// Notices get lost, and servers stand still. So this asks the stores for what we did not hear of, and gives it to <see cref="NoticeJob"/> as if
/// it had been told. Each question has a mark in store_marks: up to when it was asked. After days without a server it goes on from there.
/// </summary>
[WritingJob("It only notes how far it has asked. What it finds is kept by NoticeJob, each once. To ask twice changes nothing.")]
internal sealed class CatchUpJob(
    NpgsqlDataSource database, NoticeJob notices, Stores stores, IEnumerable<IStore> known, AppleApi appleApi, AppleSignature signature, AppleNotices reader,
    IOptions<NoticeSettings> settings, IOptions<AppleSettings> apple, IOptions<PurchasesSettings> pace, TimeProvider clock, ILogger<CatchUpJob> log) : BackgroundService
{
    /// <summary>A mark that is older is a danger: Google shows only the last 30 days.</summary>
    private const int WarnAfterDays = 7;

    /// <summary>Of a mark that is new. This job is older than the first purchase, so there is nothing before.</summary>
    private const int FirstDays = 6;

    /// <summary>In which a store still knows of a purchase that waits, or that is held.</summary>
    private const int OpenDays = 30;

    /// <summary>A refund can still be taken back, or a chargeback be won. Google: "within 120 days" for one that nobody knows of. Apple's history has 180.</summary>
    private const int RefundDays = 180;

    private const int Bite = 100;

    /// <summary>For one day, or one customer. Far more than there can be: a store that never comes to an end is not asked for ever.</summary>
    private const int MostPages = 2000;

    private static readonly TimeSpan Slice = TimeSpan.FromDays(1), Overlap = TimeSpan.FromDays(1), Held = TimeSpan.FromMinutes(10), AlarmAgain = TimeSpan.FromHours(1);

    /// <summary>What is newer may not be in the lists of the stores yet, and their clocks are not ours.</summary>
    private static readonly TimeSpan NotYet = TimeSpan.FromMinutes(5);

    private DateTimeOffset rang = DateTimeOffset.MinValue;

    /// <param name="Days">So far back the store answers.</param>
    /// <param name="AskAsync">Asks from a moment on, and says how far it came with StepAsync.</param>
    private sealed record Line(string Name, bool IsOn, int Days, TimeSpan Every, Func<Mark, CancellationToken, Task> AskAsync);

    private sealed record Mark(Line Line, DateTimeOffset DoneUntil, Guid? After, int Tries)
    {
        /// <summary>Of this run, in the ids of what it only wants to be looked at again.</summary>
        public DateTimeOffset Now { get; init; }
    }

    private GoogleStore? Google => known.OfType<GoogleStore>().FirstOrDefault();

    private TimeSpan Often => TimeSpan.FromHours(settings.Value.CatchUpHours);

    private Line[] Lines =>
    [
        new("apple_notices", apple.Value.IsOn, 180, Often, (mark, cancel) => AppleNoticesAsync(mark, sandbox: false, cancel)),
        new("apple_notices_sandbox", apple.Value.IsOn, 30, Often, (mark, cancel) => AppleNoticesAsync(mark, sandbox: true, cancel)),
        new("apple_refunds", apple.Value.IsOn, 180, TimeSpan.FromHours(24), AppleRefundsAsync),
        new("google_voided", Google != null, 30, Often, GoogleVoidedAsync),
        new("open", stores.Find(PurchaseStore.Apple) != null || stores.Find(PurchaseStore.Google) != null, 180, Often, OpenAsync),
    ];

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        using var often = new PeriodicTimer(TimeSpan.FromSeconds(pace.Value.LookEverySeconds), clock);
        try
        {
            while (await often.WaitForNextTickAsync(stop))
            {
                try
                {
                    await RunOnceAsync(stop);
                }
                catch (Exception e) when (!stop.IsCancellationRequested)
                {
                    log.LogError(e, "The stores were not all asked for what we missed. It goes on at the next look");
                }
            }
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
            // The server is stopping.
        }
    }

    /// <summary>Asks whatever is due. One that fails stops no other.</summary>
    /// <returns>How many questions were answered to the end.</returns>
    public async Task<int> RunOnceAsync(CancellationToken cancel)
    {
        var done = 0;
        foreach (var line in Lines.Where(line => line.IsOn))
        {
            if (await TakeAsync(line, cancel) is not { } mark) continue;
            try
            {
                await line.AskAsync(mark, cancel);
                await SaveAsync("done_until = greatest(done_until, @until), after_id = NULL, tries = 0, next_at = @next", mark, cancel, mark.Now - NotYet, clock.GetUtcNow() + line.Every);
                done++;
            }
            catch (Exception e) when (!cancel.IsCancellationRequested)
            {
                // Never with what the store wrote: these errors hold only our own words.
                log.LogWarning(e, "What we missed ({Name}) could not be asked for, try {Tries}. Up to {Until:O} it is done", line.Name, mark.Tries, mark.DoneUntil);
                await SaveAsync("next_at = @next", mark, cancel, next: clock.GetUtcNow() + TimeSpan.FromMinutes(Math.Min(60, Math.Pow(2, Math.Min(mark.Tries - 1, 6)))));
            }
        }
        await AlarmAsync(cancel);
        return done;
    }

    /// <summary>
    /// Get Notification History, a day at a time, so that a long gap is not begun anew after a crash. Everything is in it, also what reached us:
    /// a notice has the same number there, so it is kept once.
    /// </summary>
    private async Task AppleNoticesAsync(Mark mark, bool sandbox, CancellationToken cancel)
    {
        for (var from = From(mark); from < mark.Now - NotYet;)
        {
            var to = Earlier(from + Slice, mark.Now - NotYet);
            string? page = null;
            var pages = new HashSet<string>();
            do
            {
                (var texts, page) = await WithTimeAsync(limit => appleApi.NoticesAsync(sandbox, from, to, page, limit), cancel);
                if (!IsNew(pages, page)) throw new StrangeAnswerException("the pages of its history have no end");
                var found = new List<StoreNotice>();
                // One that is not from Apple stops it here: to go on would lose it, and somebody has to look.
                foreach (var text in texts) found.Add(reader.Read(text));
                await notices.KeepAsync(found, cancel);
                await StepAsync(mark, null, null, cancel);
            }
            while (page != null);
            await StepAsync(mark, to, null, cancel);
            from = to;
        }
    }

    /// <summary>
    /// Get Refund History, once a day for each player who bought something, by the newest purchase: Apple then tells of all refunds of that
    /// customer. Only what we do not know yet becomes a notice.
    /// </summary>
    private async Task AppleRefundsAsync(Mark mark, CancellationToken cancel)
    {
        var after = mark.After ?? Guid.Empty;
        while (await CustomersAsync(after, mark.Now, cancel) is { Count: > 0 } some)
        {
            foreach (var (player, key) in some)
            {
                try
                {
                    await RefundsOfAsync(new(PurchaseStore.Apple, false, key), cancel);
                }
                catch (StrangeAnswerException e) when (e.IsUnknown)
                {
                    log.LogError("Apple does not know a purchase of {Player} that it had confirmed. The refunds of the others are asked for all the same", player);
                }
                after = player;
                await StepAsync(mark, null, after, cancel);
            }
        }
    }

    private async Task RefundsOfAsync(StoreKey purchase, CancellationToken cancel)
    {
        string? page = null;
        var pages = new HashSet<string>();
        do
        {
            (var texts, page) = await WithTimeAsync(limit => appleApi.RefundsAsync(purchase, page, limit), cancel);
            var found = new List<StoreNotice>();
            foreach (var text in texts)
                if (ReadRefund(text) is { TakenBackAt: { } at } one && !await IsKnownAsync(one.Key, one.TakenBackMilli, cancel))
                    found.Add(new(PurchaseStore.Apple, $"refund:{one.Key.Key}:{at.ToUnixTimeMilliseconds()}:{one.TakenBackMilli}", "REFUND_HISTORY", at) { Key = one.Key.Key, Sandbox = one.Key.Sandbox });
            await notices.KeepAsync(found, cancel);
            if (IsNew(pages, page)) continue;
            log.LogError("Apple's list of the refunds of one customer has no end. What was in it is kept, and the others are asked for all the same");
            return;
        }
        while (page != null);
    }

    /// <returns>Null: it is for another app, or strange. One that cannot be read must not hide the refunds of everybody after it.</returns>
    private AppleTransaction? ReadRefund(string text)
    {
        try
        {
            var says = signature.Read(text, isFresh: false);
            return AppleTransaction.KeyOf(says, apple.Value.BundleId) is { } key ? AppleTransaction.Read(says, key) : null;
        }
        catch (Exception e) when (e is NotFromAppleException or StrangeAnswerException)
        {
            log.LogError("One entry in Apple's list of refunds cannot be read and is left out: {Reason}", e.Message);
            return null;
        }
    }

    /// <returns>False: this page was there already, or there are too many. No page at all is the end, and good.</returns>
    private static bool IsNew(HashSet<string> pages, string? page) => page == null || (pages.Count < MostPages && pages.Add(page));

    private async Task GoogleVoidedAsync(Mark mark, CancellationToken cancel)
    {
        for (var from = From(mark); from < mark.Now - NotYet;)
        {
            var to = Earlier(from + Slice, mark.Now - NotYet);
            string? page = null;
            var pages = new HashSet<string>();
            do
            {
                (var voided, page) = await WithTimeAsync(limit => Google!.VoidedAsync(from, to, page, limit), cancel);
                if (!IsNew(pages, page)) throw new GoogleTroubleException("lists voided purchases without an end");
                await notices.KeepAsync([.. voided.Select(one => new StoreNotice(PurchaseStore.Google, $"voided:{Short(one.Token)}:{one.Word}", StoreNotice.VoidedList, one.At)
                {
                    Key = one.Token,
                    Detail = one.Asked switch { true => StoreNotice.PlayerAsked, false => StoreNotice.NotAsked, null => "" },
                })], cancel);
                await StepAsync(mark, null, null, cancel);
            }
            while (page != null);
            await StepAsync(mark, to, null, cancel);
            from = to;
        }
    }

    /// <summary>
    /// What we know of and is not at its end: purchases that wait for cash or are held, and refunds that a store could take back. No store can be
    /// asked by our own id. Of a start without any word from a store we hear through Apple's history. At Google, what nobody brought is paid back
    /// after three days.
    /// </summary>
    private async Task OpenAsync(Mark mark, CancellationToken cancel)
    {
        var (run, day) = ($"{mark.Now:yyyyMMddHHmm}", $"{mark.Now:yyyyMMdd}");
        await using var read = database.CreateCommand(
            """
            SELECT store, sandbox, key, is_refund FROM (
                SELECT store, sandbox, key, false AS is_refund FROM purchase_waits WHERE since > @open
                UNION ALL SELECT store, sandbox, key, false FROM purchase_payments WHERE step = 2 AND paid_at > @open
                UNION ALL SELECT p.store, p.sandbox, p.key, true FROM refunds r JOIN purchase_payments p USING (store, sandbox, key)
                    WHERE p.step = 1 AND p.paid_at > @refund AND (r.share > 0 OR r.pieces_left < p.pieces)) one
            -- One that nobody could answer yet is still asked: a store that forgot it would get a new one each day.
            WHERE NOT EXISTS (SELECT FROM store_notices n WHERE n.done_at IS NULL AND NOT n.is_question AND n.store = one.store AND n.key = one.key)
            """);
        read.Parameters.AddWithValue("open", mark.Now.AddDays(-OpenDays).ToUniversalTime());
        read.Parameters.AddWithValue("refund", mark.Now.AddDays(-RefundDays).ToUniversalTime());
        var found = new List<StoreNotice>();
        await using (var row = await read.ExecuteReaderAsync(cancel))
            while (await row.ReadAsync(cancel))
            {
                var (key, isRefund) = (row.GetString(2), row.GetBoolean(3));
                found.Add(new((PurchaseStore)row.GetInt16(0), $"asked:{(isRefund ? day : run)}:{Short(key)}", isRefund ? StoreNotice.AskedRefund : StoreNotice.Asked, mark.Now) { Key = key, Sandbox = row.GetBoolean(1) });
            }
        foreach (var some in found.Where(one => stores.Find(one.Store) != null).Chunk(Bite)) await notices.KeepAsync(some, cancel);
    }

    /// <summary>A day before the mark: what happened late on that day may have come into the list later.</summary>
    private DateTimeOffset From(Mark mark)
    {
        // A minute less than the store allows, or it would refuse the whole question.
        var first = mark.Now.AddDays(-mark.Line.Days).AddMinutes(1);
        if (mark.DoneUntil < first)
            log.LogCritical("{Name}: nobody asked since {Until:O}, and the store answers only for {Days} days. What happened before {First:O} is lost to us. Compare the reports of the store with our book", mark.Line.Name, mark.DoneUntil, mark.Line.Days, first);
        var from = mark.DoneUntil - Overlap;
        return from < first ? first : from;
    }

    /// <summary>One server at a time, and only when it is due. What it takes is free again after a while, should it die.</summary>
    private async Task<Mark?> TakeAsync(Line line, CancellationToken cancel)
    {
        var now = clock.GetUtcNow();
        await using var connection = await database.OpenConnectionAsync(cancel);
        await using var transaction = await connection.BeginWriteAsync(cancel);
        await using var make = new NpgsqlCommand("INSERT INTO store_marks (name, done_until, next_at) VALUES (@name, @first, @now) ON CONFLICT DO NOTHING", connection, transaction);
        make.Parameters.AddWithValue("name", line.Name);
        make.Parameters.AddWithValue("first", now.AddDays(-FirstDays).ToUniversalTime());
        make.Parameters.AddWithValue("now", now.ToUniversalTime());
        await make.ExecuteNonQueryAsync(cancel);
        await using var take = new NpgsqlCommand(
            "UPDATE store_marks SET next_at = @held, tries = tries + 1 WHERE name = @name AND next_at <= @now RETURNING done_until, after_id, tries", connection, transaction);
        take.Parameters.AddWithValue("name", line.Name);
        take.Parameters.AddWithValue("held", (now + Held).ToUniversalTime());
        take.Parameters.AddWithValue("now", now.ToUniversalTime());
        Mark? mark = null;
        await using (var row = await take.ExecuteReaderAsync(cancel))
            if (await row.ReadAsync(cancel))
                mark = new(line, row.GetFieldValue<DateTimeOffset>(0), row.IsDBNull(1) ? null : row.GetGuid(1), row.GetInt32(2)) { Now = now };
        await transaction.CommitAsync(cancel);
        return mark;
    }

    /// <summary>So far it has come, and it goes on.</summary>
    private Task StepAsync(Mark mark, DateTimeOffset? until, Guid? after, CancellationToken cancel) =>
        SaveAsync("done_until = greatest(done_until, @until), after_id = coalesce(@after, after_id), next_at = @next", mark, cancel, until, clock.GetUtcNow() + Held, after);

    private async Task SaveAsync(string set, Mark mark, CancellationToken cancel, DateTimeOffset? until = null, DateTimeOffset? next = null, Guid? after = null)
    {
        await using var connection = await database.OpenConnectionAsync(cancel);
        await using var transaction = await connection.BeginWriteAsync(cancel);
        await using var write = new NpgsqlCommand($"UPDATE store_marks SET {set} WHERE name = @name", connection, transaction);
        write.Parameters.AddWithValue("name", mark.Line.Name);
        write.Parameters.Add(new("until", NpgsqlTypes.NpgsqlDbType.TimestampTz) { Value = (object?)until?.ToUniversalTime() ?? DBNull.Value });
        write.Parameters.Add(new("next", NpgsqlTypes.NpgsqlDbType.TimestampTz) { Value = (object?)next?.ToUniversalTime() ?? DBNull.Value });
        write.Parameters.Add(new("after", NpgsqlTypes.NpgsqlDbType.Uuid) { Value = (object?)after ?? DBNull.Value });
        await write.ExecuteNonQueryAsync(cancel);
        await transaction.CommitAsync(cancel);
    }

    private async Task<List<(Guid Player, string Key)>> CustomersAsync(Guid after, DateTimeOffset now, CancellationToken cancel)
    {
        await using var read = database.CreateCommand(
            """
            SELECT DISTINCT ON (player_id) player_id, key FROM purchase_payments
            WHERE store = 1 AND NOT sandbox AND step = 1 AND paid_at > @since AND player_id > @after ORDER BY player_id, paid_at DESC, key LIMIT @bite
            """);
        read.Parameters.AddWithValue("since", now.AddDays(-RefundDays).ToUniversalTime());
        read.Parameters.AddWithValue("after", after);
        read.Parameters.AddWithValue("bite", Bite);
        var some = new List<(Guid, string)>();
        await using var row = await read.ExecuteReaderAsync(cancel);
        while (await row.ReadAsync(cancel)) some.Add((row.GetGuid(0), row.GetString(1)));
        return some;
    }

    private async Task<bool> IsKnownAsync(StoreKey key, int share, CancellationToken cancel)
    {
        await using var read = database.CreateCommand("SELECT EXISTS (SELECT FROM refunds WHERE store = @store AND sandbox = @sandbox AND key = @key AND share = @share)");
        PurchaseRows.AddKey(read, key);
        read.Parameters.AddWithValue("share", share);
        return (bool)(await read.ExecuteScalarAsync(cancel))!;
    }

    /// <summary>Somebody is called long before the store forgets. Also when no server has the settings any more to ask it.</summary>
    private async Task AlarmAsync(CancellationToken cancel)
    {
        var now = clock.GetUtcNow();
        if (now >= rang && now - rang < AlarmAgain) return;
        await using var read = database.CreateCommand("SELECT name, done_until FROM store_marks WHERE done_until <= @old AND name <> 'apple_notices_sandbox' ORDER BY name");
        read.Parameters.AddWithValue("old", now.AddDays(-WarnAfterDays).ToUniversalTime());
        await using var row = await read.ExecuteReaderAsync(cancel);
        while (await row.ReadAsync(cancel))
        {
            var (name, days) = (row.GetString(0), (now - row.GetFieldValue<DateTimeOffset>(1)).Days);
            var left = (Lines.FirstOrDefault(line => line.Name == name)?.Days ?? 30) - days;
            log.LogCritical("{Name}: for {Days} days nobody could ask the store for what we missed. In {Left} days the store begins to forget it", name, days, Math.Max(0, left));
            rang = now;
        }
    }

    private async Task<T> WithTimeAsync<T>(Func<CancellationToken, Task<T>> ask, CancellationToken cancel)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        limit.CancelAfter(TimeSpan.FromSeconds(pace.Value.StoreSeconds * 3)); // a whole page
        return await ask(limit.Token);
    }

    private static DateTimeOffset Earlier(DateTimeOffset one, DateTimeOffset other) => one < other ? one : other;

    /// <summary>A token is longer than an id may be, and an id is shown.</summary>
    private static string Short(string key) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(key)));
}
