using Game.Contracts;
using Game.Server.Tests.Data;
using Game.Server.Data;
using Game.Server.Privacy;
using Game.Server.Social;
using Game.Server.Tests.Box;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Npgsql;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Social;

/// <summary>What nobody calls: the counting, the night and the mail.</summary>
[Collection(ServerTests.Name)]
public sealed class GuildJobTests(FriendServer server, PostgresFixture postgres) : IClassFixture<FriendServer>
{
    /// <summary>All three loops do their work without being told, and nobody's reward waits for the night.</summary>
    [Fact]
    public async Task TheLoopsRunByThemselves()
    {
        var own = new FriendServer(postgres) { SecondLooksEvery = 1 };
        await own.InitializeAsync();
        try
        {
            var (slow, busy) = (await own.GuildAsync(3), await own.GuildAsync(2));
            await own.LongAgoAsync(TimeSpan.FromDays(9), slow);
            var id = (await slow[1].HomeAsync()).Info.Id;
            await own.LastLoginAsync(slow[0], TimeSpan.FromDays(4));
            await own.LastLoginAsync(slow[1], TimeSpan.FromDays(1));
            // The night begins and hangs at the first guild.
            await using var other = new NpgsqlConnection(own.Database + ";Pooling=false");
            await other.OpenAsync();
            await using (var hold = new NpgsqlCommand($"BEGIN; SELECT FROM guilds WHERE id = '{id}' FOR NO KEY UPDATE", other)) await hold.ExecuteNonQueryAsync();
            own.Second.Services.GetRequiredService<Daily.DailyKnobs>().Now = GuildKeeper.NextNight(DateTimeOffset.UtcNow, new GuildSettings().LeaderHourUtc).AddMinutes(1);
            await UntilAsync(async () => await ScalarAsync<long>(own.Database, "SELECT count(*) FROM pg_locks l JOIN pg_stat_activity a USING (pid) WHERE NOT granted AND a.datname = current_database()") > 0);
            await busy[1].RaidAsync();
            await busy[1].RaidAsync();
            await UntilAsync(async () => (await busy[1].Phone.MailAsync()).Length == 1);
            Assert.Equal(GuildPlace.Leader, (await slow[2].HomeAsync()).Members.Single(member => member.Tag == slow[0].Tag).Role);
            await using (var end = new NpgsqlCommand("COMMIT", other)) await end.ExecuteNonQueryAsync();
            await UntilAsync(async () => (await slow[2].HomeAsync()).MyRole == GuildPlace.Leader);
        }
        finally
        {
            await own.DisposeAsync();
        }

        // Long enough for a slow machine, and never waited for when it works.
        static async Task UntilAsync(Func<Task<bool>> done)
        {
            for (var tries = 0; !await done(); tries++)
            {
                Assert.True(tries < 250, "it did not happen by itself");
                await Task.Delay(100);
            }
        }
    }

    [Theory]
    [InlineData("2026-12-25T04:59:59Z", 5, "2026-12-25T05:00:00Z")]
    [InlineData("2026-12-25T05:00:00Z", 5, "2026-12-26T05:00:00Z")]
    [InlineData("2026-12-31T23:00:00Z", 5, "2027-01-01T05:00:00Z")]
    [InlineData("2026-12-31T00:00:00Z", 0, "2027-01-01T00:00:00Z")]
    [InlineData("2026-12-25T01:30:00+03:00", 23, "2026-12-24T23:00:00Z")] // it is 22:30 the day before
    public void WhenTheNightIs(string now, int hour, string night) =>
        Assert.Equal(Time(night), GuildKeeper.NextNight(Time(now), hour));

