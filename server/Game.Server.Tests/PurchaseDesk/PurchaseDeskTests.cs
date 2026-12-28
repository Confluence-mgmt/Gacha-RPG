using System.Net;
using System.Text.RegularExpressions;
using Game.Contracts;
using Game.Server.Privacy;
using Game.Server.PurchaseDesks;
using Game.Server.Purchases;
using Game.Server.Refunds;
using Game.Server.Tests.Admin;
using Game.Server.Tests.Purchases;
using Microsoft.Extensions.DependencyInjection;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.PurchaseDesks;

/// <summary>A server with both stand-in stores and the admin page.</summary>
public sealed class DeskServer(PostgresFixture postgres) : IAsyncLifetime
{
    public PurchaseServer Shop { get; private set; } = null!;

    internal static Task<PurchaseServer> OwnAsync(PostgresFixture postgres, string? database = null, params (string, string)[] settings) => PurchaseServer.OwnAsync(postgres, database,
        [("Admin:Secret", AdminServer.Secret), ("Admin:Port", "0"), ("Admin:LoginTries", "1000"), ("Purchases:LookEverySeconds", "3600"), .. settings]);

    public async Task InitializeAsync() => Shop = await OwnAsync(postgres);

    public Task DisposeAsync() => Shop.DisposeAsync();
}

[Collection(ServerTests.Name)]
public sealed partial class PurchaseDeskTests(DeskServer desk, PostgresFixture postgres) : IClassFixture<DeskServer>
{
    private const string Page = "/Purchases";

    private readonly PurchaseServer _shop = desk.Shop;

