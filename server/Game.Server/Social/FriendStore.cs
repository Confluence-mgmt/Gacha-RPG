using Game.Server.Data;
using Npgsql;
using NpgsqlTypes;

namespace Game.Server.Social;

public sealed record FriendRow(Guid Id, Guid Low, Guid High, DateTimeOffset Since)
{
    public Guid Other(Guid me) => me == Low ? High : Low;
}

/// <param name="To">Null: nobody has the code.</param>
/// <param name="Code">Null: asked after a battle.</param>
public sealed record AskRow(Guid Id, Guid From, Guid? To, string? Code, DateTimeOffset At, bool Hidden, bool Dead, bool Taken);

public sealed record BlockRow(Guid Id, Guid By, Guid Other, DateTimeOffset At);

public sealed record MetRow(Guid Id, Guid Other, DateTimeOffset At);

/// <summary>Everything of one or two players. Requests that are hidden from them are not in it, except between the two.</summary>
public sealed record FriendRows(IReadOnlyList<FriendRow> Friends, IReadOnlyList<AskRow> Asks, IReadOnlyList<BlockRow> Blocks)
{
    public IEnumerable<Guid> FriendsOf(Guid player) => Friends.Where(row => row.Low == player || row.High == player).Select(row => row.Other(player));

    /// <summary>What this player asked and did not take back.</summary>
    public IEnumerable<AskRow> SentBy(Guid player) => Asks.Where(ask => ask.From == player && !ask.Taken);

    /// <summary>Who asked this player. Not somebody whom the player asked too: nobody is in both lists.</summary>
    public IEnumerable<AskRow> WaitingFor(Guid player) => Asks.Where(ask => ask.To == player && !SentBy(player).Any(sent => sent.To == ask.From));

    public IEnumerable<Guid> Everybody() =>
        [.. Friends.SelectMany(row => new[] { row.Low, row.High }), .. Asks.SelectMany(row => new[] { row.From, row.To ?? row.From }), .. Blocks.Select(row => row.Other)];
}

/// <summary>The only place with SQL that writes the tables of 0010_friends.sql.</summary>
public sealed class FriendStore(FriendTerms terms, CodeDice dice)
{
    /// <summary>
    /// Makes the rows that are missing and takes the locks of all these players in one order. Whoever changes anything between
    /// two players has called this once, with both, before looking at anything. New rows come first, in the same order: whoever
    /// waits there holds nothing yet that somebody with a lock could want.
    /// </summary>
    public async Task LockAsync(Change change, params Guid[] players)
    {
        // A new code can be there already. That is one in a million with a million players, so five tries are more than enough.
        for (var tries = 0; tries < 5; tries++)
        {
            await using (var make = change.Command(
                """
                INSERT INTO friend_books (player_id, code)
                SELECT l.player, l.code FROM unnest(@players, @codes) AS l (player, code) ORDER BY l.player ON CONFLICT DO NOTHING
                """))
            {
                make.Parameters.AddWithValue("players", players);
                make.Parameters.AddWithValue("codes", players.Select(_ => dice.New()).ToArray());
                await make.ExecuteNonQueryAsync(change.Cancel);
            }
            await using var take = change.Command("SELECT player_id FROM friend_books WHERE player_id = ANY(@players) ORDER BY player_id FOR NO KEY UPDATE");
            take.Parameters.AddWithValue("players", players);
            var locked = 0;
            await using var row = await take.ExecuteReaderAsync(change.Cancel);
            while (await row.ReadAsync(change.Cancel)) locked++;
            if (locked == players.Length) return;
        }
        throw new InvalidOperationException("No free friend code was found");
    }

    /// <summary>
    /// Whoever asks by one code goes one after the other, whether anybody has it or not. Only then come the locks of the players.
    /// Two numbers, so it is never the key of a login or of the migrations, which have one.
    /// </summary>
    public static Task LockCodeAsync(Change change, string code) =>
        RunAsync(change, "SELECT pg_advisory_xact_lock(56, hashtext(@code))", new NpgsqlParameter("code", code));

    /// <summary>The time of the database: one clock for all servers, so a server with a wrong one ends no request too early.</summary>
    public static async Task<DateTimeOffset> NowAsync(Func<string, NpgsqlCommand> command, CancellationToken cancel)
    {
        await using var read = command("SELECT clock_timestamp()");
        return new((DateTime)(await read.ExecuteScalarAsync(cancel))!);
    }

