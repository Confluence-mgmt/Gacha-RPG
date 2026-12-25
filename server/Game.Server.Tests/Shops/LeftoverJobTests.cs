using System.Diagnostics;
using Game.Contracts;
using Game.Server.Data;
using Game.Server.Shops;
using Game.Server.Tests.Box;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;
using static Game.Server.Tests.PostgresFixture;
using static Game.Server.Tests.Shops.ShopContents;
using static Game.Server.Tests.Shops.ShopSamples;

namespace Game.Server.Tests.Shops;

/// <summary>
/// Left-over currency becomes gold, by itself and by mail (ruling R45). The job only works for days near the server's clock, so
/// every test has a database of its own.
/// </summary>
[Collection(ServerTests.Name)]
public sealed class LeftoverJobTests(PostgresFixture postgres)
{
    private static readonly DateTimeOffset KaedaCloses = At(LastOfKaeda), SnowCloses = At("2027-01-26T15:30Z");

    [Fact]
    public async Task ItTurnsWhatIsLeftOnceAndSaysSo()
    {
        var database = await postgres.NewDatabaseAsync();
        await using var server = await StartAsync(database, KaedaCloses.AddTicks(-1));
        await using var second = await StartAsync(database, KaedaCloses.AddTicks(-1));
        using var player = await server.PlayerAsync(("kaeda_token", 21), ("snowflake", 34), ("medal", 6), ("gold", 5), ("ice", 8));
        using var friend = await server.PlayerAsync(("kaeda_token", 1));
        using var stranger = await server.PlayerAsync(("medal", 9));
        var before = await EverythingAsync(server, stranger.Id);
        Assert.Equal(0, await Job(server).RunOnceAsync(default)); // the last tick of the shop
        await player.BuyAsync("kaeda_shop", "k_soul");

        // From then on nobody buys with it, and it is turned: by two servers at once, eight times.
        foreach (var each in new[] { server, second }) each.Clock().Now = KaedaCloses;
        var given = await Task.WhenAll(Enumerable.Range(0, 8).Select(i => Job(i % 2 == 0 ? server : second).RunOnceAsync(default)));
        Assert.Equal(2, given.Sum());
        Assert.Equal("gold 5, ice 8, medal 6, snowflake 34, soul 9", await player.HasAsync());

        var mail = Assert.Single(await player.Phone.MailAsync());
        Assert.Equal(("Shops.Leftovers", "gold", 153L), (mail.Reason, mail.Things.Single().Id, mail.Things.Single().Count)); // 9 x 17
        Assert.Equal(17, Assert.Single(await friend.Phone.MailAsync()).Things.Single().Count);
        var told = Assert.Single((await player.Shops.GetLeftovers()).Leftovers);
        Assert.Equal(("kaeda_farm", "kaeda_token 9", "gold 153", mail.Id, KaedaCloses.ToUnixTimeMilliseconds()),
            (told.Event, Show([told.Took]), Show([told.Gave]), told.MailId, told.AtMs));
        Assert.Equal("Shops.Leftovers", await ScalarAsync<string>(database,
            "SELECT reason FROM wallet_ledger WHERE player_id = @me AND item = 'kaeda_token' AND change = -9", ("me", player.Id)));
        await player.Phone.ClaimAsync(mail.Id);
        Assert.Equal("gold 158, ice 8, medal 6, snowflake 34, soul 9", await player.HasAsync());

        // The next event the same way, the newest first. Nothing more of the first.
        server.Clock().Now = SnowCloses;
        Assert.Equal(1, await Job(server).RunOnceAsync(default));
        Assert.Equal(["snow gold 782", "kaeda_farm gold 153"], (await player.Shops.GetLeftovers()).Leftovers.Select(left => $"{left.Event} {Show([left.Gave])}")); // 34 x 23
        Assert.Equal((before, 0), (await EverythingAsync(server, stranger.Id), (await stranger.Shops.GetLeftovers()).Leftovers.Length));
    }

    /// <summary>Both shops are closed: each event has a change, a mail and a line of its own.</summary>
    [Fact]
    public async Task TwoEventsInOneRun()
    {
        await using var server = await StartAsync(await postgres.NewDatabaseAsync(), SnowCloses);
        using var player = await server.PlayerAsync(("kaeda_token", 2), ("snowflake", 3));
        Assert.Equal(2, await Job(server).RunOnceAsync(default));
        Assert.Equal(["gold 34", "gold 69"], (await player.Phone.MailAsync()).SelectMany(m => m.Things).Select(thing => $"{thing.Id} {thing.Count}").Order());
        Assert.Equal("", await player.HasAsync());
    }