    /// <summary>Everything that can stand on the pages, and the keys, the proofs and the order numbers in none of it, not even hidden in a form.</summary>
    [Fact]
    public async Task ShowsNoSecrets()
    {
        await using var shop = await DeskServer.OwnAsync(postgres);
        using var buyer = await shop.BuyerAsync();
        await buyer.Player.Privacy.SetSpendingLimit(new() { RequestId = Guid.NewGuid(), LimitCents = 5_000 });
        await buyer.StartAsync("crystals_27");
        var refunded = await buyer.PayAsync();
        await buyer.DeliverAsync(refunded);
        await CrystalsOwedTests.TradeAsync(buyer.Player.Phone, take: 20);
        await SayAsync(shop, refunded, 100_000);
        await SettledAsync(shop);
        shop.Apple.Before = (what, _) => what == "close" ? throw new HttpRequestException("503") : Task.CompletedTask;
        var untold = await buyer.PayAsync("crystals_5", PurchaseStore.Apple);
        await buyer.DeliverAsync(untold);
        await buyer.DeliverAsync(await buyer.PayAsync("crystals_5"));
        var held = await HeldAsync(shop, buyer);
        var unknown = await HeldAsync(shop, buyer, PurchaseStore.Apple, "crystals_999"); // without an offer of ours, so the store's name for it is shown
        await SayAsync(shop, held, 50_000); // of what gave nothing yet
        await FailingRefundAsync(shop, untold);
        shop.Now += TimeSpan.FromHours(30);
        await shop.Closings.RunOnceAsync(default);
        var receipt = shop.Apple.Receipt(untold);
        using var browser = await shop.Server.LoggedInAsync(); // only now: a session ends with the time

        var player = await browser.FindAsync(buyer.Id.ToString());
        var parts = Parts(player.Text);
        var bought = Rows(parts["Purchases"]);
        Assert.Equal(5, bought.Length);
        Assert.Contains(bought, row => row[1..7] is ["Apple", "crystals_999", "1", "$0.00", "0", "Held: it names a start that we never gave"]);
        Assert.Contains(bought, row => row is [_, "Google", "crystals_5", "1", "$1.99", "5", "Given", ""]); // and never a word of money back
        Assert.Contains(bought, row => row is [_, "Google", "crystals_13", "1", "$4.99", "26, with the first doubling", "Given", "$4.99"]);
        Assert.Contains(bought, row => row[1..7] is ["Apple", "crystals_5", "1", "$1.99", "10, with the first doubling", "Given. The store was not told yet, and it is late"]
            && NotSettled().IsMatch(row[7]) && row[7].StartsWith("$1.99. ", StringComparison.Ordinal));
        Assert.Contains(bought, row => row[1..7] is ["Google", "crystals_13", "1", "$4.99", "0", "Held: it names a start that we never gave"] && row[7] == "$2.49. Nothing to take: the purchase gave nothing yet");
        Assert.Equal([["crystals_27", "$9.99", "Begun: the window of the store may be open", ""]], Rows(parts["Purchases without payment"]).Select(row => row[1..]));

        // One panel for refunds: what is not settled first, then what was taken.
        var back = Rows(parts["Refunds"]);
        Assert.Equal(["", "", "26"], back.Select(row => row[0].Length == 0 ? "" : row[3]));
        Assert.Contains(back, row => row[2] == "crystals_5" && NotSettled().IsMatch(row[3]));
        Assert.Equal(["&#x2B;20", "20"], Rows(parts["Crystals owed"])[^1][1..3]);
        Assert.Equal(["$50.00", "$13.97", "$36.03", "", ""], Rows(parts["Monthly limit"]).Single()[..5]); // the open one and the one of Apple. What was paid back counts no longer
        Assert.Contains("not what the store pays out", player.Text);

        var page = await browser.GetAsync(Page);
        var lists = Parts(page.Text);
        Assert.Contains("Held: it names a start that we never gave", lists["Held purchases"]);
        Assert.Contains("<td>crystals_5</td><td>It arrived</td>", Squeeze(lists["Stores that were not told in time"]));
        Assert.Matches(NotSettled(), lists["Refunds that are not settled"]);
        Assert.Contains("not what the stores pay out", page.Text);
        var found = await browser.PostAsync(Page, "/Purchases?handler=find", ("order", receipt));
        Assert.Equal(HttpStatusCode.OK, found.Status);

        var secrets = new[] { refunded, untold, held, unknown }.SelectMany(proof => (string[])[proof, shop.Store(proof.Contains("Apple", StringComparison.Ordinal) ? PurchaseStore.Apple : PurchaseStore.Google).Of(proof).Key.Key]).Append(receipt).ToArray();
        foreach (var text in new[] { player.Text, page.Text, found.Text }) Assert.All(secrets, secret => Assert.DoesNotContain(secret, text, StringComparison.OrdinalIgnoreCase));
        Assert.All(secrets, secret => Assert.DoesNotContain(shop.Log.Lines, line => line.Contains(secret, StringComparison.OrdinalIgnoreCase)));
        Assert.All(secrets, secret => Assert.DoesNotContain(secret, page.Raw.RequestMessage!.RequestUri!.ToString()));
    }

