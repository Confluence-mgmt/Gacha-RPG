using System.Text.Json.Nodes;
using Game.Contracts;
using Game.Server.StoreNotices;
using Game.Server.Tests.Purchases;
using Game.Server.Tests.StoreApple;
using Game.Server.Tests.StoreGoogle;
using Microsoft.Extensions.DependencyInjection;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.StoreNotices;

/// <summary>No notice reaches us in here. The job finds out all the same.</summary>
[Collection(ServerTests.Name)]
public sealed class CatchUpTests(PostgresFixture postgres)
{
    [Fact]
    public async Task FindsWhatWasLost()
    {
        await using var shop = await NoticeShop.StartAsync(postgres);
        (shop.Apple.Page, shop.Google.Page) = (2, 2);
        using var buyer = await shop.Shop.BuyerAsync();
        using var other = await shop.Shop.BuyerAsync();

        // Apple: paid, and the app never came back. Five of them, on three pages.
        for (var i = 0; i < 5; i++) shop.Apple.Notice("ONE_TIME_CHARGE", await shop.PayAppleAsync(buyer));
        // Google: cash that was paid later, and the app is closed. And one that was never paid.
        var (cash, never) = (await shop.PayGoogleAsync(buyer, state: "PENDING"), await shop.PayGoogleAsync(buyer, "crystals_5", "PENDING"));
        foreach (var token in new[] { cash, never }) Assert.Equal(PurchaseOutcome.Waiting, (await buyer.DeliverAsync(token, PurchaseStore.Google)).Outcome);
        shop.Google.Pays(cash, shop.Now);
        shop.Google.Now(never, one => one["purchaseStateContext"]!["purchaseState"] = "CANCELLED");
        await LaterAsync(1);
        await NoticeShop.HasAsync(buyer, 26 + (4 * 13) + 13, 6 * 499);
        Assert.False((await buyer.OfferAsync("crystals_5")).Waits);
        await shop.Shop.AllToldAsync();

        // Refunds that nobody told us of. Apple's is not in its history of notices either, only in that of the refunds.
        var apple = new List<JsonObject>();
        for (var i = 0; i < 4; i++)
        {
            apple.Add(await shop.PayAppleAsync(other));
            await other.DeliverAsync(shop.Apple.Proof(apple[^1]), PurchaseStore.Apple);
        }
        List<string> google = [];
        for (var i = 0; i < 4; i++)
        {
            google.Add(await shop.PayGoogleAsync(other, "crystals_5", quantity: 2));
            await other.DeliverAsync(google[^1], PurchaseStore.Google);
        }
        await NoticeShop.HasAsync(other, 26 + (3 * 13) + 15 + (3 * 10), (4 * 499) + (8 * 199));
        shop.Now += TimeSpan.FromMinutes(1);
        shop.Apple.Refund(apple[1]);
        shop.Apple.Refund(apple[2]);
        shop.Apple.Refund(apple[3], 50_000);
        foreach (var token in google[1..]) shop.Google.Refund(token, shop.Now, token == google[3] ? 1 : 0);
        await LaterAsync(25);
        await NoticeShop.HasAsync(other, 26 + 7 + 15 + 5, 499 + 250 + (3 * 199));

        // Google takes a refund back. No notice and no list of Google's says so.
        shop.Google.Restore(google[1]);
        await LaterAsync(25);
        await NoticeShop.HasAsync(other, 26 + 7 + 15 + 10 + 5, 499 + 250 + (5 * 199));
        // Apple does, and says it in the history.
        shop.Apple.Refund(apple[1], 0);
        shop.Apple.Notice("REFUND_REVERSED", apple[1]);
        await LaterAsync(1 + 6);
        await NoticeShop.HasAsync(other, 26 + 13 + 7 + 15 + 10 + 5, (2 * 499) + 250 + (5 * 199));

        // Asked again and again it finds nothing new, and does not ask about what it knows.
        var looks = shop.Apple.Calls.Count(call => call.StartsWith("get", StringComparison.Ordinal));
        var count = await shop.CountAsync("kind NOT LIKE 'ASKED%'");
        for (var i = 0; i < 3; i++) await LaterAsync(6);
        Assert.Equal(count, await shop.CountAsync("kind NOT LIKE 'ASKED%'"));
        Assert.InRange(shop.Apple.Calls.Count(call => call.StartsWith("get", StringComparison.Ordinal)) - looks, 0, 6); // whether two refunds still stand, once a day
        Assert.Empty(shop.Apple.Wrong);

        async Task LaterAsync(int hours)
        {
            shop.Now += TimeSpan.FromHours(hours);
            Assert.InRange(await shop.CatchUp.RunOnceAsync(default), 1, 5);
            await shop.SettleAsync();
        }
    }

