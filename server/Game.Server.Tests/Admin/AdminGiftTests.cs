using System.Net;
using Game.Server.Admin;
using Game.Server.Box;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Admin;

/// <summary>Gifts on their way: many players, stopping, the order, the sum of a day, and what holds "once" when something else has gone.</summary>
[Collection(ServerTests.Name)]
public sealed class AdminGiftTests(PostgresFixture postgres)
{
    private const string Gold = "Goods:gold";

    /// <summary>More than two bites. A gift to one player that is ordered meanwhile does not wait for the end.</summary>
    [Fact]
    public async Task ALargeGiftReachesAllAndASmallOneGoesInBetween()
    {
        await using var server = await StartAsync();
        await server.ManyPlayersAsync(1100);
        await server.SlowGiftsAsync();
        using var browser = await server.LoggedInAsync();
        var one = await ScalarAsync<Guid>(server.Database, "SELECT max(id::text)::uuid FROM players");
        var (large, small) = (Guid.NewGuid(), Guid.NewGuid());
        await browser.GiftAsync(large, null, (Gold, "10"));
        await browser.ConfirmAsync(large);
        await GivenAsync(server, large, 3);
        await browser.GiftAsync(small, one.ToString(), ("Goods:crystals", "1"));
        await server.EndedAsync(large);
        await server.EndedAsync(small);

        Assert.Equal((1100L, 1L), (await MailsAsync(server, large), await MailsAsync(server, small)));
        Assert.Equal(1101L, await ScalarAsync<long>(server.Database, "SELECT count(*) FROM mail"));
        Assert.InRange(await ScalarAsync<long>(server.Database,
            "SELECT count(*) FROM admin_gift_players WHERE gift_id = @large AND number < (SELECT number FROM admin_gift_players WHERE gift_id = @small)", ("large", large), ("small", small)), 3, 1000);
    }

    /// <summary>Each of them is small. All together they are as good as one large one.</summary>
    [Fact]
    public async Task ManySmallGiftsToDifferentPlayersNeedASecondYesToo()
    {
        await using var server = await AdminServer.StartAsync(await postgres.NewDatabaseAsync(), ("Admin:GiftLimitGold", "100"), ("Admin:GiftLimitTimesForSingles", "3"));
        using var browser = await server.LoggedInAsync();
        // What everybody gets has its own limit and does not count here.
        var toAll = Guid.NewGuid();
        await server.NewPlayerAsync();
        await browser.GiftAsync(toAll, null, (Gold, "10"));
        await server.EndedAsync(toAll);
        var gifts = new List<Guid>();
        foreach (var gold in new[] { "90", "90", "90", "25", "6" })
        {
            gifts.Add(Guid.NewGuid());
            await browser.GiftAsync(gifts[^1], (await server.NewPlayerAsync()).Id.ToString(), (Gold, gold));
        }
        Assert.Equal("true true true true false", await ScalarAsync<string>(server.Database, "SELECT string_agg((ordered_at IS NOT NULL)::text, ' ' ORDER BY made_at) FROM admin_gifts WHERE player_id IS NOT NULL"));
        Assert.Contains("To single players, all together: 295 gold", (await browser.GetAsync($"/Gift?id={gifts[^1]}")).Text);
        await browser.ConfirmAsync(gifts[^1]);
        await server.EndedAsync(gifts[^1]);
    }

    /// <summary>Deleted after the job had looked who still wants it, and before it was their turn.</summary>
    [Fact]
    public async Task AnAccountThatIsDeletedOnTheWayGetsNothing()
    {
        await using var server = await StartAsync();
        var (stays, leaves) = (await server.NewPlayerAsync(), await server.NewPlayerAsync());
        // Nobody can be given anything yet, so the gift stays on its way.
        await ExecuteAsync(server.Database,
            """
            CREATE FUNCTION wait() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'not yet'; END $$;
            CREATE TRIGGER wait BEFORE INSERT ON admin_gift_players FOR EACH ROW EXECUTE FUNCTION wait()
            """);
        using var browser = await server.LoggedInAsync();
        var gift = Guid.NewGuid();
        await browser.GiftAsync(gift, null, (Gold, "1"));
        var order = (await server.Job().FindAsync(gift, default))!;
        Assert.Equal(GiftState.Running, order.State);
        Assert.Equal(2, (await server.Job().NextAsync(order, Guid.Empty, default)).Count(next => next.Wants));

        await ExecuteAsync(server.Database, "DELETE FROM logins WHERE player_id = @me", ("me", leaves.Id));
        await ExecuteAsync(server.Database, "DROP TRIGGER wait ON admin_gift_players");
        await GiveAsync(server, order, leaves.Id);
        await GiveAsync(server, order, stays.Id);
        Assert.Equal(stays.Id, await ScalarAsync<Guid>(server.Database, "SELECT string_agg(player_id::text, ',')::uuid FROM admin_gift_players"));
        Assert.Equal(stays.Id, await ScalarAsync<Guid>(server.Database, "SELECT string_agg(player_id::text, ',')::uuid FROM mail"));
    }

