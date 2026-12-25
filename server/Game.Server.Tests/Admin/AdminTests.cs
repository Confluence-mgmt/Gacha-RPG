using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Game.Contracts;
using Game.Server.Admin;
using Game.Server.Box;
using Game.Server.Social;
using Game.Server.Tests.Box;
using Game.Server.Wallet;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Admin;

[Collection(ServerTests.Name)]
public sealed partial class AdminTests(AdminServer admin, PostgresFixture postgres) : IClassFixture<AdminServer>
{
    private const string Gold = "Goods:gold";

    private readonly TestServer _server = admin.Server;

    [Fact]
    public async Task FindPlayer()
    {
        var (player, other) = (await _server.NewPlayerAsync(), await _server.NewPlayerAsync());
        using var phone = _server.Connect(player.Token);
        using var otherPhone = _server.Connect(other.Token);
        await phone.GiveAsync(Gift.Goods("gold", 4321), Gift.Unit("u5", 3), Gift.Item("eq_1"));
        await phone.RunAsync(new() { Mail = MailContents.Write([Gift.Goods("ma_1", 77)]) });
        await otherPhone.GiveAsync(Gift.Goods("gold", 987654), Gift.Unit("ua", 3));
        var code = FriendCode.New();
        await ExecuteAsync(_server.Database, "INSERT INTO friend_books (player_id, code) VALUES (@me, @code)", ("me", player.Id), ("code", code));
        await ExecuteAsync(_server.Database, "INSERT INTO friendships (low, high, since) VALUES (least(@me, @other), greatest(@me, @other), now())", ("me", player.Id), ("other", other.Id));
        using var browser = await _server.LoggedInAsync();
        var before = await _server.LogEndAsync();

        foreach (var typed in new[] { player.Id.ToString(), $"  {player.Id:N} ", "CODE-" + player.Id.ToString()[^12..], code[..3] + " " + code[3..].ToLowerInvariant() })
        {
            var page = await browser.FindAsync(typed);
            Assert.Equal(HttpStatusCode.OK, page.Status);
            var parts = Parts(page.Text);
            Assert.Contains(player.Id.ToString(), parts["Account"]);
            Assert.Contains("<td>gold</td><td>4321</td>", parts["Balances"]);
            Assert.Contains("<td>gold</td><td>&#x2B;4321</td><td>4321</td><td>Test.Run</td>", parts["Ledger"]);
            Assert.Contains("<td>u5</td>", parts["Units"]);
            Assert.Contains("<td>eq_1</td>", parts["Equipment"]);
            Assert.Contains("<td>77 x ma_1</td><td>Test.Run</td><td></td>", parts["Mail"]);
            Assert.Contains("<td>given</td>", parts["Box history"]);
            Assert.Contains($"<td>{other.Id}</td><td>{code}</td>", parts["Friends"]);
            // Nothing of anybody else, and it says what cannot be seen yet.
            Assert.DoesNotContain("987654", page.Text);
            Assert.DoesNotContain("<td>ua</td>", page.Text);
            Assert.Contains("Guild", parts["Not on this page yet"]);
            Assert.DoesNotContain("Name and reports", parts["Not on this page yet"]); // a feature brought it
            Assert.Equal(["Broken"], parts.Where(part => part.Value.Contains("could not be read", StringComparison.Ordinal)).Select(part => part.Key)); // and one that fails hides nothing
        }
        Assert.Equal(4, await ScalarAsync<long>(_server.Database,
            "SELECT count(*) FROM admin_log WHERE id > @before AND action = 'player.view' AND done AND player_id = @player AND session_id IS NOT NULL", ("before", before), ("player", player.Id)));

        before = await _server.LogEndAsync();
        foreach (var typed in new[] { Guid.NewGuid().ToString(), "", "CODE-1", "' OR true --", new string('9', 5000) })
        {
            var page = await browser.FindAsync(typed);
            Assert.Contains("No player has this id or code", page.Text);
            Assert.DoesNotContain("<h2>", page.Text);
        }
        Assert.Equal(Enumerable.Repeat("player.view false nobody", 5), await _server.LogAsync(before));
    }

