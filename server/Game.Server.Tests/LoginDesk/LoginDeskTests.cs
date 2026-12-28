using System.Net;
using System.Text.RegularExpressions;
using Game.Contracts;
using Game.Server.Tests.Admin;
using Game.Server.Tests.Linking;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.LoginDesk;

/// <summary>Support ends a login for good on the admin page (ruling R93).</summary>
[Collection(ServerTests.Name)]
public sealed partial class LoginDeskTests(LinkServer world) : IClassFixture<LinkServer>, IAsyncLifetime
{
    private const LoginProvider Apple = LoginProvider.Apple, Google = LoginProvider.Google;
    private const string Receipt = "owner_receipts";

    private TestServer server = null!;
    private AdminBrowser support = null!;

    private string Database => server.Database;

    public async Task InitializeAsync()
    {
        server = await world.StartAsync(("Admin:Secret", AdminServer.Secret), ("Admin:Port", "0"), ("Admin:LoginTries", "1000"), ("Linking:TriesPerMinutePerPlayer", "1000"), ("Linking:TriesPerMinutePerAddress", "1000"));
        support = await server.LoggedInAsync();
    }

    public async Task DisposeAsync()
    {
        support.Dispose();
        await server.DisposeAsync();
    }

    [Fact]
    public async Task ShowsNoSecrets()
    {
        var (first, apple) = await world.LinkedAsync(on: server);
        using var owner = first;
        var google = LinkServer.NewSubject();
        await owner.LinkAsync(Google, google, await owner.ProveAsync(Apple, apple));
        await owner.UnlinkAsync(Google, await owner.ProveAsync(Apple, apple));
        using var thief = await world.SignInAsync(Google, google, server);
        await owner.UnlinkAsync(Google, await owner.ProveAsync(Apple, apple));
        // The days, as if it had gone on for a while.
        foreach (var (what, day) in new[] { (1, "2026-12-01"), (2, "2026-12-03"), (3, "2026-12-04") })
            await ExecuteAsync(Database, "UPDATE link_days SET day = @day::date WHERE player_id = @me AND provider = 'google' AND what = @what", ("me", owner.Id), ("day", day), ("what", (short)what));
        await ExecuteAsync(Database, "UPDATE players SET created_at = '2026-11-30 12:00Z' WHERE id = @me", ("me", owner.Id));
        await ExecuteAsync(Database, "INSERT INTO purchase_payments (store, sandbox, key, player_id, product, offer, pieces, step, reason, cents, crystals, doubled, paid_at, booked_at) SELECT 2, test, 'secret-key-of-the-store', @me, 'crystals_56', CASE WHEN test THEN 'only_a_test' ELSE 'crystals_56' END, 1, 2, 1, 1999, 0, false, '2026-12-02 10:00Z', now() FROM unnest(ARRAY[true, false]) AS test", ("me", owner.Id));
        var kept = await ScalarAsync<DateTime>(Database, "SELECT kept_until FROM account_links WHERE player_id = @me AND kept_until IS NOT NULL", ("me", owner.Id));

        foreach (var page in new[] { (await support.FindAsync(owner.Id.ToString())).Text, (await ListAsync(owner.Id)).Text, (await AskAsync(owner.Id, await IdAsync(google))).Text })
        {
            foreach (var shown in new[] { "Google", "Apple", "2026-12-01", $"until {kept:yyyy-MM-dd HH:mm:ss} UTC", "2026-12-04 came back" }) Assert.Contains(shown, page);
            foreach (var secret in new[] { apple, google, owner.Account.Token, thief.Account.Token, "secret-key-of-the-store", "only_a_test" }) Assert.DoesNotContain(secret, page);
            Assert.DoesNotContain("@", page);
            Assert.DoesNotContain("\\x", page);
        }
        var list = (await ListAsync(owner.Id)).Text;
        foreach (var shown in new[] { "2026-11-30", "<td>2026-12-02</td><td>Google</td><td>crystals_56</td>", "Apple, the first login of this account" }) Assert.Contains(shown, list);
        Assert.Equal(2, Regex.Count(list, "crystals_56|<th>Store</th>"));

        // Many times on one day is one line, so a thief cannot fill the page.
        for (var i = 0; i < 3; i++)
        {
            await owner.LinkAsync(Google, google);
            await owner.UnlinkAsync(Google, await owner.ProveAsync(Apple, apple));
        }
        Assert.Contains("came back 3 times", (await ListAsync(owner.Id)).Text);

        // A login that ran out is still told, or the one of a thief who waited would look like the first.
        await ExecuteAsync(Database, "DELETE FROM account_links WHERE subject = @subject", ("subject", google));
        Assert.Contains("Taken off and run out", (await ListAsync(owner.Id)).Text);
    }