    [Fact]
    public async Task FindsByReceipt()
    {
        using var browser = await _shop.Server.LoggedInAsync();
        using var buyer = await _shop.BuyerAsync();
        var (one, two, google, never) = (await buyer.PayAsync("crystals_5", PurchaseStore.Apple), await buyer.PayAsync("crystals_27", PurchaseStore.Apple), await buyer.PayAsync("crystals_56"), await buyer.PayAsync("crystals_145"));
        foreach (var proof in new[] { one, two, google }) await buyer.DeliverAsync(proof);
        var before = await _shop.Server.LogEndAsync();

        // Typed as people type. An order of Apple can have several purchases.
        Assert.Equal(["crystals_56"], await FindAsync($"  {_shop.Google.Receipt(google).ToLowerInvariant()} "));
        Assert.Equal(["crystals_27", "crystals_5"], await FindAsync(_shop.Apple.Receipt(one, two)));
        Assert.Equal(3, await ScalarAsync<long>(_shop.Server.Database,
            "SELECT count(*) FROM admin_log l JOIN purchase_payments p ON p.id = l.about WHERE l.id > @before AND l.action = 'purchase.find' AND l.done AND l.player_id = @me AND p.player_id = @me", ("before", before), ("me", buyer.Id)));

        before = await _shop.Server.LogEndAsync();
        Assert.Contains("the app never brought it here", await RefusedAsync(_shop.Google.Receipt(never)));
        Assert.Contains("does not know this order number", await RefusedAsync("GPA.0000-0000-0000-00000"));
        var calls = _shop.Google.Calls.Count + _shop.Apple.Calls.Count;
        foreach (var bad in new[] { "", "..", "../orders", "a b", "<b>", "é1", new string('1', 65) }) Assert.Contains("no order number", await RefusedAsync(bad));
        Assert.Equal(calls, _shop.Google.Calls.Count + _shop.Apple.Calls.Count); // no store was asked for those
        _shop.Google.Before = (what, _) => what == "order" ? throw new HttpRequestException("503") : Task.CompletedTask;
        Assert.Contains("could not be asked just now", await RefusedAsync(_shop.Google.Receipt(google)));
        _shop.Google.Before = null;
        string[] refused = ["purchase.find false order_not_here", "purchase.find false no_order", .. Enumerable.Repeat("purchase.find false bad_order", 7), "purchase.find false store_away"];
        Assert.Equal(refused, await _shop.Server.LogAsync(before));

        async Task<string[]> FindAsync(string order)
        {
            var answer = await browser.PostAsync(Page, "/Purchases?handler=find", ("order", order));
            Assert.Equal(HttpStatusCode.OK, answer.Status);
            Assert.Contains($"value=\"{buyer.Id}\"", Parts(answer.Text)["Find a purchase"]); // the way to the page of the player
            return [.. Rows(Parts(answer.Text)["Find a purchase"]).Select(row => row[2]).Order()];
        }
        async Task<string> RefusedAsync(string order)
        {
            var answer = await browser.PostAsync(Page, "/Purchases?handler=find", ("order", order));
            Assert.Equal(HttpStatusCode.Conflict, answer.Status);
            Assert.Empty(Rows(Parts(answer.Text)["Find a purchase"]));
            return answer.Text;
        }
    }