    /// <summary>What was held because the age was not known, or because an offer was missing, is judged again without the app.</summary>
    [Fact]
    public async Task HeldOnesAreJudgedAgain()
    {
        await using var shop = await NoticeShop.StartAsync(postgres);
        using var buyer = await shop.Shop.BuyerAsync();
        await ExecuteAsync(shop.Shop.Server.Database, "UPDATE privacy_players SET band = NULL WHERE player_id = @me", ("me", buyer.Id));
        var token = shop.Google.Sell("crystals_13", null, shop.Now, order: false);
        Assert.Equal(PurchaseOutcome.Held, (await buyer.DeliverAsync(token, PurchaseStore.Google)).Outcome);
        shop.Now += TimeSpan.FromHours(6);
        await shop.CatchUp.RunOnceAsync(default);
        await shop.SettleAsync();
        await NoticeShop.HasAsync(buyer, 0, 0);
        await ExecuteAsync(shop.Shop.Server.Database, "UPDATE privacy_players SET band = 3 WHERE player_id = @me", ("me", buyer.Id));
        shop.Now += TimeSpan.FromHours(6);
        await shop.CatchUp.RunOnceAsync(default);
        await shop.SettleAsync();
        await NoticeShop.HasAsync(buyer, 26, 499);
    }

    /// <summary>After thirty days it is left to support: to judge one anew must not make it young again.</summary>
    [Fact]
    public async Task HeldOnesAreNotAskedForEver()
    {
        await using var shop = await NoticeShop.StartAsync(postgres);
        using var buyer = await shop.Shop.BuyerAsync();
        var held = shop.Google.Sell("crystals_13", Guid.NewGuid(), shop.Now);
        Assert.Equal(PurchaseOutcome.Held, (await buyer.DeliverAsync(held, PurchaseStore.Google)).Outcome);
        for (var day = 0; day < 35; day++)
        {
            shop.Now += TimeSpan.FromDays(1);
            await shop.CatchUp.RunOnceAsync(default);
            await shop.SettleAsync();
        }
        Assert.InRange(shop.Google.Count("look", held), 28, 31);
    }