    [Fact]
    public async Task EndsForGood()
    {
        var (first, apple) = await world.LinkedAsync(on: server);
        using var owner = first;
        var google = LinkServer.NewSubject();
        await owner.LinkAsync(Google, google, await owner.ProveAsync(Apple, apple));
        using var thief = await world.SignInAsync(Google, google, server);
        using var sly = await world.SignInAsync(Google, google, server); // came in by it, then signs in with the other one too
        Assert.True((await world.SignInAsync(await world.SignInRequestAsync(Apple, apple, sly.Account.Secret, server), server)).Found);
        using var again = await sly.LogInAsync();
        using var other = await world.SignInAsync(Apple, apple, server);
        using var turned = await world.SignInAsync(Apple, apple, server); // and the other way round
        Assert.True((await world.SignInAsync(await world.SignInRequestAsync(Google, google, turned.Account.Secret, server), server)).Found);
        using var after = await turned.LogInAsync();
        await owner.UnlinkAsync(Google, await owner.ProveAsync(Apple, apple));
        var id = await IdAsync(google);
        var line = await server.LogEndAsync();

        // The list ends nothing, and the question neither. It names what happens, and the way back comes before the dangerous button.
        var page = (await ListAsync(owner.Id)).Text;
        Assert.DoesNotContain("handler=end", page);
        var asked = await AskAsync(owner.Id, id);
        Assert.Contains("3 phones of 5 came in by it", asked.Text);
        Assert.InRange(asked.Text.IndexOf("Go back and end nothing", StringComparison.Ordinal), 1, asked.Text.IndexOf("handler=end", StringComparison.Ordinal));
        Assert.Contains("<option value=\"\">Choose</option>", asked.Text);
        Assert.DoesNotContain("checked", asked.Text);
        var form = FormOf(asked.Text);

        // Without a reason of ours or without the tick nothing happens, whatever the browser lets through.
        foreach (var (reason, sure) in new[] { (null, "true"), ("", "true"), ("he said so", "true"), ("wrong_secret", "true"), (Receipt, null), (Receipt, "false") })
            Assert.Equal(HttpStatusCode.Conflict, (await EndAsync(owner.Id, id, form, reason, sure)).Status);
        await thief.IsInAsync();
        Assert.Equal(1L, await RowsAsync(google));

        // Pressed twice at one moment: once done, and both say so.
        var answers = await Task.WhenAll(EndAsync(owner.Id, id, form, Receipt), EndAsync(owner.Id, id, form, Receipt));
        Assert.All(answers, answer => Assert.Equal(HttpStatusCode.OK, answer.Status));
        Assert.All(answers, answer => Assert.Contains("ended for good", answer.Text));
        Assert.All(answers, answer => Assert.Contains("3 phones that came in by it: signed out", answer.Text));
        await thief.IsOutAsync();
        await again.IsOutAsync();
        await after.IsOutAsync();
        await owner.IsInAsync();
        await other.IsInAsync();
        Assert.False((await world.SignInAsync(await world.SignInRequestAsync(Google, google, on: server), server)).Found);
        Assert.Contains((await owner.LookAsync()).News, news => (news.Kind, news.Provider) == (LinkNewsKind.Unlinked, Google));
        Assert.Contains("Ended for good by support on", (await ListAsync(owner.Id)).Text);

        // A second form for what is gone.
        Assert.Equal(HttpStatusCode.Conflict, (await EndAsync(owner.Id, id, Guid.NewGuid(), Receipt)).Status);

        // Who, when and why.
        var lines = await server.LogAsync(line);
        Assert.Equal(["link.view true", "link.ask true", .. Enumerable.Repeat("link.end false no_reason", 4), .. Enumerable.Repeat("link.end false not_sure", 2),
            $"link.end_google true {Receipt}", "link.view true", "link.end false link_gone"], lines);
        Assert.Equal(1L, await ScalarAsync<long>(Database,
            "SELECT count(*) FROM admin_log l JOIN admin_log_addresses a ON a.log_id = l.id WHERE action = 'link.end_google' AND player_id = @me AND session_id IS NOT NULL AND l.at > now() - interval '5 minutes' AND a.address <> ''", ("me", owner.Id)));
        var log = (await support.GetAsync("/Log")).Text;
        foreach (var words in new[] { "Ended a login at Google for good", "The caller has a receipt of the store that fits a purchase here.", owner.Id.ToString() }) Assert.Contains(words, log);
    }