    /// <summary>A guild that cannot be looked after stops no other, and is not tried again at every look.</summary>
    [Fact]
    public async Task OneBrokenGuildStopsNoOther()
    {
        var log = new LogCatcher();
        using var logs = LoggerFactory.Create(builder => builder.AddProvider(log));
        var keeper = Keeper(logs);
        var guilds = new[] { await server.GuildAsync(2), await server.GuildAsync(2) };
        foreach (var guild in guilds) await guild[1].WinAsync();
        // The one that comes first when wins are counted: by the id of the guild.
        var first = await ScalarAsync<Guid>(server.Database, "SELECT player_id FROM guild_members WHERE player_id = ANY(@all) ORDER BY guild_id LIMIT 1", ("all", guilds.Select(guild => guild[0].Id).ToArray()));
        var (bad, good) = guilds[0][0].Id == first ? (guilds[0], guilds[1]) : (guilds[1], guilds[0]);
        await RoleAsync(bad, 0);
        for (var i = 0; i < 3; i++) await keeper.RunOnceAsync(false, default);
        Assert.Equal((0, 1), (await CountedAsync(bad), await CountedAsync(good)));
        Assert.Single(log.Lines, line => line.StartsWith("Error Guild ", StringComparison.Ordinal));
        await RoleAsync(bad, 2);

        // The night goes by the players, and the first guild has the older ones.
        foreach (var guild in guilds) guild[1].Is(AgeBand.Child);
        await RoleAsync(guilds[0], 0);
        await keeper.RunOnceAsync(true, default);
        Assert.Equal((true, false), (await IsInAsync(guilds[0][1]), await IsInAsync(guilds[1][1])));
        await RoleAsync(guilds[0], 2);
        await keeper.RunOnceAsync(true, default);
        Assert.False(await IsInAsync(guilds[0][1]));
        Assert.Equal(0, await server.WrongGuildsAsync());

        Task RoleAsync(FriendPlayer[] guild, int role) => ExecuteAsync(server.Database, "UPDATE guild_members SET role = @role WHERE player_id = @me", ("me", guild[0].Id), ("role", (short)role));

        async Task<long> CountedAsync(FriendPlayer[] guild) => await ScalarAsync<long>(server.Database, "SELECT count(*) FROM guild_wins WHERE player_id = @me AND counted_at IS NOT NULL", ("me", guild[1].Id));

        async Task<bool> IsInAsync(FriendPlayer player) => await ScalarAsync<bool>(server.Database, "SELECT guild_id IS NOT NULL FROM guild_members WHERE player_id = @me", ("me", player.Id));
    }

    /// <summary>The night asks for no lock of a guild in which there is nothing to do, also not when nobody at all is left who plays.</summary>
    [Fact]
    public async Task TheNightLeavesAllOthersAlone()
    {
        var (fine, dead) = (await server.GuildAsync(2), await server.GuildAsync(2));
        await server.LongAgoAsync(TimeSpan.FromDays(9), [.. fine, .. dead]);
        foreach (var player in dead) await server.LastLoginAsync(player, TimeSpan.FromDays(5));
        await using var other = new NpgsqlConnection(server.Database + ";Pooling=false");
        await other.OpenAsync();
        await using var hold = new NpgsqlCommand("BEGIN; SELECT FROM guilds WHERE id IN (SELECT guild_id FROM guild_members WHERE player_id = ANY(@all)) FOR NO KEY UPDATE", other);
        hold.Parameters.AddWithValue("all", fine.Concat(dead).Select(player => player.Id).ToArray());
        await hold.ExecuteNonQueryAsync();
        var log = new LogCatcher();
        using var logs = LoggerFactory.Create(builder => builder.AddProvider(log));
        await Keeper(logs).RunOnceAsync(true, default);
        // A wait for one of these locks ends with an error after some seconds, and the others go on.
        Assert.StartsWith("Information Looked after the guilds", Assert.Single(log.Lines), StringComparison.Ordinal);
    }

    /// <summary>Old raids of somebody who only fights along. Never one that still waits to be counted, and none of now.</summary>
    [Fact]
    public async Task TheNightTakesAwayOldRaids()
    {
        var all = await server.GuildAsync(2);
        var (ann, bob) = (all[0], all[1]);
        var (_, counted) = (await ann.BeginRaidAsync(bob), await ann.BeginRaidAsync(bob));
        await bob.WonAsync(counted);
        await server.Server.Keeper().RunOnceAsync(false, default);
        var waits = await ann.BeginRaidAsync(bob);
        await bob.WonAsync(waits);
        await ExecuteAsync(server.Database, "UPDATE guild_wins SET begun_at = begun_at - interval '60 days' WHERE player_id = @me", ("me", bob.Id));
        var now = await ann.BeginRaidAsync(bob);
        await server.Second.Keeper().RunOnceAsync(true, default);
        Assert.Equal([waits, now], await ScalarAsync<Guid[]>(server.Database, "SELECT array_agg(fight_id ORDER BY begun_at) FROM guild_wins WHERE player_id = @me", ("me", bob.Id)));
    }