    [Fact]
    public async Task HeldOnesAreGivenOnce()
    {
        await using var shop = await DeskServer.OwnAsync(postgres);
        await using var second = await DeskServer.OwnAsync(postgres, shop.Server.Database);
        using var browser = await shop.Server.LoggedInAsync(); // a new login ends the one before
        using var buyer = await shop.BuyerAsync();
        var held = await HeldAsync(shop, buyer);
        var id = await IdAsync(shop, held);
        Assert.Contains(id.ToString(), Parts((await browser.GetAsync(Page)).Text)["Held purchases"]);
        shop.Google.Before = second.Google.Before = (what, _) => what == "close" ? throw new HttpRequestException("503") : Task.CompletedTask;

        // Two supporters press at once, several times, each on another server.
        second.Google.Knows(held, shop.Google.Of(held));
        using var other = await second.Server.LoggedInAsync();
        var token = AdminBrowser.Token((await browser.GetAsync(Page)).Text);
        var otherToken = AdminBrowser.Token((await other.GetAsync(Page)).Text);
        var answers = await Task.WhenAll(Enumerable.Range(0, 8).Select(i => (i % 2 == 0 ? browser : other).SubmitAsync("/Purchases?handler=give", i % 2 == 0 ? token : otherToken, ("purchase", id.ToString()))));
        Assert.Contains("with 26 crystals", Assert.Single(answers, answer => answer.Status == HttpStatusCode.OK).Text); // the first of its size
        Assert.All(answers.Where(answer => answer.Status != HttpStatusCode.OK), answer => Assert.Contains("Nothing was given twice", answer.Text));
        Assert.Equal((26, 0), await buyer.CrystalsAsync());
        Assert.Equal(499, await buyer.UsedAsync()); // the monthly count
        Assert.Equal(1, await shop.CountAsync("purchase_closings")); // the store will hear of it
        Assert.Equal((1L, 7L), (await LoggedAsync("done"), await LoggedAsync("why = 'not_held'")));

        // Long after the ids of the job are forgotten, and when the phone brings it.
        await ExecuteAsync(shop.Server.Database, "DELETE FROM requests");
        shop.Now += TimeSpan.FromDays(9);
        using var later = await shop.Server.LoggedInAsync();
        Assert.Contains("Nothing was given twice", (await GiveAsync(later, id)).Text);
        Assert.Equal((PurchaseOutcome.Given, 26), await buyer.DeliverAsync(held) is var receipt ? (receipt.Outcome, receipt.Crystals) : default);
        Assert.Equal((26, 0), await buyer.CrystalsAsync());
        Assert.DoesNotContain(id.ToString(), (await later.GetAsync(Page)).Text);

        // What is paid after another start was made gives what was paid. That start is free for its own payment.
        var start = await buyer.StartAsync("crystals_5");
        var otherOffer = shop.Google.Sell("crystals_27", start, shop.Now);
        Assert.Equal(PurchaseOutcome.Held, (await buyer.DeliverAsync(otherOffer)).Outcome);
        Assert.Equal(HttpStatusCode.OK, (await GiveAsync(later, await IdAsync(shop, otherOffer))).Status);
        Assert.Equal((80, 0), await buyer.CrystalsAsync());
        Assert.Equal((short)StartStep.Open, await ScalarAsync<short>(shop.Server.Database, "SELECT step FROM purchase_starts WHERE id = @id", ("id", start)));

        // Apple paid a part back meanwhile: it is given whole and the part goes, as when the phone brings it.
        var part = shop.Apple.Sell("crystals_13", Guid.NewGuid(), shop.Now);
        await buyer.DeliverAsync(part);
        shop.Apple.Now(part, one => one with { PaidBack = 50_000 });
        Assert.Equal(HttpStatusCode.OK, (await GiveAsync(later, await IdAsync(shop, part))).Status);
        await SettledAsync(shop);
        Assert.Equal((87, 0), await buyer.CrystalsAsync()); // 13 and minus 6
        Assert.Empty(await LedgerProofTests.ProofAsync(shop.Server));

        Task<long> LoggedAsync(string which) => ScalarAsync<long>(shop.Server.Database,
            $"SELECT count(*) FROM admin_log WHERE action = 'purchase.give' AND about = @id AND player_id = @me AND session_id IS NOT NULL AND {which}", ("id", id), ("me", buyer.Id));
    }