    [Fact]
    public async Task FindPlayerGoesThroughALongLedgerPageByPage()
    {
        var player = await _server.NewPlayerAsync();
        await BoxSamples.ChangeAsync(_server, player.Id, async (box, change, request) =>
        {
            for (var i = 1; i <= 120; i++) await box.GiveAsync(change, request, "Test.Run", [Gift.Goods(i % 2 == 0 ? "gold" : "crystals", i)]);
        });
        using var browser = await _server.LoggedInAsync();
        var seen = new List<int>();
        var page = await browser.FindAsync(player.Id.ToString());
        while (true)
        {
            seen.AddRange(Change().Matches(Parts(page.Text)["Ledger"]).Select(m => int.Parse(m.Groups[1].Value)));
            if (Before().Match(Parts(page.Text)["Ledger"]) is not { Success: true } older) break;
            page = await browser.SubmitAsync("/Player?handler=older", AdminBrowser.Token(page.Text), ("player", player.Id.ToString()), ("panel", "Ledger"), ("before", older.Groups[1].Value));
            Assert.Equal(["Ledger"], Parts(page.Text).Keys);
        }
        Assert.Equal(Enumerable.Range(1, 120).Reverse(), seen);
    }

    /// <summary>Three servers, every form sent several times at one moment, players who join meanwhile.</summary>
    [Fact]
    public async Task GiftOnce()
    {
        var database = await postgres.NewDatabaseAsync();
        await using var one = await AdminServer.StartAsync(database);
        await using var two = await AdminServer.StartAsync(database);
        await using var three = await TestServer.StartAsync(database, BoxSamples.Content); // its admin page is off. It sends all the same
        Assert.Null(three.Host().Address);
        var players = await Task.WhenAll(Enumerable.Range(0, 40).Select(i => (i % 2 == 0 ? one : three).NewPlayerAsync()));
        AdminBrowser[] browsers = [await one.LoggedInAsync(), await two.LoggedInAsync()];

        // To one player. Small, so it goes at once.
        var small = Guid.NewGuid();
        var answers = await Task.WhenAll(Enumerable.Range(0, 8).Select(i => browsers[i % 2].GiftAsync(small, players[0].Id.ToString(), (Gold, "500"), ("Unit:u5", "2"))));
        Assert.All(answers, answer => Assert.Equal((HttpStatusCode.Redirect, $"/Gift?id={small}"), (answer.Status, answer.Location)));
        await one.EndedAsync(small);
        Assert.Equal((1L, 1L), await MailAsync(database, small));
        Assert.Equal(players[0].Id, await ScalarAsync<Guid>(database, "SELECT player_id FROM mail"));

        // To all. Large, so nothing goes before the second yes, which says exactly what and to how many.
        var large = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.Redirect, (await browsers[0].GiftAsync(large, null, (Gold, "1000"), ("Item:eq_1", "1"))).Status);
        await one.Services.GetRequiredService<AdminJob>().RunOnceAsync(default);
        Assert.Equal((0L, 0L), await MailAsync(database, large));
        var shown = (await browsers[1].GetAsync($"/Gift?id={large}")).Text;
        Assert.Contains("Nothing has been sent yet", shown);
        Assert.Contains("All 40 players", shown);
        Assert.Contains("1,000 x gold. Together: 40,000", shown);
        Assert.Contains("1 x eq_1. Together: 40", shown);
        Assert.Contains("Yes, send this to 40 players", shown);

        var late = await one.NewPlayerAsync(); // before the yes, but the page said 40
        var joining = Task.Run(async () => { for (var i = 0; i < 10; i++) await two.NewPlayerAsync(); });
        await Task.WhenAll([joining, .. Enumerable.Range(0, 8).Select(i => browsers[i % 2].ConfirmAsync(large)),
            .. new[] { one, two, three }.Select(server => server.Services.GetRequiredService<AdminJob>().RunOnceAsync(default))]);
        await one.EndedAsync(large);
        await Task.WhenAll(new[] { one, two, three }.Select(server => server.Services.GetRequiredService<AdminJob>().RunOnceAsync(default)));
        Assert.Equal((40L, 40L), await MailAsync(database, large));
        Assert.Equal(0L, await ScalarAsync<long>(database, "SELECT count(*) FROM mail WHERE player_id = @late", ("late", late.Id)));
        Assert.Contains("Finished: 40 of 40 got it", (await browsers[0].GetAsync($"/Gift?id={large}")).Text);

