using System.Net;
using Game.Contracts;
using Game.Server.Admin;
using Game.Server.Purchases;
using Game.Server.Refunds;
using Game.Server.Tests.Admin;
using Game.Server.Tests.Packs;
using Game.Server.Tests.Purchases;
using Microsoft.Extensions.DependencyInjection;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.PurchaseDesks;

/// <summary>What support reads fits what happened: whoever answers a player goes by it.</summary>
[Collection(ServerTests.Name)]
public sealed class DeskWordsTests(DeskServer desk, PostgresFixture postgres) : IClassFixture<DeskServer>
{
    private readonly PurchaseServer _shop = desk.Shop;

    /// <summary>It was held for another reason, and then the account went. Support is told that, before a tap and after one.</summary>
    [Fact]
    public async Task ADeletedAccount()
    {
        using var browser = await _shop.Server.LoggedInAsync();
        using var buyer = await _shop.BuyerAsync();
        var (id, _) = await HeldAsync(_shop, buyer);
        Assert.True((await buyer.Player.DeleteAsync(DeletionChoice.Now)).IsDone);

        var row = RowOf((await browser.GetAsync("/Purchases")).Text, buyer);
        Assert.Contains("Held: it names a start that we never gave. The account was deleted since", row);
        Assert.DoesNotContain("handler=give", row);
        Assert.Contains("handler=close", row);
        var before = await _shop.Server.LogEndAsync();
        var answer = await GiveAsync(browser, id);
        Assert.Equal(HttpStatusCode.Conflict, answer.Status);
        Assert.Contains("This account was deleted", answer.Text);
        Assert.DoesNotContain("All players", answer.Text); // those are the words of the page for gifts
        Assert.Equal(["purchase.give false held_account_gone"], await _shop.Server.LogAsync(before));
    }

    /// <summary>The connection is gone in the middle. Nobody is told that it was given or that nothing happened, but where to look.</summary>
    [Fact]
    public async Task ACrash()
    {
        await using var shop = await DeskServer.OwnAsync(postgres);
        using var browser = await shop.Server.LoggedInAsync();
        using var buyer = await shop.BuyerAsync();
        var (id, _) = await HeldAsync(shop, buyer);
        await ExecuteAsync(shop.Server.Database,
            """
            CREATE FUNCTION crash() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN PERFORM pg_terminate_backend(pg_backend_pid()); PERFORM pg_sleep(1); RETURN NULL; END $$;
            CREATE TRIGGER crash AFTER INSERT OR UPDATE ON purchase_closings FOR EACH STATEMENT EXECUTE FUNCTION crash()
            """);
        await BrokenAsync();
        // And a fault of ours, which no repeat cures.
        await ExecuteAsync(shop.Server.Database, "DROP TRIGGER crash ON purchase_closings; CREATE OR REPLACE FUNCTION crash() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'broken'; END $$; CREATE TRIGGER crash AFTER INSERT ON purchase_closings FOR EACH STATEMENT EXECUTE FUNCTION crash()");
        await BrokenAsync();
        await ExecuteAsync(shop.Server.Database, "DROP TRIGGER crash ON purchase_closings");
        Assert.Contains("with 26 crystals", (await GiveAsync(browser, id)).Text);

        async Task BrokenAsync()
        {
            var before = await shop.Server.LogEndAsync();
            var answer = await GiveAsync(browser, id);
            Assert.Equal(HttpStatusCode.Conflict, answer.Status);
            Assert.Contains("Look for it below", answer.Text);
            Assert.Contains("handler=give", RowOf(answer.Text, buyer)); // and there it is, still held
            Assert.Equal(["purchase.give false held_broke"], await shop.Server.LogAsync(before));
            Assert.Equal((0, 0), await buyer.CrystalsAsync());
        }
    }