    /// <summary>
    /// The two loops of the job at the same moment: each has its connection, and neither counts as held by the other. When a server
    /// test moved the clock into the night, the watch took them for one now and then.
    /// </summary>
    [Fact]
    public async Task WinsAreCountedWhileTheNightHoldsAConnection()
    {
        await server.Server.Keeper().RunOnceAsync(false, default); // a win that another test left would wait for the lock too
        await using var other = new NpgsqlConnection(server.Database + ";Pooling=false");
        await other.OpenAsync();
        await using var hold = new NpgsqlCommand("BEGIN; LOCK TABLE guild_wins IN SHARE MODE", other); // may be read, not tidied
        await hold.ExecuteNonQueryAsync();
        using var logs = LoggerFactory.Create(_ => { });
        var keeper = Keeper(logs);
        OneConnection.BeginWork(); // as the host does for a job
        var night = keeper.RunOnceAsync(true, default);
        await Waits.UntilAsync(async () => await ScalarAsync<bool>(server.Database, "SELECT EXISTS (SELECT FROM pg_locks l JOIN pg_database d ON d.oid = l.database WHERE NOT l.granted AND d.datname = current_database())"), "the night holds one and waits");
        await keeper.RunOnceAsync(false, default);
        Assert.False(night.IsCompleted);
        await using var end = new NpgsqlCommand("ROLLBACK", other);
        await end.ExecuteNonQueryAsync();
        await night;
    }

    /// <summary>The request id of the job is used up, whoever did it. One line a day and no trace, not one at every look.</summary>
    [Fact]
    public async Task AUsedRequestIdIsLoggedOnce()
    {
        var log = new LogCatcher();
        using var logs = LoggerFactory.Create(builder => builder.AddProvider(log));
        var services = server.Second.Services;
        var mail = new GuildMail(services.GetRequiredService<NpgsqlDataSource>(), services.GetRequiredService<IServiceScopeFactory>(), services.GetRequiredService<ChangeHandler>(),
            services.GetRequiredService<IOptions<GuildSettings>>(), services.GetRequiredService<TimeProvider>(), logs.CreateLogger<GuildMail>());
        // What other tests have left.
        await server.Server.Keeper().RunOnceAsync(false, default);
        await server.Server.Mail().RunOnceAsync(default);
        var ann = (await server.GuildAsync(1))[0];
        await ann.WinAsync(2);
        await server.Server.Keeper().RunOnceAsync(false, default);
        var (week, noon) = ((await server.NowAsync()).Week, new DateTimeOffset(DateTime.UtcNow.Date, TimeSpan.Zero).AddDays(1).AddHours(12));
        var knobs = services.GetRequiredService<Daily.DailyKnobs>();
        try
        {
            knobs.Now = noon;
            var id = await JobIds.TurnedAwayAsync($"Guild.Goal.{week:yyyy-MM-dd}.0", DateOnly.FromDateTime(noon.UtcDateTime), ann.Id, async id => await ann.Phone.Service<ITestBattleService>().End(new() { RequestId = id }));
            await JobIds.UseUpAsync(server.Database, ann.Id, id);
            for (var i = 0; i < 3; i++) Assert.Equal(0, await mail.RunOnceAsync(default));
            knobs.Now = noon.AddHours(11.9);
            Assert.Equal(0, await mail.RunOnceAsync(default));
            var line = Assert.Single(log.Lines);
            Assert.StartsWith("Warning Step 0 of the week", line, StringComparison.Ordinal);
            Assert.DoesNotContain("   at ", line, StringComparison.Ordinal);
            knobs.Now = noon.AddHours(12);
            Assert.Equal(1, await mail.RunOnceAsync(default));
        }
        finally
        {
            knobs.Now = null;
        }
        Assert.Single(await ann.Phone.MailAsync());
    }