    /// <summary>The first login is most likely the owner's: whoever asks to end that one needs more than days.</summary>
    [Fact]
    public async Task TheFirstLoginNeedsAReceipt()
    {
        var (first, apple) = await world.LinkedAsync(on: server);
        using var phone = first;
        await phone.LinkAsync(Google, LinkServer.NewSubject(), await phone.ProveAsync(Apple, apple));
        var id = await IdAsync(apple);
        var asked = (await AskAsync(phone.Id, id)).Text;
        Assert.Contains("this is the first login that this account ever had", asked);
        Assert.DoesNotContain("value=\"owner_days\"", asked);
        var refused = await EndAsync(phone.Id, id, Guid.NewGuid(), "owner_days");
        Assert.Equal(HttpStatusCode.Conflict, refused.Status);
        Assert.Contains("you need a receipt", refused.Text);
        Assert.Equal(1L, await RowsAsync(apple));
        Assert.Equal(HttpStatusCode.OK, (await EndAsync(phone.Id, id, Guid.NewGuid(), Receipt)).Status);
        Assert.Equal(0L, await RowsAsync(apple));

        // The next one does not become the first by that.
        await phone.LinkAsync(Apple, LinkServer.NewSubject(), await phone.ProveAsync(Google, await ScalarAsync<string>(Database, "SELECT subject FROM account_links WHERE player_id = @me", ("me", phone.Id))));
        Assert.DoesNotContain("Google, the first", (await ListAsync(phone.Id)).Text);
        Assert.Equal(HttpStatusCode.OK, (await EndAsync(phone.Id, await ScalarAsync<long>(Database, "SELECT id FROM account_links WHERE player_id = @me AND provider = 'google'", ("me", phone.Id)), Guid.NewGuid(), "owner_days")).Status);
    }