    /// <summary>The store told of a refund long before support gives it: all of it, then there is nothing to give; or a part, then that share goes again.</summary>
    [Fact]
    public async Task ARefundThatWasKnownBefore()
    {
        using var browser = await _shop.Server.LoggedInAsync();
        using var buyer = await _shop.BuyerAsync();
        var (id, proof) = await HeldAsync(_shop, buyer);
        await KnownAsync(proof, 100_000);
        _shop.Google.Now(proof, one => one with { State = StoreState.Over });
        Assert.Contains("$4.99", RowOf((await browser.GetAsync("/Purchases")).Text, buyer));
        var answer = await GiveAsync(browser, id);
        Assert.Contains("the money went back. So there is nothing to give, and it can be closed", answer.Text);

        using var other = await _shop.BuyerAsync();
        (id, proof) = await HeldAsync(_shop, other);
        await KnownAsync(proof, 50_000);
        _shop.Google.Now(proof, one => one with { PaidBack = 50_000 });
        answer = await GiveAsync(browser, id);
        Assert.Contains("with 26 crystals", answer.Text);
        Assert.Contains("paid a part of the money back before, so that share of it goes again", answer.Text);
        await Data.Waits.UntilAsync(async () => await other.CrystalsAsync() == (13, 0), "the share");

        // Nothing of the kind is said where nothing went back.
        using var third = await _shop.BuyerAsync();
        (id, _) = await HeldAsync(_shop, third);
        Assert.DoesNotContain("a part of the money", (await GiveAsync(browser, id)).Text);

        Task KnownAsync(string of, int share) => _shop.Server.Services.GetRequiredService<RefundJob>().SayAsync(StoreRefund.OfShare(_shop.Google.Of(of).Key, share, _shop.Now), default);
    }

    /// <summary>A pull that was rolled is no gift of 0 crystals.</summary>
    [Fact]
    public async Task APullIsCalledAPull()
    {
        await using var shop = await DeskServer.OwnAsync(postgres);
        using var browser = await shop.Server.LoggedInAsync();
        using var buyer = await shop.BuyerAsync();
        // Held, because the store called it something else for a moment.
        var id = await buyer.StartAsync("pull_11");
        var proof = shop.Google.Sell("nothing_we_sell", id, shop.Now);
        Assert.Equal(PurchaseOutcome.Held, (await buyer.DeliverAsync(proof)).Outcome);
        shop.Google.Now(proof, one => one with { Product = "pull_11" });
        var answer = await GiveAsync(browser, await IdAsync(shop, buyer));
        Assert.Contains("It was given: 11 pulls.", answer.Text);
        Assert.DoesNotContain("0 crystals", answer.Text);
        Assert.Single((await buyer.Player.Phone.Service<IDirectPullService>().GetDirectPulls()).Waiting);
        Assert.Contains("<td>11 pulls</td>", (await browser.FindAsync(buyer.Id.ToString())).Text);
        Assert.Contains("Given, 11 pulls", (await browser.PostAsync("/Purchases", "/Purchases?handler=find", ("order", shop.Google.Receipt(proof)))).Text);
        await buyer.DeliverAsync(shop.Google.Sell("pull_1", await buyer.StartAsync("pull_1"), shop.Now));
        Assert.Contains("<td>1 pull</td>", (await browser.FindAsync(buyer.Id.ToString())).Text);
    }

    /// <summary>Whoever has not said an age yet is not somebody who may not: support waits, and reads so in the list and after the tap.</summary>
    [Fact]
    public async Task NotKnownYet()
    {
        using var browser = await _shop.Server.LoggedInAsync();
        using var player = new Privacy.PrivacyPlayer(_shop.Server, await _shop.Server.NewPlayerAsync());
        using var buyer = new Buyer(_shop, player);
        Assert.Equal(PurchaseOutcome.Held, (await buyer.DeliverAsync(_shop.Google.Sell("crystals_5", null, _shop.Now))).Outcome);
        var row = RowOf((await browser.GetAsync("/Purchases")).Text, buyer);
        Assert.Contains("the player has not said an age or a country yet. It is settled with the answer", row);
        Assert.DoesNotContain("may not buy", row);
        var before = await _shop.Server.LogEndAsync();
        var answer = await GiveAsync(browser, await IdAsync(_shop, buyer));
        Assert.Contains("has not said an age or a country yet", answer.Text);
        Assert.Contains("Nobody has to do anything", answer.Text);
        Assert.Equal(["purchase.give false held_not_known"], await _shop.Server.LogAsync(before));
    }

    /// <summary>Which word of the store is the newest goes by the clock of the database. By that of this server, which is behind, the refund that it hears of would be older than the one it knows.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AWrongClockHearsTheStoreAllTheSame(bool bySupport)
    {
        await using var shop = await DeskServer.OwnAsync(postgres);
        using var buyer = await shop.BuyerAsync();
        var (id, proof) = await HeldAsync(shop, buyer);
        var job = shop.Server.Services.GetRequiredService<RefundJob>();
        await job.SayAsync(StoreRefund.OfShare(shop.Google.Of(proof).Key, 20_000, await shop.Server.Services.GetRequiredService<StoreMoments>().NowAsync(default)), default);
        shop.Google.Now(proof, one => one with { PaidBack = 50_000 });
        shop.Now += TimeSpan.FromSeconds(1);
        shop.Server.Services.GetRequiredService<Daily.DailyKnobs>().Off = TimeSpan.FromSeconds(-20); // only this server's, not the database's
        if (bySupport)
        {
            using var browser = await shop.Server.LoggedInAsync();
            await GiveAsync(browser, id);
        }
        else await buyer.DeliverAsync(proof);
        Assert.Equal(50_000, await ScalarAsync<int>(shop.Server.Database, "SELECT share FROM refunds"));
    }