    [Fact]
    public async Task GoesOnAfterAGap()
    {
        await using var shop = await NoticeShop.StartAsync(postgres);
        await using var second = await PurchaseServer.OwnAsync(postgres, shop.Shop.Server.Database, NoticeShop.SettingsOf(shop.Apple, shop.Google));
        using var buyer = await shop.Shop.BuyerAsync();
        List<(JsonObject Apple, string Google)> paid = [];
        for (var i = 0; i < 5; i++)
        {
            paid.Add((await shop.PayAppleAsync(buyer), await shop.PayGoogleAsync(buyer)));
            await buyer.DeliverAsync(shop.Apple.Proof(paid[^1].Apple), PurchaseStore.Apple);
            await buyer.DeliverAsync(paid[^1].Google, PurchaseStore.Google);
        }
        await shop.Shop.AllToldAsync();
        await shop.CatchUp.RunOnceAsync(default);
        var mark = await MarkAsync(shop, "google_voided");

        // Nobody looks for five days, and each day something is refunded.
        for (var day = 0; day < 5; day++)
        {
            shop.Now += TimeSpan.FromDays(1);
            shop.Google.Refund(paid[day].Google, shop.Now);
            shop.Apple.Refund(paid[day].Apple);
            shop.Apple.Notice("REFUND", paid[day].Apple);
        }
        shop.Now += TimeSpan.FromHours(1);
        second.Now = shop.Now;

        // It breaks in the middle: the third day of Google cannot be had. What is before it is not asked for again.
        shop.Google.VoidedAsked.Clear();
        shop.Google.Before = async (what, http) => what == "voided" && shop.Google.VoidedAsked.Count >= 3 && await StandInGoogle.NoAsync(http, 503, "backendError");
        await shop.CatchUp.RunOnceAsync(default);
        Assert.Equal(mark.AddDays(2), await MarkAsync(shop, "google_voided"));
        shop.Google.Before = null;
        shop.Google.VoidedAsked.Clear();
        shop.Now = second.Now += TimeSpan.FromMinutes(1);
        // Two servers at once: one of them does it.
        await Task.WhenAll(shop.CatchUp.RunOnceAsync(default), second.Server.Services.GetRequiredService<CatchUpJob>().RunOnceAsync(default));
        var asked = shop.Google.VoidedAsked.Select(one => long.Parse(one.Split(' ')[0])).ToArray();
        Assert.Equal((mark.AddDays(1).ToUnixTimeMilliseconds(), asked.Length), (asked[0], asked.Distinct().Count())); // a day before the mark, in case something came late
        Assert.Equal(shop.Now.AddMinutes(-5), await MarkAsync(shop, "google_voided"));
        await shop.SettleAsync();
        await NoticeShop.HasAsync(buyer, 0, 0);
    }

    /// <summary>
    /// A page of refunds can take Google longer than a player waits at the shop, and nobody waits for it. Were it cut off like a purchase, a refund whose notice got lost would
    /// never be found.
    /// </summary>
    [Fact]
    public async Task ASlowPageOfRefundsIsWaitedFor()
    {
        await using var shop = await NoticeShop.StartAsync(postgres, ("Purchases:StoreSeconds", "1"));
        using var buyer = await shop.Shop.BuyerAsync();
        var token = await shop.PayGoogleAsync(buyer);
        await buyer.DeliverAsync(token, PurchaseStore.Google);
        shop.Google.Refund(token, shop.Now);
        shop.Now += TimeSpan.FromHours(2);
        shop.Google.Before = async (what, _) =>
        {
            if (what == "voided") await Task.Delay(2500);
            return false;
        };
        await shop.CatchUp.RunOnceAsync(default);
        await shop.SettleAsync();
        await NoticeShop.HasAsync(buyer, 0, 0);
    }

    /// <summary>Google forgets after 30 days. Somebody is called after 7 of them, each hour, and hears what is lost when it is too late.</summary>
    [Fact]
    public async Task WarnsBeforeTheStoreForgets()
    {
        await using var shop = await NoticeShop.StartAsync(postgres);
        using var buyer = await shop.Shop.BuyerAsync();
        var token = await shop.PayGoogleAsync(buyer);
        await buyer.DeliverAsync(token, PurchaseStore.Google);
        await shop.CatchUp.RunOnceAsync(default);
        shop.Google.Before = async (what, http) => what == "voided" && await StandInGoogle.NoAsync(http, 503, "backendError");
        for (var hour = 0; hour < (7 * 24) - 1; hour++) await HourAsync();
        Assert.Empty(Calls());
        for (var hour = 0; hour < 24; hour++) await HourAsync();
        Assert.InRange(Calls().Length, 23, 25);
        Assert.Contains("In 23 days", Calls()[0], StringComparison.Ordinal);

        shop.Now += TimeSpan.FromDays(24);
        shop.Google.Refund(token, shop.Now.AddDays(-20));
        shop.Google.Before = null;
        await shop.CatchUp.RunOnceAsync(default);
        Assert.Contains(shop.Shop.Log.Lines, line => line.StartsWith("Critical", StringComparison.Ordinal) && line.Contains("is lost to us", StringComparison.Ordinal));
        await shop.SettleAsync();
        await NoticeShop.HasAsync(buyer, 0, 0); // what Google still knows is found

        async Task HourAsync()
        {
            shop.Now += TimeSpan.FromHours(1);
            await shop.CatchUp.RunOnceAsync(default);
        }

        string[] Calls() => [.. shop.Shop.Log.Lines.Where(line => line.StartsWith("Critical", StringComparison.Ordinal) && line.Contains("google_voided: for", StringComparison.Ordinal))];
    }

