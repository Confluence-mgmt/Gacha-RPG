using System.Net;
using Game.Contracts;
using Game.Server.Tests.Admin;
using Game.Server.Tests.StoreGoogle;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.PurchaseDesks;

/// <summary>The page of support with our real code for Google, and a stand-in for Google behind the wire.</summary>
[Collection(ServerTests.Name)]
public sealed class GoogleDeskTests(PostgresFixture postgres)
{
    /// <summary>Support gives a held one of which Google has paid one piece of three back: the player gets the rest, and that piece if the refund is taken back.</summary>
    [Fact]
    public async Task SupportGivesWhatIsStillPaid()
    {
        await using var shop = await GoogleShop.OwnAsync(postgres, ("Admin:Secret", AdminServer.Secret), ("Admin:Port", "0"), ("Admin:LoginTries", "1000"));
        using var browser = await shop.Shop.Server.LoggedInAsync();
        using var buyer = await shop.Shop.BuyerAsync();
        var held = shop.Google.Sell("crystals_13", Guid.NewGuid(), shop.Shop.Now, quantity: 3);
        Assert.Equal(PurchaseOutcome.Held, (await GoogleShop.DeliverAsync(buyer, held)).Outcome);
        shop.Google.Refund(held, shop.Shop.Now, left: 2);
        shop.Shop.Now += TimeSpan.FromMinutes(1);
        var id = await ScalarAsync<Guid>(shop.Shop.Server.Database, "SELECT id FROM purchase_payments WHERE player_id = @me", ("me", buyer.Id));
        Assert.Equal(HttpStatusCode.OK, (await browser.PostAsync("/Purchases", "/Purchases?handler=give", ("purchase", id.ToString()))).Status);
        await Data.Waits.UntilAsync(async () => await buyer.CrystalsAsync() == (52 - 17, 0), "two of three pieces");
        shop.Google.Restore(held);
        shop.Shop.Now += TimeSpan.FromMinutes(1);
        await GoogleShop.DeliverAsync(buyer, held);
        await Data.Waits.UntilAsync(async () => await buyer.CrystalsAsync() == (52, 0), "the third");
    }

    [Fact]
    public async Task GoogleIsAskedForReceiptsAndHeldOnes()
    {
        await using var shop = await GoogleShop.OwnAsync(postgres, ("Admin:Secret", AdminServer.Secret), ("Admin:Port", "0"), ("Admin:LoginTries", "1000"));
        using var browser = await shop.Shop.Server.LoggedInAsync();
        using var buyer = await shop.Shop.BuyerAsync();
        var held = shop.Google.Sell("crystals_13", Guid.NewGuid(), shop.Shop.Now);
        Assert.Equal(PurchaseOutcome.Held, (await GoogleShop.DeliverAsync(buyer, held)).Outcome);

        var receipt = (string)shop.Google.OrderOf(held)["orderId"]!;
        var found = await FindAsync(receipt);
        Assert.Equal(HttpStatusCode.OK, found.Status);
        Assert.Contains("it names a start that we never gave", found.Text.Split("Held purchases")[0]);
        Assert.DoesNotContain(WebUtility.HtmlEncode(held), found.Text);
        Assert.Contains("does not know this order number", (await FindAsync("GPA.9999-9999-9999-99999")).Text);
        Assert.Contains("the app never brought it here", (await FindAsync((string)shop.Google.OrderOf(shop.Google.Sell("crystals_5", null, shop.Shop.Now))["orderId"]!)).Text);
        shop.Google.OrderOf(held).Remove("purchaseToken");
        Assert.Contains("could not be asked just now", (await FindAsync(receipt)).Text);
        shop.Google.Before = (what, http) => what == "order" ? StandInGoogle.NoAsync(http, 503, "backendError") : Task.FromResult(false);
        Assert.Contains("could not be asked just now", (await FindAsync(receipt)).Text);

        var id = await ScalarAsync<Guid>(shop.Shop.Server.Database, "SELECT id FROM purchase_payments WHERE player_id = @me", ("me", buyer.Id));
        Assert.Equal(HttpStatusCode.OK, (await browser.PostAsync("/Purchases", "/Purchases?handler=give", ("purchase", id.ToString()))).Status);
        await shop.ToldAsync(buyer);
        Assert.Equal((26, 0), await buyer.CrystalsAsync());
        Assert.True(shop.Google.Of(held).Consumed);

        Task<AdminAnswer> FindAsync(string order) => browser.PostAsync("/Purchases", "/Purchases?handler=find", ("order", order));
    }
}