    [Fact]
    public async Task StopEndsAGiftOnItsWay()
    {
        await using var server = await StartAsync();
        await using var other = await AdminServer.StartAsync(server.Database); // both send
        await server.ManyPlayersAsync(700);
        await server.SlowGiftsAsync();
        using var browser = await server.LoggedInAsync();
        var gift = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.NotFound, (await StopAsync(browser, gift)).Status);
        await browser.GiftAsync(gift, null, (Gold, "100"));
        Assert.Equal(HttpStatusCode.Conflict, (await StopAsync(browser, gift)).Status); // not sent yet
        await browser.ConfirmAsync(gift);
        await GivenAsync(server, gift, 3);
        Assert.Matches("On its way: [0-9]+ of 700 have it", (await browser.GetAsync($"/Gift?id={gift}")).Text);

        var before = await server.LogEndAsync();
        Assert.Equal($"/Gift?id={gift}", (await StopAsync(browser, gift)).Location);
        var given = await ScalarAsync<long>(server.Database, "SELECT given FROM admin_gifts");
        Assert.InRange(given, 3, 699);
        Assert.Equal(HttpStatusCode.Conflict, (await StopAsync(browser, gift)).Status);
        await Task.WhenAll(server.Job().RunOnceAsync(default), other.Job().RunOnceAsync(default));
        await Task.Delay(500); // for whatever was still running
        Assert.Equal((given, given), (await MailsAsync(server, gift), await GivenAsync(server, gift)));
        Assert.Contains($"Stopped: {given} of 700 got it", (await browser.GetAsync($"/Gift?id={gift}")).Text);
        Assert.Equal(["gift.stop true", "gift.stop false not_running"], await server.LogAsync(before));