    public static async Task<string> CodeAsync(Func<string, NpgsqlCommand> command, CancellationToken cancel)
    {
        await using var read = command("SELECT code FROM friend_books WHERE player_id = @me");
        return await read.ExecuteScalarAsync(cancel) as string ?? "";
    }

    public static async Task SeenAsync(Change change, DateTimeOffset now)
    {
        await using var save = At(change.Command("UPDATE friend_books SET seen_at = greatest(seen_at, @now) WHERE player_id = @me"), "now", now);
        await save.ExecuteNonQueryAsync(change.Cancel);
    }

    public async Task<string> NewCodeAsync(Change change)
    {
        for (var tries = 0; tries < 5; tries++)
        {
            var code = dice.New();
            await using var save = change.Command("UPDATE friend_books SET code = @code WHERE player_id = @me AND NOT EXISTS (SELECT FROM friend_books WHERE code = @code)");
            save.Parameters.AddWithValue("code", code);
            if (await save.ExecuteNonQueryAsync(change.Cancel) == 1) return code;
        }
        throw new InvalidOperationException("No free friend code was found");
    }

    public static Task<Guid?> WithCodeAsync(Change change, string code) =>
        FindAsync(change, "SELECT player_id FROM friend_books WHERE code = @what", new NpgsqlParameter("what", code));

    public Task<Guid?> MetAsync(Change change, Guid id, DateTimeOffset now) =>
        FindAsync(change, MetSql, new("what", id), Time("oldest", now.AddHours(-terms.MetHours)));

    public static Task<Guid?> FriendAsync(Change change, Guid id) => FindAsync(change, FriendSql, new NpgsqlParameter("what", id));

    public static Task<Guid?> WaitingAsync(Change change, Guid id) => FindAsync(change, WaitingSql, new NpgsqlParameter("what", id));

    public static Task<Guid?> BlockedAsync(Change change, Guid id) =>
        FindAsync(change, "SELECT other_id FROM friend_blocks WHERE id = @what AND player_id = @me", new NpgsqlParameter("what", id));

    /// <summary>Whoever is an entry in one of the lists with people this player has something to do with.</summary>
    public Task<Guid?> AnybodyAsync(Change change, Guid id, DateTimeOffset now) =>
        FindAsync(change, $"{FriendSql} UNION ALL {WaitingSql} UNION ALL {MetSql}", new("what", id), Time("oldest", now.AddHours(-terms.MetHours)));

    private const string FriendSql = "SELECT CASE WHEN low = @me THEN high ELSE low END FROM friendships WHERE id = @what AND @me IN (low, high)";

    private const string WaitingSql = "SELECT from_id FROM friend_requests WHERE id = @what AND to_id = @me AND NOT hidden";

    private const string MetSql = "SELECT other_id FROM friend_met WHERE id = @what AND player_id = @me AND met_at > @oldest";

    public async Task<FriendRows> ReadAsync(Func<string, NpgsqlCommand> command, Guid[] players, DateTimeOffset now, CancellationToken cancel)
    {
        return new(
        await ListAsync(Of("SELECT id, low, high, since FROM friendships WHERE low = ANY(@players) OR high = ANY(@players) ORDER BY since, id"),
            row => new FriendRow(row.GetGuid(0), row.GetGuid(1), row.GetGuid(2), row.GetFieldValue<DateTimeOffset>(3)), cancel),
        await ListAsync(At(Of(
            """
            SELECT id, from_id, to_id, code, asked_at, hidden, dead, taken FROM friend_requests
            WHERE (from_id = ANY(@players) OR (to_id = ANY(@players) AND NOT hidden)) AND asked_at > @oldest ORDER BY asked_at, id
            """), "oldest", now.AddDays(-terms.Friends.RequestDays)),
            row => new AskRow(row.GetGuid(0), row.GetGuid(1), row.IsDBNull(2) ? null : row.GetGuid(2), row.IsDBNull(3) ? null : row.GetString(3),
                row.GetFieldValue<DateTimeOffset>(4), row.GetBoolean(5), row.GetBoolean(6), row.GetBoolean(7)), cancel),
        await ListAsync(Of("SELECT id, player_id, other_id, blocked_at FROM friend_blocks WHERE player_id = ANY(@players) ORDER BY blocked_at, id"),
            row => new BlockRow(row.GetGuid(0), row.GetGuid(1), row.GetGuid(2), row.GetFieldValue<DateTimeOffset>(3)), cancel));

        NpgsqlCommand Of(string sql)
        {
            var read = command(sql);
            read.Parameters.AddWithValue("players", players);
            return read;
        }
    }

