using System.Diagnostics;
using Npgsql;
using Xunit.Abstractions;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Arena;

/// <summary>
/// Many players. A normal run has enough of them for every page and both ways of drawing. The numbers in README.md of Arena/ come
/// from the same tests with ARENA_PLAYERS=1000000.
/// </summary>
[Collection(Alone.Name)]
public sealed class ArenaSizeTests(PostgresFixture postgres, ITestOutputHelper output) : IClassFixture<PostgresFixture>
{
    private static readonly int Players = int.TryParse(Environment.GetEnvironmentVariable("ARENA_PLAYERS"), out var number) ? number : 6_000;

    /// <param name="fairOneOf">Of so many one is within reach, by power and by rating. The others make the search longer.</param>
    [Theory]
    [InlineData(1)]
    [InlineData(400)]
    public async Task AListAmongMany(int fairOneOf)
    {
        await using var arena = await ArenaServer.StartAsync(postgres);
        using var me = await arena.NewAsync();
        using var master = await arena.NewMasterAsync(1_300);
        await FillAsync(arena, "1 + (i % 2)", "0");
        if (fairOneOf > 1)
            await RunAsync(arena, $"UPDATE arena_players SET power = 900000000, rating = 4000 WHERE player_id <> '{me.Id}' AND player_id <> '{master.Id}' AND shuffle % {fairOneOf} <> 0; VACUUM ANALYZE arena_players");
        var seen = new List<Guid>();
        foreach (var (phone, what) in new[] { (me, "by power"), (master, "by rating") })
        {
            var times = new List<double>();
            for (var i = 0; i < 20; i++)
            {
                await phone.SetAsync("offers_at = offers_at - interval '1 day'");
                var watch = Stopwatch.StartNew();
                var list = (await phone.FindAsync()).Now.Opponents;
                times.Add(watch.Elapsed.TotalMilliseconds);
                Assert.Equal(3, list.Length);
                if (fairOneOf == 1) Assert.All(list, one => Assert.Null(one.House));
                seen.AddRange(await ScalarAsync<Guid[]>(arena.Database, "SELECT coalesce(array_agg(rival_id) FILTER (WHERE rival_id IS NOT NULL), '{}') FROM arena_offers WHERE player_id = @me", ("me", phone.Id)));
            }
            times.Sort();
            output.WriteLine($"a list {what} among {Players} players, one of {fairOneOf} fair: half within {times[10]:0} ms, the slowest {times[^1]:0} ms");
        }
        var clean = Stopwatch.StartNew();
        await arena.Job().CleanUpAsync(default);
        output.WriteLine($"cleaning up among {Players} copies: {clean.ElapsedMilliseconds} ms");
        // Drawn from everywhere: 120 of thousands are nearly never the same.
        if (fairOneOf == 1) Assert.True(seen.Distinct().Count() > 100, $"only {seen.Distinct().Count()} different ones");
    }

    [Fact]
    public async Task ASeasonOfMany()
    {
        await using var arena = await ArenaServer.StartAsync(postgres);
        using var me = await arena.NewMasterAsync(5_000);
        // The season before is over for all of them.
        await me.SetAsync("season = season - 1");
        await FillAsync(arena, "1 + (i % 2)", "3");
        var watch = Stopwatch.StartNew();
        using var stop = new CancellationTokenSource();
        var run = arena.Job().RunOnceAsync(stop.Token);
        if (Players > 100_000)
        {
            // The whole would take an hour. The table is made for all of them, then the first ones show how fast it goes.
            while (!run.IsCompleted && await ScalarAsync<long>(arena.Database, "SELECT count(*) FROM arena_seasons") == 0) await Task.Delay(200);
            output.WriteLine($"the table of {Players / 2} Masters: {watch.Elapsed.TotalSeconds:0.0} s");
            watch.Restart();
            stop.CancelAfter(TimeSpan.FromMinutes(1));
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run);
            output.WriteLine($"{await ScalarAsync<long>(arena.Database, "SELECT count(*) FROM arena_paid") / watch.Elapsed.TotalSeconds:0} players a second");
            return;
        }
        await run;
        Assert.Equal((Players + 1L, Players + 1L), (await ScalarAsync<long>(arena.Database, "SELECT count(*) FROM arena_paid"), await ScalarAsync<long>(arena.Database, "SELECT count(*) FROM mail")));
        Assert.True(await ScalarAsync<bool>(arena.Database, "SELECT done_at IS NOT NULL FROM arena_seasons"));
        Assert.Equal(1, (await me.OpenAsync()).Now.LastSeason!.Place);
        watch.Restart();
        await arena.Job().RunOnceAsync(default);
        output.WriteLine($"a run with nothing to do: {watch.ElapsedMilliseconds} ms");
        Assert.Empty(arena.Faults);
    }

    /// <summary>Without a time limit. Each statement by itself, for VACUUM.</summary>
    private static async Task RunAsync(ArenaServer arena, string sql)
    {
        await using var source = NpgsqlDataSource.Create(arena.Database);
        await using var connection = await source.OpenConnectionAsync();
        foreach (var one in sql.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            await using var command = new NpgsqlCommand(one, connection) { CommandTimeout = 0 };
            await command.ExecuteNonQueryAsync();
        }
    }

    /// <summary>All within reach of the two who ask: the power is that of u_ace, u_mate and u_three, the ratings lie around 1300.</summary>
    private static async Task FillAsync(ArenaServer arena, string kind, string fights)
    {
        await RunAsync(arena,
            $"""
            CREATE TEMP TABLE new_ones AS SELECT gen_random_uuid() AS id, i FROM generate_series(1, {Players}) i;
            INSERT INTO players (id) SELECT id FROM new_ones;
            INSERT INTO arena_defenses (player_id, copy, power, team, saved_at) SELECT id, 1, 10000 + i % 30000, (SELECT team FROM arena_defenses LIMIT 1), now() FROM new_ones;
            INSERT INTO arena_players (player_id, season, class, wins, rank, badges, rating, ranks_paid, season_fights, season_wins, tries, tries_at, tries_ms, tries_cap, defense, defense_copy, power, offers_at, met, seen_at)
            SELECT id, p.season, {kind}, 0, 0, 0, 1200 + i % 200, 0, {fights}, {fights}, 4, p.tries_at, p.tries_ms, p.tries_cap, '[]', 1, 10000 + i % 30000, p.offers_at, '[]', p.seen_at
            FROM new_ones, (SELECT * FROM arena_players LIMIT 1) p;
            ANALYZE arena_players; ANALYZE arena_defenses; ANALYZE players;
            """);
    }
}
