using System.Text.Json;
using Game.Contracts;
using Game.Server.Box;
using Game.Server.Configs;
using Game.Server.Data;
using Game.Server.Equipment;
using Game.Server.Hosting;
using MessagePack;
using Npgsql;

namespace Game.Server.Rooms;

/// <summary>A fight as the database has it. The start never changes, and neither does the end once it is there.</summary>
/// <param name="Result">One of <see cref="RoomEnds"/>, or null while it runs.</param>
/// <param name="EnergyBack">What the payer got back. Null: nothing yet, and nothing ever for a win.</param>
/// <param name="PayerIsThere">False: the account was deleted since the start.</param>
/// <param name="Players">Everybody who began it, by seat: always the same order.</param>
public sealed record SavedFight(
    Guid Id, string Raid, string Stage, ContentHash Config, Guid Payer, BattleUnit[] Team, string? Result, DateTimeOffset? EndedAt, TimeSpan Age, int? EnergyBack, bool PayerIsThere,
    IReadOnlyList<SavedFighter> Players)
{
    /// <summary>Over and not won, and the payer is still there and has not heard what becomes of the energy.</summary>
    public bool OwesEnergy => PayerIsThere && Result is RoomEnds.Lost or RoomEnds.Cancelled && EnergyBack is null;
}

/// <param name="State">fighting, owed, paid or none: 0008_rooms.sql. Or gone: the account was deleted since the start.</param>
/// <param name="Praise">Null: none, 0048_room_praise.sql.</param>
public sealed record SavedFighter(Guid Player, int Seat, string State, bool Acted, Praise? Praise);

/// <summary>Something that RoomJob has to look after for this player.</summary>
public readonly record struct Due(Guid Fight, Guid Player)
{
    /// <summary>So many are read at once.</summary>
    public const int Bite = 500;
}

/// <summary>The only SQL for the tables of the rooms, but for the housekeeping in RoomJob. All times are those of the database.</summary>
public sealed class RoomStore(NpgsqlDataSource database)
{
    public const string Owed = "owed", Paid = "paid", Gone = "gone";

    private const string OneFightIndex = "room_fighters_one_fight";

    private const string SelectFight =
        """
        SELECT raid, stage, config_hash, payer_id, team::text, result, ended_at, greatest(clock_timestamp() - started_at, interval '0'),
            p.players, p.seats, p.states, p.acted, energy_back,
            EXISTS (SELECT FROM logins WHERE player_id = f.payer_id), p.praises, p.amounts
        FROM room_fights f, LATERAL (
            SELECT array_agg(w.player ORDER BY w.seat) AS players, array_agg(w.seat::integer ORDER BY w.seat) AS seats,
                array_agg(coalesce(one.state, 'gone') ORDER BY w.seat) AS states, array_agg(coalesce(one.acted, false) ORDER BY w.seat) AS acted,
                array_agg(one.praise ORDER BY w.seat) AS praises, array_agg(coalesce(one.praise_amount, 0) ORDER BY w.seat) AS amounts
            FROM unnest(f.players, f.seats) AS w (player, seat) LEFT JOIN room_fighters one ON one.fight_id = f.id AND one.player_id = w.player) AS p
        WHERE f.id = @fight
        """;

