using System.Numerics;
using Game.Config;
using Game.Server.Box;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Summon;
using Game.Server.Wallet;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Game.Server.Admin;

/// <summary>Who does something on the admin page.</summary>
/// <param name="Session">Of the log only, it opens nothing. Null: not logged in.</param>
internal sealed record AdminWho(Guid? Session, string Address)
{
    public static readonly AdminWho Server = new(null, "");
}

/// <summary>One line of the log.</summary>
/// <param name="Action">A fixed word, such as "gift.send".</param>
/// <param name="Why">A fixed word when it was refused, else empty. Never anything that was typed: no line can be deleted.</param>
/// <param name="Switch">A row of switches.</param>
internal sealed record AdminDeed(string Action, string Why = "", Guid? Player = null, Guid? Gift = null, long? Switch = null)
{
    public bool Done { get; init; } = Why.Length == 0;

    /// <summary>What else it was done to, such as a guild.</summary>
    public Guid? About { get; init; }
}

/// <summary>
/// Everything the admin page writes, and the job that sends its gifts. Each action and its line in admin_log are one
/// transaction. The players themselves are only touched through ChangeHandler.RunForJobAsync, once each (ruling R45).
/// Every server runs the job, also one whose admin page is off.
/// </summary>
[WritingJob("It writes only the admin log, the orders for gifts and what an action of the page asks for in ActAsync. An order has the id of its form as its key, so the same form counts once. What a player gets goes through ChangeHandler.")]
internal sealed class AdminJob(
    NpgsqlDataSource database, ChangeHandler changes, IServiceScopeFactory scopes, SummonDice dice,
    IOptions<AdminSettings> settings, IOptions<ServerSettings> server, TimeProvider clock, ILogger<AdminJob> log) : BackgroundService
{
    internal const string MailReason = "Admin.Gift";
    internal const string NameReason = "Admin.NameReset";
    internal const int MinutesToConfirm = 15;
    private const int PlayersAtOnce = 500;
    private const int FailuresInTheLog = 5;
    private const int FailuresInARow = 20; // of the passing kind: then it is the database, not the player

    private static readonly TimeSpan LookEvery = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan WaitAfterFailures = TimeSpan.FromMinutes(1);

    private static readonly TimeSpan TidyEvery = TimeSpan.FromHours(1);

    /// <summary>
    /// Not a lock on the row: there, servers that keep on giving could let "Stop" wait for ever, here they queue behind it.
    /// 63 is this ticket's, so it is never the key of a login, a friend code or the migrations.
    /// </summary>
    private const string GiftLock = "pg_advisory_xact_lock(63, hashtext(@gift::text))";

    private readonly SemaphoreSlim wake = new(0, 1);

    /// <summary>For what changes nothing or was refused. An action that changes something writes its line itself. Hanging up does not keep a line out of the log.</summary>
    public Task RecordAsync(AdminWho who, AdminDeed deed) => WriteAsync(async write =>
    {
        await NoteAsync(write, who, deed);
        return true;
    });

    /// <summary>For an action on tables that are not of this file: the work and its line in the log are one transaction.</summary>
    /// <param name="work">Uses only the command it gets. A refusal must come before anything is written.</param>
    /// <returns>Why not, or null.</returns>
    public async Task<string?> ActAsync(AdminWho who, Func<Func<string, NpgsqlCommand>, CancellationToken, Task<AdminDeed>> work)
    {
        var refused = await WriteAsync(async write =>
        {
            var deed = await work(write.Command, write.Cancel);
            await NoteAsync(write, who, deed);
            return deed.Done ? null : deed.Why;
        });
        Wake();
        return refused;
    }

    /// <summary>
    /// Writes the order down. A small one is on its way with that, a large one waits for <see cref="ConfirmAsync"/>. The same
    /// form a second time changes nothing.
    /// </summary>
    /// <returns>Why not, or null: there is a gift with this id now.</returns>
    public async Task<string?> OrderAsync(AdminWho who, GiftOrder order)
    {
        string? problem;
        await using (var scope = scopes.CreateAsyncScope()) problem = order.Problem(scope.ServiceProvider.GetRequiredService<GameConfig>());
        var refused = await WriteAsync(async write =>
        {
            // One order after the other, or two at one moment would not see each other in the sum of the day.
            await using (var turn = write.Command("SELECT pg_advisory_xact_lock(63, 0)")) await turn.ExecuteNonQueryAsync(write.Cancel);
            var why = problem ?? await SaveAsync(write, order);
            // Only ids that are known to be there: the log points at them.
            await NoteAsync(write, who, new("gift.order", why ?? "", why is null or "sent_before" ? order.Player : null, why is null or "sent_before" or "form_used" ? order.Id : null));
            if (why != null) return why;
            var gift = (await FindAsync(write, order.Id))!;
            var large = GiftOrder.IsLarge(gift.Lines, gift.Players, await RecentAsync(write.Command, order.Player, write.Cancel), settings.Value)
                || (order.Player != null && GiftOrder.IsLarge(gift.Lines, 1, await RecentToSinglesAsync(write.Command, write.Cancel), settings.Value, settings.Value.GiftLimitTimesForSingles));
            return large ? null : await StartAsync(write, who, order.Id);
        });
        Wake();
        return refused == "sent_before" ? null : refused;
    }

    /// <summary>The second yes for a large gift.</summary>
    /// <returns>Why not, or null: it is on its way.</returns>
    public async Task<string?> ConfirmAsync(AdminWho who, Guid gift)
    {
        var refused = await WriteAsync(async write =>
        {
            var found = await FindAsync(write, gift, " FOR NO KEY UPDATE");
            var why = found switch
            {
                null => "no_gift",
                { State: not GiftState.Waiting } => "sent_before",
                _ => null,
            };
            if (why == null) return await StartAsync(write, who, gift);
            await NoteAsync(write, who, new("gift.send", why, Gift: found?.Id));
            return why;
        });
        Wake();
        return refused == "sent_before" ? null : refused;
    }

    /// <summary>Whoever has it keeps it. From the moment this is saved nobody else gets it, on any server.</summary>
    /// <returns>Why not, or null.</returns>
    public Task<string?> StopAsync(AdminWho who, Guid gift) => WriteAsync(async write =>
    {
        await using (var turn = write.Command($"SELECT {GiftLock}")) // waits for the players who are getting it right now
        {
            turn.Parameters.AddWithValue("gift", gift);
            await turn.ExecuteNonQueryAsync(write.Cancel);
        }
        var found = await FindAsync(write, gift, " FOR NO KEY UPDATE");
        var why = found?.State switch
        {
            null => "no_gift",
            GiftState.Running => null,
            _ => "not_running",
        };
        if (why == null)
        {
            await using var stop = write.Command($"UPDATE admin_gifts SET stopped_at = now(), {End} WHERE id = @gift");
            stop.Parameters.AddWithValue("gift", gift);
            await stop.ExecuteNonQueryAsync(write.Cancel);
        }
        await NoteAsync(write, who, new("gift.stop", why ?? "", why == null ? found!.Player : null, found?.Id));
        return why;
    });

    /// <summary>What was given in the last 24 hours: to this player, or to all.</summary>
    public Task<IReadOnlyDictionary<GiftSort, BigInteger>> RecentAsync(Guid? player, CancellationToken cancel) => RecentAsync(sql => database.CreateCommand(sql), player, cancel);

    /// <summary>The same for all gifts to a single player, whoever got them.</summary>
    public Task<IReadOnlyDictionary<GiftSort, BigInteger>> RecentToSinglesAsync(CancellationToken cancel) => RecentToSinglesAsync(sql => database.CreateCommand(sql), cancel);

    private static async Task<IReadOnlyDictionary<GiftSort, BigInteger>> RecentToSinglesAsync(Func<string, NpgsqlCommand> command, CancellationToken cancel)
    {
        await using var read = command("SELECT contents::text, 1::bigint FROM admin_gifts WHERE ordered_at > now() - interval '24 hours' AND player_id IS NOT NULL");
        return await SumAsync(read, cancel);
    }

    private static async Task<IReadOnlyDictionary<GiftSort, BigInteger>> RecentAsync(Func<string, NpgsqlCommand> command, Guid? player, CancellationToken cancel)
    {
        // One player also got what all got. All together got what was sent to all, as often as there were players.
        await using var read = command(
            """
            SELECT contents::text, CASE WHEN @player IS NULL THEN players ELSE 1 END FROM admin_gifts
            WHERE ordered_at > now() - interval '24 hours' AND (player_id IS NULL OR player_id = @player)
            """);
        read.Parameters.Add(new("player", NpgsqlTypes.NpgsqlDbType.Uuid) { Value = (object?)player ?? DBNull.Value });
        return await SumAsync(read, cancel);
    }

    private static async Task<IReadOnlyDictionary<GiftSort, BigInteger>> SumAsync(NpgsqlCommand read, CancellationToken cancel)
    {
        var sums = new Dictionary<GiftSort, BigInteger>();
        await using var row = await read.ExecuteReaderAsync(cancel);
        while (await row.ReadAsync(cancel)) GiftOrder.Add(sums, GiftLine.Read(row.GetString(0)), row.GetInt64(1));
        return sums;
    }

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        var nextTidy = DateTimeOffset.MinValue;
        try
        {
            while (true)
            {
                var wait = LookEvery;
                try
                {
                    if (!await RunOnceAsync(stop) | !await TellAsync(stop)) wait = WaitAfterFailures;
                    if (clock.GetUtcNow() >= nextTidy)
                    {
                        await ForgetAddressesAsync();
                        nextTidy = clock.GetUtcNow() + TidyEvery;
                    }
                }
                catch (Exception e) when (!stop.IsCancellationRequested)
                {
                    log.LogError(e, "Sending the gifts of the admin page failed. Next try in a minute");
                    wait = WaitAfterFailures;
                }
                using var over = CancellationTokenSource.CreateLinkedTokenSource(stop);
                await Task.WhenAny(wake.WaitAsync(over.Token), Task.Delay(wait, clock, over.Token));
                await over.CancelAsync();
                stop.ThrowIfCancellationRequested();
            }
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
            // The server is stopping. Another one goes on, or this one after its next start.
        }
    }

    /// <summary>An address is about a person, so it goes after some time. The line in the log stays.</summary>
    internal Task<int> ForgetAddressesAsync() => WriteAsync(async write =>
    {
        await using var forget = write.Command("DELETE FROM admin_log_addresses WHERE at < now() - make_interval(days => @days)");
        forget.Parameters.AddWithValue("days", settings.Value.AddressDays);
        return await forget.ExecuteNonQueryAsync(write.Cancel);
    });

    /// <summary>Goes through all gifts that are on their way. What another server or an earlier run has given is left out.</summary>
    /// <returns>False: something is left that did not work.</returns>
    internal async Task<bool> RunOnceAsync(CancellationToken cancel)
    {
        var tried = new HashSet<Guid>();
        var all = await SendToOneEachAsync(tried, cancel);
        foreach (var gift in await RunningAsync("player_id IS NULL", cancel)) all &= await TryAsync(gift, tried, cancel);
        return all;
    }

    /// <summary>Those to a single player go first, and again between the bites of a large one: somebody is waiting for help.</summary>
    /// <param name="tried">Each once in a run, so that one that fails does not hold up the large ones.</param>
    private async Task<bool> SendToOneEachAsync(HashSet<Guid> tried, CancellationToken cancel)
    {
        var all = true;
        foreach (var gift in await RunningAsync("player_id IS NOT NULL", cancel))
            if (tried.Add(gift.Id)) all &= await TryAsync(gift, tried, cancel);
        return all;
    }

    /// <summary>
    /// A mail to everybody whose name was taken away since. The mailbox carries nothing without a thing in it, so there is a
    /// little gold in it. The same change notes that it was sent, so nobody gets it twice.
    /// </summary>
    /// <returns>False: something is left that did not work.</returns>
    internal async Task<bool> TellAsync(CancellationToken cancel)
    {
        await using (var any = database.CreateCommand("SELECT EXISTS (SELECT FROM name_notices WHERE told_at IS NULL AND given_up_at IS NULL)"))
            if (await any.ExecuteScalarAsync(cancel) is not true) return true; // nearly always, every few seconds
        // Older ones RunForJobAsync refuses, because a repeat could be a second mail. They end like a gift that is too old.
        var oldest = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime).AddDays(1 - Math.Max(1, server.Value.RequestDays - 1));
        var givenUp = await WriteAsync(async write =>
        {
            await using var end = write.Command("UPDATE name_notices SET given_up_at = now() WHERE told_at IS NULL AND given_up_at IS NULL AND at < @oldest");
            end.Parameters.AddWithValue("oldest", oldest.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));
            return await end.ExecuteNonQueryAsync(write.Cancel);
        });
        if (givenUp > 0) log.LogError("{Count} players were never told that their name was taken away. It did not work for days, and is not tried any more", givenUp);

        await using var scope = scopes.CreateAsyncScope();
        var (box, all, after) = (scope.ServiceProvider.GetRequiredService<PlayerBox>(), true, 0L);
        while (true)
        {
            var waiting = new List<(long Id, Guid Player, DateTime At)>();
            await using (var read = database.CreateCommand("SELECT id, player_id, at FROM name_notices WHERE told_at IS NULL AND given_up_at IS NULL AND id > @after ORDER BY id LIMIT 500"))
            {
                read.Parameters.AddWithValue("after", after); // those that fail hold up nobody
                await using var row = await read.ExecuteReaderAsync(cancel);
                while (await row.ReadAsync(cancel)) waiting.Add((row.GetInt64(0), row.GetGuid(1), row.GetDateTime(2)));
            }
            if (waiting.Count == 0) return all;
            after = waiting[^1].Id;
            all &= await TellAsync(box, waiting, cancel);
        }
    }

    private async Task<bool> TellAsync(PlayerBox box, List<(long Id, Guid Player, DateTime At)> waiting, CancellationToken cancel)
    {
        var all = true;
        foreach (var (id, player, at) in waiting)
        {
            try
            {
                // The day of the notice and not today: two servers with midnight between them would ask for two mails.
                await changes.RunForJobAsync($"{NameReason}.{id}", DateOnly.FromDateTime(at), player, async (change, request) =>
                {
                    // Two things hold "once" here: the day in the request above, and told_at below for a list that is days old.
                    await using var note = change.Command(
                        """
                        UPDATE name_notices SET told_at = now() WHERE id = @id AND told_at IS NULL
                        RETURNING EXISTS (SELECT FROM logins WHERE player_id = @me)
                        """);
                    note.Parameters.AddWithValue("id", id);
                    if (await note.ExecuteScalarAsync(change.Cancel) is not true) return false; // told before, or the account was deleted
                    await box.MailAsync(change, request, NameReason, [Gift.Goods(WalletItems.Gold, settings.Value.NameMailGold)]);
                    return true;
                }, cancel);
            }
            catch (Exception e) when (!cancel.IsCancellationRequested)
            {
                log.LogWarning(e, "Player {Player} could not be told that their name was taken away. It is tried again", player);
                all = false;
            }
        }
        return all;
    }

    private async Task<List<SavedGift>> RunningAsync(string which, CancellationToken cancel)
    {
        await using var read = database.CreateCommand($"{SelectGift} WHERE ordered_at IS NOT NULL AND ended_at IS NULL AND {which} ORDER BY ordered_at");
        return await ReadGiftsAsync(read, cancel);
    }

    private async Task<bool> TryAsync(SavedGift gift, HashSet<Guid> tried, CancellationToken cancel)
    {
        try
        {
            return await SendAsync(gift, tried, cancel);
        }
        catch (Exception e) when (!cancel.IsCancellationRequested)
        {
            log.LogError(e, "Gift {Gift} stopped on the way. It goes on later", gift.Id);
            return false;
        }
    }

    private async Task<bool> SendAsync(SavedGift gift, HashSet<Guid> tried, CancellationToken cancel)
    {
        var day = DateOnly.FromDateTime(gift.OrderedAt!.Value);
        var age = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime).DayNumber - day.DayNumber;
        if (age < 0) return false; // the clock of this server is behind
        if (age >= Math.Max(1, server.Value.RequestDays - 1)) // from here on RunForJobAsync refuses
        {
            await EndAsync(gift);
            return true;
        }

        await using var scope = scopes.CreateAsyncScope();
        if (GiftOrder.ProblemOfLines(gift.Lines, scope.ServiceProvider.GetRequiredService<GameConfig>()) != null)
        {
            log.LogError("Gift {Gift} has something in it that this server's config does not know", gift.Id);
            return false;
        }

        var (failed, inARow, after, others) = (0, 0, Guid.Empty, true);
        while (await NextAsync(gift, after, cancel) is { Count: > 0 } players)
        {
            foreach (var (player, wants) in players)
            {
                if (!wants) continue;
                try
                {
                    await GiveAsync(scope.ServiceProvider, gift, day, player, cancel);
                    inARow = 0;
                }
                catch (Exception e) when (!cancel.IsCancellationRequested)
                {
                    // One player never stops the others. A few lines say what is wrong, a million would only fill the disk.
                    if (++failed <= FailuresInTheLog) log.LogWarning(e, "Gift {Gift} did not reach player {Player}. It is tried again", gift.Id, player);
                    inARow = Faults.IsPassing(e) ? inARow + 1 : 0;
                    if (inARow >= FailuresInARow) throw;
                }
            }
            after = players[^1].Player;
            if (gift.Player != null) break;
            others &= await SendToOneEachAsync(tried, cancel);
        }
        if (failed == 0) await EndAsync(gift);
        else log.LogWarning("Gift {Gift}: {Failed} players could not be given it yet", gift.Id, failed);
        return failed == 0 && others;
    }

    internal async Task GiveAsync(IServiceProvider scope, SavedGift gift, DateOnly day, Guid player, CancellationToken cancel)
    {
        var (box, terms) = (scope.GetRequiredService<PlayerBox>(), scope.GetRequiredService<SummonTerms>());
        await changes.RunForJobAsync($"{MailReason}.{gift.Id}", day, player, async (change, request) =>
        {
            // "Stop" waits until this one is done, and whoever comes after "Stop" waits for that and finds the gift stopped.
            await using (var turn = change.Command($"SELECT {GiftLock.Replace("lock(", "lock_shared(", StringComparison.Ordinal)}"))
            {
                turn.Parameters.AddWithValue("gift", gift.Id);
                await turn.ExecuteNonQueryAsync(change.Cancel);
            }
            await using (var running = change.Command("SELECT 1 FROM admin_gifts WHERE id = @gift AND ended_at IS NULL"))
            {
                running.Parameters.AddWithValue("gift", gift.Id);
                if (await running.ExecuteScalarAsync(change.Cancel) == null) return false;
            }
            // An account that is being deleted has no login any more. Under the player's lock nobody can take it away meanwhile.
            await using var note = change.Command(
                """
                INSERT INTO admin_gift_players (gift_id, player_id) SELECT @gift, @me WHERE EXISTS (SELECT FROM logins WHERE player_id = @me)
                ON CONFLICT DO NOTHING
                """);
            note.Parameters.AddWithValue("gift", gift.Id);
            if (await note.ExecuteNonQueryAsync(change.Cancel) == 0) return false;
            await box.MailAsync(change, request, MailReason,
                GiftOrder.Gifts(gift.Lines, () => terms.StartLuckLowest + dice.Below(terms.StartLuckHighest - terms.StartLuckLowest + 1)));
            return true;
        }, cancel);
    }

    /// <summary>The next players in the order of their ids, and who of them still has to get it. Never more than one bite, however many have it. Nobody once it was stopped.</summary>
    internal async Task<List<(Guid Player, bool Wants)>> NextAsync(SavedGift gift, Guid after, CancellationToken cancel)
    {
        await using var next = database.CreateCommand(
            $"""
            SELECT p.id, {(gift.Player == null ? "p.created_at <= @until" : "true")}
                AND EXISTS (SELECT FROM logins l WHERE l.player_id = p.id)
                AND NOT EXISTS (SELECT FROM admin_gift_players g WHERE g.gift_id = @gift AND g.player_id = p.id)
            FROM (SELECT id, created_at FROM players WHERE {(gift.Player == null ? "id > @after" : "id = @one")}
                AND EXISTS (SELECT FROM admin_gifts WHERE id = @gift AND ended_at IS NULL) ORDER BY id LIMIT @most) p ORDER BY p.id
            """);
        next.Parameters.AddWithValue("gift", gift.Id);
        next.Parameters.AddWithValue("until", gift.Until);
        next.Parameters.AddWithValue("after", after);
        next.Parameters.AddWithValue("one", gift.Player ?? Guid.Empty);
        next.Parameters.AddWithValue("most", PlayersAtOnce);
        var players = new List<(Guid, bool)>();
        await using var row = await next.ExecuteReaderAsync(cancel);
        while (await row.ReadAsync(cancel)) players.Add((row.GetGuid(0), row.GetBoolean(1)));
        return players;
    }

    private const string End = "ended_at = now(), given = (SELECT count(*) FROM admin_gift_players WHERE gift_id = @gift)";

    private Task EndAsync(SavedGift gift) => WriteAsync(async write =>
    {
        await using var end = write.Command($"UPDATE admin_gifts SET {End} WHERE id = @gift AND ended_at IS NULL");
        end.Parameters.AddWithValue("gift", gift.Id);
        if (await end.ExecuteNonQueryAsync(write.Cancel) == 0) return false; // another server was first, or it was stopped
        var given = (await FindAsync(write, gift.Id))!.Given;
        await NoteAsync(write, AdminWho.Server, new("gift.ended", given < gift.Players ? "not_all" : "", gift.Player, gift.Id));
        return true;
    });

    private async Task<string?> SaveAsync(Writing write, GiftOrder order)
    {
        // Everybody who can still log in: a deleted account keeps its row, without a login.
        await using var save = write.Command(
            """
            INSERT INTO admin_gifts (id, player_id, until, players, contents, note)
            SELECT @id, @player, t.until, a.players, @contents::jsonb, @note
            FROM (SELECT now() - make_interval(secs => @settle) AS until) t CROSS JOIN LATERAL (
                SELECT count(*) AS players FROM players p
                WHERE ((@player IS NULL AND p.created_at <= t.until) OR p.id = @player) AND EXISTS (SELECT FROM logins l WHERE l.player_id = p.id)) a
            WHERE a.players > 0 ON CONFLICT (id) DO NOTHING
            """);
        save.Parameters.AddWithValue("id", order.Id);
        save.Parameters.Add(new("player", NpgsqlTypes.NpgsqlDbType.Uuid) { Value = (object?)order.Player ?? DBNull.Value });
        save.Parameters.AddWithValue("settle", (double)settings.Value.SettleSeconds);
        save.Parameters.AddWithValue("contents", GiftLine.Write(order.Lines));
        save.Parameters.AddWithValue("note", order.Note);
        if (await save.ExecuteNonQueryAsync(write.Cancel) == 1) return null;
        return await FindAsync(write, order.Id) is not { } first ? "no_player" : first.IsSame(order) ? "sent_before" : "form_used";
    }

    private static async Task<string?> StartAsync(Writing write, AdminWho who, Guid gift)
    {
        await using var start = write.Command(
            """
            UPDATE admin_gifts SET ordered_at = now()
            WHERE id = @gift AND ordered_at IS NULL AND made_at > now() - make_interval(mins => @minutes) RETURNING player_id
            """);
        start.Parameters.AddWithValue("gift", gift);
        start.Parameters.AddWithValue("minutes", MinutesToConfirm);
        var started = await start.ExecuteScalarAsync(write.Cancel);
        var why = started == null ? "too_late" : null;
        await NoteAsync(write, who, new("gift.send", why ?? "", started as Guid?, gift));
        return why;
    }

    private const string SelectGift =
        """
        SELECT id, player_id, until, players, contents::text, note, made_at, ordered_at, ended_at, stopped_at IS NOT NULL,
            CASE WHEN ordered_at IS NULL THEN 0 ELSE coalesce(given, (SELECT count(*) FROM admin_gift_players g WHERE g.gift_id = admin_gifts.id)) END FROM admin_gifts
        """;

    /// <summary>The newest ones, for the first page.</summary>
    public async Task<List<SavedGift>> NewestAsync(int most, CancellationToken cancel)
    {
        await using var read = database.CreateCommand(SelectGift + " ORDER BY made_at DESC LIMIT @most");
        read.Parameters.AddWithValue("most", most);
        return await ReadGiftsAsync(read, cancel);
    }

    private static async Task<List<SavedGift>> ReadGiftsAsync(NpgsqlCommand read, CancellationToken cancel)
    {
        var gifts = new List<SavedGift>();
        await using var row = await read.ExecuteReaderAsync(cancel);
        while (await row.ReadAsync(cancel)) gifts.Add(ReadGift(row));
        return gifts;
    }

    public async Task<SavedGift?> FindAsync(Guid gift, CancellationToken cancel)
    {
        await using var read = database.CreateCommand(SelectGift + " WHERE id = @gift");
        read.Parameters.AddWithValue("gift", gift);
        await using var row = await read.ExecuteReaderAsync(cancel);
        return await row.ReadAsync(cancel) ? ReadGift(row) : null;
    }

    private static async Task<SavedGift?> FindAsync(Writing write, Guid gift, string locked = "")
    {
        await using var read = write.Command(SelectGift + " WHERE id = @gift" + locked);
        read.Parameters.AddWithValue("gift", gift);
        await using var row = await read.ExecuteReaderAsync(write.Cancel);
        return await row.ReadAsync(write.Cancel) ? ReadGift(row) : null;
    }

    private static SavedGift ReadGift(NpgsqlDataReader row) => new(
        row.GetGuid(0), row.IsDBNull(1) ? null : row.GetGuid(1), row.GetDateTime(2), row.GetInt64(3), GiftLine.Read(row.GetString(4)), row.GetString(5),
        row.GetDateTime(6), row.IsDBNull(7) ? null : row.GetDateTime(7), row.IsDBNull(8) ? null : row.GetDateTime(8), row.GetBoolean(9), row.GetInt64(10));

    private static Task NoteAsync(Writing write, AdminWho who, AdminDeed deed) => NoteAsync(write.Command, who, deed, write.Cancel);

    /// <summary>For an action that is a change of one player: its line in the log is written in that same change.</summary>
    internal static async Task NoteAsync(Func<string, NpgsqlCommand> command, AdminWho who, AdminDeed deed, CancellationToken cancel)
    {
        await using var note = command(
            """
            WITH line AS (INSERT INTO admin_log (session_id, action, done, why, player_id, gift_id, switch_id, about) VALUES (@session, @action, @done, @why, @player, @gift, @switch, @about) RETURNING id)
            INSERT INTO admin_log_addresses (log_id, address) SELECT id, @address FROM line WHERE @address <> ''
            """);
        note.Parameters.AddWithValue("address", who.Address);
        note.Parameters.AddWithValue("action", deed.Action);
        note.Parameters.AddWithValue("done", deed.Done);
        note.Parameters.AddWithValue("why", deed.Why);
        foreach (var (name, id) in new[] { ("session", who.Session), ("player", deed.Player), ("gift", deed.Gift), ("about", deed.About) })
            note.Parameters.Add(new(name, NpgsqlTypes.NpgsqlDbType.Uuid) { Value = (object?)id ?? DBNull.Value });
        note.Parameters.Add(new("switch", NpgsqlTypes.NpgsqlDbType.Bigint) { Value = (object?)deed.Switch ?? DBNull.Value });
        await note.ExecuteNonQueryAsync(cancel);
    }

    private async Task<T> WriteAsync<T>(Func<Writing, Task<T>> work)
    {
        var cancel = CancellationToken.None; // whoever hangs up in the middle undoes nothing. The limits in Database.cs end what hangs
        await using var connection = await database.OpenConnectionAsync(cancel);
        await using var transaction = await connection.BeginWriteAsync(cancel); // leaving without a commit undoes everything
        var answer = await work(new(connection, transaction, cancel));
        await transaction.CommitAsync(cancel);
        return answer;
    }

    private void Wake()
    {
        try
        {
            wake.Release();
        }
        catch (SemaphoreFullException)
        {
            // Somebody woke it already.
        }
    }

    private sealed record Writing(NpgsqlConnection Connection, NpgsqlTransaction Transaction, CancellationToken Cancel)
    {
        public NpgsqlCommand Command(string sql) => new(sql, Connection, Transaction);
    }
}