    /// <summary>A refused one is held as before: nothing of the booking stays, and the money does not go back by this button either.</summary>
    [Fact]
    public async Task WhatCannotBeGivenStaysHeld()
    {
        using var browser = await _shop.Server.LoggedInAsync();
        using var buyer = await _shop.BuyerAsync();
        using var child = await _shop.BuyerAsync(AgeBand.YoungTeen);

        await RefusedAsync(await HeldAsync(_shop, child), "held_not_allowed");
        await RefusedAsync(await HeldAsync(_shop, child, PurchaseStore.Apple), "held_not_allowed");
        await RefusedAsync(await HeldAsync(_shop, buyer, product: "crystals_999"), "held_product");
        var over = await HeldAsync(_shop, buyer);
        _shop.Google.Now(over, one => one with { State = StoreState.Over });
        await RefusedAsync(over, "held_not_paid");
        var strange = await HeldAsync(_shop, buyer);
        _shop.Google.Now(strange, one => one with { Pieces = 0 });
        await RefusedAsync(strange, "store_away");
        var away = await HeldAsync(_shop, buyer);
        _shop.Google.Before = (what, _) => what == "check" ? throw new HttpRequestException("503") : Task.CompletedTask;
        await RefusedAsync(away, "store_away");
        _shop.Google.Before = null;

        // One of an account that is gone has no button, and a form that was made by hand gives nothing.
        using var gone = await _shop.BuyerAsync();
        var late = await gone.PayAsync(store: PurchaseStore.Apple);
        await gone.Purchases.CancelPurchase(new() { RequestId = Guid.NewGuid(), PurchaseId = _shop.Apple.Of(late).PurchaseId!.Value, Store = PurchaseStore.Apple });
        Assert.True((await gone.Player.DeleteAsync(DeletionChoice.Now)).IsDone);
        Assert.Equal(PurchaseOutcome.Held, (await buyer.DeliverAsync(late)).Outcome);
        Assert.DoesNotMatch($"handler=give\">\\s*<input type=\"hidden\" name=\"purchase\" value=\"{await IdAsync(_shop, late)}", (await browser.GetAsync(Page)).Text);
        await RefusedAsync(late, "held_account_gone");

        var before = await _shop.Server.LogEndAsync();
        foreach (var none in new[] { Guid.NewGuid().ToString(), "", "x" }) Assert.Equal(HttpStatusCode.Conflict, (await browser.PostAsync(Page, "/Purchases?handler=give", ("purchase", none))).Status);
        Assert.Equal(Enumerable.Repeat("purchase.give false no_purchase", 3), await _shop.Server.LogAsync(before));
        Assert.Equal(0L, await ScalarAsync<long>(_shop.Server.Database, "SELECT count(*) FROM admin_log WHERE id > @before AND about IS NOT NULL", ("before", before))); // nothing typed gets into the log
        Assert.Equal((0, 0), await buyer.CrystalsAsync());
        Assert.Equal((0, 0), await child.CrystalsAsync());

        Task RefusedAsync(string proof, string why) => PurchaseDeskTests.RefusedAsync(_shop, browser, proof, why);
    }

    /// <summary>For the server's settings: nothing there gives a pull. Another stand-in, or another kind that nothing gives, goes in here.</summary>
    private static readonly (string, string) NothingGivesIt = NoPulls.Off;

    private const string Ungiven = "pull_1";

    [Fact]
    public async Task WhatNothingGivesStaysHeld()
    {
        await using var shop = await DeskServer.OwnAsync(postgres, null, NothingGivesIt);
        using var browser = await shop.Server.LoggedInAsync();
        using var buyer = await shop.BuyerAsync(country: "US"); // may buy what is random too, so only the goods are missing
        await RefusedAsync(shop, browser, await HeldAsync(shop, buyer, product: Ungiven), "held_no_goods");
    }

    /// <summary>The page says why, and a second one is not given, whichever way it came. Google's is not paid back by the button either.</summary>
    [Fact]
    public async Task WhatNobodyCanHaveTwiceStaysHeld()
    {
        const string Once = "starter_pack";
        using var browser = await _shop.Server.LoggedInAsync();
        using var buyer = await _shop.BuyerAsync();
        Assert.Equal(PurchaseOutcome.Given, (await buyer.DeliverAsync(await buyer.PayAsync(Once))).Outcome);
        var had = await buyer.CrystalsAsync();

        var second = _shop.Apple.Sell(Once, null, _shop.Now);
        Assert.Equal(PurchaseOutcome.Held, (await buyer.DeliverAsync(second)).Outcome);
        var row = Rows(Parts((await browser.GetAsync(Page)).Text)["Held purchases"]).Single(cells => string.Concat(cells).Contains(buyer.Id.ToString(), StringComparison.Ordinal));
        Assert.Contains("Held: the player has it already, and nobody can have two", row);
        await RefusedAsync(_shop, browser, second, "held_only_once");
        await RefusedAsync(_shop, browser, await HeldAsync(_shop, buyer, product: Once), "held_only_once");
        Assert.Equal(had, await buyer.CrystalsAsync());
        Assert.NotEqual("held_not_known", Game.Server.Admin.AdminWords.Reason("held_not_known"));
        Assert.NotEqual("held_only_once", Game.Server.Admin.AdminWords.Reason("held_only_once")); // a sentence and not the word
    }