    /// <summary>One question that fails stops no other, and neither does one customer whom Apple does not know.</summary>
    [Fact]
    public async Task OneThatFailsStopsNobody()
    {
        await using var shop = await NoticeShop.StartAsync(postgres);
        List<(Buyer Who, JsonObject What)> all = [];
        for (var i = 0; i < 4; i++)
        {
            var buyer = await shop.Shop.BuyerAsync();
            all.Add((buyer, await shop.PayAppleAsync(buyer)));
            all[i].What["appTransactionId"] = $"70400000000000000{i}"; // each is another customer
            await buyer.DeliverAsync(shop.Apple.Proof(all[i].What), PurchaseStore.Apple);
        }
        shop.Now += TimeSpan.FromMinutes(1);
        foreach (var (_, what) in all) shop.Apple.Refund(what);
        var lost = all.OrderBy(one => one.Who.Id.ToString(), StringComparer.Ordinal).ToArray()[1];
        shop.Apple.Trouble = async http =>
        {
            var path = http.Request.Path.Value!;
            if (path.EndsWith("history", StringComparison.Ordinal)) await StandInApple.SayAsync(http, 500, "{}");
            else if (path.EndsWith($"lookup/{StandInApple.IdOf(lost.What)}", StringComparison.Ordinal)) await StandInApple.SayAsync(http, 404, """{"errorCode":4040010}""");
            else return false;
            return true;
        };
        shop.Now += TimeSpan.FromHours(1);
        Assert.Equal(3, await shop.CatchUp.RunOnceAsync(default)); // both histories of notices failed
        await shop.SettleAsync();
        foreach (var (who, _) in all)
        {
            await NoticeShop.HasAsync(who, who == lost.Who ? 26 : 0, who == lost.Who ? 499 : 0);
            who.Dispose();
        }
    }

