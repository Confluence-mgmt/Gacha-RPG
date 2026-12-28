using System.Text.RegularExpressions;
using Game.Server.Admin;
using Game.Server.Tests.Battles;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Admin;

public sealed partial class AdminTests
{
    /// <summary>
    /// Worked out by hand. Day 3 is three days ago, and so on. Anna and Ben are new on day 3, Cleo on day 2, Dora on day 40.
    /// Day 3: Anna, Ben. Day 2: Anna, Cleo. Day 1: Anna, Cleo, Dora. Today does not count yet.
    /// </summary>
    [Fact]
    public async Task Numbers()
    {
        var database = await postgres.NewDatabaseAsync();
        var today = await ScalarAsync<DateTime>(database, "SELECT date_trunc('day', now() AT TIME ZONE 'UTC')"); // and never asked again: midnight may pass here
        await using var one = await AdminServer.StartAsync(database);
        await using var two = await AdminServer.StartAsync(database);
        using var browser = await one.LoggedInAsync();
        Assert.Contains("There is nothing yet", (await browser.GetAsync("/Numbers")).Text);

        var (anna, ben, cleo, dora) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        // The last moment of a day is in it, its midnight is in the next one.
        await RunAsync($"INSERT INTO players (id, created_at) VALUES ('{anna}', {At(3, "00:00")}), ('{ben}', {At(3, "23:59:59.999999")}), ('{cleo}', {At(2, "00:00")}), ('{dora}', {At(31, "12:00")})");
        await PlayedAsync(3, "00:00", anna, "Account.Login");
        await PlayedAsync(3, "10:00", anna, "Summon.Pull");
        await PlayedAsync(3, "23:59:59.999999", ben, "Account.Login");
        await PlayedAsync(2, "00:00", anna, "Daily.Open");
        await PlayedAsync(2, "09:00", cleo, "Account.Login");
        await PlayedAsync(2, "05:00", ben, "Job:Arena.SeasonReward"); // the server did that, not Ben
        await PlayedAsync(1, "11:00", anna, "Daily.Open");
        await PlayedAsync(1, "12:00", cleo, "Daily.Open");
        await PlayedAsync(1, "13:00", dora, "Daily.Open");
        await PlayedAsync(0, "00:00", ben, "Daily.Open");
        await RunAsync($"INSERT INTO config_contents (content_hash, content) VALUES (sha256('x'::bytea), 'x')");
        await FoughtAsync(3, anna, "st_one", "won", "ua", "ub");
        await FoughtAsync(3, anna, "st_one", "lost", "ua");
        await FoughtAsync(3, ben, "st_one", "won", "ua", "uc");
        await FoughtAsync(3, ben, "st_two", "given_up", "uc");
        await FoughtAsync(3, ben, "st_two", "differs", "uc");
        await FoughtAsync(2, cleo, "st_two", "too_late", "ub");
        await PulledAsync(3, anna, 1, "lim_a", 10);
        await PulledAsync(3, anna, 11, "std_a", 1);
        await PulledAsync(1, dora, 1, "std_a", 2);
        await PulledAsync(3, dora, 3, "std_a", 1); // begun just before midnight: she did not play on day 3, so she is no part of those who did
        await RunAsync($"INSERT INTO progress (player_id, step, draws, rolls, drawn, drawn_with, kept, leveled_up, equipped) VALUES ('{ben}', 'StoryScene', 0, 0, '[]', 0, false, false, false)");

        await Task.WhenAll(Enumerable.Range(0, 6).Select(i => CountAsync(i % 2 == 0 ? one : two)));
        await CountAsync(one); // whoever came while another one counted had left it to that one
        const string None = NumbersText;
        const string NoMoney = "0 | 0 | 0 | 0 | 0 | 0"; // purchases, sales, paid back, waiting, owed, tests: PurchaseNumbersTests
        Assert.Equal(
            [
                // new, played, finished the first session, back after 1, 7 and 30 days, won, left, unclear, pulls, pulled, and the money
                $"1: 0 | 3 | 0 of 0 | {None} | {None} | {None} | 0 of 0 | 0 of 0 | 0 of 0 | 2 | 1 of 3 (33.3%) | {NoMoney}",
                $"2: 1 | 2 | 0 of 1 (0%) | 1 of 1 (100%) | {None} | {None} | 0 of 0 | 1 of 1 (100%) | 0 of 1 (0%) | 0 | 0 of 2 (0%) | {NoMoney}",
                $"3: 2 | 2 | 0 of 2 (0%) | 1 of 2 (50%) | {None} | {None} | 2 of 3 (66.7%) | 1 of 5 (20%) | 1 of 5 (20%) | 12 | 1 of 2 (50%) | {NoMoney}",
                "4: 0 | 0 | 0 of 0 | 0 of 0", "5: 0 | 0 | 0 of 0 | 0 of 0", "6: 0 | 0 | 0 of 0 | 0 of 0",
            ], (await RowsAsync()).Where(row => row[0] is >= '1' and <= '6' && row[1] == ':').Select(row => row[0] is '4' or '5' or '6' ? string.Join(" | ", row.Split(" | ").Take(4)) : row));
        // Of Dora, who was new 31 days ago, and came back exactly 30 days later.
        Assert.Contains(await RowsAsync(), row => row == $"31: {None} | {None} | {None} | {None} | {None} | 1 of 1 (100%) | {None} | {None} | {None} | {None} | {None} | {None} | {None} | {None} | {None} | {None} | {None}");

        Assert.DoesNotContain(await RowsAsync(), row => row.StartsWith("32:", StringComparison.Ordinal)); // there was no game yet

        var page = (await browser.GetAsync("/Numbers")).Text;
        // The parts of a number, on its newest day.
        Assert.Contains("<tr><td>std_a</td><td>2 of 2 (100%)</td></tr>", page);
        Assert.Equal(
            ["st_one 2 of 3", "st_two 0 of 0"],
            await PartsAsync("battles_won", 3));
        Assert.Equal(["st_one 0 of 3", "st_two 1 of 2"], await PartsAsync("battles_left", 3));
        Assert.Equal(["ua 3 of", "ub 1 of", "uc 3 of"], await PartsAsync("units_taken", 3));
        Assert.Equal(["lim_a 10 of", "std_a 2 of"], await PartsAsync("pulls", 3));

        Assert.Equal(["01 AgeQuestion 1 of 2", "02 OpeningFight 0 of 2", "03 StoryScene 1 of 2"], (await PartsAsync("first_session", 3))[..3]);

        // Each has its sentence, and what nobody writes down never looks like a zero.
        var numbers = BasicNumbers.With(one.Services.GetServices<DailyNumber>());
        Assert.All(numbers.Where(number => !number.OnlyParts), number => Assert.Contains(System.Net.WebUtility.HtmlEncode(number.Sentence), page));
        Assert.All(numbers, number => Assert.True(number.Sentence.Length > 30 && number.Sentence.EndsWith('.')));
        foreach (var missing in new[] { "Time until a room is full", "Rooms played to the end", "Lost connections", "Crashes" })
            Assert.Contains($"<strong>{missing}:</strong> not counted yet.", page);

        // Counted once: what comes later, or is counted again, changes nothing.
        var before = await AllAsync();
        await RunAsync($"INSERT INTO players (id, created_at) VALUES (gen_random_uuid(), {At(2, "03:00")})");
        await CountAsync(two);
        Assert.Equal(before, await AllAsync());

        // A day that no server counted is made up for, as long as its requests are kept. An older one is never guessed.
        await ExecuteAsync(database, $"DELETE FROM daily_numbers WHERE day <> {Day(3)}");
        await CountAsync(two);
        Assert.Contains($"2: 2 | 2 | 0 of 2 (0%) | 1 of 2 (50%)", (await RowsAsync()).Select(row => string.Join(" | ", row.Split(" | ").Take(4))));
        Assert.Equal(0L, await ScalarAsync<long>(database, $"SELECT count(*) FROM daily_numbers WHERE day < {Day(6)} AND number NOT LIKE 'return%'"));

        // Only sums: no id of anybody anywhere.
        Assert.DoesNotContain(anna.ToString(), await AllAsync());

        Task CountAsync(TestServer server) => server.Services.GetRequiredService<NumbersJob>().CountAsync(default, DateTime.SpecifyKind(today.AddHours(12), DateTimeKind.Utc));
        Task RunAsync(string sql) => ExecuteAsync(database, sql);
        Task<string> AllAsync() => ScalarAsync<string>(database, "SELECT string_agg(n::text, '; ' ORDER BY day, number, about) FROM daily_numbers n");
        Task PlayedAsync(int day, string time, Guid player, string call) => RunAsync($"INSERT INTO requests (player_id, request_id, call, fingerprint, answer, created_at) VALUES ('{player}', gen_random_uuid(), '{call}', sha256('x'::bytea), 'x', {At(day, time)})");
        Task FoughtAsync(int day, Guid player, string stage, string result, params string[] units) => RunAsync(
            $"""
            INSERT INTO battles (player_id, id, stage, config_hash, seed, seed_since, paid, team, start_hash, start_request, started_at, finish_by, ended_at, result, end_request, ticks, end_hash)
            VALUES ('{player}', gen_random_uuid(), '{stage}', sha256('x'::bytea), 1, now(), 1, '[{string.Join(", ", units.Select(unit => $"{{\"Unit\": \"{unit}\"}}"))}]', 1, gen_random_uuid(),
                {At(day, "20:00")}, {At(day, "21:00")}, {At(day, "20:10")}, '{result}', gen_random_uuid(), 1, 1)
            """);
        Task PulledAsync(int day, Guid player, int first, string banner, int count) => RunAsync(
            $"""
            INSERT INTO pulls (player_id, id, request_id, place, banner, banner_version, kind, carry_group, since_best, featured_sure, pulls_before, result, tier, featured, created_at)
            SELECT '{player}', {first} + i, gen_random_uuid(), 1, '{banner}', 'v', 0, 'g', 0, false, {first} + i, 'ua', 1, false, {At(day, "10:00")} FROM generate_series(0, {count - 1}) i
            """);
        async Task<string[]> PartsAsync(string number, int day) => await ScalarAsync<string[]>(database,
            $"SELECT array_agg(rtrim(about || ' ' || value || ' of ' || coalesce(of_all::text, '')) ORDER BY about) FROM daily_numbers WHERE number = @number AND about <> '' AND day = {Day(day)}", ("number", number));
        async Task<string[]> RowsAsync()
        {
            var table = (await browser.GetAsync("/Numbers")).Text.Split("</table>")[0];
            return [.. DayRow().Matches(table).Select(row => $"{(today - DateTime.Parse(row.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture)).Days}: {string.Join(" | ", Cell().Matches(row.Groups[2].Value).Select(cell => cell.Groups[1].Value))}")];
        }
        string Day(int ago) => $"DATE '{today.AddDays(-ago):yyyy-MM-dd}'";
        string At(int ago, string time) => $"(({Day(ago)} + time '{time}') AT TIME ZONE 'UTC')";
    }

