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
/// <param name="Players">Everybody who began it, by seat: always the same order.</param>
internal sealed record SavedFight(
    Guid Id, string Raid, string Stage, ContentHash Config, Guid Payer, BattleUnit[] Team, string? Result, DateTimeOffset? EndedAt, TimeSpan Age, IReadOnlyList<SavedFighter> Players);

/// <param name="State">fighting, owed, paid or none: 0008_rooms.sql.</param>
internal sealed record SavedFighter(Guid Player, int Seat, string State, bool Acted);

/// <summary>The only SQL for the tables of the rooms, but for the housekeeping in RoomJob. All times are those of the database.</summary>
internal sealed class RoomStore(NpgsqlDataSource database)
{
    public const string Owed = "owed", Paid = "paid";

    private const string OneFightIndex = "room_fighters_one_fight";

    private const string SelectFight =
        """
        SELECT raid, stage, config_hash, payer_id, team::text, result, ended_at, greatest(clock_timestamp() - started_at, interval '0'),
            p.players, p.seats, p.states, p.acted
        FROM room_fights f, LATERAL (
            SELECT array_agg(player_id ORDER BY seat) AS players, array_agg(seat::integer ORDER BY seat) AS seats, array_agg(state ORDER BY seat) AS states,
                array_agg(coalesce(acted, false) ORDER BY seat) AS acted
            FROM room_fighters WHERE fight_id = f.id) AS p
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

    /// <summary>In the change of the host that takes the energy.</summary>
    /// <exception cref="RefusedException">Somebody is still in another fight, on whatever server.</exception>
    public static async Task BeginAsync(Change change, FightOrder order, string stage, ContentHash config, ulong seed, IReadOnlyList<BattleUnit> team, ulong startHash, int paid)
    {
        await using (var begin = change.Command(
            """
            INSERT INTO room_fights (id, raid, stage, config_hash, seed, payer_id, paid, team, start_hash)
            VALUES (@fight, @raid, @stage, @config, @seed, @me, @paid, @team::jsonb, @hash)
            """))
        {
            begin.Parameters.AddWithValue("fight", order.FightId);
            begin.Parameters.AddWithValue("raid", order.Raid);
            begin.Parameters.AddWithValue("stage", stage);
            begin.Parameters.AddWithValue("config", config.ToArray());
            begin.Parameters.AddWithValue("seed", unchecked((long)seed));
            begin.Parameters.AddWithValue("paid", paid);
            begin.Parameters.AddWithValue("team", JsonSerializer.Serialize(team));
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

    /// <summary>In the change of the host, once.</summary>
    public static async Task EndAsync(Change change, FightReport report)
    {
        await using (var end = change.Command(
            """
            UPDATE room_fights SET ended_at = clock_timestamp(), result = @result, ticks = @ticks, end_hash = @hash WHERE id = @fight AND payer_id = @me AND ended_at IS NULL
            """))
        {
            end.Parameters.AddWithValue("fight", report.Fight);
            end.Parameters.AddWithValue("result", report.Result);
            end.Parameters.Add(new NpgsqlParameter<int?>("ticks", report.Ticks));
            end.Parameters.Add(new NpgsqlParameter<long?>("hash", report.Hash is { } hash ? unchecked((long)hash) : null));
            if (await end.ExecuteNonQueryAsync(change.Cancel) != 1) throw new InvalidOperationException($"Room fight {report.Fight} has ended already, or another player paid for it");
        }
        await using var settle = change.Command(
            """
            UPDATE room_fighters SET acted = coalesce(player_id = ANY(@acted), false), state = CASE WHEN @cancelled OR player_id = ANY(@left) THEN 'none' ELSE 'owed' END
            WHERE fight_id = @fight
            """);
        settle.Parameters.AddWithValue("fight", report.Fight);
        settle.Parameters.AddWithValue("cancelled", report.Result == RoomEnds.Cancelled);
        settle.Parameters.AddWithValue("acted", report.Players.Where(one => one.Acted).Select(one => one.Player).ToArray());
        settle.Parameters.AddWithValue("left", report.Players.Where(one => one.Left).Select(one => one.Player).ToArray());
        await settle.ExecuteNonQueryAsync(change.Cancel);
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
            SELECT f.id, f.raid, f.result, f.started_at, CASE WHEN f.payer_id = @me AND f.result IN ('lost', 'cancelled') THEN f.paid ELSE 0 END, p.state, p.reward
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
        };
    }

    /// <summary>Fights whose server has not said for so long that it is still there.</summary>
    public Task<IReadOnlyList<(Guid Fight, Guid Player)>> SilentAsync(TimeSpan silent, CancellationToken cancel) => PairsAsync(
        "SELECT id, payer_id FROM room_fights WHERE ended_at IS NULL AND alive_at < clock_timestamp() - @time ORDER BY alive_at LIMIT 500", silent, cancel);

    /// <summary>Whoever still has to get something for a fight that ended so long ago. Before that its own server is at it.</summary>
    public Task<IReadOnlyList<(Guid Fight, Guid Player)>> OwedAsync(TimeSpan since, CancellationToken cancel) => PairsAsync(
        """
        SELECT p.fight_id, p.player_id FROM room_fighters p JOIN room_fights f ON f.id = p.fight_id
        WHERE p.state = 'owed' AND f.ended_at < clock_timestamp() - @time ORDER BY f.ended_at LIMIT 500
        """, since, cancel);

    private async Task<IReadOnlyList<(Guid Fight, Guid Player)>> PairsAsync(string sql, TimeSpan time, CancellationToken cancel)
    {
        await using var read = database.CreateCommand(sql);
        read.Parameters.AddWithValue("time", time);
        await using var row = await read.ExecuteReaderAsync(cancel);
        var pairs = new List<(Guid, Guid)>();
        while (await row.ReadAsync(cancel)) pairs.Add((row.GetGuid(0), row.GetGuid(1)));
        return pairs;
    }

    private static async Task<SavedFight?> ReadAsync(NpgsqlCommand read, Guid fight, CancellationToken cancel)
    {
        read.Parameters.AddWithValue("fight", fight);
        await using var row = await read.ExecuteReaderAsync(cancel);
        if (!await row.ReadAsync(cancel)) return null;
        var (players, seats, states, acted) = (row.GetFieldValue<Guid[]>(8), row.GetFieldValue<int[]>(9), row.GetFieldValue<string[]>(10), row.GetFieldValue<bool[]>(11));
        return new(
            fight, row.GetString(0), row.GetString(1), new(row.GetFieldValue<byte[]>(2)), row.GetGuid(3), JsonSerializer.Deserialize<BattleUnit[]>(row.GetString(4))!,
            row.IsDBNull(5) ? null : row.GetString(5), row.IsDBNull(6) ? null : row.GetFieldValue<DateTimeOffset>(6), row.GetTimeSpan(7),
            [.. players.Select((player, i) => new SavedFighter(player, seats[i], states[i], acted[i]))]);
    }
}