    /// <summary>A fight that began in time and ended after the shop closed. The job name and day are used up, so it is the next day.</summary>
    [Fact]
    public async Task CurrencyThatComesLateIsTurnedToo()
    {
        await using var server = await StartAsync(await postgres.NewDatabaseAsync(), At("2027-01-19T04:00Z").AddTicks(-1));
        using var player = await server.PlayerAsync(("kaeda_token", 5));
        var fight = Guid.NewGuid();
        await player.BeginAsync(fight, "kx_boss");
        server.Clock().Now = KaedaCloses;
        Assert.Equal(1, await Job(server).RunOnceAsync(default));
        await player.WinAsync(fight);
        await Job(server).RunOnceAsync(default);
        Assert.Contains("kaeda_token 11", await player.HasAsync());
        server.Clock().Now = At("2027-01-26T00:00Z").AddTicks(-1); // the days of a job are those of UTC
        await Job(server).RunOnceAsync(default);
        Assert.Contains("kaeda_token 11", await player.HasAsync());
        server.Clock().Now = At("2027-01-26T00:00Z");
        Assert.Equal(1, await Job(server).RunOnceAsync(default));
        Assert.Equal("snowflake 30", await player.HasAsync());
        Assert.Equal(["gold 187", "gold 85"], (await player.Shops.GetLeftovers()).Leftovers.Select(left => Show([left.Gave]))); // 11 and 5 x 17
    }

    [Fact]
    public async Task OnePlayersErrorDoesNotStopTheOthers()
    {
        var log = new LogCatcher();
        var database = await postgres.NewDatabaseAsync();
        await using var server = await StartAsync(database, KaedaCloses, log: log);
        var players = new List<ShopPlayer>();
        for (var i = 0; i < 5; i++) players.Add(await server.PlayerAsync(("kaeda_token", 10 + i)));
        // One in the middle: somebody used the request id of the job before it. Another one cannot be written.
        var ordered = players.OrderBy(player => player.Id.ToString(), StringComparer.Ordinal).ToArray();
        await server.Services.GetRequiredService<ChangeHandler>().RunForJobAsync("Shops.Leftovers.kaeda_farm", new DateOnly(2027, 1, 25), ordered[1].Id, (_, _) => Task.FromResult(false), default);
        await ExecuteAsync(database, "INSERT INTO event_leftovers VALUES (@me, 'kaeda_farm', '2027-01-25', gen_random_uuid(), 'x', 1, 'y', 1, 1, now())", ("me", ordered[2].Id));
        var before = await EverythingAsync(server, ordered[2].Id);

        Assert.Equal(3, await Job(server).RunOnceAsync(default));
        foreach (var good in new[] { ordered[0], ordered[3], ordered[4] }) Assert.Equal("", await good.HasAsync());
        Assert.Equal(before, await EverythingAsync(server, ordered[2].Id)); // all or nothing
        Assert.Contains(log.Lines, line => line.Contains(ordered[2].Id.ToString(), StringComparison.Ordinal) && line.Contains("kaeda_farm", StringComparison.Ordinal));

        server.Clock().Now = KaedaCloses.AddDays(1);
        Assert.Equal(2, await Job(server).RunOnceAsync(default));
        foreach (var player in players)
        {
            Assert.Equal("", await player.HasAsync());
            player.Dispose();
        }
    }

    /// <summary>During a deploy the server with the old config still runs. The event has become longer, and gives more gold.</summary>
    [Fact]
    public async Task AnOldServerLeavesALongerEventAlone()
    {
        var database = await postgres.NewDatabaseAsync();
        await using var old = await StartAsync(database, KaedaCloses);
        using var player = await old.PlayerAsync(("kaeda_token", 10));
        var later = KaedaCloses.AddHours(5);
        await using (await StartAsync(database, KaedaCloses, With(KaedaPlan with { End = KaedaPlan.End.AddHours(5), LeftoverGold = 18 })))
        {
            Assert.Equal(0, await Job(old).RunOnceAsync(default));
            old.Clock().Now = later.AddTicks(-1);
            Assert.Equal(0, await Job(old).RunOnceAsync(default));
            Assert.Equal("kaeda_token 10", await player.HasAsync());
        }
        old.Clock().Now = later; // the same day: the looks before did not use it up
        Assert.Equal(1, await Job(old).RunOnceAsync(default));
        Assert.Equal(180, (await player.Phone.MailAsync()).Single().Things.Single().Count);
    }