    [Fact]
    public void EachTryWaitsLonger()
    {
        var clock = new FakeTimeProvider(Time("2026-12-25T20:00:00Z"));
        var retries = new Retries<int>(clock);
        Assert.False(retries.Waits(1));
        foreach (var minutes in new[] { 1, 2, 4, 8, 16, 32, 64, 128, 256, 512, 1024, 1440, 1440 })
        {
            Assert.Equal(clock.GetUtcNow().AddMinutes(minutes), retries.Failed(1));
            clock.Advance(TimeSpan.FromMinutes(minutes) - TimeSpan.FromSeconds(1));
            Assert.True(retries.Waits(1));
            Assert.False(retries.Waits(2));
            clock.Advance(TimeSpan.FromSeconds(1));
            Assert.False(retries.Waits(1));
        }
        retries.Worked(1);
        Assert.Equal(clock.GetUtcNow().AddMinutes(1), retries.Failed(1));
        clock.SetUtcNow(Time("2027-02-28T23:59:00Z"));
        Assert.Equal(Time("2027-03-01T00:00:00Z"), retries.FailedForToday(3));
    }

    /// <summary>Among many full guilds the few with places are found, all of them, and without looking at the full ones.</summary>
    [Fact]
    public async Task FullGuildsAreNotFoundAndCostNothing()
    {
        var database = await postgres.NewDatabaseAsync();
        await using (await TestServer.StartAsync(database)) { } // makes the tables
        // 3,000 full ones, one closed for asking, one ended, and five open ones with 1 to 5 members.
        await ExecuteAsync(database,
            """
            INSERT INTO guilds (name, about, open, edit_from, made_at, closed_at) SELECT n, '', n <> 3001, now(), now(), CASE n WHEN 3002 THEN now() END FROM generate_series(1, 3007) n;
            INSERT INTO players (id) SELECT gen_random_uuid() FROM generate_series(1, 18017);
            INSERT INTO guild_members (player_id, guild_id, entry_id, joined_at)
            SELECT p.id, g.id, gen_random_uuid(), now() FROM (SELECT id, row_number() OVER () AS n FROM players) p
            JOIN (SELECT id, sum(size) OVER (ORDER BY name::int) - size AS before, size FROM (SELECT id, name, CASE WHEN name::int <= 3000 THEN 6 WHEN name::int <= 3002 THEN 1 ELSE name::int - 3002 END AS size FROM guilds) s) g
                ON p.n > g.before AND p.n <= g.before + g.size;
            """);
        await ExecuteAsync(database, "VACUUM ANALYZE"); // PostgreSQL does it by itself at any moment, and then the search needs the index alone
        Assert.Equal(0, await ScalarAsync<long>(database, "SELECT count(*) FROM guilds g WHERE members <> (SELECT count(*) FROM guild_members WHERE guild_id = g.id)"));
        var free = await ScalarAsync<Guid[]>(database, "SELECT array_agg(id) FROM guilds WHERE name::int > 3002");
        var store = new GuildStore(GuildSamples.Odd, server.Server.Services.GetRequiredService<IOptions<Server.Hosting.ServerSettings>>());
        await using var connection = new NpgsqlConnection(database + ";Pooling=false");
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        var seen = new HashSet<Guid>();
        for (var i = 0; i < 60; i++)
        {
            var found = await store.FindAsync(sql => new(sql, connection), null, default);
            Assert.Equal((3, 3), (found.Length, found.Distinct().Count()));
            Assert.Empty(found.Except(free));
            seen.UnionWith(found);
        }
        Assert.Equal(5, seen.Count);
        // Rows, not seconds, and only those of this transaction. Entries of an index count also when the table itself is never read.
        await using var read = new NpgsqlCommand("SELECT sum(pg_stat_get_xact_tuples_returned(oid))::bigint FROM pg_class WHERE oid IN ('guilds'::regclass, 'guild_members'::regclass) OR oid IN (SELECT indexrelid FROM pg_index WHERE indrelid IN ('guilds'::regclass, 'guild_members'::regclass))", connection);
        Assert.InRange((long)(await read.ExecuteScalarAsync())!, 60 * 3, 60 * 20);
    }

    private GuildKeeper Keeper(ILoggerFactory logs)
    {
        var services = server.Second.Services;
        return new(services.GetRequiredService<NpgsqlDataSource>(), services.GetRequiredService<IServiceScopeFactory>(), services.GetRequiredService<IOptions<GuildSettings>>(),
            services.GetRequiredService<TimeProvider>(), logs.CreateLogger<GuildKeeper>());
    }

    private static DateTimeOffset Time(string text) => DateTimeOffset.Parse(text, System.Globalization.CultureInfo.InvariantCulture);
}