        // Also whoever had read the page of players before that gives nothing any more.
        var left = await ScalarAsync<Guid>(server.Database, "SELECT id FROM players WHERE NOT EXISTS (SELECT FROM admin_gift_players WHERE player_id = id) LIMIT 1");
        await GiveAsync(server, (await server.Job().FindAsync(gift, default))!, left);
        Assert.Equal((given, given), (await MailsAsync(server, gift), await GivenAsync(server, gift)));
    }

    /// <summary>Requests are forgotten after some days, or lost with a table. Who has a gift stands in a table that nobody can empty.</summary>
    [Fact]
    public async Task OnceAlsoWhenTheRequestsAreGone()
    {
        await using var server = await StartAsync();
        await server.ManyPlayersAsync(3);
        var (gift, players) = (Guid.NewGuid(), new List<Guid>());
        await OrderedAsync(server, gift, "gold", 7);
        var order = (await server.Job().FindAsync(gift, default))!;
        foreach (var (player, wants) in await server.Job().NextAsync(order, Guid.Empty, default))
        {
            if (wants) players.Add(player);
            await GiveAsync(server, order, player);
        }
        await ExecuteAsync(server.Database, "DELETE FROM requests");

        Assert.All(await server.Job().NextAsync(order, Guid.Empty, default), next => Assert.False(next.Wants));
        foreach (var player in players) await GiveAsync(server, order, player);
        Assert.Equal((3L, 3L), (await ScalarAsync<long>(server.Database, "SELECT count(*) FROM mail"), await GivenAsync(server, gift)));
    }

    [Fact]
    public async Task AGiftToAllLeavesOutWhoJustCame()
    {
        await using var server = await AdminServer.StartAsync(await postgres.NewDatabaseAsync(), ("Admin:SettleSeconds", "3600"));
        await server.ManyPlayersAsync(2);
        using var browser = await server.LoggedInAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await browser.GiftAsync(Guid.NewGuid(), null, (Gold, "1"))).Status); // there is nobody yet
        var old = await ScalarAsync<Guid>(server.Database, "UPDATE players SET created_at = now() - interval '2 hours' WHERE id = (SELECT id FROM players LIMIT 1) RETURNING id");
        var gift = Guid.NewGuid();
        await browser.GiftAsync(gift, null, (Gold, "1"));
        await server.EndedAsync(gift);
        Assert.Contains("Finished: 1 of 1 got it", (await browser.GetAsync($"/Gift?id={gift}")).Text);
        Assert.Equal(old, await ScalarAsync<Guid>(server.Database, "SELECT player_id FROM mail"));
    }

    /// <summary>A new config without the thing, or an older server beside a new one. It waits, and the others go on.</summary>
    [Fact]
    public async Task AGiftOfAThingTheConfigNoLongerKnowsWaits()
    {
        var log = new LogCatcher();
        await using var server = await AdminServer.StartAsync(await postgres.NewDatabaseAsync(), log);
        await server.ManyPlayersAsync(2);
        var (gone, good) = (Guid.NewGuid(), Guid.NewGuid());
        await OrderedAsync(server, gone, "a_thing_that_is_gone", 1);
        await OrderedAsync(server, good, "gold", 1);
        Assert.False(await server.Job().RunOnceAsync(default));
        await server.EndedAsync(good);
        Assert.Equal((0L, 2L), (await MailsAsync(server, gone), await MailsAsync(server, good)));
        Assert.Equal(0L, await GivenAsync(server, gone));
        Assert.Contains(log.Lines, line => line.Contains($"Gift {gone} has something in it", StringComparison.Ordinal));
        Assert.DoesNotContain(log.Lines, line => line.Contains($"Gift {gone} did not reach", StringComparison.Ordinal)); // not tried with a million players one by one
        Assert.True(await ScalarAsync<bool>(server.Database, "SELECT ended_at IS NULL FROM admin_gifts WHERE id = @gift", ("gift", gone)));
    }

    /// <summary>Many small ones are a large one.</summary>
    [Fact]
    public async Task TheSumOfADayCountsTowardsTheLimit()
    {
        await using var server = await StartAsync();
        await server.ManyPlayersAsync(2);
        var players = (await ScalarAsync<Guid[]>(server.Database, "SELECT array_agg(id) FROM players")).Select(id => id.ToString()).ToArray();
        using var browser = await server.LoggedInAsync();

        Assert.True(await GoesAtOnceAsync(players[0], (Gold, "6000")));
        Assert.True(await GoesAtOnceAsync(players[1], (Gold, "6000"))); // each player for himself
        Assert.True(await GoesAtOnceAsync(players[0], ("Goods:crystals", "5"))); // each sort of thing for itself
        var second = Guid.NewGuid();
        await browser.GiftAsync(second, players[0], (Gold, "4001"));
        Assert.False(await IsOrderedAsync(server, second));
        Assert.Contains("to this player: 5 crystals, 6,000 gold", (await browser.GetAsync($"/Gift?id={second}")).Text);
        Assert.Contains("To this player, with that: 5 crystals, 6,000 gold", (await browser.PostAsync("/NewGift", "/NewGift?handler=for", ("player", players[0]))).Text);
        Assert.True(await GoesAtOnceAsync(players[0], (Gold, "4000"))); // the one that waits does not count

        // To all: 2 players, so 1,500 are 3,000.
        for (var i = 0; i < 3; i++) Assert.True(await GoesAtOnceAsync(null, (Gold, "1500")));
        Assert.Contains("Given in the last 24 hours to all: 9,000 gold", (await browser.GetAsync("/NewGift")).Text);
        Assert.False(await GoesAtOnceAsync(null, (Gold, "501")));
        Assert.False(await GoesAtOnceAsync(players[1], (Gold, "1"))); // who got 6,000 and 4,500
        await ExecuteAsync(server.Database, "ALTER TABLE admin_gifts DISABLE TRIGGER written_once; UPDATE admin_gifts SET ordered_at = ordered_at - interval '25 hours', made_at = made_at - interval '25 hours'");
        Assert.True(await GoesAtOnceAsync(players[1], (Gold, "1")));

        // Ten forms at one moment do not pass it either: only one of them is still small.
        var many = Enumerable.Range(0, 10).Select(_ => Guid.NewGuid()).ToArray();
        await ExecuteAsync(server.Database,
            """
            CREATE FUNCTION wait() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN PERFORM pg_sleep(0.1); RETURN NEW; END $$;
            CREATE TRIGGER wait AFTER UPDATE ON admin_gifts FOR EACH ROW EXECUTE FUNCTION wait()
            """); // between "it is small" and the end of its transaction, so that the others really look in the middle
        await Task.WhenAll(many.Select(id => browser.GiftAsync(id, players[0], ("Unit:u5", "2"))));
        Assert.Equal(1, (await Task.WhenAll(many.Select(id => IsOrderedAsync(server, id)))).Count(ordered => ordered));

        async Task<bool> GoesAtOnceAsync(string? to, (string, string) line)
        {
            var gift = Guid.NewGuid();
            Assert.Equal(HttpStatusCode.Redirect, (await browser.GiftAsync(gift, to, line)).Status);
            return await IsOrderedAsync(server, gift);
        }
    }

    /// <summary>Not even the owner of the database rewrites what was given, also with normal triggers off.</summary>
    [Fact]
    public async Task WhatWasOrderedStaysAsItWas()
    {
        await using var server = await StartAsync();
        await server.ManyPlayersAsync(1);
        using var browser = await server.LoggedInAsync();
        var (ended, waiting) = (Guid.NewGuid(), Guid.NewGuid());
        await browser.GiftAsync(ended, null, (Gold, "1"));
        await server.EndedAsync(ended);
        await browser.GiftAsync(waiting, null, (Gold, "20000"));
        foreach (var role in new[] { "", "SET session_replication_role = replica; " })
        {
            foreach (var change in new[]
            {
                "ordered_at = NULL", "ordered_at = now() + interval '1 second'", "ended_at = NULL, given = NULL", "ended_at = now() + interval '1 second'", "given = 0", "stopped_at = now()",
                "id = gen_random_uuid()", "player_id = (SELECT id FROM players LIMIT 1)", "until = now()", "players = 5", "contents = '[]'", "note = 'another'", "made_at = now()",
            }) await RefusedAsync($"{role}UPDATE admin_gifts SET {change} WHERE id = '{ended}'");
            foreach (var change in new[] { "players = 5", "contents = '[]'", "note = 'x', ordered_at = now()" }) await RefusedAsync($"{role}UPDATE admin_gifts SET {change} WHERE id = '{waiting}'");
            await RefusedAsync(role + "DELETE FROM admin_gifts");
        }
        // What may happen: each time once, and a note about somebody can go.
        await ExecuteAsync(server.Database, "UPDATE admin_gifts SET note = ''");
        await ExecuteAsync(server.Database, $"UPDATE admin_gifts SET ordered_at = now() - interval '9 days' WHERE id = '{waiting}'");
        await RefusedAsync($"UPDATE admin_gifts SET ordered_at = now() WHERE id = '{waiting}'");

        async Task RefusedAsync(string sql) =>
            Assert.Equal(PostgresErrorCodes.RestrictViolation, (await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(server.Database, sql))).SqlState);
    }

    /// <summary>The address is about a person and goes after its days. The line stays.</summary>
    [Fact]
    public async Task AddressesAreForgotten()
    {
        await using var server = await AdminServer.StartAsync(await postgres.NewDatabaseAsync(), ("Admin:AddressDays", "30"));
        using var browser = await server.LoggedInAsync();
        await browser.FindAsync("nobody");
        Assert.Equal(2L, await ScalarAsync<long>(server.Database, "SELECT count(*) FROM admin_log_addresses WHERE address = '127.0.0.1'"));
        await ExecuteAsync(server.Database, "UPDATE admin_log_addresses SET at = now() - (CASE WHEN log_id = (SELECT min(id) FROM admin_log) THEN 31 ELSE 29 END) * interval '1 day'");
        Assert.Equal(1, await server.Job().ForgetAddressesAsync());
        Assert.Equal(["login.try true", "player.view false nobody"], await server.LogAsync());
        Assert.Contains("Logged in", (await browser.GetAsync("/Log")).Text);
    }

    private async Task<TestServer> StartAsync() => await AdminServer.StartAsync(await postgres.NewDatabaseAsync());

    private static Task<AdminAnswer> StopAsync(AdminBrowser browser, Guid gift) => browser.PostAsync("/NewGift", "/Gift?handler=stop", ("id", gift.ToString()));

    private static async Task GiveAsync(TestServer server, SavedGift gift, Guid player)
    {
        await using var scope = server.Services.CreateAsyncScope();
        await server.Job().GiveAsync(scope.ServiceProvider, gift, DateOnly.FromDateTime(gift.OrderedAt!.Value), player, default);
    }

    /// <summary>A gift to all that is on its way, without the page and without waking the job.</summary>
    private static Task OrderedAsync(TestServer server, Guid gift, string thing, long count) => ExecuteAsync(server.Database,
        "INSERT INTO admin_gifts (id, until, players, contents, made_at, ordered_at) SELECT @id, now(), count(*), @contents::jsonb, now(), now() FROM players",
        ("id", gift), ("contents", GiftLine.Write([new(GiftKind.Goods, thing, count)])));

    private static Task<bool> IsOrderedAsync(TestServer server, Guid gift) =>
        ScalarAsync<bool>(server.Database, "SELECT ordered_at IS NOT NULL FROM admin_gifts WHERE id = @gift", ("gift", gift));

    private static Task<long> GivenAsync(TestServer server, Guid gift) => ScalarAsync<long>(server.Database, "SELECT count(*) FROM admin_gift_players WHERE gift_id = @gift", ("gift", gift));

    private static Task GivenAsync(TestServer server, Guid gift, int least) => AdminSteps.UntilAsync("some who have it", async () => await GivenAsync(server, gift) >= least);

    private static Task<long> MailsAsync(TestServer server, Guid gift) => ScalarAsync<long>(server.Database,
        "SELECT count(*) FROM mail m JOIN requests r USING (player_id, request_id) WHERE r.call = 'Job:Admin.Gift.' || @gift", ("gift", gift.ToString()));
}