    /// <summary>The last ones, the newest first.</summary>
    /// <param name="only">These, and then all of them.</param>
    public async Task<IReadOnlyList<MetRow>> MetAsync(Func<string, NpgsqlCommand> command, DateTimeOffset now, CancellationToken cancel, IReadOnlyCollection<Guid>? only = null)
    {
        var read = At(command(
            """
            SELECT id, other_id, met_at FROM friend_met WHERE player_id = @me AND met_at > @oldest AND (@only IS NULL OR other_id = ANY(@only))
            ORDER BY met_at DESC, id LIMIT @most
            """), "oldest", now.AddHours(-terms.MetHours));
        read.Parameters.Add(new("only", NpgsqlDbType.Array | NpgsqlDbType.Uuid) { Value = (object?)only?.ToArray() ?? DBNull.Value });
        read.Parameters.AddWithValue("most", only?.Count ?? terms.MostMet);
        return await ListAsync(read, row => new MetRow(row.GetGuid(0), row.GetGuid(1), row.GetFieldValue<DateTimeOffset>(2)), cancel);
    }

    public static async Task<Guid> AddAskAsync(Change change, Guid? to, string? code, FriendRequest request)
    {
        await using var save = At(change.Command(
            "INSERT INTO friend_requests (from_id, to_id, code, asked_at, hidden, dead) VALUES (@me, @to, @code, @now, @hidden, @dead) RETURNING id"), "now", request.At);
        save.Parameters.Add(new("to", NpgsqlDbType.Uuid) { Value = (object?)to ?? DBNull.Value });
        save.Parameters.Add(new("code", NpgsqlDbType.Text) { Value = (object?)code ?? DBNull.Value });
        save.Parameters.AddWithValue("hidden", request.Hidden);
        save.Parameters.AddWithValue("dead", request.Dead);
        return (Guid)(await save.ExecuteScalarAsync(change.Cancel))!;
    }

    public static Task SaveAskAsync(Change change, Guid id, FriendRequest request) => RunAsync(change,
        "UPDATE friend_requests SET hidden = @hidden, dead = @dead, taken = @taken WHERE id = @id",
        new("id", id), new("hidden", request.Hidden), new("dead", request.Dead), new("taken", request.Taken));

    public static Task TakeBackAsync(Change change, Guid id) => RunAsync(change,
        "UPDATE friend_requests SET hidden = true, dead = true, taken = true WHERE id = @id AND from_id = @me", new NpgsqlParameter("id", id));

    public static Task DropAskAsync(Change change, Guid id) => RunAsync(change, "DELETE FROM friend_requests WHERE id = @id", new NpgsqlParameter("id", id));

    /// <summary>Those that nobody sees any more, so the table does not grow for ever.</summary>
    public Task DropOldAsksAsync(Change change, DateTimeOffset now) => RunAsync(change,
        "DELETE FROM friend_requests WHERE from_id = @me AND asked_at <= @oldest", Time("oldest", now.AddDays(-terms.Friends.RequestDays)));

    public static async Task<Guid> AddFriendAsync(Change change, Guid other, DateTimeOffset now)
    {
        await using var save = At(change.Command("INSERT INTO friendships (low, high, since) VALUES (least(@me, @other), greatest(@me, @other), @now) RETURNING id"), "now", now);
        save.Parameters.AddWithValue("other", other);
        return (Guid)(await save.ExecuteScalarAsync(change.Cancel))!;
    }

    /// <summary>
    /// A new block: nobody sees a request between the two any more, whatever the rules saw. For them one of somebody who is
    /// closed is hidden already, and it would show again with the age.
    /// </summary>
    public static Task HideAsksAsync(Change change, Guid other) => RunAsync(change,
        "UPDATE friend_requests SET hidden = true, dead = dead OR from_id = @me WHERE (from_id, to_id) IN ((@me, @other), (@other, @me))", new NpgsqlParameter("other", other));

    public static Task DropFriendAsync(Change change, Guid one, Guid other) => RunAsync(change,
        "DELETE FROM friendships WHERE low = least(@one, @other) AND high = greatest(@one, @other)", new("one", one), new("other", other));

    /// <summary>In one order, because these can also go when only the other one is locked.</summary>
    public static Task DropFriendsAsync(Change change, Guid[] ids) => RunAsync(change,
        "DELETE FROM friendships WHERE id IN (SELECT id FROM friendships WHERE id = ANY(@ids) ORDER BY id FOR UPDATE)", new NpgsqlParameter("ids", ids));