    /// <summary>Refused with this word in the log, and the row of the payment is as it was.</summary>
    private static async Task RefusedAsync(PurchaseServer shop, AdminBrowser browser, string proof, string why)
    {
        var (id, begun) = (await IdAsync(shop, proof), await shop.Server.LogEndAsync());
        var row = await RowAsync();
        Assert.Equal(HttpStatusCode.Conflict, (await GiveAsync(browser, id)).Status);
        Assert.Equal([$"purchase.give false {why}"], await shop.Server.LogAsync(begun));
        Assert.Equal((row, 0L), (await RowAsync(), await ScalarAsync<long>(shop.Server.Database, "SELECT count(*) FROM purchase_closings c JOIN purchase_payments p USING (store, sandbox, key) WHERE p.id = @id", ("id", id))));

        Task<string> RowAsync() => ScalarAsync<string>(shop.Server.Database, "SELECT p::text FROM purchase_payments p WHERE id = @id AND step = 2", ("id", id));
    }

    [Fact]
    public async Task TestersAreLogged()
    {
        using var browser = await _shop.Server.LoggedInAsync();
        using var buyer = await _shop.BuyerAsync();
        var before = await _shop.Server.LogEndAsync();
        var test = _shop.Google.Sell("crystals_13", await buyer.StartAsync(), _shop.Now, sandbox: true);
        await Buyer.NotGoodAsync(() => buyer.DeliverAsync(test));

        Assert.Equal((HttpStatusCode.Redirect, Page), await MarkAsync(buyer.Id.ToString()) is var done ? (done.Status, done.Location) : default);
        Assert.Contains(buyer.Id.ToString(), Parts((await browser.GetAsync(Page)).Text)["Testers"]);
        Assert.Contains("is a tester already", (await MarkAsync(buyer.Id.ToString())).Text);
        Assert.Equal((PurchaseOutcome.Given, 26), await buyer.DeliverAsync(test) is var receipt ? (receipt.Outcome, receipt.Crystals) : default);

        Assert.Equal(HttpStatusCode.Redirect, (await EndAsync(buyer.Id)).Status);
        Assert.Equal(HttpStatusCode.Conflict, (await EndAsync(buyer.Id)).Status);
        await Buyer.NotGoodAsync(async () => await buyer.DeliverAsync(_shop.Google.Sell("crystals_13", await buyer.StartAsync(), _shop.Now, sandbox: true)));
        Assert.Equal((26, 0), await buyer.CrystalsAsync()); // what was given stays

        // Somebody who is not there, or not any more, cannot be marked. The mark goes with the account.
        using var gone = await _shop.BuyerAsync();
        await MarkAsync(gone.Id.ToString());
        Assert.True((await gone.Player.DeleteAsync(DeletionChoice.Now)).IsDone);
        Assert.Equal("", await gone.Player.RowAsync("purchase_testers"));
        Assert.Equal(HttpStatusCode.Conflict, (await MarkAsync(gone.Id.ToString())).Status);
        Assert.Equal(HttpStatusCode.Conflict, (await MarkAsync(Guid.NewGuid().ToString())).Status);
        Assert.Equal(
            ["tester.mark true", "tester.mark false tester_already", "tester.end true", "tester.end false no_tester", "tester.mark true", "tester.mark false no_player", "tester.mark false no_player"],
            await _shop.Server.LogAsync(before));
        Assert.Equal(3L, await ScalarAsync<long>(_shop.Server.Database, "SELECT count(*) FROM admin_log WHERE id > @before AND player_id = @me AND session_id IS NOT NULL", ("before", before), ("me", buyer.Id)));

        Task<AdminAnswer> MarkAsync(string typed) => browser.PostAsync(Page, "/Purchases?handler=mark", ("typed", typed));
        Task<AdminAnswer> EndAsync(Guid player) => browser.PostAsync(Page, "/Purchases?handler=end", ("player", player.ToString()));
    }

