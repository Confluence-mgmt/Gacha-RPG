using System.Security.Cryptography;
using Game.Config;
using Game.Server.Box;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Summon;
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
internal sealed record AdminDeed(string Action, string Why = "", Guid? Player = null, Guid? Gift = null)
{
    public bool Done { get; init; } = Why.Length == 0;
}

/// <summary>
/// Everything the admin page writes, and the job that sends its gifts. Each action and its line in admin_log are one
/// transaction. The players themselves are only touched through ChangeHandler.RunForJobAsync, once each (ruling R45).
/// Every server runs the job, also one whose admin page is off.
/// </summary>
[WritingJob("It writes only the admin log and the orders for gifts. An order has the id of its form as its key, so the same form counts once. What a player gets goes through ChangeHandler.")]
internal sealed class AdminJob(
    NpgsqlDataSource database, ChangeHandler changes, IServiceScopeFactory scopes, SummonDice dice,
    IOptions<AdminSettings> settings, IOptions<ServerSettings> server, TimeProvider clock, ILogger<AdminJob> log) : BackgroundService
{
    internal const string MailReason = "Admin.Gift";
    internal const int MinutesToConfirm = 15;
    private const int PlayersAtOnce = 500;
    private const int FailuresInTheLog = 5;
    private const int FailuresInARow = 20; // of the passing kind: then it is the database, not the player

    private static readonly TimeSpan LookEvery = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan WaitAfterFailures = TimeSpan.FromMinutes(1);

    private readonly SemaphoreSlim wake = new(0, 1);

    /// <summary>For what changes nothing or was refused. An action that changes something writes its line itself.</summary>
    public Task RecordAsync(AdminWho who, AdminDeed deed, CancellationToken cancel) => WriteAsync(async write =>
    {
        await NoteAsync(write, who, deed);
        return true;
    }, cancel);

    /// <summary>
    /// Writes the order down. A small one is on its way with that, a large one waits for <see cref="ConfirmAsync"/>. The same
    /// form a second time changes nothing.
    /// </summary>
    /// <returns>Why not, or null: there is a gift with this id now.</returns>
    public async Task<string?> OrderAsync(AdminWho who, GiftOrder order, CancellationToken cancel)
    {
        string? problem;
        await using (var scope = scopes.CreateAsyncScope()) problem = order.Problem(scope.ServiceProvider.GetRequiredService<GameConfig>());
        var refused = await WriteAsync(async write =>
        {
            var why = problem ?? await SaveAsync(write, order);
            // Only ids that are known to be there: the log points at them.
            await NoteAsync(write, who, new("gift.order", why ?? "", why is null or "sent_before" ? order.Player : null, why is null or "sent_before" or "form_used" ? order.Id : null));
            return why == null && !IsLarge((await FindAsync(write, order.Id))!) ? await StartAsync(write, who, order.Id) : why;
        }, cancel);
        Wake();
        return refused == "sent_before" ? null : refused;
    }

    /// <summary>The second yes for a large gift.</summary>
    /// <returns>Why not, or null: it is on its way.</returns>
    public async Task<string?> ConfirmAsync(AdminWho who, Guid gift, CancellationToken cancel)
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
        }, cancel);
        Wake();
        return refused == "sent_before" ? null : refused;
    }

    /// <summary>Whether it needs the second yes.</summary>
    public bool IsLarge(SavedGift gift) => GiftOrder.IsLarge(gift.Lines, gift.Players, settings.Value);

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        try
        {
            while (true)
            {
                var wait = LookEvery;
                try
                {
                    if (!await RunOnceAsync(stop)) wait = WaitAfterFailures;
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

    /// <summary>Goes through all gifts that are on their way. What another server or an earlier run has given is left out.</summary>
    /// <returns>False: something is left that did not work.</returns>
    internal async Task<bool> RunOnceAsync(CancellationToken cancel)
    {
        var running = new List<SavedGift>();
        await using (var read = database.CreateCommand(SelectGift + " WHERE ordered_at IS NOT NULL AND ended_at IS NULL ORDER BY ordered_at"))
        await using (var row = await read.ExecuteReaderAsync(cancel))
            while (await row.ReadAsync(cancel)) running.Add(ReadGift(row));

        var all = true;
        foreach (var gift in running)
        {
            try
            {
                all &= await SendAsync(gift, cancel);
            }
            catch (Exception e) when (!cancel.IsCancellationRequested)
            {
                log.LogError(e, "Gift {Gift} stopped on the way. It goes on later", gift.Id);
                all = false;
            }
        }
        return all;
    }

    private async Task<bool> SendAsync(SavedGift gift, CancellationToken cancel)
    {
        var day = DateOnly.FromDateTime(gift.OrderedAt!.Value);
        var age = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime).DayNumber - day.DayNumber;
        if (age < 0) return false; // the clock of this server is behind
        if (age >= Math.Max(1, server.Value.RequestDays - 1)) // from here on RunForJobAsync refuses
        {
            await EndAsync(gift, cancel);
            return true;
        }

        await using var scope = scopes.CreateAsyncScope();
        if (GiftOrder.ProblemOfLines(gift.Lines, scope.ServiceProvider.GetRequiredService<GameConfig>()) != null)
        {
            log.LogError("Gift {Gift} has something in it that this server's config does not know", gift.Id);
            return false;
        }

        var (failed, inARow, after) = (0, 0, Guid.Empty);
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
        }
        if (failed == 0) await EndAsync(gift, cancel);
        else log.LogWarning("Gift {Gift}: {Failed} players could not be given it yet", gift.Id, failed);
        return failed == 0;
    }

    private async Task GiveAsync(IServiceProvider scope, SavedGift gift, DateOnly day, Guid player, CancellationToken cancel)
    {
        var (box, terms) = (scope.GetRequiredService<PlayerBox>(), scope.GetRequiredService<SummonTerms>());
        await changes.RunForJobAsync($"{MailReason}.{gift.Id}", day, player, async (change, request) =>
        {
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

    /// <summary>The next players in the order of their ids, and who of them still has to get it. Never more than one bite, however many have it.</summary>
    private async Task<List<(Guid Player, bool Wants)>> NextAsync(SavedGift gift, Guid after, CancellationToken cancel)
    {
        await using var next = database.CreateCommand(
            $"""
            SELECT p.id, {(gift.Player == null ? "p.created_at <= @until" : "true")}
                AND EXISTS (SELECT FROM logins l WHERE l.player_id = p.id)
                AND NOT EXISTS (SELECT FROM admin_gift_players g WHERE g.gift_id = @gift AND g.player_id = p.id)
            FROM (SELECT id, created_at FROM players WHERE {(gift.Player == null ? "id > @after" : "id = @one")} ORDER BY id LIMIT @most) p ORDER BY p.id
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

    private Task EndAsync(SavedGift gift, CancellationToken cancel) => WriteAsync(async write =>
    {
        await using var end = write.Command(
            "UPDATE admin_gifts SET ended_at = now(), given = (SELECT count(*) FROM admin_gift_players WHERE gift_id = @gift) WHERE id = @gift AND ended_at IS NULL");
        end.Parameters.AddWithValue("gift", gift.Id);
        if (await end.ExecuteNonQueryAsync(cancel) == 0) return false; // another server was first
        var given = (await FindAsync(write, gift.Id))!.Given;
        await NoteAsync(write, AdminWho.Server, new("gift.ended", given < gift.Players ? "not_all" : "", gift.Player, gift.Id));
        return true;
    }, cancel);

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
        SELECT id, player_id, until, players, contents::text, note, made_at, ordered_at, ended_at,
            CASE WHEN ordered_at IS NULL THEN 0 ELSE coalesce(given, (SELECT count(*) FROM admin_gift_players g WHERE g.gift_id = admin_gifts.id)) END FROM admin_gifts
        """;

    /// <summary>The newest ones, for the first page.</summary>
    public async Task<List<SavedGift>> NewestAsync(int most, CancellationToken cancel)
    {
        await using var read = database.CreateCommand(SelectGift + " ORDER BY made_at DESC LIMIT @most");
        read.Parameters.AddWithValue("most", most);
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
        row.GetDateTime(6), row.IsDBNull(7) ? null : row.GetDateTime(7), row.IsDBNull(8) ? null : row.GetDateTime(8), row.GetInt64(9));

    private static async Task NoteAsync(Writing write, AdminWho who, AdminDeed deed)
    {
        await using var note = write.Command(
            """
            INSERT INTO admin_log (session_id, address, action, done, why, player_id, gift_id)
            VALUES (@session, @address, @action, @done, @why, @player, @gift)
            """);
        note.Parameters.AddWithValue("address", who.Address);
        note.Parameters.AddWithValue("action", deed.Action);
        note.Parameters.AddWithValue("done", deed.Done);
        note.Parameters.AddWithValue("why", deed.Why);
        foreach (var (name, id) in new[] { ("session", who.Session), ("player", deed.Player), ("gift", deed.Gift) })
            note.Parameters.Add(new(name, NpgsqlTypes.NpgsqlDbType.Uuid) { Value = (object?)id ?? DBNull.Value });
        await note.ExecuteNonQueryAsync(write.Cancel);
    }

    private async Task<T> WriteAsync<T>(Func<Writing, Task<T>> work, CancellationToken cancel)
    {
        await using var connection = await database.OpenConnectionAsync(cancel);
        await using var transaction = await connection.BeginWriteAsync(cancel); // leaving without a commit undoes everything
        var answer = await work(new(connection, transaction, cancel));
        await transaction.CommitAsync(CancellationToken.None);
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
