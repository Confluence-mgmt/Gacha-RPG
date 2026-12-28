using Microsoft.AspNetCore.Http;
using Game.Contracts;
using Game.Server.Privacy;
using Game.Server.Tests.Purchases;

namespace Game.Server.Tests.StoreGoogle;

/// <summary>What the server tells Google, and that nothing is lost while Google does not hear it.</summary>
[Collection(ServerTests.Name)]
public sealed class GoogleCallsTests : IClassFixture<GoogleShop>
{
    private readonly GoogleShop _shop;

    public GoogleCallsTests(GoogleShop shop)
    {
        _shop = shop;
        (shop.Shop.Now, shop.Google.Before, shop.Google.After) = (Privacy.PrivacySamples.Now, null, null);
    }

    [Theory]
    [InlineData("as always")]
    [InlineData("the app was first")]
    [InlineData("the word got lost")]
    [InlineData("taken back meanwhile")]
    public async Task Consumes(string what)
    {
        using var buyer = await _shop.Shop.BuyerAsync();
        var (google, token) = (_shop.Google, await _shop.PayAsync(buyer));
        switch (what)
        {
            case "the app was first": google.Now(token, one => StandInGoogle.Details(one)["consumptionState"] = "CONSUMPTION_STATE_CONSUMED"); break;
            case "the word got lost": google.After = (call, http) => call == "consume" ? StandInGoogle.NoAsync(http, 500, "backendError") : Task.FromResult(false); break;
            case "taken back meanwhile":
                var looks = 0;
                google.Before = (call, _) =>
                {
                    if (call == "look" && ++looks == 2) google.Now(token, one => one["purchaseStateContext"]!["purchaseState"] = "CANCELLED");
                    return Task.FromResult(false);
                };
                break;
        }
        Assert.Equal(PurchaseOutcome.Given, (await GoogleShop.DeliverAsync(buyer, token)).Outcome);
        if (what == "the word got lost")
        {
            await Data.Waits.UntilAsync(() => Task.FromResult(google.Count("consume", token) == 1), "the first try");
            await _shop.LaterAsync();
        }
        await _shop.ToldAsync(buyer);
        Assert.Equal(what is "as always" or "the word got lost" ? 1 : 0, google.Count("consume", token));
        Assert.Equal(what != "taken back meanwhile", google.Of(token).Consumed);
        Assert.Equal((26, 0), await buyer.CrystalsAsync());
        Assert.DoesNotContain(google.Calls, call => call.StartsWith("refund", StringComparison.Ordinal) && call.Contains((string)google.OrderOf(token)["orderId"]!, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("as always")]
    [InlineData("the word got lost")]
    [InlineData("no order")]
    [InlineData("support was first")]
    [InlineData("cancelled already")]
    public async Task RefundsWhatItRefuses(string what)
    {
        using var child = await _shop.Shop.BuyerAsync(AgeBand.YoungTeen);
        var google = _shop.Google;
        var token = google.Sell("crystals_13", null, _shop.Shop.Now, order: what != "no order"); // bought outside the app, by somebody who may not
        if (what == "the word got lost") google.After = (call, http) => call == "refund" ? StandInGoogle.NoAsync(http, 500, "backendError") : Task.FromResult(false);
        if (what == "support was first") google.OrderOf(token)["state"] = "REFUNDED";
        if (what == "cancelled already")
        {
            var looks = 0;
            google.Before = (call, _) =>
            {
                if (call == "look" && ++looks == 2) google.Now(token, one => one["purchaseStateContext"]!["purchaseState"] = "CANCELLED");
                return Task.FromResult(false);
            };
        }

        Assert.Equal((PurchaseOutcome.MoneyBack, false), await GoogleShop.DeliverAsync(child, token) is var receipt ? (receipt.Outcome, receipt.Finish) : default);
        if (what == "the word got lost")
        {
            await Data.Waits.UntilAsync(() => Task.FromResult(Refunds() == 1), "the first try");
            await _shop.LaterAsync();
        }
        await _shop.ToldAsync(child);
        var revoked = what is not ("no order" or "support was first");
        Assert.Equal((revoked ? "CANCELLED" : "PURCHASED", false), google.Of(token)); // revoked, not only paid back, and never consumed
        Assert.Equal((what is "as always" or "the word got lost" ? 1 : 0, 0), (Refunds(), google.Count("consume", token)));
        Assert.Equal((0, 0), await child.CrystalsAsync());
        if (what == "no order") Assert.Contains(_shop.Shop.Log.Lines, line => line.Contains("has no order", StringComparison.Ordinal));
        Assert.Equal(PurchaseOutcome.MoneyBack, (await GoogleShop.DeliverAsync(child, token)).Outcome);

        int Refunds() => what == "no order" ? google.Calls.Count(call => call.StartsWith("refund", StringComparison.Ordinal) && call.Contains(token, StringComparison.Ordinal)) : google.Count("refund", (string)google.OrderOf(token)["orderId"]!);
    }

    /// <summary>Money moves only for the order of this very purchase, and only once nothing about it is in doubt.</summary>
    [Theory]
    [InlineData("purchaseToken", "somebody.elses")]
    [InlineData("orderId", "GPA.0000-0000-0000-00000")]
    [InlineData("state", "PENDING_REFUND")]
    [InlineData("state", "SOMETHING_NEW")]
    [InlineData("state", null)]
    public async Task ADoubtfulOrderIsNotPaidBackYet(string field, string? value)
    {
        await using var shop = await GoogleShop.OwnAsync(_shop.Postgres);
        using var child = await shop.Shop.BuyerAsync(AgeBand.YoungTeen);
        var token = shop.Google.Sell("crystals_13", null, shop.Shop.Now);
        var (order, name) = (shop.Google.OrderOf(token), (string)shop.Google.OrderOf(token)["orderId"]!);
        var good = order.DeepClone()[field]!.DeepClone();
        GoogleShop.Set(order, field, value);
        await GoogleShop.DeliverAsync(child, token);
        await Data.Waits.UntilAsync(() => Task.FromResult(shop.Google.Count("order", name) == 1), "the first look");
        await shop.LaterAsync();
        Assert.Equal((0, 1), (shop.Google.Count("refund", name), await shop.RowsAsync("purchase_closings", child)));

        GoogleShop.Set(order, field, good);
        await shop.LaterAsync();
        await shop.ToldAsync(child);
        Assert.Equal((1, "CANCELLED"), (shop.Google.Count("refund", name), shop.Google.Of(token).State));
    }

    /// <summary>Both for the question and for what is told: nothing is given, nothing lost, and when Google is back everything arrives once.</summary>
    [Theory]
    [InlineData("slow")]
    [InlineData("down")]
    [InlineData("cuts the line")]
    [InlineData("too many questions")]
    [InlineData("the quota of the day")]
    [InlineData("no right")]
    [InlineData("the app is not known")]
    [InlineData("a 404 of somebody else")]
    [InlineData("sends elsewhere")]
    [InlineData("the login is refused")]
    [InlineData("the login is down")]
    [InlineData("the login is a page")]
    [InlineData("the pass is not taken")]
    public async Task AStoreThatFails(string what)
    {
        await using var shop = await GoogleShop.OwnAsync(_shop.Postgres, ("Purchases:StoreSeconds", what == "slow" ? "1" : "10"));
        var google = shop.Google;
        using var buyer = await shop.Shop.BuyerAsync();
        var token = await shop.PayAsync(buyer);
        google.Before = Trouble;
        for (var i = 0; i < 2; i++) await GoogleShop.AwayAsync(buyer, token);
        Assert.Equal(((0, 0), 0, 499), (await buyer.CrystalsAsync(), await shop.RowsAsync("purchase_payments", buyer), await buyer.UsedAsync()));
        Assert.True((google.Count("look", token), what) is ( <= 4, _), "it asks once for each delivery, and once more only with a new pass");

        // Google hears the question, but not what became of it. The pass is there by then, so a login that fails is seen above only.
        if (what.StartsWith("the login", StringComparison.Ordinal)) google.Before = (call, http) => call == "consume" ? StandInGoogle.NoAsync(http, 503, "backendError") : Task.FromResult(false);
        else google.Before = (call, http) => call == "consume" ? Trouble(call, http) : Task.FromResult(false);
        Assert.Equal(PurchaseOutcome.Given, (await GoogleShop.DeliverAsync(buyer, token)).Outcome);
        await Data.Waits.UntilAsync(() => Task.FromResult(google.Count("consume", token) >= 1), "the first try");
        await shop.LaterAsync();
        Assert.Equal((1, false), (await shop.RowsAsync("purchase_closings", buyer), google.Of(token).Consumed));

        google.Before = null;
        await shop.LaterAsync();
        await shop.ToldAsync(buyer);
        Assert.Equal(((26, 0), true), (await buyer.CrystalsAsync(), google.Of(token).Consumed));
        Assert.DoesNotContain(google.Calls, call => call.Contains("elsewhere", StringComparison.Ordinal)); // our pass goes to nobody else
        SecretsStayOut(shop, token);

        async Task<bool> Trouble(string call, HttpContext http)
        {
            if (what.StartsWith("the login", StringComparison.Ordinal))
            {
                if (call != "login") return false;
                if (what == "the login is down") return await StandInGoogle.NoAsync(http, 503, "down");
                if (what == "the login is a page") return await StandInGoogle.SayAsync(http, "<html>Sign in</html>", "text/html");
                http.Response.StatusCode = 400;
                return await StandInGoogle.SayAsync(http, """{ "error": "invalid_grant", "error_description": "Invalid JWT Signature." }""");
            }
            if (call == "login") return false;
            switch (what)
            {
                case "slow": await Task.Delay(Timeout.Infinite, http.RequestAborted).ContinueWith(_ => { }, TaskScheduler.Default); return true;
                case "down": return await StandInGoogle.NoAsync(http, 503, "backendError", token);
                case "cuts the line": http.Abort(); return true;
                case "too many questions": return await StandInGoogle.NoAsync(http, 429, "rateLimitExceeded");
                case "the quota of the day": return await StandInGoogle.NoAsync(http, 403, "quotaExceeded");
                case "no right": return await StandInGoogle.NoAsync(http, 403, "permissionDenied");
                case "the app is not known": return await StandInGoogle.NoAsync(http, 404, "applicationNotFound");
                case "a 404 of somebody else": http.Response.StatusCode = 404; return await StandInGoogle.SayAsync(http, "<html>Not found</html>", "text/html");
                case "sends elsewhere": (http.Response.StatusCode, http.Response.Headers.Location) = (302, $"{google.Address}/elsewhere"); return true;
                case "the pass is not taken": return await StandInGoogle.NoAsync(http, 401, "authError");
                default: throw new InvalidOperationException(what);
            }
        }
    }

    /// <summary>All questions wait for one pass. A sign-in that hangs must not hold up those that come after it.</summary>
    [Fact]
    public async Task ALoginThatHangsEnds()
    {
        await using var shop = await GoogleShop.OwnAsync(_shop.Postgres, ("Purchases:StoreSeconds", "1"));
        using var buyer = await shop.Shop.BuyerAsync();
        var token = await shop.PayAsync(buyer);
        shop.Google.Before = async (call, http) =>
        {
            if (call == "login") await Task.Delay(Timeout.Infinite, http.RequestAborted).ContinueWith(_ => { }, TaskScheduler.Default);
            return call == "login";
        };
        await GoogleShop.AwayAsync(buyer, token);
        shop.Google.Before = null;
        await Data.Waits.UntilAsync(async () =>
        {
            try
            {
                return (await GoogleShop.DeliverAsync(buyer, token)).Outcome == PurchaseOutcome.Given;
            }
            catch (Grpc.Core.RpcException e) when (e.Status.Detail == PurchasesErrorCodes.StoreAway)
            {
                return false; // the one that hung may still be on its last moment
            }
        }, "a new sign-in");
        Assert.Equal((26, 0), await buyer.CrystalsAsync());
    }

    /// <summary>Google says that both are answered with an empty body. A page from something in between is no yes.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AStrangeYesIsNoYes(bool back)
    {
        await using var shop = await GoogleShop.OwnAsync(_shop.Postgres);
        using var buyer = await shop.Shop.BuyerAsync(back ? AgeBand.YoungTeen : AgeBand.Adult);
        var token = shop.Google.Sell("crystals_13", null, shop.Shop.Now);
        shop.Google.Before = async (call, http) => call is "consume" or "refund" && await StandInGoogle.SayAsync(http, "<html>Sign in</html>", "text/html");
        await GoogleShop.DeliverAsync(buyer, token);
        await Data.Waits.UntilAsync(() => Task.FromResult(shop.Google.Calls.Any(call => call.StartsWith(back ? "refund" : "consume", StringComparison.Ordinal))), "the first try");
        await shop.LaterAsync();
        Assert.Equal(1, await shop.RowsAsync("purchase_closings", buyer));
        shop.Google.Before = null;
        await shop.LaterAsync();
        await shop.ToldAsync(buyer);
        Assert.Equal(back ? ("CANCELLED", false) : ("PURCHASED", true), shop.Google.Of(token));
    }

    private static void SecretsStayOut(GoogleShop shop, string token)
    {
        var key = shop.Google.PrivateKey.Split('\n');
        Assert.NotEmpty(shop.Shop.Log.Lines);
        Assert.DoesNotContain(shop.Shop.Log.Lines, line => line.Contains(token, StringComparison.Ordinal) || line.Contains("ya29.", StringComparison.Ordinal) || line.Contains(key[1], StringComparison.Ordinal));
    }
}