    /// <summary>Whose purchase it is decides, not whose phone brings it: a friend can bring the test of a tester, and a tester makes nobody else one.</summary>
    [Fact]
    public async Task TheOwnerIsTheTester()
    {
        using var browser = await _shop.Server.LoggedInAsync();
        using var tester = await _shop.BuyerAsync();
        using var friend = await _shop.BuyerAsync();
        Assert.Equal(HttpStatusCode.Redirect, (await browser.PostAsync(Page, "/Purchases?handler=mark", ("typed", tester.Id.ToString()))).Status);
        var (ofTester, ofFriend) = (_shop.Google.Sell("crystals_5", await tester.StartAsync("crystals_5"), _shop.Now, sandbox: true), _shop.Google.Sell("crystals_5", await friend.StartAsync("crystals_5"), _shop.Now, sandbox: true));
        await Buyer.NotGoodAsync(() => tester.DeliverAsync(ofFriend));
        Assert.Equal(PurchaseOutcome.OtherAccount, (await friend.DeliverAsync(ofTester)).Outcome);
        Assert.Equal(((10, 0), (0, 0)), (await tester.CrystalsAsync(), await friend.CrystalsAsync()));
    }

    /// <summary>What a store says about another purchase than the one asked for is no answer: nothing is given or closed for it.</summary>
    [Fact]
    public async Task AnAnswerAboutAnotherPurchaseIsNone()
    {
        await using var shop = await DeskServer.OwnAsync(postgres);
        using var browser = await shop.Server.LoggedInAsync();
        using var buyer = await shop.BuyerAsync();
        var held = await HeldAsync(shop, buyer);
        shop.Google.Mistakes = one => one with { Key = one.Key with { Key = "another" } };
        await RefusedAsync(shop, browser, held, "store_away");
        shop.Google.Mistakes = one => one with { Key = one.Key with { Key = "another" }, State = StoreState.Over };
        Assert.Contains("could not be asked", (await browser.PostAsync(Page, "/Purchases?handler=close", ("purchase", (await IdAsync(shop, held)).ToString()))).Text);
        Assert.Equal((1L, 0L), (await shop.CountAsync("purchase_payments"), await shop.CountAsync("refunds")));
    }

    /// <summary>Whoever looks at refunds that are not settled sees first what fails, then what only waits for its purchase.</summary>
    [Fact]
    public async Task WhatFailsStandsFirst()
    {
        await using var shop = await DeskServer.OwnAsync(postgres);
        await ExecuteAsync(shop.Server.Database,
            "INSERT INTO refunds (store, sandbox, key, id, share, said_at, turn, tries, next_at) SELECT 2, false, 'r' || i, gen_random_uuid(), 100000, now() - i * interval '1 day', 1, i % 4, now() + interval '1 day' FROM generate_series(1, 8) i");
        await using var scope = shop.Server.Services.CreateAsyncScope();
        var said = (await scope.ServiceProvider.GetRequiredService<SeenPurchases>().RefundsAsync(default)).Select(one => one.SaidAt).ToArray();
        Assert.Equal(await ScalarAsync<DateTime[]>(shop.Server.Database, "SELECT array_agg(said_at ORDER BY tries DESC, said_at) FROM refunds"), said.Select(at => at.UtcDateTime));
    }

    /// <summary>More purchases than fit on a page are gone through without a gap.</summary>
    [Fact]
    public async Task ManyPurchasesHaveMorePages()
    {
        using var buyer = await _shop.BuyerAsync();
        await ExecuteAsync(_shop.Server.Database,
            """
            INSERT INTO purchase_payments (store, sandbox, key, player_id, count_id, product, offer, pieces, step, cents, crystals, doubled, paid_at, booked_at)
            SELECT 1, false, @me || '.' || i, @me, gen_random_uuid(), 'p' || i, 'p' || i, 1, 1, i, 1, false, now() - interval '1 day', now() FROM generate_series(1, 120) i
            """, ("me", buyer.Id));
        await using var scope = _shop.Server.Services.CreateAsyncScope();
        var panel = scope.ServiceProvider.GetServices<Game.Server.Admin.IPlayerPanel>().Single(one => one.Title == "Purchases");
        var seen = new List<string>();
        for (long? before = long.MaxValue; before is { } place;)
        {
            var rows = await panel.ReadAsync(buyer.Id, place, default);
            Assert.True(rows.Rows.Count <= 50);
            seen.AddRange(rows.Rows.Select(row => row[2]));
            before = rows.OlderThan;
        }
        Assert.Equal((120, 120), (seen.Count, seen.Distinct().Count()));
    }

