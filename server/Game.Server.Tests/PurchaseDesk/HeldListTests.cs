using System.Net;
using System.Text.RegularExpressions;
using Game.Contracts;
using Game.Server.Purchases;
using Game.Server.Tests.Admin;
using Game.Server.Tests.Purchases;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.PurchaseDesks;

[Collection(ServerTests.Name)]
public sealed partial class HeldListTests(PostgresFixture postgres)
{
    private const string Page = "/Purchases";

    /// <summary>More than fit on a page, some of one moment: the newest first, each once, also when one is given while support reads.</summary>
    [Fact]
    public async Task TheNewestFirstInPages()
    {
        await using var shop = await DeskServer.OwnAsync(postgres);
        using var buyer = await shop.BuyerAsync();
        await ExecuteAsync(shop.Server.Database,
            """
            INSERT INTO purchase_payments (store, sandbox, key, player_id, product, pieces, step, reason, cents, crystals, doubled, paid_at, booked_at)
            SELECT 1, false, 'many.' || i, @me, 'p' || i, 1, 2, 2, 499, 0, false, now() - (i / 7) * interval '1 minute', now() FROM generate_series(1, 120) i
            """, ("me", buyer.Id));
        using var browser = await shop.Server.LoggedInAsync();
        var (seen, page, pages) = (new List<string>(), Page, 0);
        while (page != null)
        {
            var part = HeldPart((await browser.GetAsync(page)).Text);
            var ids = Purchase().Matches(part).Select(match => match.Groups[1].Value).Distinct().ToArray();
            Assert.InRange(ids.Length, 1, 50);
            seen.AddRange(ids);
            page = Older().Match(part) is { Success: true } older ? older.Groups[1].Value : null;
            pages++;
            // The last one of this page is no longer held when the next one is asked for.
            await ExecuteAsync(shop.Server.Database, "UPDATE purchase_payments SET closed_at = now() WHERE id = @id", ("id", Guid.Parse(ids[^1])));
        }
        Assert.Equal((3, 120, 120), (pages, seen.Count, seen.Distinct().Count()));
        Assert.Equal(await ScalarAsync<Guid[]>(shop.Server.Database, "SELECT array_agg(id ORDER BY paid_at DESC, id DESC) FROM purchase_payments"), seen.Select(Guid.Parse));

        // An address that somebody made up begins at the newest.
        foreach (var strange in new[] { Guid.NewGuid().ToString(), "x" })
            Assert.Contains($"value=\"{seen[0]}\"", HeldPart((await browser.GetAsync($"{Page}?after={strange}")).Text));
    }

    [Theory]
    [InlineData(PurchaseStore.Apple)]
    [InlineData(PurchaseStore.Google)]
    public async Task OneThatIsOverIsClosed(PurchaseStore name)
    {
        await using var shop = await DeskServer.OwnAsync(postgres);
        using var buyer = await shop.BuyerAsync();
        using var browser = await shop.Server.LoggedInAsync();
        var store = shop.Store(name);
        var held = store.Sell("crystals_13", Guid.NewGuid(), shop.Now);
        Assert.Equal(PurchaseOutcome.Held, (await buyer.DeliverAsync(held)).Outcome);
        var id = await ScalarAsync<Guid>(shop.Server.Database, "SELECT id FROM purchase_payments WHERE key = @key", ("key", store.Of(held).Key.Key));

        // Only when the store says so.
        await IsRefusedAsync("held_still_paid", "The store says that this is paid");
        store.Before = (what, _) => what == "check" ? throw new HttpRequestException("503") : Task.CompletedTask;
        await IsRefusedAsync("store_away", "could not be asked");
        store.Before = null;
        Assert.Contains(id.ToString(), HeldPart((await browser.GetAsync(Page)).Text));

        store.Now(held, one => one with { State = StoreState.Over });
        var before = await shop.Server.LogEndAsync();
        Assert.Equal(HttpStatusCode.OK, (await CloseAsync()).Status);
        Assert.Equal(["purchase.close true store_over"], await shop.Server.LogAsync(before));
        Assert.Equal(buyer.Id, await ScalarAsync<Guid>(shop.Server.Database, "SELECT player_id FROM admin_log WHERE id > @before AND about = @id AND session_id IS NOT NULL", ("before", before), ("id", id)));
        var page = (await browser.GetAsync(Page)).Text;
        Assert.DoesNotContain(id.ToString(), page);
        Assert.DoesNotContain("Nothing to take", page); // nor does its refund stand among those that somebody has to settle
        Assert.Contains("Closed by support, the money went back. It was held: it names a start that we never gave", (await browser.FindAsync(buyer.Id.ToString())).Text);
        await IsRefusedAsync("not_held", "not held any more");
        // The player reads it too, and the phone that brings it again changes nothing.
        await buyer.DeliverAsync(held);
        Assert.Equal((MyPurchaseState.Held, MyRefund.All), Assert.Single((await buyer.Purchases.GetMyPurchases(new())).Purchases) is var mine ? (mine.State, mine.Refund) : default);
        Assert.DoesNotContain(id.ToString(), (await browser.GetAsync(Page)).Text);

        // The store takes the refund back: it is judged anew, and is here again for somebody to look at, with a line that calls.
        var calls = Critical();
        store.Now(held, one => one with { State = StoreState.Paid });
        Assert.Equal(PurchaseOutcome.Held, (await buyer.DeliverAsync(held)).Outcome);
        Assert.Contains(id.ToString(), HeldPart((await browser.GetAsync(Page)).Text));
        Assert.Equal(calls + 1, Critical());
        Assert.Equal(HttpStatusCode.OK, (await browser.PostAsync(Page, "/Purchases?handler=give", ("purchase", id.ToString()))).Status);
        Assert.Equal((26, 0), await buyer.CrystalsAsync());
        await IsRefusedAsync("not_held", "not held any more"); // what was given is never closed

        int Critical() => shop.Log.Lines.Count(line => line.StartsWith("Critical", StringComparison.Ordinal) && line.Contains("Somebody has to look at it", StringComparison.Ordinal));

        Task<AdminAnswer> CloseAsync() => browser.PostAsync(Page, "/Purchases?handler=close", ("purchase", id.ToString()));

        async Task IsRefusedAsync(string why, string says)
        {
            var begun = await shop.Server.LogEndAsync();
            var answer = await CloseAsync();
            Assert.Equal(HttpStatusCode.Conflict, answer.Status);
            Assert.Contains(says, answer.Text);
            Assert.Equal([$"purchase.close false {why}"], await shop.Server.LogAsync(begun));
        }
    }