    /// <summary>It saw currency, waited for the player, and then there was none. What comes later on that day is still turned.</summary>
    [Fact]
    public async Task ABalanceOfZeroDoesNotUseUpTheDay()
    {
        var database = await postgres.NewDatabaseAsync();
        await using var server = await StartAsync(database, KaedaCloses);
        using var player = await server.PlayerAsync(("kaeda_token", 10));
        await using var source = NpgsqlDataSource.Create(database);
        await using var connection = await source.OpenConnectionAsync();
        await using (var transaction = await connection.BeginTransactionAsync())
        {
            await RunAsync("SELECT 1 FROM players WHERE id = @me FOR UPDATE");
            var job = Job(server).RunOnceAsync(default);
            while (!job.IsCompleted && await ScalarAsync<long>(database, "SELECT count(*) FROM pg_locks WHERE NOT granted") == 0) await Task.Delay(20);
            Assert.False(job.IsCompleted, "it did not wait, so this test proves nothing");
            await RunAsync("UPDATE wallet SET amount = 0 WHERE player_id = @me AND item = 'kaeda_token'");
            await transaction.CommitAsync();
            Assert.Equal(0, await job);

            async Task RunAsync(string sql)
            {
                await using var command = new NpgsqlCommand(sql, connection, transaction) { Parameters = { new("me", player.Id) } };
                await command.ExecuteNonQueryAsync();
            }
        }
        await player.GiveAsync(("kaeda_token", 3));
        Assert.Equal(1, await Job(server).RunOnceAsync(default));
        Assert.Equal("", await player.HasAsync());
    }

    /// <summary>It looks at 1,000 players at a time. These come after them.</summary>
    [Fact]
    public async Task ItGoesOnAfterTheFirstThousandPlayers()
    {
        var database = await postgres.NewDatabaseAsync();
        await using var server = await StartAsync(database, KaedaCloses);
        using var one = await server.PlayerAsync(("kaeda_token", 1));
        using var two = await server.PlayerAsync(("kaeda_token", 1));
        await ExecuteAsync(database, "INSERT INTO players (id) SELECT ('00000000-0000-0000-0000-' || lpad(n::text, 12, '0'))::uuid FROM generate_series(1, 2000) n");
        await ExecuteAsync(database, "INSERT INTO logins (player_id, secret_hash) SELECT id, sha256(uuid_send(id)) FROM players WHERE id::text LIKE '00000000-%'");
        Assert.Equal(2, await Job(server).RunOnceAsync(default));
        Assert.Equal(("", ""), (await one.HasAsync(), await two.HasAsync()));
    }

    /// <summary>The wallet of a deleted account stays, and nothing can be changed in it. That is no failure, every day anew.</summary>
    [Fact]
    public async Task ADeletedAccountIsLeftAlone()
    {
        var log = new LogCatcher();
        var database = await postgres.NewDatabaseAsync();
        await using var server = await TestServer.StartAsync(database, log, Setting, ShopKnobs.Start(Normal), Daily.DailyServer.AnyTime);
        server.Clock().Now = KaedaCloses;
        using var gone = await server.PlayerAsync(("kaeda_token", 5));
        using var player = await server.PlayerAsync(("kaeda_token", 1));
        await ExecuteAsync(database,
            """
            INSERT INTO privacy_deletions (player_id, ends_at, latest_at, is_final, gone_at, gone_in) VALUES (@me, now(), now(), true, now(), pg_current_xact_id());
            DELETE FROM logins WHERE player_id = @me
            """, ("me", gone.Id));
        Assert.Equal(1, await Job(server).RunOnceAsync(default));
        Assert.DoesNotContain(log.Lines, line => line.Contains("was not turned", StringComparison.Ordinal));
        Assert.Equal(5L, await ScalarAsync<long>(database, "SELECT amount FROM wallet WHERE player_id = @me", ("me", gone.Id)));
    }