    /// <summary>Paid with an id that we never gave.</summary>
    private static async Task<string> HeldAsync(PurchaseServer shop, Buyer buyer, PurchaseStore store = PurchaseStore.Google, string product = "crystals_13")
    {
        var proof = shop.Store(store).Sell(product, Guid.NewGuid(), shop.Now);
        Assert.Equal(PurchaseOutcome.Held, (await buyer.DeliverAsync(proof)).Outcome);
        return proof;
    }

    private static Task<AdminAnswer> GiveAsync(AdminBrowser browser, Guid id) => browser.PostAsync(Page, "/Purchases?handler=give", ("purchase", id.ToString()));

    private static StoreKey KeyOf(PurchaseServer shop, string proof) => shop.Store(proof.Contains("Apple", StringComparison.Ordinal) ? PurchaseStore.Apple : PurchaseStore.Google).Of(proof).Key;

    private static Task<Guid> IdAsync(PurchaseServer shop, string proof) => ScalarAsync<Guid>(shop.Server.Database, "SELECT id FROM purchase_payments WHERE key = @key", ("key", KeyOf(shop, proof).Key));

    private static Task SayAsync(PurchaseServer shop, string proof, int share) =>
        shop.Server.Services.GetRequiredService<RefundJob>().SayAsync(StoreRefund.OfShare(KeyOf(shop, proof), share, shop.Now), default);

    /// <summary>The server settles by itself, a moment later.</summary>
    private static Task SettledAsync(PurchaseServer shop) => Data.Waits.UntilAsync(async () => await ScalarAsync<long>(shop.Server.Database,
        "SELECT count(*) FROM refunds JOIN purchase_payments p USING (store, sandbox, key) WHERE turn > done_turn AND p.step = 1") == 0, "a refund was not settled");

    /// <summary>One that breaks whenever it is settled.</summary>
    private static async Task FailingRefundAsync(PurchaseServer shop, string proof)
    {
        await ExecuteAsync(shop.Server.Database,
            """
            CREATE FUNCTION broken() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'broken'; END $$;
            CREATE TRIGGER broken BEFORE INSERT ON refund_parts FOR EACH ROW EXECUTE FUNCTION broken()
            """);
        await SayAsync(shop, proof, 100_000);
        await Data.Waits.UntilAsync(() => Task.FromResult(shop.Log.Lines.Any(line => line.Contains("could not be settled", StringComparison.Ordinal))), "the refund did not fail");
    }

    private static Dictionary<string, string> Parts(string page) => page.Split("<h2>").Skip(1).Select(part => part.Split("</h2>", 2)).ToDictionary(part => part[0], part => part[1]);

    private static string Squeeze(string html) => Between().Replace(html, "><");

    /// <summary>The cells of each row, without the head.</summary>
    private static string[][] Rows(string part) => [.. Row().Matches(part).Select(row => Cell().Matches(row.Value).Select(cell => cell.Groups[1].Value.Trim()).ToArray()).Where(cells => cells.Length > 0)];

    /// <summary>One try or more: the job may look once more when the time of the test has moved.</summary>
    [GeneratedRegex(@"Not settled after (1 try|\d+ tries)\. The next one: 2026-12-\d\d \d\d:\d\d:\d\d UTC")]
    private static partial Regex NotSettled();

    [GeneratedRegex(@">\s+<")]
    private static partial Regex Between();

    [GeneratedRegex("<tr>.*?</tr>", RegexOptions.Singleline)]
    private static partial Regex Row();

    [GeneratedRegex("<td>(.*?)</td>", RegexOptions.Singleline)]
    private static partial Regex Cell();
}