    /// <summary>One that the store forgot can go too, and the log says which of the two it was. Nothing made up is closed.</summary>
    [Fact]
    public async Task WhatTheStoreForgotAndWhatIsNotThere()
    {
        await using var shop = await DeskServer.OwnAsync(postgres);
        using var buyer = await shop.BuyerAsync();
        using var browser = await shop.Server.LoggedInAsync();
        await ExecuteAsync(shop.Server.Database,
            "INSERT INTO purchase_payments (store, sandbox, key, player_id, product, pieces, step, reason, cents, crystals, doubled, paid_at, booked_at) VALUES (2, false, 'forgotten', @me, 'p', 1, 2, 2, 499, 0, false, now(), now())", ("me", buyer.Id));
        var id = await ScalarAsync<Guid>(shop.Server.Database, "SELECT id FROM purchase_payments");
        var before = await shop.Server.LogEndAsync();
        foreach (var (purchase, status) in new[] { (id.ToString(), HttpStatusCode.OK), (Guid.NewGuid().ToString(), HttpStatusCode.Conflict), ("x", HttpStatusCode.Conflict) })
            Assert.Equal(status, (await browser.PostAsync(Page, "/Purchases?handler=close", ("purchase", purchase))).Status);
        Assert.Equal(["purchase.close true store_forgot", "purchase.close false no_purchase", "purchase.close false no_purchase"], await shop.Server.LogAsync(before));
        // The database lets nobody close what was given.
        await Assert.ThrowsAsync<Npgsql.PostgresException>(() => ExecuteAsync(shop.Server.Database, "UPDATE purchase_payments SET step = 3"));
    }

    /// <summary>
    /// While the store is asked somebody else gives it, or closes it: then nothing is closed, and the word and the moment of the first one stay.
    /// </summary>
    [Theory]
    [InlineData("UPDATE purchase_payments SET closed_at = '2027-01-01Z', closed_why = 1")]
    [InlineData("UPDATE purchase_payments SET step = 3, closed_at = NULL")]
    public async Task OnlyWhatIsStillOpenIsClosed(string meanwhile)
    {
        await using var shop = await DeskServer.OwnAsync(postgres);
        using var buyer = await shop.BuyerAsync();
        using var browser = await shop.Server.LoggedInAsync();
        var held = shop.Google.Sell("crystals_13", Guid.NewGuid(), shop.Now);
        await buyer.DeliverAsync(held);
        shop.Google.Forget(held);
        var id = await ScalarAsync<Guid>(shop.Server.Database, "SELECT id FROM purchase_payments");
        shop.Google.Before = (what, _) => what == "check" ? ExecuteAsync(shop.Server.Database, meanwhile) : Task.CompletedTask;
        var before = await shop.Server.LogEndAsync();
        Assert.Equal(HttpStatusCode.Conflict, (await browser.PostAsync(Page, "/Purchases?handler=close", ("purchase", id.ToString()))).Status);
        Assert.Equal(["purchase.close false not_held"], await shop.Server.LogAsync(before));
        Assert.Equal(1, await shop.CountAsync("purchase_payments WHERE closed_at = '2027-01-01Z' AND closed_why = 1 OR step = 3 AND closed_at IS NULL"));
    }

    private static string HeldPart(string page) => page.Split("<h2>Held purchases</h2>")[1].Split("<h2>")[0];

    [GeneratedRegex("name=\"purchase\" value=\"([^\"]+)\"")]
    private static partial Regex Purchase();

    [GeneratedRegex("href=\"([^\"]+)\">Older ones")]
    private static partial Regex Older();
}