    /// <summary>It counts and saves over the one connection with which it keeps other servers away.</summary>
    [Fact]
    public async Task NumbersNeedOneConnection()
    {
        var database = await postgres.NewDatabaseAsync();
        await using var server = await AdminServer.StartAsync(database + ";Maximum Pool Size=4;Timeout=10");
        await ExecuteAsync(database, "INSERT INTO players (id, created_at) VALUES (gen_random_uuid(), now() - interval '2 days')");
        var pool = server.Services.GetRequiredService<NpgsqlDataSource>();
        await using (await pool.OpenConnectionAsync())
        await using (await pool.OpenConnectionAsync())
        await using (await pool.OpenConnectionAsync())
            await server.Services.GetRequiredService<NumbersJob>().CountAsync(default);
        Assert.True(await ScalarAsync<long>(database, "SELECT count(*) FROM daily_numbers") > 0);
    }

    /// <summary>What was begun before midnight is saved a few minutes after it.</summary>
    [Fact]
    public async Task NumbersWaitFiveMinutesAfterMidnight()
    {
        var database = await postgres.NewDatabaseAsync();
        await using var server = await AdminServer.StartAsync(database);
        var midnight = new DateTime(2026, 11, 5, 0, 0, 0, DateTimeKind.Utc);
        await ExecuteAsync(database, "INSERT INTO players (id, created_at) VALUES (gen_random_uuid(), '2026-11-04 23:00Z')");
        await CountAsync(midnight.AddMinutes(5).AddTicks(-10));
        Assert.Equal(0L, await RowsAsync());
        await CountAsync(midnight.AddMinutes(5));
        Assert.True(await RowsAsync() > 0);
        Assert.Equal(new DateOnly(2026, 11, 4), await ScalarAsync<DateOnly>(database, "SELECT max(day) FROM daily_numbers"));

        Task CountAsync(DateTime at) => server.Services.GetRequiredService<NumbersJob>().CountAsync(default, at);
        Task<long> RowsAsync() => ScalarAsync<long>(database, "SELECT count(*) FROM daily_numbers");
    }