    /// <summary>
    /// Ends all friendships and requests of this player, with only the player's own lock. The requests first, as in every step
    /// between two, and each kind in one order: another player may leave at the same moment.
    /// </summary>
    public async Task EndAllAsync(Change change, DateTimeOffset now)
    {
        await RunAsync(change,
            """
            UPDATE friend_requests SET hidden = true, dead = dead OR from_id = @me, taken = taken OR from_id = @me
            WHERE id IN (SELECT id FROM friend_requests WHERE @me IN (from_id, to_id) AND asked_at > @oldest ORDER BY id FOR UPDATE)
            """, Time("oldest", now.AddDays(-terms.Friends.RequestDays)));
        await RunAsync(change, "DELETE FROM friendships WHERE id IN (SELECT id FROM friendships WHERE @me IN (low, high) ORDER BY id FOR UPDATE)");
    }

    public static async Task<Guid> AddBlockAsync(Change change, Guid other, DateTimeOffset now)
    {
        await using var save = At(change.Command("INSERT INTO friend_blocks (player_id, other_id, blocked_at) VALUES (@me, @other, @now) RETURNING id"), "now", now);
        save.Parameters.AddWithValue("other", other);
        return (Guid)(await save.ExecuteScalarAsync(change.Cancel))!;
    }

    public static Task DropBlockAsync(Change change, Guid other) => RunAsync(change,
        "DELETE FROM friend_blocks WHERE player_id = @me AND other_id = @other", new NpgsqlParameter("other", other));

    /// <summary>For whom something was given, and how much in all.</summary>
    public static async Task<(IReadOnlyList<Guid> Paid, long Total)> RewardsAsync(Change change)
    {
        var paid = await ListAsync(change.Command("SELECT other_id FROM friend_met WHERE player_id = @me AND paid"), row => row.GetGuid(0), change.Cancel);
        await using var read = change.Command("SELECT total FROM friend_rewards WHERE player_id = @me");
        return (paid, await read.ExecuteScalarAsync(change.Cancel) as long? ?? 0);
    }

    /// <summary>All of a battle at once. Nobody who was paid for is ever not paid again.</summary>
    public async Task SaveMetAsync(Change change, IReadOnlyCollection<Guid> others, IReadOnlyCollection<Guid> paid, long total, DateTimeOffset now)
    {
        await RunAsync(change, "DELETE FROM friend_met WHERE player_id = @me AND NOT paid AND met_at <= @oldest", Time("oldest", now.AddHours(-terms.MetHours)));
        await RunAsync(change,
            """
            INSERT INTO friend_met AS m (player_id, other_id, met_at, paid) SELECT @me, o, @now, o = ANY(@paid) FROM unnest(@others) AS o
            ON CONFLICT (player_id, other_id) DO UPDATE SET met_at = greatest(m.met_at, excluded.met_at), paid = m.paid OR excluded.paid
            """, new("others", others.ToArray()), new("paid", paid.ToArray()), Time("now", now));
        if (total > 0)
            await RunAsync(change, "INSERT INTO friend_rewards (player_id, total) VALUES (@me, @total) ON CONFLICT (player_id) DO UPDATE SET total = excluded.total", new NpgsqlParameter("total", total));
    }

    private static async Task<Guid?> FindAsync(Change change, string sql, params NpgsqlParameter[] values)
    {
        await using var find = change.Command(sql);
        find.Parameters.AddRange(values);
        return await find.ExecuteScalarAsync(change.Cancel) as Guid?;
    }

    private static async Task RunAsync(Change change, string sql, params NpgsqlParameter[] values)
    {
        await using var run = change.Command(sql);
        run.Parameters.AddRange(values);
        await run.ExecuteNonQueryAsync(change.Cancel);
    }

    internal static async Task<IReadOnlyList<T>> ListAsync<T>(NpgsqlCommand command, Func<NpgsqlDataReader, T> read, CancellationToken cancel)
    {
        await using var all = command;
        var list = new List<T>();
        await using var row = await command.ExecuteReaderAsync(cancel);
        while (await row.ReadAsync(cancel)) list.Add(read(row));
        return list;
    }

    private static NpgsqlParameter Time(string name, DateTimeOffset time) => new(name, NpgsqlDbType.TimestampTz) { Value = time.UtcDateTime };

    private static NpgsqlCommand At(NpgsqlCommand command, string name, DateTimeOffset time)
    {
        command.Parameters.Add(Time(name, time));
        return command;
    }
}