        // One line each, however often it was pressed.
        Assert.Equal(1L, await ScalarAsync<long>(database, "SELECT count(*) FROM admin_log WHERE action = 'gift.send' AND done AND gift_id = @gift", ("gift", large)));
        Assert.Equal(7L, await ScalarAsync<long>(database, "SELECT count(*) FROM admin_log WHERE action = 'gift.send' AND why = 'sent_before' AND gift_id = @gift", ("gift", large)));
        Assert.Equal(1L, await ScalarAsync<long>(database, "SELECT count(*) FROM admin_log WHERE action = 'gift.ended' AND done AND gift_id = @gift", ("gift", large)));

        // No balance has moved. It does when the player claims it, through the ledger, and both agree.
        Assert.Equal(0L, await ScalarAsync<long>(database, "SELECT count(*) FROM wallet_ledger"));
        using var phone = one.Connect(players[0].Token);
        var claimed = await phone.ClaimAsync([.. (await phone.MailAsync()).Select(mail => mail.Id)]);
        Assert.Equal(1500, claimed.Received.Balances.Items.Single().Count);
        var page = Parts((await browsers[0].FindAsync(players[0].Id.ToString())).Text);
        Assert.Contains("<td>A gift from the admin page</td>", page["Mail"]);
        Assert.Contains("<td>Claimed from the mailbox</td>", page["Ledger"]);
        Assert.Contains("<td>500 x gold, 2 x u5</td><td>a test</td><td>this player</td>", page["Gifts from this page"]);
        Assert.Contains("<td>1000 x gold, 1 x eq_1</td><td>a test</td><td>all players</td>", page["Gifts from this page"]);
        Assert.All((await phone.BoxAsync()).Units, unit => Assert.InRange(unit.Luck, 1, 5));
        Assert.Equal(1500L, await ScalarAsync<long>(database, "SELECT sum(change)::bigint FROM wallet_ledger WHERE player_id = @me", ("me", players[0].Id)));
        Assert.Empty(await one.Services.GetRequiredService<IEnumerable<Microsoft.Extensions.Hosting.IHostedService>>().OfType<LedgerProof>().Single().RunOnceAsync(default));
        foreach (var browser in browsers) browser.Dispose();
    }

    /// <summary>Every connection of the servers is cut again and again while the gift is on its way, as when they die.</summary>
    [Fact]
    public async Task GiftOnceAlsoWhenTheServerDiesInTheMiddle()
    {
        var database = await postgres.NewDatabaseAsync();
        var gift = Guid.NewGuid();
        var first = await AdminServer.StartAsync(database);
        await Task.WhenAll(Enumerable.Range(0, 60).Select(_ => first.NewPlayerAsync()));
        using (var browser = await first.LoggedInAsync())
        {
            await browser.GiftAsync(gift, null, (Gold, "1000"));
            await browser.ConfirmAsync(gift);
        }
        for (var i = 0; i < 5; i++)
        {
            await ScalarAsync<long>(postgres.Shared, "SELECT count(pg_terminate_backend(pid)) FROM pg_stat_activity WHERE datname = @name", ("name", new NpgsqlConnectionStringBuilder(database).Database!));
            await Task.Delay(20);
        }
        await first.DisposeAsync(); // it stops in the middle, or is done already

        await using var second = await AdminServer.StartAsync(database);
        await second.EndedAsync(gift);
        Assert.Equal((60L, 60L), await MailAsync(database, gift));
    }

    [Fact]
    public async Task GiftOfOneThatFailsHoldsNobodyBack()
    {
        var database = await postgres.NewDatabaseAsync();
        await using var server = await AdminServer.StartAsync(database);
        var players = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => server.NewPlayerAsync()));
        var (gift, stuck) = (Guid.NewGuid(), players.Select(player => player.Id).MinBy(id => id.ToString(), StringComparer.Ordinal)); // the first one it comes to
        // Somebody uses the request id of this gift first, which is all a player could ever do to it.
        var day = DateOnly.FromDateTime(DateTime.UtcNow);
        await ExecuteAsync(database, "INSERT INTO requests (player_id, request_id, call, fingerprint, answer) SELECT @me, r, 'Test', sha256('x'), '' FROM unnest(@ids) r",
            ("me", stuck), ("ids", new[] { day, day.AddDays(1) }.Select(d => new Guid(SHA256.HashData(Encoding.UTF8.GetBytes($"Admin.Gift.{gift}\n{d:yyyy-MM-dd}\n{stuck}")).AsSpan(0, 16))).ToArray()));

        using var browser = await server.LoggedInAsync();
        await browser.GiftAsync(gift, null, (Gold, "1"));
        await AdminSteps.UntilAsync("four mails", async () => await MailAsync(database, gift) == (4L, 4L));
        Assert.Contains("On its way: 4 of 5 have it", (await browser.GetAsync($"/Gift?id={gift}")).Text);

        // Once nobody can know any more whether it was given, it ends and says so.
        await ExecuteAsync(database, "ALTER TABLE admin_gifts DISABLE TRIGGER written_once; UPDATE admin_gifts SET ordered_at = ordered_at - interval '6 days', made_at = made_at - interval '6 days'");
        Assert.True(await server.Services.GetRequiredService<AdminJob>().RunOnceAsync(default));
        Assert.Contains("Finished: 4 of 5 got it", (await browser.GetAsync($"/Gift?id={gift}")).Text);
        Assert.Equal("gift.ended false not_all", (await server.LogAsync())[^1]);
        Assert.Equal((4L, 4L), await MailAsync(database, gift));
    }

    /// <summary>A slip must never turn "one player" into "all players".</summary>
    [Fact]
    public async Task GiftThatIsWrongGoesToNobody()
    {
        var player = (await _server.NewPlayerAsync()).Id;
        var deleted = (await _server.NewPlayerAsync()).Id;
        await ExecuteAsync(_server.Database, "DELETE FROM logins WHERE player_id = @me", ("me", deleted));
        using var browser = await _server.LoggedInAsync();
        var (before, mails) = (await _server.LogEndAsync(), await ScalarAsync<long>(_server.Database, "SELECT count(*) FROM mail"));
        var one = player.ToString();

        (string? To, string Why, (string, string)[] Lines)[] wrong =
        [
            ("", "no_player", [(Gold, "1")]), ("nobody", "no_player", [(Gold, "1")]), (Guid.NewGuid().ToString(), "no_player", [(Gold, "1")]), (Guid.Empty.ToString(), "no_player", [(Gold, "1")]),
            (deleted.ToString(), "no_player", [(Gold, "1")]),
            (one, "empty", []), (one, "empty", [("", "")]), (one, "bad_form", [(Gold, "")]), (one, "bad_form", [("", "5")]), (one, "bad_form", [(Gold, "-1")]), (one, "bad_form", [(Gold, "1.5")]),
            (one, "bad_form", [(Gold, "99999999999999999999")]), (one, "bad_form", [("Thing:gold", "1")]), (one, "bad_form", [.. Enumerable.Repeat((Gold, "1"), 6)]),
            (one, "bad_count", [(Gold, "0")]), (one, "unknown_thing", [(Gold, "2147483648")]), (one, "unknown_thing", [("Goods:golb", "1")]), (one, "unknown_thing", [("Goods:crystals_paid", "1")]),
            (one, "unknown_thing", [("Unit:<script>", "1")]), (one, "too_many", [("Unit:u5", "101")]), (one, "too_many", [("Item:eq_1", "2000000000")]),
        ];
        foreach (var (to, why, lines) in wrong)
        {
            var answer = await browser.GiftAsync(Guid.NewGuid(), to, lines);
            Assert.True(answer.Status == HttpStatusCode.BadRequest, $"{to} {why}: {answer.Status}");
            Assert.Contains(WebUtility.HtmlEncode(AdminWords.Reason(why)), answer.Text);
            Assert.DoesNotContain("<script>", answer.Text);
        }
        Assert.Equal(wrong.Select(w => $"gift.order false {w.Why}"), await _server.LogAsync(before));

        // Neither "one" nor "all" was chosen, or the form has no number.
        before = await _server.LogEndAsync();
        foreach (var fields in new (string, string?)[][] { [("id", Guid.NewGuid().ToString()), ("player", one)], [("whom", "all")], [("id", "x"), ("whom", "all")] })
            Assert.Equal(HttpStatusCode.BadRequest, (await browser.PostAsync("/NewGift", "/NewGift", [.. fields, ("what", Gold), ("count", "1")])).Status);
        Assert.Equal(["gift.order false no_player", "gift.order false no_player", "gift.order false bad_form"], await _server.LogAsync(before));
        Assert.Equal(0L, await ScalarAsync<long>(_server.Database, "SELECT count(*) FROM admin_gifts WHERE player_id = @me", ("me", player)));
        Assert.Equal(mails, await ScalarAsync<long>(_server.Database, "SELECT count(*) FROM mail"));
    }

    [Fact]
    public async Task GiftFormsCountOnceAndSecondYesDoesNotWaitForEver()
    {
        var (player, other) = ((await _server.NewPlayerAsync()).Id.ToString(), (await _server.NewPlayerAsync()).Id.ToString());
        using var browser = await _server.LoggedInAsync();
        var (gift, before) = (Guid.NewGuid(), await _server.LogEndAsync());
        await browser.GiftAsync(gift, player, (Gold, "10001"));
        await browser.GiftAsync(gift, player, (Gold, "10001"));
        Assert.Contains("already used for another gift", (await browser.GiftAsync(gift, player, (Gold, "10002"))).Text); // with the back button, and changed
        Assert.Contains("already used for another gift", (await browser.GiftAsync(gift, other, (Gold, "10001"))).Text);
        Assert.Contains("already used for another gift", (await browser.GiftAsync(gift, null, (Gold, "10001"))).Text);
        Assert.Contains("already used for another gift", (await browser.PostAsync("/NewGift", "/NewGift",
            ("id", gift.ToString()), ("whom", "one"), ("player", player), ("note", "another note"), ("what", Gold), ("count", "10001"))).Text);
        await ExecuteAsync(_server.Database, "ALTER TABLE admin_gifts DISABLE TRIGGER written_once; UPDATE admin_gifts SET made_at = made_at - interval '16 minutes' WHERE id = @gift", ("gift", gift));
        Assert.Equal(HttpStatusCode.Conflict, (await browser.ConfirmAsync(gift)).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await browser.PostAsync("/NewGift", "/Gift", ("id", Guid.NewGuid().ToString()))).Status);
        Assert.Equal(["gift.order true", "gift.order false sent_before", "gift.order false form_used", "gift.order false form_used", "gift.order false form_used", "gift.order false form_used", "gift.send false too_late", "gift.send false no_gift"], await _server.LogAsync(before));
        Assert.Equal((0L, 0L), await MailAsync(_server.Database, gift));
    }

    [Fact]
    public async Task EverythingLogged()
    {
        var database = await postgres.NewDatabaseAsync();
        await using var server = await AdminServer.StartAsync(database);
        var player = (await server.NewPlayerAsync()).Id.ToString();
        using var browser = server.Browser();
        await browser.LoginAsync("wrong");
        await browser.LoginAsync(AdminServer.Secret);
        await browser.FindAsync("nobody");
        await browser.FindAsync(player);
        var gift = Guid.NewGuid();
        await browser.GiftAsync(gift, player, ("Goods:golb", "1"));
        await browser.GiftAsync(gift, player, (Gold, "1"));
        await server.EndedAsync(gift);
        await browser.SubmitAsync("/Player", null, ("typed", player)); // a form without its token
        await browser.PostAsync("/", "/Logout");
        string[] all =
        [
            "login.try false wrong_secret", "login.try true", "player.view false nobody", "player.view true", "gift.order false unknown_thing", "gift.order true", "gift.send true",
            "gift.ended true", "page.form false foreign_form", "login.end true",
        ];
        Assert.Equal(all, await server.LogAsync());
        Assert.Equal(1L, await ScalarAsync<long>(database, "SELECT count(DISTINCT session_id) FROM admin_log"));
        Assert.Equal(1L, await ScalarAsync<long>(database, "SELECT count(*) FROM admin_log l WHERE NOT EXISTS (SELECT FROM admin_log_addresses a WHERE a.log_id = l.id)")); // only the job has none

        // Nobody can change or delete a row, not even the owner of the database who switches normal triggers off.
        foreach (var sql in new[] { "UPDATE admin_log SET done = true", "DELETE FROM admin_log", "TRUNCATE admin_log CASCADE", "DELETE FROM admin_gifts", "TRUNCATE admin_gifts CASCADE", "UPDATE admin_gift_players SET given_at = now()", "DELETE FROM admin_gift_players", "TRUNCATE admin_gift_players" })
            foreach (var role in new[] { "", "SET session_replication_role = replica; " })
            {
                var e = await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(database, role + sql));
                Assert.Equal(PostgresErrorCodes.RestrictViolation, e.SqlState);
            }
        Assert.Equal(all, await server.LogAsync());

        // The page shows it. Logging in and reading it is all that was added.
        using var reader = await server.LoggedInAsync();
        var log = (await reader.GetAsync("/Log")).Text;
        Assert.Equal(12, Regex.Count(log, "<tr>")); // the 11 and their titles
        foreach (var words in new[] { "The secret was wrong.", "Looked at a player", player, gift.ToString(), "did not come from this page" }) Assert.Contains(words, log);
    }

    /// <summary>What cannot be written down does not happen: both are in one transaction.</summary>
    [Fact]
    public async Task EverythingLoggedOrNothingDone()
    {
        var database = await postgres.NewDatabaseAsync();
        await using var server = await AdminServer.StartAsync(database);
        var player = (await server.NewPlayerAsync()).Id.ToString();
        using var browser = await server.LoggedInAsync();
        var (small, large) = (Guid.NewGuid(), Guid.NewGuid());
        await browser.GiftAsync(large, player, (Gold, "10001"));
        await ExecuteAsync(database, "ALTER TABLE admin_log ADD CONSTRAINT full_disk CHECK (action NOT IN ('gift.send', 'player.view', 'login.try')) NOT VALID");

        Assert.Equal(HttpStatusCode.InternalServerError, (await browser.GiftAsync(small, player, (Gold, "1"))).Status);
        Assert.Equal(HttpStatusCode.InternalServerError, (await browser.ConfirmAsync(large)).Status);
        var look = await browser.FindAsync(player);
        Assert.Equal(HttpStatusCode.InternalServerError, look.Status);
        Assert.DoesNotContain(player, look.Text);
        Assert.DoesNotContain("full_disk", look.Text);
        Assert.Equal(Enumerable.Repeat("page.form false broken", 3), (await server.LogAsync())[^3..]); // and that much can still be written down
        using var stranger = server.Browser();
        await stranger.LoginAsync(AdminServer.Secret);
        Assert.Equal("/Login", (await stranger.GetAsync("/")).Location);

        await server.Services.GetRequiredService<AdminJob>().RunOnceAsync(default);
        Assert.Equal(0L, await ScalarAsync<long>(database, "SELECT count(*) FROM mail"));
        Assert.Equal(1L, await ScalarAsync<long>(database, "SELECT count(*) FROM admin_gifts WHERE ordered_at IS NULL"));
    }

    [Fact]
    public void EverythingLoggedHasWords() =>
        Assert.All(AdminWords.AllReasons, word => Assert.Matches("^[a-z_]+$", word));

    /// <returns>How many mails of this gift there are, and how many players they went to.</returns>
    private static async Task<(long, long)> MailAsync(string database, Guid gift) => (
        await ScalarAsync<long>(database, "SELECT count(*) FROM mail m JOIN requests r USING (player_id, request_id) WHERE m.reason = 'Admin.Gift' AND r.call = 'Job:Admin.Gift.' || @gift", ("gift", gift.ToString())),
        await ScalarAsync<long>(database, "SELECT count(*) FROM admin_gift_players WHERE gift_id = @gift", ("gift", gift)));

    /// <summary>What stands under each title.</summary>
    private static Dictionary<string, string> Parts(string page) => page.Split("<h2>").Skip(1).Select(part => part.Split("</h2>", 2)).ToDictionary(part => part[0], part => part[1]);

    [GeneratedRegex(@"<td>(?:gold|crystals_free)</td><td>&#x2B;(\d+)</td>")]
    private static partial Regex Change();

    [GeneratedRegex("name=\"before\" value=\"(\\d+)\"")]
    private static partial Regex Before();
}