    /// <summary>One number that breaks holds up no other and no other day. When it works again, only that one is counted.</summary>
    [Fact]
    public async Task NumbersThatBreakHoldUpNoOther()
    {
        var database = await postgres.NewDatabaseAsync();
        await using var server = await AdminServer.StartAsync(database);
        var noon = new DateTime(2026, 11, 5, 12, 0, 0, DateTimeKind.Utc);
        await ExecuteAsync(database, "INSERT INTO players (id, created_at) VALUES (gen_random_uuid(), '2026-11-02 23:00Z'); ALTER TABLE battles RENAME COLUMN result TO result_x");
        var told = await Assert.ThrowsAsync<InvalidOperationException>(CountAsync);
        Assert.Contains("battles_left, battles_unclear, battles_won", told.Message);
        Assert.Equal(3L, await DaysAsync("pulls"));
        Assert.Equal(3L, await DaysAsync("units_taken"));
        Assert.Equal(0L, await DaysAsync("battles_won"));
        var before = await ScalarAsync<string>(database, "SELECT string_agg(ctid::text || xmin::text, ' ' ORDER BY day, number, about) FROM daily_numbers");
        await ExecuteAsync(database, "ALTER TABLE battles RENAME COLUMN result_x TO result");
        await CountAsync();
        Assert.Equal(3L, await DaysAsync("battles_won"));
        Assert.Equal(before, await ScalarAsync<string>(database, "SELECT string_agg(ctid::text || xmin::text, ' ' ORDER BY day, number, about) FROM daily_numbers WHERE number NOT IN ('battles_won', 'battles_left', 'battles_unclear')"));

        Task CountAsync() => server.Services.GetRequiredService<NumbersJob>().CountAsync(default, noon);
        Task<long> DaysAsync(string number) => ScalarAsync<long>(database, "SELECT count(*) FROM daily_numbers WHERE about = '' AND number = @number", ("number", number));
    }