    [Fact]
    public async Task NeverTheLastWay()
    {
        var (first, apple) = await world.LinkedAsync(on: server);
        using var phone = first;
        var google = LinkServer.NewSubject();
        var id = await IdAsync(apple);
        await RefusedAsync(id); // the only one, though a phone is in

        // Taken off with none linked beside it. If it could be ended, whoever has the open phone would link their own without a proof.
        await phone.UnlinkAsync(Apple, await phone.ProveAsync(Apple, apple));
        await RefusedAsync(id);

        // A kept one beside it runs out, so it is no other way. Both ways round.
        await phone.LinkAsync(Google, google, await phone.ProveAsync(Apple, apple));
        await phone.UnlinkAsync(Google, await phone.ProveAsync(Google, google));
        await RefusedAsync(id);
        await phone.LinkAsync(Apple, apple);
        await RefusedAsync(id);

        // Somebody takes the other one off between the question and the answer.
        await phone.LinkAsync(Google, google);
        var form = FormOf((await AskAsync(phone.Id, id)).Text);
        await phone.UnlinkAsync(Google, await phone.ProveAsync(Google, google));
        var late = await EndAsync(phone.Id, id, form, Receipt);
        Assert.Equal((HttpStatusCode.Conflict, 1L), (late.Status, await RowsAsync(apple)));
        // It was refused, so the same form works once the other one is back.
        await phone.LinkAsync(Google, google);
        Assert.Equal(HttpStatusCode.OK, (await EndAsync(phone.Id, id, form, Receipt)).Status);

        async Task RefusedAsync(long login)
        {
            var list = (await ListAsync(phone.Id)).Text;
            Assert.Contains("This one cannot be ended.", list);
            Assert.DoesNotContain($"name=\"login\" value=\"{login}\"", list);
            var asked = await AskAsync(phone.Id, login);
            Assert.Equal(HttpStatusCode.Conflict, asked.Status);
            Assert.DoesNotContain("handler=end", asked.Text);
            Assert.Equal(HttpStatusCode.Conflict, (await EndAsync(phone.Id, login, Guid.NewGuid(), Receipt)).Status);
            Assert.Equal(1L, await RowsAsync(apple));
            await phone.IsInAsync();
        }
    }

