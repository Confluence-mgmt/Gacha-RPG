using System.Text.Json;
using Game.Contracts;
using Game.Server.Configs;
using Game.Server.Data;
using Game.Server.Hosting;
using Npgsql;

namespace Game.Server.Battles;

/// <summary>A battle as it was fixed at the start.</summary>
/// <param name="Left">Time to finish it, by the clock of the database. Zero: too late.</param>
/// <param name="Ended">Nothing can change any more.</param>
/// <param name="Age">Time since the start, by the same clock.</param>
public sealed record SavedBattle(
    Guid Token, string Stage, ContentHash Config, ulong Seed, BattleUnit[] Units, ulong StartHash, DateTimeOffset StartedAt, TimeSpan Left, bool Ended, TimeSpan Age)
{
    public BattleInfo ToInfo() => new()
    {
        Token = Token,
        Stage = Stage,
        Seed = Seed,
        ConfigHash = Config.ToString(),
        Units = Units,
        StartHash = StartHash,
        FinishWithinMs = (long)Left.TotalMilliseconds,
    };
}

/// <summary>How a battle can end. The names stand in the database.</summary>
internal static class Ends
{
    public const string Won = "won", Lost = "lost", Differs = "differs", CannotCheck = "cannot_check", GivenUp = "given_up", TooLate = "too_late";
}

/// <summary>The only SQL for the table of battles. All times are those of the database: servers may have clocks that differ.</summary>
public sealed class BattleStore(NpgsqlDataSource database)
{
    /// <summary>Logs of battles that differ are for us. Nobody can fill the database with them.</summary>
    private const int LogsKeptADay = 5;

    private const string Select =
        """
        SELECT id, stage, config_hash, seed, team::text, start_hash, started_at, greatest(finish_by - clock_timestamp(), interval '0'), ended_at IS NOT NULL,
            greatest(clock_timestamp() - started_at, interval '0')
        FROM battles WHERE player_id = @me
        """;

    private const string Open = Select + " AND ended_at IS NULL";

    /// <summary>What it was at the start never changes, so it may be read outside a change. "not_found" when it is not of this player.</summary>
    public async Task<SavedBattle> FindAsync(Guid player, Guid token, CancellationToken cancel)
    {
        await using var read = database.CreateCommand(Select + " AND id = @id");
        read.Parameters.AddWithValue("me", player);
        read.Parameters.AddWithValue("id", token);
        return await ReadAsync(read, cancel) ?? throw RefusedException.NotFound();
    }

    public async Task<SavedBattle?> FindOpenAsync(Guid player, CancellationToken cancel)
    {
        await using var read = database.CreateCommand(Open);
        read.Parameters.AddWithValue("me", player);
        return await ReadAsync(read, cancel);
    }

    public async Task<SavedBattle?> FindOpenAsync(Change change)
    {
        await using var read = change.Command(Open);
        return await ReadAsync(read, change.Cancel);
    }

    /// <summary>
    /// The seed of the last battle of this stage, if that one came to no result. Else null. So nobody can give up again and
    /// again, for nothing, until a lucky seed comes.
    /// </summary>
    public async Task<ulong?> UnusedSeedAsync(Change change, string stage)
    {
        await using var read = change.Command(
            "SELECT CASE WHEN result NOT IN ('won', 'lost') THEN seed END FROM battles WHERE player_id = @me AND stage = @stage ORDER BY started_at DESC LIMIT 1");
        read.Parameters.AddWithValue("stage", stage);
        return await read.ExecuteScalarAsync(change.Cancel) is long seed ? unchecked((ulong)seed) : null;
    }

    /// <param name="within">From now on.</param>
    public async Task<SavedBattle> BeginAsync(Change change, IChangeRequest request, SavedBattle battle, TimeSpan within)
    {
        await using (var begin = change.Command(
            """
            INSERT INTO battles (player_id, id, stage, config_hash, seed, team, start_hash, start_request, started_at, finish_by)
            SELECT @me, @id, @stage, @config, @seed, @team::jsonb, @hash, @request, begun, begun + @within FROM clock_timestamp() AS begun
            """))
        {
            begin.Parameters.AddWithValue("id", battle.Token);
            begin.Parameters.AddWithValue("stage", battle.Stage);
            begin.Parameters.AddWithValue("config", battle.Config.ToArray());
            begin.Parameters.AddWithValue("seed", unchecked((long)battle.Seed));
            begin.Parameters.AddWithValue("team", JsonSerializer.Serialize(battle.Units));
            begin.Parameters.AddWithValue("hash", unchecked((long)battle.StartHash));
            begin.Parameters.AddWithValue("request", request.RequestId);
            begin.Parameters.AddWithValue("within", within);
            await begin.ExecuteNonQueryAsync(change.Cancel);
        }
        return (await FindOpenAsync(change))!;
    }