    /// <summary>
    /// The store forgot it. That is no refund: neither support nor the player reads of one, the row says so for ever, and one that a server from before 0050 has
    /// closed says only what is known. If the store told of the refund before it forgot, that word stands.
    /// </summary>
    [Fact]
    public async Task ForgottenIsNotRefunded()
    {
        await using var shop = await DeskServer.OwnAsync(postgres);
        using var browser = await shop.Server.LoggedInAsync();
        using var buyer = await shop.BuyerAsync();
        var (id, proof) = await HeldAsync(shop, buyer);
        var forgotten = shop.Google.Forget(proof);
        var done = (await CloseAsync(id)).Text;
        Assert.Contains("It was closed. Nothing was given. The store does not know this purchase any more, and nobody has said that money went back", done);
        Assert.DoesNotContain("the store has paid the money back", done);
        var page = (await browser.FindAsync(buyer.Id.ToString())).Text;
        Assert.Contains("Closed by support, the store does not know it any more. Nobody said that money went back. It was held: it names a start that we never gave", page);
        Assert.DoesNotContain("the money went back. It was held", page);
        Assert.Equal((MyPurchaseState.Forgotten, MyRefund.None), await MineAsync());
        Assert.Equal(0, await shop.CountAsync("refunds"));

        // The store remembers it: held again, and nothing of the old word is left.
        shop.Google.Knows(proof, forgotten);
        Assert.Equal(PurchaseOutcome.Held, (await buyer.DeliverAsync(proof)).Outcome);
        Assert.Equal((MyPurchaseState.Held, MyRefund.None), await MineAsync());
        Assert.Equal(1, await shop.CountAsync("purchase_payments WHERE closed_at IS NULL AND closed_why IS NULL"));

        // Closed by an old server.
        await ExecuteAsync(shop.Server.Database, "UPDATE purchase_payments SET closed_at = now()");
        page = (await browser.FindAsync(buyer.Id.ToString())).Text;
        Assert.Contains("Closed by support. It was held", page);
        Assert.Equal(MyPurchaseState.Held, (await MineAsync()).State);
        await ExecuteAsync(shop.Server.Database, "UPDATE purchase_payments SET closed_at = NULL");

        // Refunded first, and then forgotten.
        await shop.RefundAsync(proof, 100_000);
        shop.Google.Forget(proof);
        await CloseAsync(id);
        Assert.Equal((MyPurchaseState.Held, MyRefund.All), await MineAsync());

        Task<AdminAnswer> CloseAsync(Guid which) => browser.PostAsync("/Purchases", "/Purchases?handler=close", ("purchase", which.ToString()));
        async Task<(MyPurchaseState State, MyRefund Refund)> MineAsync() => Assert.Single((await buyer.Purchases.GetMyPurchases(new())).Purchases) is var mine ? (mine.State, mine.Refund) : default;
    }

    private static string RowOf(string page, Buyer buyer) => page.Split("<h2>Held purchases</h2>")[1].Split("<h2>")[0].Split("<tr>").Single(row => row.Contains(buyer.Id.ToString(), StringComparison.Ordinal));

    private static async Task<(Guid Id, string Proof)> HeldAsync(PurchaseServer shop, Buyer buyer)
    {
        var proof = shop.Google.Sell("crystals_13", Guid.NewGuid(), shop.Now);
        Assert.Equal(PurchaseOutcome.Held, (await buyer.DeliverAsync(proof)).Outcome);
        return (await IdAsync(shop, buyer), proof);
    }

    private static Task<Guid> IdAsync(PurchaseServer shop, Buyer buyer) => ScalarAsync<Guid>(shop.Server.Database, "SELECT id FROM purchase_payments WHERE player_id = @me AND step = 2", ("me", buyer.Id));

    private static Task<AdminAnswer> GiveAsync(AdminBrowser browser, Guid id) => browser.PostAsync("/Purchases", "/Purchases?handler=give", ("purchase", id.ToString()));
}