    /// <summary>Here every second. Something is broken at first: that is logged, the server goes on, and the next look works.</summary>
    [Fact]
    public async Task ItLooksAgainAlsoAfterAFailure()
    {
        var log = new LogCatcher();
        var database = await postgres.NewDatabaseAsync();
        await using var server = await TestServer.StartAsync(database, log, Setting, ShopKnobs.Start(Normal), ("Shops:LeftoverSeconds", "1"),
            Daily.DailyServer.AnyTime);
        using var player = await server.PlayerAsync(("kaeda_token", 2));
        await ExecuteAsync(database, "ALTER TABLE wallet RENAME COLUMN item TO item_gone");
        server.Clock().Now = KaedaCloses;
        await UntilAsync(() => Task.FromResult(log.Lines.Any(line => line.Contains("did not finish", StringComparison.Ordinal))));
        await ExecuteAsync(database, "ALTER TABLE wallet RENAME COLUMN item_gone TO item");
        await UntilAsync(async () => await player.HasAsync() == "");
        Assert.Equal(34, (await player.Phone.MailAsync()).Single().Things.Single().Count);

        static async Task UntilAsync(Func<Task<bool>> done)
        {
            var watch = Stopwatch.StartNew();
            while (!await done())
            {
                Assert.True(watch.Elapsed < TimeSpan.FromSeconds(60), "it did not come");
                await Task.Delay(50);
            }
        }
    }

    [Fact]
    public async Task ThePlayerSeesTheLastFifty()
    {
        await using var server = await StartAsync(await postgres.NewDatabaseAsync(), Noon);
        using var player = await server.PlayerAsync();
        await ExecuteAsync(server.Database,
            "INSERT INTO event_leftovers SELECT @me, 'e' || n, '2027-01-25', gen_random_uuid(), 'x', n, 'y', 1, n, '2027-01-25'::timestamptz + n * interval '1 minute' FROM generate_series(1, 53) n", ("me", player.Id));
        Assert.Equal(Enumerable.Range(4, 50).Reverse().Select(n => $"e{n}"), (await player.Shops.GetLeftovers()).Leftovers.Select(left => left.Event));
    }

    /// <summary>More than one line of a mail can count is turned on several days, and nothing is lost on the way.</summary>
    [Fact]
    public async Task MoreThanAMailCanCount()
    {
        await using var server = await StartAsync(await postgres.NewDatabaseAsync(), KaedaCloses);
        using var player = await server.PlayerAsync(("kaeda_token", 126_322_600));
        await Job(server).RunOnceAsync(default);
        Assert.Equal("kaeda_token 33", await player.HasAsync()); // 2147483647 / 17 = 126322567
        server.Clock().Now = KaedaCloses.AddDays(1);
        await Job(server).RunOnceAsync(default);
        Assert.Equal(["gold 2147483639", "gold 561"], (await player.Phone.MailAsync()).SelectMany(m => m.Things).Select(thing => $"{thing.Id} {thing.Count}").Order(StringComparer.Ordinal));
        Assert.Equal("", await player.HasAsync());
    }

    /// <summary>Nobody has to start it: it wakes when a shop closes. Here that is seconds after the start.</summary>
    [Fact]
    public async Task ItRunsByItself()
    {
        var closes = DateTimeOffset.UtcNow.AddSeconds(20);
        var content = With(KaedaPlan with { Start = closes.AddDays(-16), End = closes - Normal.EventRules.ShopStaysOpen }) with { };
        content = content with { Events = [content.Events[0]], Shops = [.. content.Shops.Where(shop => shop.Id is "arena" or "kaeda_shop")], Stages = [.. content.Stages.Where(stage => stage.Id is not ("kx_new" or "kx_none"))] };
        await using var server = await TestServer.StartAsync(await postgres.NewDatabaseAsync(), Setting, ShopKnobs.Start(content));
        using var player = await server.PlayerAsync(("kaeda_token", 4));
        var clock = Stopwatch.StartNew();
        while (await player.HasAsync() != "" && clock.Elapsed < TimeSpan.FromSeconds(60)) await Task.Delay(100);
        Assert.Equal(68, Assert.Single(await player.Phone.MailAsync()).Things.Single().Count);
        Assert.True((await player.Shops.GetLeftovers()).Leftovers.Single().AtMs >= closes.ToUnixTimeMilliseconds());
    }

    private static LeftoverJob Job(TestServer server) => server.Services.GetServices<IHostedService>().OfType<LeftoverJob>().Single();
}