    /// <summary>One entry that nobody can read, and a list that never ends, hide the refunds of nobody else.</summary>
    [Fact]
    public async Task AStrangeListOfRefundsStopsNobody()
    {
        await using var shop = await NoticeShop.StartAsync(postgres);
        List<(Buyer Who, JsonObject What)> all = [];
        for (var i = 0; i < 4; i++)
        {
            var buyer = await shop.Shop.BuyerAsync();
            all.Add((buyer, await shop.PayAppleAsync(buyer)));
            all[i].What["appTransactionId"] = $"70400000000000000{i}";
            await buyer.DeliverAsync(shop.Apple.Proof(all[i].What), PurchaseStore.Apple);
        }
        shop.Now += TimeSpan.FromMinutes(1);
        foreach (var (_, what) in all) shop.Apple.Refund(what);
        var inOrder = all.OrderBy(one => one.Who.Id.ToString(), StringComparer.Ordinal).Select(one => one.What).ToArray();
        var strange = (JsonObject)inOrder[0].DeepClone();
        strange["quantity"] = "many";
        var asked = 0;
        shop.Apple.Trouble = async http =>
        {
            var path = http.Request.Path.Value!;
            JsonObject answer;
            if (path.EndsWith($"lookup/{StandInApple.IdOf(inOrder[0])}", StringComparison.Ordinal))
                answer = new() { ["signedTransactions"] = new JsonArray(7, "a.b.c", shop.Apple.Proof(strange), shop.Apple.Proof(inOrder[0])), ["hasMore"] = false, ["revision"] = "r" };
            else if (path.EndsWith($"lookup/{StandInApple.IdOf(inOrder[1])}", StringComparison.Ordinal))
                answer = new() { ["signedTransactions"] = new JsonArray(shop.Apple.Proof(inOrder[1])), ["hasMore"] = ++asked < 100, ["revision"] = "the same" };
            else return false;
            await StandInApple.SayAsync(http, 200, answer.ToJsonString());
            return true;
        };
        shop.Now += TimeSpan.FromHours(1);
        await shop.CatchUp.RunOnceAsync(default);
        await shop.SettleAsync();
        foreach (var (who, _) in all)
        {
            await NoticeShop.HasAsync(who, 0, 0);
            who.Dispose();
        }
        Assert.Equal(2, asked);
        Assert.Equal(3, shop.Shop.Log.Lines.Count(line => line.StartsWith("Error", StringComparison.Ordinal) && line.Contains("cannot be read and is left out", StringComparison.Ordinal)));
    }

    /// <summary>A store that names the same next page for ever is left, and asked again later. The mark does not move, so nothing is lost.</summary>
    [Fact]
    public async Task PagesWithoutAnEndAreLeft()
    {
        await using var shop = await NoticeShop.StartAsync(postgres);
        await shop.CatchUp.RunOnceAsync(default);
        var (google, apple) = (await MarkAsync(shop, "google_voided"), await MarkAsync(shop, "apple_notices"));
        var asked = 0;
        shop.Google.Before = async (what, http) => what == "voided" && ++asked < 100 && await StandInGoogle.SayAsync(http, """{"tokenPagination":{"nextPageToken":"again"}}""");
        shop.Apple.Trouble = async http =>
        {
            if (!http.Request.Path.Value!.EndsWith("history", StringComparison.Ordinal) || ++asked >= 100) return false;
            await StandInApple.SayAsync(http, 200, """{"notificationHistory":[],"hasMore":true,"paginationToken":"again"}""");
            return true;
        };
        shop.Now += TimeSpan.FromHours(7);
        await shop.CatchUp.RunOnceAsync(default);
        Assert.Equal((6, google, apple), (asked, await MarkAsync(shop, "google_voided"), await MarkAsync(shop, "apple_notices"))); // twice each
    }

    /// <summary>Google no longer knows a purchase whose refund we once settled. That is one open question and not one more each day.</summary>
    [Fact]
    public async Task AForgottenRefundIsAskedOnce()
    {
        await using var shop = await NoticeShop.StartAsync(postgres);
        using var buyer = await shop.Shop.BuyerAsync();
        var token = await shop.PayGoogleAsync(buyer);
        await buyer.DeliverAsync(token, PurchaseStore.Google);
        shop.Google.Refund(token, shop.Now);
        shop.Now += TimeSpan.FromHours(1);
        await shop.CatchUp.RunOnceAsync(default);
        await shop.SettleAsync();
        shop.Google.Before = async (what, http) => what == "look" && await StandInGoogle.NoAsync(http, 410, "purchaseTokenNoLongerValid");
        for (var day = 0; day < 4; day++)
        {
            shop.Now += TimeSpan.FromDays(1);
            await shop.CatchUp.RunOnceAsync(default);
        }
        Assert.Equal(1, await shop.OpenAsync());
    }

    private static async Task<DateTimeOffset> MarkAsync(NoticeShop shop, string name) => new(await ScalarAsync<DateTime>(shop.Shop.Server.Database, "SELECT done_until FROM store_marks WHERE name = @name", ("name", name)));
}