    /// <summary>The units that these ids name in the box of this player, and all that they wear.</summary>
    public async Task<(IReadOnlyList<BoxUnit> Units, IReadOnlyList<OwnedItem> Items)> BoxAsync(Guid player, IReadOnlyList<long> units, bool withItems, CancellationToken cancel)
    {
        await using var connection = await database.OpenConnectionAsync(cancel);
        // One view for both, or an item could be on two units.
        await using var view = await connection.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead, cancel);
        var found = new List<BoxUnit>();
        await using (var read = new NpgsqlCommand(Rows.Units + " AND id = ANY(@units)", connection, view))
        {
            read.Parameters.AddWithValue("me", player);
            read.Parameters.AddWithValue("units", units.ToArray());
            await using var row = await read.ExecuteReaderAsync(cancel);
            while (await row.ReadAsync(cancel)) found.Add(Rows.Unit(row));
        }
        var items = new List<OwnedItem>();
        if (withItems)
        {
            await using var read = new NpgsqlCommand(Rows.Items + " AND worn_by = ANY(@units) ORDER BY id", connection, view);
            read.Parameters.AddWithValue("me", player);
            read.Parameters.AddWithValue("units", units.ToArray());
            await using var row = await read.ExecuteReaderAsync(cancel);
            while (await row.ReadAsync(cancel)) items.Add(Rows.Item(row));
        }
        return ([.. units.Select(id => found.Find(unit => unit.Id == id)).OfType<BoxUnit>()], items);
    }

    /// <summary>
    /// Until the end of this change nobody can delete the account of a guest: else the start would write rows for somebody who is
    /// gone, and nobody would ever take them away. Whoever deletes it waits, and then takes them with the rest.
    /// </summary>
    /// <remarks>It holds the logins, which AccountEraser removes first, and no lock of another player. Other rooms may hold the same ones.</remarks>
    /// <exception cref="RefusedException">Somebody has no account any more.</exception>
    public static async Task HoldAsync(Change change, Guid[] guests)
    {
        await using var hold = change.Command("SELECT count(DISTINCT player_id) FROM (SELECT player_id FROM logins WHERE player_id = ANY(@guests) ORDER BY id FOR KEY SHARE) AS held");
        hold.Parameters.AddWithValue("guests", guests);
        if ((long)(await hold.ExecuteScalarAsync(change.Cancel))! != guests.Length) throw new RefusedException(Grpc.Core.StatusCode.FailedPrecondition, RoomsErrorCodes.Changed);
    }

    /// <summary>In the change of the host that takes the energy.</summary>
    /// <exception cref="RefusedException">Somebody is still in another fight, on whatever server.</exception>
    public static async Task BeginAsync(Change change, FightOrder order, string stage, ContentHash config, ulong seed, IReadOnlyList<BattleUnit> team, ulong startHash, int paid)
    {
        await using (var begin = change.Command(
            """
            INSERT INTO room_fights (id, raid, stage, config_hash, seed, payer_id, paid, team, players, seats, start_hash)
            VALUES (@fight, @raid, @stage, @config, @seed, @me, @paid, @team::jsonb, @players, @seats, @hash)
            """))
        {
            begin.Parameters.AddWithValue("fight", order.FightId);
            begin.Parameters.AddWithValue("raid", order.Raid);
            begin.Parameters.AddWithValue("stage", stage);
            begin.Parameters.AddWithValue("config", config.ToArray());
            begin.Parameters.AddWithValue("seed", unchecked((long)seed));
            begin.Parameters.AddWithValue("paid", paid);
            begin.Parameters.AddWithValue("team", JsonSerializer.Serialize(team));
            begin.Parameters.AddWithValue("players", order.Fighters.Select(fighter => fighter.Player).ToArray());
            begin.Parameters.AddWithValue("seats", order.Fighters.Select(fighter => (short)fighter.Seat).ToArray());
            begin.Parameters.AddWithValue("hash", unchecked((long)startHash));
            await begin.ExecuteNonQueryAsync(change.Cancel);
        }
        try
        {
            // One by one in the order of the ids: two rooms with the same people wait for each other in one direction only.
            foreach (var fighter in order.Fighters.OrderBy(fighter => fighter.Player))
            {
                await using var sit = change.Command("INSERT INTO room_fighters (fight_id, player_id, seat) VALUES (@fight, @player, @seat)");
                sit.Parameters.AddWithValue("fight", order.FightId);
                sit.Parameters.AddWithValue("player", fighter.Player);
                sit.Parameters.AddWithValue("seat", (short)fighter.Seat);
                await sit.ExecuteNonQueryAsync(change.Cancel);
            }
        }
        catch (PostgresException e) when (e.ConstraintName == OneFightIndex)
        {
            throw new RefusedException(Grpc.Core.StatusCode.FailedPrecondition, RoomsErrorCodes.SomebodyBusy);
        }
    }

    public async Task<SavedFight?> FindAsync(Guid fight, CancellationToken cancel)
    {
        await using var read = database.CreateCommand(SelectFight);
        return await ReadAsync(read, fight, cancel);
    }

    public static async Task<SavedFight> LoadAsync(Change change, Guid fight)
    {
        await using var read = change.Command(SelectFight);
        return await ReadAsync(read, fight, change.Cancel) ?? throw new InvalidOperationException($"Room fight {fight} is not there");
    }

    /// <summary>
    /// The end, once and for all, and who is owed something for it. Not in a change of any player: whatever one of them does, the
    /// others must get their due. Whoever has deleted the account meanwhile is owed nothing.
    /// </summary>
    /// <param name="command">Makes a command in the transaction of RoomJob.</param>
    /// <returns>False: it had an end already.</returns>
    public static async Task<bool> EndAsync(Func<string, NpgsqlCommand> command, FightReport report, TimeSpan? silent, CancellationToken cancel)
    {
        // First of all, as everywhere (server/README.md, lock order): whoever is being deleted at this moment is gone when the rest begins.
        await using (var hold = command("SELECT FROM logins WHERE player_id = ANY(@players) ORDER BY id FOR KEY SHARE"))
        {
            hold.Parameters.AddWithValue("players", report.Players.Select(one => one.Player).ToArray());
            await hold.ExecuteNonQueryAsync(cancel);
        }
        await using (var end = command(
            """
            UPDATE room_fights SET ended_at = clock_timestamp(), result = @result, ticks = @ticks, end_hash = @hash
            WHERE id = @fight AND ended_at IS NULL AND (@silent IS NULL OR alive_at < clock_timestamp() - @silent)
            """))
        {
            end.Parameters.AddWithValue("fight", report.Fight);
            end.Parameters.AddWithValue("result", report.Result);
            end.Parameters.Add(new NpgsqlParameter("silent", NpgsqlTypes.NpgsqlDbType.Interval) { Value = (object?)silent ?? DBNull.Value });
            end.Parameters.Add(new NpgsqlParameter<int?>("ticks", report.Ticks));
            end.Parameters.Add(new NpgsqlParameter<long?>("hash", report.Hash is { } hash ? unchecked((long)hash) : null));
            if (await end.ExecuteNonQueryAsync(cancel) == 0) return false;
        }
        await using var settle = command(
            """
            UPDATE room_fighters p SET acted = coalesce(player_id = ANY(@acted), false),
                damage = (SELECT did FROM unnest(@players, @damage) AS told (player, did) WHERE player = p.player_id),
                (praise, praise_amount) = (SELECT kind, amount FROM unnest(@players, @praises, @amounts) AS told (player, kind, amount) WHERE player = p.player_id),
                state = CASE WHEN @cancelled OR player_id = ANY(@left) OR NOT EXISTS (SELECT FROM logins WHERE player_id = p.player_id) THEN 'none' ELSE 'owed' END
            WHERE fight_id = @fight
            """);
        settle.Parameters.AddWithValue("fight", report.Fight);
        settle.Parameters.AddWithValue("cancelled", report.Result == RoomEnds.Cancelled);
        settle.Parameters.AddWithValue("acted", report.Players.Where(one => one.Acted).Select(one => one.Player).ToArray());
        settle.Parameters.AddWithValue("players", report.Players.Select(one => one.Player).ToArray());
        settle.Parameters.AddWithValue("damage", report.Players.Select(one => one.Damage).ToArray());
        settle.Parameters.AddWithValue("praises", report.Players.Select(one => one.Praise?.Kind.ToString()).ToArray());
        settle.Parameters.AddWithValue("amounts", report.Players.Select(one => one.Praise?.Amount).ToArray());
        settle.Parameters.AddWithValue("left", report.Players.Where(one => one.Left).Select(one => one.Player).ToArray());
        await settle.ExecuteNonQueryAsync(cancel);
        return true;
    }

    /// <summary>In the change of the payer that gave it back.</summary>
    /// <param name="points">What really came back.</param>
    public static async Task GaveBackAsync(Change change, Guid fight, int points)
    {
        await using var save = change.Command("UPDATE room_fights SET energy_back = @points WHERE id = @fight AND payer_id = @me AND result IN ('lost', 'cancelled') AND energy_back IS NULL");
        save.Parameters.AddWithValue("fight", fight);
        save.Parameters.AddWithValue("points", points);
        if (await save.ExecuteNonQueryAsync(change.Cancel) != 1) throw new InvalidOperationException($"Player {change.PlayerId} is not owed the energy of room fight {fight}");
    }

    /// <summary>In how many won fights since this moment the player of the change did nothing and was paid. By the end of the fights.</summary>
    public static async Task<int> IdleWinsAsync(Change change, DateTimeOffset from, DateTimeOffset until)
    {
        await using var read = change.Command("SELECT count(*)::integer FROM room_fighters WHERE player_id = @me AND idle_win >= @from AND idle_win < @until");
        read.Parameters.AddWithValue("from", from.ToUniversalTime());
        read.Parameters.AddWithValue("until", until.ToUniversalTime());
        return (int)(await read.ExecuteScalarAsync(change.Cancel))!;
    }

    /// <summary>In the change that gave it.</summary>
    public static async Task PaidAsync(Change change, Guid fight, RoomReward reward, DateTimeOffset? idleWin)
    {
        await using var save = change.Command("UPDATE room_fighters SET state = 'paid', reward = @reward, idle_win = @idle WHERE fight_id = @fight AND player_id = @me AND state = 'owed'");
        save.Parameters.AddWithValue("fight", fight);
        save.Parameters.AddWithValue("reward", MessagePackSerializer.Serialize(reward, Wire.Options, change.Cancel));
        save.Parameters.Add(new NpgsqlParameter<DateTimeOffset?>("idle", idleWin?.ToUniversalTime()));
        if (await save.ExecuteNonQueryAsync(change.Cancel) != 1) throw new InvalidOperationException($"Player {change.PlayerId} is not owed anything for room fight {fight}");
    }

    /// <summary>What the player of the change got for it before.</summary>
    public static async Task<byte[]> RewardAsync(Change change, Guid fight)
    {
        await using var read = change.Command("SELECT reward FROM room_fighters WHERE fight_id = @fight AND player_id = @me");
        read.Parameters.AddWithValue("fight", fight);
        return (byte[])(await read.ExecuteScalarAsync(change.Cancel))!;
    }

    public static RoomReward Reward(byte[] saved) => MessagePackSerializer.Deserialize<RoomReward>(saved, Wire.Options);

    public async Task<LastRoomFight?> LastAsync(Guid player, CancellationToken cancel)
    {
        await using var read = database.CreateCommand(
            """
            SELECT f.id, f.raid, f.result, f.started_at, CASE WHEN f.payer_id = @me THEN coalesce(f.energy_back, 0) ELSE 0 END, p.state, p.reward,
                f.payer_id = @me AND coalesce(f.result, 'won') <> 'won' AND f.energy_back IS NULL
            FROM room_fighters p JOIN room_fights f ON f.id = p.fight_id WHERE p.player_id = @me ORDER BY p.started_at DESC LIMIT 1
            """);
        read.Parameters.AddWithValue("me", player);
        await using var row = await read.ExecuteReaderAsync(cancel);
        if (!await row.ReadAsync(cancel)) return null;
        return new()
        {
            Fight = row.GetGuid(0),
            Raid = row.GetString(1),
            Outcome = RoomEnds.ToOutcome(row.IsDBNull(2) ? null : row.GetString(2)),
            StartedAtMs = row.GetFieldValue<DateTimeOffset>(3).ToUnixTimeMilliseconds(),
            EnergyBack = row.GetInt32(4),
            RewardComes = row.GetString(5) == Owed,
            Reward = row.IsDBNull(6) ? null : Reward(row.GetFieldValue<byte[]>(6)),
            EnergyComes = row.GetBoolean(7),
        };
    }

    /// <summary>Which of these sessions still count. A new login ends the one before it, and each ends by itself after some hours.</summary>
    /// <param name="sessions">Hashes, as logins has them.</param>
    public async Task<IReadOnlySet<string>> LiveSessionsAsync(IReadOnlyCollection<byte[]> sessions, CancellationToken cancel)
    {
        await using var read = database.CreateCommand("SELECT session_hash FROM logins WHERE session_hash = ANY(@sessions) AND session_expires_at > now()");
        read.Parameters.AddWithValue("sessions", sessions.ToArray());
        await using var row = await read.ExecuteReaderAsync(cancel);
        var live = new HashSet<string>();
        while (await row.ReadAsync(cancel)) live.Add(Convert.ToHexString(row.GetFieldValue<byte[]>(0)));
        return live;
    }

    /// <summary>
    /// Fights whose server has not said for so long that it is still there, with the payer. Like the two below: the next ones after
    /// this pair, in an order that never changes. So those that fail again and again never stand before the others.
    /// </summary>
    public Task<IReadOnlyList<Due>> SilentAsync(TimeSpan silent, Due after, CancellationToken cancel) => DueAsync(
        "SELECT id, payer_id FROM room_fights WHERE ended_at IS NULL AND alive_at < clock_timestamp() - @time AND id > @fight ORDER BY id", silent, after, cancel);

    /// <summary>Whoever still has to get something for a fight that ended so long ago. Before that its own server is at it.</summary>
    public Task<IReadOnlyList<Due>> OwedAsync(TimeSpan since, Due after, CancellationToken cancel) => DueAsync(
        """
        SELECT p.fight_id, p.player_id FROM room_fighters p JOIN room_fights f ON f.id = p.fight_id
        WHERE p.state = 'owed' AND f.ended_at < clock_timestamp() - @time AND (p.fight_id, p.player_id) > (@fight, @player)
            AND EXISTS (SELECT FROM logins WHERE player_id = p.player_id)
        ORDER BY p.fight_id, p.player_id
        """, since, after, cancel);

    /// <summary>The same for the energy of a fight that was not won.</summary>
    public Task<IReadOnlyList<Due>> OwedEnergyAsync(TimeSpan since, Due after, CancellationToken cancel) => DueAsync(
        """
        SELECT id, payer_id FROM room_fights f WHERE result IN ('lost', 'cancelled') AND energy_back IS NULL AND ended_at < clock_timestamp() - @time AND id > @fight
            AND EXISTS (SELECT FROM logins WHERE player_id = f.payer_id)
        ORDER BY id
        """, since, after, cancel);

    private async Task<IReadOnlyList<Due>> DueAsync(string sql, TimeSpan time, Due after, CancellationToken cancel)
    {
        await using var read = database.CreateCommand(sql + " LIMIT @bite");
        read.Parameters.AddWithValue("time", time);
        read.Parameters.AddWithValue("fight", after.Fight);
        if (sql.Contains("@player", StringComparison.Ordinal)) read.Parameters.AddWithValue("player", after.Player);
        read.Parameters.AddWithValue("bite", Due.Bite);
        await using var row = await read.ExecuteReaderAsync(cancel);
        var due = new List<Due>();
        while (await row.ReadAsync(cancel)) due.Add(new(row.GetGuid(0), row.GetGuid(1)));
        return due;
    }

    private static async Task<SavedFight?> ReadAsync(NpgsqlCommand read, Guid fight, CancellationToken cancel)
    {
        read.Parameters.AddWithValue("fight", fight);
        await using var row = await read.ExecuteReaderAsync(cancel);
        if (!await row.ReadAsync(cancel)) return null;
        var (players, seats, states, acted) = (row.GetFieldValue<Guid[]>(8), row.GetFieldValue<int[]>(9), row.GetFieldValue<string[]>(10), row.GetFieldValue<bool[]>(11));
        var (praises, amounts) = (row.GetFieldValue<string?[]>(14), row.GetFieldValue<long[]>(15));
        return new(
            fight, row.GetString(0), row.GetString(1), new(row.GetFieldValue<byte[]>(2)), row.GetGuid(3), JsonSerializer.Deserialize<BattleUnit[]>(row.GetString(4))!,
            row.IsDBNull(5) ? null : row.GetString(5), row.IsDBNull(6) ? null : row.GetFieldValue<DateTimeOffset>(6), row.GetTimeSpan(7), row.IsDBNull(12) ? null : row.GetInt32(12), row.GetBoolean(13),
            [.. players.Select((player, i) => new SavedFighter(player, seats[i], states[i], acted[i], praises[i] is { } kind ? new Praise(Enum.Parse<RoomPraiseKind>(kind), amounts[i]) : null))]);
    }
}
