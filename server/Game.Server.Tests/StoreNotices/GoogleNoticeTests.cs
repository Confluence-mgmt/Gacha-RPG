using System.Text.Json.Nodes;
using Game.Contracts;
using Game.Server.StoreNotices;
using Game.Server.Tests.Purchases;
using Game.Server.Tests.StoreGoogle;
using Microsoft.Extensions.DependencyInjection;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.StoreNotices;

[Collection(ServerTests.Name)]
public sealed class GoogleNoticeTests(PostgresFixture postgres)
{
    /// <summary>A notice says anything it likes. What counts is what Google says when we ask.</summary>
    [Fact]
    public async Task OnlyAHint()
    {
        await using var shop = await NoticeShop.StartAsync(postgres);
        using var buyer = await shop.Shop.BuyerAsync();
        // Paid in cash, says the notice. It waits, says Google.
        var token = await shop.PayGoogleAsync(buyer, state: "PENDING");
        await TellAsync(StandInGoogle.Bought(token, 1, shop.Now));
        await NoticeShop.HasAsync(buyer, 0, 499);
        Assert.True((await buyer.OfferAsync()).Waits); // that much is known now, without the app
        // The other way round: cancelled, says the notice, and it was paid at the kiosk, with the app closed.
        shop.Now += TimeSpan.FromHours(40);
        shop.Google.Pays(token, shop.Now);
        await TellAsync(StandInGoogle.Bought(token, 2, shop.Now));
        await NoticeShop.HasAsync(buyer, 26, 499);
        await shop.Shop.AllToldAsync();
        Assert.True(shop.Google.Of(token).Consumed);
        // Voided, says the notice, and Google knows of no refund.
        await TellAsync(StandInGoogle.Voided(token, "GPA.1", 1, shop.Now));
        await NoticeShop.HasAsync(buyer, 26, 499);
        shop.Now += TimeSpan.FromMinutes(1);
        shop.Google.Refund(token, shop.Now);
        await TellAsync(StandInGoogle.Voided(token, "GPA.1", 1, shop.Now));
        await NoticeShop.HasAsync(buyer, 0, 0);

        // A token that nobody sold: Google is asked, and nothing happens.
        var before = await shop.Shop.CountAsync("purchase_payments");
        await TellAsync(StandInGoogle.Bought("made-up", 1, shop.Now));
        Assert.Equal((1, before), (shop.Google.Count("look", "made-up"), await shop.Shop.CountAsync("purchase_payments")));

        async Task TellAsync(JsonNode says)
        {
            shop.Google.Tell(says);
            Assert.Equal(1, await shop.Fetch.RunOnceAsync(default));
            await shop.SettleAsync();
        }
    }

    /// <summary>Google keeps a notice until we say that we have it, and we say so only when it is kept.</summary>
    [Fact]
    public async Task KeptBeforeGoogleHearsOfIt()
    {
        await using var shop = await NoticeShop.StartAsync(postgres);
        await using var second = await PurchaseServer.OwnAsync(postgres, shop.Shop.Server.Database, NoticeShop.SettingsOf(shop.Apple, shop.Google));
        using var buyer = await shop.Shop.BuyerAsync();
        var token = await shop.PayGoogleAsync(buyer);
        shop.Google.Tell(StandInGoogle.Bought(token, 1, shop.Now));
        await ExecuteAsync(shop.Shop.Server.Database, "ALTER TABLE store_notices RENAME TO gone");
        await Assert.ThrowsAsync<Npgsql.PostgresException>(() => shop.Fetch.RunOnceAsync(default));
        await ExecuteAsync(shop.Shop.Server.Database, "ALTER TABLE gone RENAME TO store_notices");
        Assert.Equal((1, 0), (shop.Google.Waiting, shop.Google.Calls.Count(call => call == "ack ")));

        // Our "we have it" gets lost, so it comes again, to both servers.
        shop.Google.Before = async (what, http) => what == "ack" && await StandInGoogle.NoAsync(http, 503, "backendError");
        foreach (var server in new[] { shop.Shop, second })
            await Assert.ThrowsAnyAsync<Game.Server.StoreGoogle.GoogleTroubleException>(() => server.Server.Services.GetRequiredService<GoogleNoticeJob>().RunOnceAsync(default));
        shop.Google.Before = null;
        Assert.Equal(1, await shop.Fetch.RunOnceAsync(default));
        Assert.Equal((0, 1), (shop.Google.Waiting, await shop.CountAsync()));
        await shop.SettleAsync();
        await NoticeShop.HasAsync(buyer, 26, 499);
    }

    [Fact]
    public async Task KeepsWhatItDoesNotKnow()
    {
        await using var shop = await NoticeShop.StartAsync(postgres);
        shop.Google.Page = 3;
        shop.Google.Tell(StandInGoogle.Notice(shop.Now, "testNotification", new() { ["version"] = "1.0" }));
        shop.Google.Tell(StandInGoogle.Notice(shop.Now, "somethingNewNotification", new() { ["purchaseToken"] = "nobodys" }));
        shop.Google.Tell(StandInGoogle.Notice(shop.Now, "oneTimeProductNotification", new() { ["purchaseToken"] = new string('a', 2000), ["notificationType"] = "1" }));
        shop.Google.Tell(StandInGoogle.Notice(shop.Now, "oneTimeProductNotification", new() { ["purchaseToken"] = 7 }));
        shop.Google.Tell(new JsonObject { ["packageName"] = "com.example.other" });
        shop.Google.Tell(new JsonArray());
        shop.Google.TellRaw("not base64!");
        shop.Google.TellRaw("");
        Assert.Equal(8, await shop.Fetch.RunOnceAsync(default));
        await shop.SettleAsync();
        Assert.Equal((0, 8), (shop.Google.Waiting, await shop.CountAsync()));
        Assert.Equal("one_time_0 one_time_1 other_app somethingNewNotification strange strange strange testNotification",
            await ScalarAsync<string>(shop.Shop.Server.Database, "SELECT string_agg(kind, ' ' ORDER BY kind) FROM store_notices"));
        Assert.Equal(1, shop.Google.Count("look", "nobodys"));
    }

    /// <summary>A purchase that we booked and that Google suddenly does not know: that is money, so it is never dropped in silence.</summary>
    [Fact]
    public async Task ABookedOneThatGoogleForgotStaysOpen()
    {
        await using var shop = await NoticeShop.StartAsync(postgres);
        using var buyer = await shop.Shop.BuyerAsync();
        var token = await shop.PayGoogleAsync(buyer);
        await buyer.DeliverAsync(token, PurchaseStore.Google);
        await shop.Shop.AllToldAsync();
        shop.Google.Before = async (what, http) => what == "look" && await StandInGoogle.NoAsync(http, 410, "purchaseTokenNoLongerValid");
        shop.Google.Tell(StandInGoogle.Voided(token, "GPA.1", 1, shop.Now));
        await shop.Fetch.RunOnceAsync(default);
        await Data.Waits.UntilAsync(() => Task.FromResult(shop.Google.Count("look", token) > 1), "the question");
        await shop.Notices.RunOnceAsync(default);
        Assert.Equal(1, await shop.OpenAsync());
        shop.Google.Before = null;
        shop.Google.Refund(token, shop.Now);
        await shop.SettleAsync();
        await NoticeShop.HasAsync(buyer, 0, 0);
    }
}