    /// <summary>Whether a finish with this id was answered already. Then the change handler has the answer, or a refusal.</summary>
    public async Task<bool> IsKnownAsync(Guid player, Guid request, CancellationToken cancel)
    {
        await using var read = database.CreateCommand("SELECT EXISTS (SELECT FROM requests WHERE player_id = @me AND request_id = @request)");
        read.Parameters.AddWithValue("me", player);
        read.Parameters.AddWithValue("request", request);
        return await read.ExecuteScalarAsync(cancel) is true;
    }

    public static async Task<int> StartsWithoutResultAsync(Change change)
    {
        await using var read = change.Command(
            "SELECT count(*)::integer FROM battles WHERE player_id = @me AND started_at > clock_timestamp() - interval '1 hour' AND result NOT IN ('won', 'lost')");
        return (int)(await read.ExecuteScalarAsync(change.Cancel))!;
    }

    /// <returns>Whether there may be one more.</returns>
    public static async Task<bool> CountReplayAsync(Change change, Guid token, int most)
    {
        await using var count = change.Command("UPDATE battles SET replays = replays + 1 WHERE player_id = @me AND id = @id AND ended_at IS NULL AND replays < @most");
        count.Parameters.AddWithValue("id", token);
        count.Parameters.AddWithValue("most", most);
        return await count.ExecuteNonQueryAsync(change.Cancel) == 1;
    }

    /// <summary>What decides about the refund of an open battle. Null when it is not open.</summary>
    /// <param name="CheckedRefunds">Of this player in the last 24 hours.</param>
    public static async Task<(int Replays, TimeSpan Age, int CheckedRefunds)?> RefundFactsAsync(Change change, Guid token)
    {
        await using var read = change.Command(
            """
            SELECT replays, greatest(clock_timestamp() - started_at, interval '0'),
                (SELECT count(*)::integer FROM battles WHERE player_id = @me AND checked_refund AND ended_at > clock_timestamp() - interval '1 day')
            FROM battles WHERE player_id = @me AND id = @id AND ended_at IS NULL
            """);
        read.Parameters.AddWithValue("id", token);
        await using var row = await read.ExecuteReaderAsync(change.Cancel);
        return await row.ReadAsync(change.Cancel) ? (row.GetInt32(0), row.GetTimeSpan(1), row.GetInt32(2)) : null;
    }

    /// <summary>Once for each battle: "battle_over" when it has ended already, "not_found" when it is not of this player.</summary>
    /// <param name="checkedRefund">The cost comes back, and that counts for the limit of the day.</param>
    /// <param name="phoneLog">Only when it differs.</param>
    public async Task EndAsync(Change change, IChangeRequest request, Guid token, string end, Replayed? replayed = null, bool checkedRefund = false, byte[]? phoneLog = null)
    {
        if (phoneLog is not null && !await MayKeepLogAsync(change)) phoneLog = null;
        await using var update = change.Command(
            """
            UPDATE battles SET ended_at = clock_timestamp(), result = @end, end_request = @request, ticks = @ticks, end_hash = @hash,
                checked_refund = @refund, phone_log = @log
            WHERE player_id = @me AND id = @id AND ended_at IS NULL
            """);
        update.Parameters.AddWithValue("id", token);
        update.Parameters.AddWithValue("end", end);
        update.Parameters.AddWithValue("request", request.RequestId);
        update.Parameters.AddWithValue("refund", checkedRefund);
        update.Parameters.Add(new NpgsqlParameter<int?>("ticks", replayed?.Ticks));
        update.Parameters.Add(new NpgsqlParameter<long?>("hash", replayed is null ? null : unchecked((long)replayed.Hash)));
        update.Parameters.Add(new NpgsqlParameter<byte[]?>("log", phoneLog));
        if (await update.ExecuteNonQueryAsync(change.Cancel) == 1) return;

        await using var exists = change.Command("SELECT EXISTS (SELECT FROM battles WHERE player_id = @me AND id = @id)");
        exists.Parameters.AddWithValue("id", token);
        throw await exists.ExecuteScalarAsync(change.Cancel) is true
            ? new RefusedException(Grpc.Core.StatusCode.FailedPrecondition, BattleErrorCodes.Over)
            : RefusedException.NotFound();
    }

    private static async Task<bool> MayKeepLogAsync(Change change)
    {
        await using var read = change.Command(
            "SELECT count(*) FROM battles WHERE player_id = @me AND phone_log IS NOT NULL AND ended_at > clock_timestamp() - interval '1 day'");
        return await read.ExecuteScalarAsync(change.Cancel) is < (long)LogsKeptADay;
    }

    private static async Task<SavedBattle?> ReadAsync(NpgsqlCommand read, CancellationToken cancel)
    {
        await using var row = await read.ExecuteReaderAsync(cancel);
        if (!await row.ReadAsync(cancel)) return null;
        return new(
            row.GetGuid(0), row.GetString(1), new(row.GetFieldValue<byte[]>(2)), unchecked((ulong)row.GetInt64(3)),
            JsonSerializer.Deserialize<BattleUnit[]>(row.GetString(4))!, unchecked((ulong)row.GetInt64(5)),
            row.GetFieldValue<DateTimeOffset>(6), row.GetTimeSpan(7), row.GetBoolean(8), row.GetTimeSpan(9));
    }
}