    /// <summary>The words that the game itself writes into its tables are those that the questions look for.</summary>
    [Fact]
    public async Task NumbersOfARealBattle()
    {
        var database = await postgres.NewDatabaseAsync();
        await using var server = await TestServer.StartAsync(database, BattleSamples.Content);
        using var fighter = await server.NewFighterAsync();
        await fighter.GiveUpAsync((await fighter.StartAsync()).Token);
        // Seen from the noon of the next day.
        await server.Services.GetRequiredService<NumbersJob>().CountAsync(default, (await ScalarAsync<DateTime>(database, "SELECT max(ended_at) FROM battles")).Date.AddHours(36));
        var got = await ScalarAsync<string>(database, "SELECT string_agg(number || '/' || about || '=' || value || ':' || coalesce(of_all::text, '-'), ' ' ORDER BY number, about) FROM daily_numbers");
        Assert.Contains("battles_left/=1:1", got, StringComparison.Ordinal);
        Assert.Matches("units_taken/=[1-9]", got);
    }

    private const string NumbersText = "not counted yet";

    [GeneratedRegex(@"<tr><td>(\d{4}-\d\d-\d\d)</td>(.*?)</tr>", RegexOptions.Singleline)]
    private static partial Regex DayRow();

    [GeneratedRegex("<td>(.*?)</td>", RegexOptions.Singleline)]
    private static partial Regex Cell();
}
