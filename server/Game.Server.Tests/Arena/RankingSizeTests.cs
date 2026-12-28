using System.Diagnostics;
using Game.Contracts;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit.Abstractions;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Arena;

/// <summary>
/// The ranking of very many Masters, with nobody else on the machine. The numbers in README.md of Arena/ come from the same test with
/// RANKING_MASTERS=500000.
/// </summary>
[Collection(Alone.Name)]
public sealed class RankingSizeTests(PostgresFixture postgres, ITestOutputHelper output) : IClassFixture<PostgresFixture>
{
    private static readonly int Masters = int.TryParse(Environment.GetEnvironmentVariable("RANKING_MASTERS"), out var number) ? number : 50_000;

    /// <summary>As in the ticket. Half of the answers have to be as fast: one alone can meet the housekeeping of Postgres or of .NET.</summary>
    private const double MostMs = 100;

    [Fact]
    public async Task Large()
    {
        await using var arena = await ArenaServer.StartAsync(postgres);
        using var top = await arena.NewMasterAsync(3_000);
        using var middle = await arena.NewMasterAsync(1_500);
        foreach (var one in new[] { top, middle }) await one.SetAsync("ranked = true");
        // Points as they come out of many fights: most in the middle, few at the ends.
        await RankingTests.FillAsync(arena.Database, Masters, "1500 + ((random() + random() + random() + random() - 2) * 600)::integer");
        await SqlAsync(arena.Database, "VACUUM ANALYZE arena_players");

        for (var i = 0; i < 5; i++) await top.RankingAsync();
        foreach (var (phone, page, what) in new[] { (top, 0, "the first page of the first one"), (middle, 0, "the first page of one in the middle"), (middle, 19, "the last page") })
            await TimeAsync($"{what}", () => phone.RankingAsync(page));

        var before = await UpToAsync(18, last: false);
        await TimeAsync("the last page, behind the one before", () => middle.RankingAsync(19, after: before));

        // Many look all the time, on both servers, while others fight. 64 of them ask again as soon as they have an answer.
        var alone = await FightsAsync("fights alone");
        using var stop = new CancellationTokenSource();
        long read = 0, busy = 0;
        using var there = middle.On(arena.Second);
        var readers = Enumerable.Range(0, 64).Select(async i =>
        {
            while (!stop.IsCancellationRequested)
            {
                try
                {
                    await (i % 2 == 0 ? middle : there).RankingAsync(i % 20);
                    Interlocked.Increment(ref read);
                }
                catch (Grpc.Core.RpcException e) when (e.Status.Detail == ErrorCodes.TryAgain)
                {
                    Interlocked.Increment(ref busy);
                }
            }
        }).ToArray();
        var watch = Stopwatch.StartNew();
        var with = await FightsAsync("fights while 64 look without a pause");
        await stop.CancelAsync();
        await Task.WhenAll(readers);
        output.WriteLine($"{read / watch.Elapsed.TotalSeconds:0} pages a second meanwhile, {busy} times \"try again\"");
        Assert.True(read > 100);
        // They share the processors, so it is not nothing. But nobody waits for a lock, a connection or a scan of all Masters.
        Assert.True(with < alone + 250, $"half of the fights within {alone:0} ms, and within {with:0} ms with readers");

        // The month ends. The table is made, and read from.
        arena.Now = ArenaSamples.T("2026-04-01 21:06");
        watch.Restart();
        using var kill = new CancellationTokenSource();
        var run = arena.Job().RunOnceAsync(kill.Token);
        while (!run.IsCompleted && await ScalarAsync<long>(arena.Database, "SELECT count(*) FROM arena_seasons") == 0) await Task.Delay(50);
        output.WriteLine($"the table of {Masters} Masters: {watch.Elapsed.TotalSeconds:0.0} s");
        await kill.CancelAsync(); // to pay all of them is not what this measures
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run);
        await SqlAsync(arena.Database, "ANALYZE arena_tables");
        foreach (var (phone, page, what) in new[] { (top, 0, "last season, the first page of the first one"), (middle, 0, "last season, the first page of one in the middle"), (middle, 19, "last season, the last page") })
            await TimeAsync(what, () => phone.RankingAsync(page, last: true));

        before = await UpToAsync(18, last: true);
        await TimeAsync("last season, the last page, behind the one before", () => middle.RankingAsync(19, last: true, after: before));

        async Task<byte[]> UpToAsync(int page, bool last)
        {
            var next = Array.Empty<byte>();
            for (var i = 0; i <= page; i++) next = (await middle.RankingAsync(i, last, after: next)).Next;
            return next;
        }

