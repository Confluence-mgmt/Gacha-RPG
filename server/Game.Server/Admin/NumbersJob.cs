using System.Runtime.InteropServices;
using Game.Server.Data;
using Game.Server.Hosting;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Game.Server.Admin;

/// <summary>
/// Counts each finished day once, a little after midnight UTC, so the page never counts anything itself. One server does it, ten
/// minutes of the day at a time. A day that was missed is made up for as long as the requests of it are kept
/// (Game:RequestDays). After that it stays "not counted".
/// </summary>
[WritingJob("It gives nobody anything. The key of a value is its day and its name, so a day that is counted twice is kept once.")]
internal sealed class NumbersJob(
    NpgsqlDataSource database, IEnumerable<DailyNumber> brought, IOptions<ServerSettings> server, TimeProvider clock, ILogger<NumbersJob> log) : BackgroundService
{
    private const int SlicesOfADay = 144;
    private static readonly TimeSpan LookEvery = TimeSpan.FromMinutes(10);

    /// <summary>What was begun before midnight is saved by then: a change lasts seconds (Database.cs).</summary>
    private static readonly TimeSpan AfterMidnight = TimeSpan.FromMinutes(5);

    private readonly IReadOnlyList<DailyNumber> numbers = BasicNumbers.With(brought);

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        try
        {
            while (true)
            {
                try
                {
                    await CountAsync(stop);
                }
                catch (Exception e) when (!stop.IsCancellationRequested)
                {
                    log.LogError(e, "The numbers of the day could not be counted. Next try in ten minutes");
                }
                await Task.Delay(LookEvery, clock, stop);
            }
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
            // The server is stopping. Another one goes on, or this one after its next start.
        }
    }

    /// <summary>All finished days that are not counted yet.</summary>
    /// <param name="at">Only for tests. Null: now, as the database has it.</param>
    /// <exception cref="InvalidOperationException">Some could not be counted. All others are, and only those are missing next time.</exception>
    internal async Task CountAsync(CancellationToken cancel, DateTime? at = null)
    {
        await using var connection = await database.OpenConnectionAsync(cancel);
        // One server at a time. It belongs to the connection, and Npgsql gives it back when the connection is closed.
        await using (var turn = new NpgsqlCommand("SELECT pg_try_advisory_lock(63, 1)", connection))
            if (await turn.ExecuteScalarAsync(cancel) is not true) return;
        try
        {
            if (await DaysAsync(connection, at, cancel) is not { } days) return; // nobody has ever played
            var failed = new SortedDictionary<string, Exception>(StringComparer.Ordinal);
            for (var day = days.First; day <= days.Last; day = day.AddDays(1)) await CountAsync(connection, day, days.Began, failed, cancel);
            if (failed.Count > 0) throw new InvalidOperationException($"These numbers are missing for a day or more: {string.Join(", ", failed.Keys)}", new AggregateException(failed.Values));
        }
        finally
        {
            await using var done = new NpgsqlCommand("SELECT pg_advisory_unlock(63, 1)", connection);
            if (connection.State == System.Data.ConnectionState.Open) await done.ExecuteNonQueryAsync(CancellationToken.None);
        }
    }

    /// <returns>The first day of the game, and which days can be counted: from the first that is still whole to the last finished one.</returns>
    private async Task<(DateOnly Began, DateOnly First, DateOnly Last)?> DaysAsync(NpgsqlConnection connection, DateTime? at, CancellationToken cancel)
    {
        await using var read = new NpgsqlCommand(
            """
            SELECT (min(created_at) AT TIME ZONE 'UTC')::date, (@now AT TIME ZONE 'UTC')::date - @days, ((@now - @after) AT TIME ZONE 'UTC')::date - 1 FROM players
            """, connection);
        read.Parameters.AddWithValue("days", server.Value.RequestDays - 1);
        read.Parameters.AddWithValue("after", AfterMidnight);
        read.Parameters.AddWithValue("now", at ?? await NowAsync(connection, cancel));
        await using var row = await read.ExecuteReaderAsync(cancel);
        await row.ReadAsync(cancel);
        if (row.IsDBNull(0)) return null;
        var (began, whole) = (row.GetFieldValue<DateOnly>(0), row.GetFieldValue<DateOnly>(1));
        return (began, began > whole ? began : whole, row.GetFieldValue<DateOnly>(2));
    }

    private static async Task<DateTime> NowAsync(NpgsqlConnection connection, CancellationToken cancel)
    {
        await using var read = new NpgsqlCommand("SELECT now()", connection);
        return (DateTime)(await read.ExecuteScalarAsync(cancel))!;
    }

    /// <param name="failed">Gets each number that could not be counted, with the first reason. It holds up no other.</param>
    private async Task CountAsync(NpgsqlConnection connection, DateOnly day, DateOnly began, SortedDictionary<string, Exception> failed, CancellationToken cancel)
    {
        HashSet<(DateOnly, string)> known = [];
        await using (var read = new NpgsqlCommand("SELECT day, number FROM daily_numbers WHERE about = '' AND (day = @day OR (day = ANY(@before) AND number LIKE 'return\\_%'))", connection))
        {
            read.Parameters.AddWithValue("day", day);
            read.Parameters.AddWithValue("before", BasicNumbers.Returns.Select(back => day.AddDays(-back.Days)).ToArray());
            await using var row = await read.ExecuteReaderAsync(cancel);
            while (await row.ReadAsync(cancel)) known.Add((row.GetFieldValue<DateOnly>(0), row.GetString(1)));
        }

        // Only in memory, and only until this day is done: nobody could make a history of a player out of the numbers.
        HashSet<Guid>? active = null;
        async Task<HashSet<Guid>> ActiveAsync() => active ??= await PlayersAsync(connection, numbers.Single(number => number.Key == BasicNumbers.Active), day, cancel);

        foreach (var number in numbers.Where(number => number.Sql != null && !known.Contains((day, number.Key))))
            await TryAsync(number.Key, async () => await SaveAsync(connection, day, number.Key, await ValuesAsync(number), cancel));
        foreach (var (days, key) in BasicNumbers.Returns)
        {
            var joined = day.AddDays(-days);
            if (joined < began || known.Contains((joined, key))) continue;
            await TryAsync(key, async () =>
            {
                var (fresh, all) = (await JoinedAsync(connection, joined, cancel), await ActiveAsync());
                await SaveAsync(connection, joined, key, new() { [""] = (fresh.Count(all.Contains), fresh.Count) }, cancel);
            });
        }

        async Task<Dictionary<string, (long Value, long? Of)>> ValuesAsync(DailyNumber number)
        {
            if (number.Key == BasicNumbers.Active) return new() { [""] = ((await ActiveAsync()).Count, null) };
            if (!number.CountsPlayers) return await SumsAsync(connection, number, day, cancel);
            // Somebody who played right through midnight can be in one and not in the other.
            var (players, all) = (await PlayersAsync(connection, number, day, cancel), await ActiveAsync());
            return new() { [""] = (players.Count(all.Contains), all.Count) };
        }

        async Task TryAsync(string key, Func<Task> count)
        {
            try
            {
                await count();
            }
            catch (Exception e) when (!cancel.IsCancellationRequested)
            {
                failed.TryAdd(key, e);
            }
        }
    }

    private static async Task<Dictionary<string, (long Value, long? Of)>> SumsAsync(NpgsqlConnection connection, DailyNumber number, DateOnly day, CancellationToken cancel)
    {
        var sums = new Dictionary<string, (long Value, long? Of)>(StringComparer.Ordinal) { [""] = (0, null) };
        await foreach (var row in SlicesAsync(connection, number.Sql!, day, cancel))
        {
            var (value, of) = (row.GetInt64(1), row.IsDBNull(2) ? (long?)null : row.GetInt64(2));
            ref var sum = ref CollectionsMarshal.GetValueRefOrAddDefault(sums, row.GetString(0), out _);
            sum = (sum.Value + value, of is { } more ? (sum.Of ?? 0) + more : sum.Of);
        }
        return sums;
    }

    private static async Task<HashSet<Guid>> PlayersAsync(NpgsqlConnection connection, DailyNumber number, DateOnly day, CancellationToken cancel)
    {
        var players = new HashSet<Guid>();
        await foreach (var row in SlicesAsync(connection, number.Sql!, day, cancel)) players.Add(row.GetGuid(0));
        return players;
    }

    private static async Task<List<Guid>> JoinedAsync(NpgsqlConnection connection, DateOnly day, CancellationToken cancel)
    {
        var players = new List<Guid>();
        await foreach (var row in SlicesAsync(connection, "SELECT id FROM players WHERE created_at >= @from AND created_at < @until", day, cancel)) players.Add(row.GetGuid(0));
        return players;
    }

    /// <summary>Each question sees a short part of the day, so none comes near the limit of ten seconds or holds up the game.</summary>
    private static async IAsyncEnumerable<NpgsqlDataReader> SlicesAsync(
        NpgsqlConnection connection, string sql, DateOnly day, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancel)
    {
        var start = new DateTimeOffset(day.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        for (var i = 0; i < SlicesOfADay; i++)
        {
            await using var read = new NpgsqlCommand(sql, connection);
            read.Parameters.AddWithValue("from", start + i * (TimeSpan.FromDays(1) / SlicesOfADay));
            read.Parameters.AddWithValue("until", start + (i + 1) * (TimeSpan.FromDays(1) / SlicesOfADay));
            await using var row = await read.ExecuteReaderAsync(cancel);
            while (await row.ReadAsync(cancel)) yield return row;
        }
    }

    /// <summary>Over the connection that has the turn, between two questions: a job that holds one must not wait for another (server/README.md).</summary>
    private static async Task SaveAsync(NpgsqlConnection connection, DateOnly day, string number, Dictionary<string, (long Value, long? Of)> values, CancellationToken cancel)
    {
        await using var transaction = await connection.BeginWriteAsync(cancel);
        await using var save = new NpgsqlCommand(
            """
            INSERT INTO daily_numbers (day, number, about, value, of_all)
            SELECT @day, @number, * FROM unnest(@abouts, @values, @ofs) ON CONFLICT DO NOTHING
            """, connection, transaction);
        save.Parameters.AddWithValue("day", day);
        save.Parameters.AddWithValue("number", number);
        save.Parameters.AddWithValue("abouts", values.Keys.ToArray());
        save.Parameters.AddWithValue("values", values.Values.Select(value => value.Value).ToArray());
        save.Parameters.AddWithValue("ofs", values.Values.Select(value => value.Of).ToArray());
        await save.ExecuteNonQueryAsync(cancel);
        await transaction.CommitAsync(cancel);
    }
}