    /// <summary>Two forms, each for one of the two linked logins, at one moment: one stays.</summary>
    [Fact]
    public async Task NotBothAtOneMoment()
    {
        var (first, apple) = await world.LinkedAsync(on: server);
        using var phone = first;
        var google = LinkServer.NewSubject();
        await phone.LinkAsync(Google, google, await phone.ProveAsync(Apple, apple));
        var answers = await Task.WhenAll(EndAsync(phone.Id, await IdAsync(apple), Guid.NewGuid(), Receipt), EndAsync(phone.Id, await IdAsync(google), Guid.NewGuid(), Receipt));
        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict], answers.Select(answer => answer.Status).Order());
        Assert.Equal(1L, await RowsAsync(apple) + await RowsAsync(google));
    }

    /// <summary>The provider of the only other login is switched off, so nobody could sign in with it.</summary>
    [Fact]
    public async Task ALoginOfAClosedProviderIsNoOtherWay()
    {
        var (first, apple) = await world.LinkedAsync(on: server);
        using var phone = first;
        await phone.LinkAsync(Google, LinkServer.NewSubject(), await phone.ProveAsync(Apple, apple));
        await using var without = await TestServer.StartAsync(Database, world.Log, [.. world.Provider.Settings, ("Admin:Secret", AdminServer.Secret), ("Admin:Port", "0"), ("Linking:Google:ClientIds", "")]);
        using var there = await without.LoggedInAsync();
        var answer = await there.PostAsync("/Player", "/Logins?handler=end", ("player", phone.Id.ToString()), ("login", (await IdAsync(apple)).ToString()), ("form", Guid.NewGuid().ToString()), ("reason", Receipt), ("sure", "true"));
        Assert.Equal((HttpStatusCode.Conflict, 1L), (answer.Status, await RowsAsync(apple)));
    }

    /// <summary>Only phones that came in by the thief's login are left. The account lives on, and the owner comes back.</summary>
    [Fact]
    public async Task TheAccountLivesOnWithoutAnyPhone()
    {
        var (first, apple) = await world.LinkedAsync(on: server);
        using var lost = first;
        var google = LinkServer.NewSubject();
        await lost.LinkAsync(Google, google, await lost.ProveAsync(Apple, apple));
        using var one = await world.SignInAsync(Google, google, server);
        using var two = await world.SignInAsync(Google, google, server);
        await two.SignOutOthersAsync();
        using var three = await world.SignInAsync(Google, google, server);

        Assert.Equal(HttpStatusCode.OK, (await EndAsync(lost.Id, await IdAsync(google), Guid.NewGuid(), Receipt)).Status);
        await two.IsOutAsync();
        await three.IsOutAsync();
        Assert.Equal(1L, await ScalarAsync<long>(Database, "SELECT count(*) FROM logins WHERE player_id = @me", ("me", lost.Id))); // none would mean: deleted
        foreach (var phone in new[] { two, three })
        {
            using var guest = await phone.LogInAsync();
            Assert.NotEqual(lost.Id, guest.Id);
        }
        using var owner = await world.SignInAsync(Apple, apple, server);
        Assert.Equal(lost.Id, owner.Id);
        await owner.SignOutOthersAsync();
        Assert.Equal(1L, await ScalarAsync<long>(Database, "SELECT count(*) FROM logins WHERE player_id = @me", ("me", lost.Id)));
    }

    /// <summary>The line in the log and the end are one: without the first there is no second.</summary>
    [Fact]
    public async Task NothingEndsWithoutItsLine()
    {
        var (first, apple) = await world.LinkedAsync(on: server);
        using var phone = first;
        var google = LinkServer.NewSubject();
        await phone.LinkAsync(Google, google, await phone.ProveAsync(Apple, apple));
        using var thief = await world.SignInAsync(Google, google, server);
        await ExecuteAsync(Database, "ALTER TABLE admin_log ADD CONSTRAINT full_disk CHECK (action <> 'link.end_google') NOT VALID");
        Assert.Equal(HttpStatusCode.InternalServerError, (await EndAsync(phone.Id, await IdAsync(google), Guid.NewGuid(), Receipt)).Status);
        Assert.Equal(1L, await RowsAsync(google));
        await thief.IsInAsync();
    }

    /// <summary>The login of one account under the name of another, somebody who is not there, and an account that was deleted.</summary>
    [Fact]
    public async Task OfNobodyElse()
    {
        var (first, apple) = await world.LinkedAsync(on: server);
        using var phone = first;
        await phone.LinkAsync(Google, LinkServer.NewSubject(), await phone.ProveAsync(Apple, apple));
        var (second, theirs) = await world.LinkedAsync(on: server);
        using var other = second;
        await other.LinkAsync(Google, LinkServer.NewSubject(), await other.ProveAsync(Apple, theirs));
        var line = await server.LogEndAsync();
        Assert.Equal(HttpStatusCode.Conflict, (await EndAsync(phone.Id, await IdAsync(theirs), Guid.NewGuid(), Receipt)).Status);
        Assert.Equal(HttpStatusCode.Conflict, (await AskAsync(phone.Id, await IdAsync(theirs))).Status);
        Assert.Equal(1L, await RowsAsync(theirs));
        var made = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.NotFound, (await EndAsync(made, 1, Guid.NewGuid(), Receipt)).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await ListAsync(made)).Status);
        Assert.Equal(["link.end false link_gone", "link.ask false link_gone", "link.end false nobody", "link.view false nobody"], await server.LogAsync(line));

        await phone.Client.Service<IPrivacyService>().GetPrivacy(); // it is one that can be deleted
        await using (var connection = new NpgsqlConnection(Database))
        {
            await connection.OpenAsync();
            await using var gone = new NpgsqlCommand("BEGIN; DELETE FROM logins WHERE player_id = @me; DELETE FROM account_links WHERE player_id = @me AND provider = 'google'; INSERT INTO privacy_deletions (player_id, ends_at, latest_at, is_final, gone_at, gone_in) VALUES (@me, now(), now(), true, now(), pg_current_xact_id()); COMMIT", connection) { Parameters = { new("me", phone.Id) } };
            await gone.ExecuteNonQueryAsync();
        }
        line = await server.LogEndAsync();
        Assert.Equal(HttpStatusCode.Conflict, (await EndAsync(phone.Id, await IdAsync(apple), Guid.NewGuid(), Receipt)).Status);
        Assert.Equal(["link.end false no_player"], await server.LogAsync(line));
    }

    [Fact]
    public async Task OnlyForAdmins()
    {
        var (first, apple) = await world.LinkedAsync(on: server);
        using var phone = first;
        var google = LinkServer.NewSubject();
        await phone.LinkAsync(Google, google, await phone.ProveAsync(Apple, apple));
        var id = await IdAsync(google);
        (string, string?)[] fields = [("player", phone.Id.ToString()), ("login", id.ToString()), ("form", Guid.NewGuid().ToString()), ("reason", Receipt), ("sure", "true")];
        using var stranger = server.Browser();
        var foreign = AdminBrowser.Token((await stranger.GetAsync("/Login")).Text);
        foreach (var cookie in new[] { "", "x", phone.Account.Token })
        {
            using var browser = new AdminBrowser(server.Host().Address!) { Cookies = new(stranger.Cookies) { ["admin"] = cookie } };
            foreach (var page in new[] { "/Logins", "/Logins?handler=ask", "/Logins?handler=end" })
            {
                var answer = await browser.SubmitAsync(page, foreign, fields);
                Assert.Equal((HttpStatusCode.Redirect, "/Login", ""), (answer.Status, answer.Location, answer.Text));
            }
            Assert.Equal("/Login", (await browser.GetAsync("/Logins")).Location);
        }
        // CSRF: with the browser of somebody who is logged in, but not from our page.
        foreach (var page in new[] { "/Logins", "/Logins?handler=ask", "/Logins?handler=end" })
            foreach (var token in new[] { null, "x", foreign })
                Assert.Equal(HttpStatusCode.BadRequest, (await support.SubmitAsync(page, token, fields)).Status);
        // And never from an address line.
        foreach (var page in new[] { "/Logins", $"/Logins?handler=end&player={phone.Id}&login={id}&reason={Receipt}&sure=true&form={Guid.NewGuid()}" })
            Assert.Equal("/Player", (await support.GetAsync(page)).Location);
        Assert.Equal(1L, await RowsAsync(google));
        // The port of the game knows nothing of it: what is no call of the game gets no page there.
        Assert.DoesNotContain(server.Services.GetRequiredService<EndpointDataSource>().Endpoints, endpoint => endpoint.DisplayName?.Contains("Logins", StringComparison.Ordinal) == true);
    }

    private Task<AdminAnswer> ListAsync(Guid player) => support.PostAsync("/Player", "/Logins", ("player", player.ToString()));

    private Task<AdminAnswer> AskAsync(Guid player, long login) => support.PostAsync("/Player", "/Logins?handler=ask", ("player", player.ToString()), ("login", login.ToString()));

    private Task<AdminAnswer> EndAsync(Guid player, long login, Guid form, string? reason, string? sure = "true") => support.PostAsync("/Player", "/Logins?handler=end",
        [("player", player.ToString()), ("login", login.ToString()), ("form", form.ToString()), .. reason == null ? [] : new (string, string?)[] { ("reason", reason) }, .. sure == null ? [] : new (string, string?)[] { ("sure", sure) }]);

    private Task<long> IdAsync(string subject) => ScalarAsync<long>(Database, "SELECT id FROM account_links WHERE subject = @subject", ("subject", subject));

    private Task<long> RowsAsync(string subject) => ScalarAsync<long>(Database, "SELECT count(*) FROM account_links WHERE subject = @subject", ("subject", subject));

    private static Guid FormOf(string page) => Guid.Parse(FormField().Match(page).Groups[1].Value);

    [GeneratedRegex("name=\"form\" value=\"([^\"]+)\"")]
    private static partial Regex FormField();
}