        async Task TimeAsync(string what, Func<Task<ArenaRanking>> call)
        {
            var times = new List<double>();
            for (var i = 0; i < 40; i++)
            {
                var one = Stopwatch.StartNew();
                Assert.Equal(50, (await call()).Places.Length);
                times.Add(one.Elapsed.TotalMilliseconds);
            }
            times.Sort();
            output.WriteLine($"{what} of {Masters}: half within {times[20]:0.0} ms, the slowest of 40 {times[^1]:0.0} ms");
            Assert.True(times[20] < MostMs, $"{what}: half within {times[20]:0} ms");
        }

        async Task<double> FightsAsync(string what)
        {
            var times = new List<double>();
            for (var i = 0; i < 20; i++)
            {
                await top.SetAsync("tries = 4, met = '[]'");
                var line = await top.OfferHouseAsync("prey");
                var one = Stopwatch.StartNew();
                var fight = await top.StartAsync(line);
                await top.Calls.GiveUpArena(new() { RequestId = Guid.NewGuid(), Token = fight.Token });
                times.Add(one.Elapsed.TotalMilliseconds);
            }
            times.Sort();
            output.WriteLine($"{what}, begun and ended: half within {times[10]:0} ms, the slowest of 20 {times[^1]:0} ms");
            return times[10];
        }
    }

    /// <summary>
    /// What the job does with all of them when a week begins, and when the config asks for another number of wins. It also shows that the
    /// ranking is read from its indexes: a plan that looks at every Master would pass the test above with few of them.
    /// </summary>
    [Fact]
    public async Task TheJobAndThePlans()
    {
        await using var arena = await ArenaServer.StartAsync(postgres);
        using var me = await arena.NewMasterAsync(1_500);
        await RankingTests.FillAsync(arena.Database, Masters, "1500 + ((random() + random() + random() + random() - 2) * 600)::integer");
        await SqlAsync(arena.Database, "UPDATE arena_players SET ranked = false WHERE player_id IN (SELECT player_id FROM arena_players ORDER BY player_id LIMIT 5000)");
        await SqlAsync(arena.Database, "VACUUM ANALYZE arena_players");
        arena.Now = ArenaSamples.T("2026-03-11 21:06");
        var watch = Stopwatch.StartNew();
        await arena.Job().RunOnceAsync(default);
        output.WriteLine($"5000 put into the ranking, and a week of {Masters} counted: {watch.ElapsedMilliseconds} ms");
        // Who came in now was not in it when the week began.
        Assert.Equal((Masters + 1L, Masters - 4_999L), (await ScalarAsync<long>(arena.Database, "SELECT count(*) FROM arena_players WHERE ranked"), await ScalarAsync<long>(arena.Database, "SELECT sum(c) FROM arena_weeks, unnest(counts) c")));
        watch.Restart();
        await arena.Job().RunOnceAsync(default);
        output.WriteLine($"with nothing to do: {watch.ElapsedMilliseconds} ms");

        var before = await ReadAsync();
        var next = Array.Empty<byte>();
        for (var i = 0; i < 40; i++) next = (await me.RankingAsync(i % 20, after: i < 20 ? next : null)).Next; // both ways to turn a page
        var after = await ReadAsync();
        Assert.Equal(before.Scans, after.Scans);
        // The count of all, a few times, and beside it some thousand lines for each page at most.
        output.WriteLine($"{after.Lines - before.Lines} lines of the index for 40 pages");
        Assert.InRange(after.Lines - before.Lines, 1, (Masters * 3L) + ((20 * 13 * 1_100) + (20 * 2 * 2_100) + 20_000));
        Assert.Empty(arena.Faults);

        // A session tells what it has read when it ends, or some seconds later.
        async Task<(long Scans, long Lines)> ReadAsync()
        {
            foreach (var server in new[] { arena.Server, arena.Second }) server.Services.GetRequiredService<NpgsqlDataSource>().Clear();
            await Task.Delay(1_000);
            return (await ScalarAsync<long>(arena.Database, "SELECT seq_scan FROM pg_stat_user_tables WHERE relname = 'arena_players'"),
                await ScalarAsync<long>(arena.Database, "SELECT idx_tup_read FROM pg_stat_user_indexes WHERE indexrelname = 'arena_players_ranked'"));
        }
    }

    private static async Task SqlAsync(string database, string sql)
    {
        await using var source = NpgsqlDataSource.Create(database);
        await using var command = source.CreateCommand(sql);
        command.CommandTimeout = 0;
        await command.ExecuteNonQueryAsync();
    }
}
