using System.Text.Json.Nodes;
using Game.Contracts;
using Game.Server.Tests.Purchases;

namespace Game.Server.Tests.StoreGoogle;

/// <summary>Only what Google itself says about a token counts. The whole way: phone, server, the wire to a stand-in, database, wallet.</summary>
[Collection(ServerTests.Name)]
public sealed class GoogleProofTests : IClassFixture<GoogleShop>
{
    private readonly GoogleShop _shop;

    public GoogleProofTests(GoogleShop shop)
    {
        _shop = shop;
        (shop.Shop.Now, shop.Google.Before, shop.Google.After) = (Privacy.PrivacySamples.Now, null, null);
    }

    [Fact]
    public async Task AGoodOneGivesOnce()
    {
        using var buyer = await _shop.Shop.BuyerAsync();
        var token = await _shop.PayAsync(buyer);
        foreach (var receipt in await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => GoogleShop.DeliverAsync(buyer, token)))) Assert.Equal((PurchaseOutcome.Given, 26, true), (receipt.Outcome, receipt.Crystals, receipt.Finish));
        await _shop.ToldAsync(buyer);
        Assert.Equal((PurchaseOutcome.Given, 26), await GoogleShop.DeliverAsync(buyer, token) is var again ? (again.Outcome, again.Crystals) : default); // consumed by now
        Assert.Equal((26, 0), await buyer.CrystalsAsync());
        Assert.Equal(_shop.Shop.Now, await PaidAtAsync(buyer));
    }

    [Theory]
    [InlineData("made up")]
    [InlineData("one letter changed")]
    [InlineData("of another app")]
    [InlineData("points elsewhere")]
    [InlineData("far too long")]
    [InlineData("no longer known")]
    [InlineData("a test purchase in the real shop")]
    [InlineData("a test purchase without a kind")]
    [InlineData("cancelled", PurchaseOutcome.NotPaid)]
    [InlineData("paid back whole", PurchaseOutcome.NotPaid)]
    [InlineData("a product of nobody", PurchaseOutcome.Held)]
    [InlineData("another product than started", PurchaseOutcome.Held)]
    [InlineData("an id that we never gave", PurchaseOutcome.Held)]
    [InlineData("an id that is none", PurchaseOutcome.Held)]
    public async Task RefusesEveryForgery(string what, PurchaseOutcome? outcome = null)
    {
        using var buyer = await _shop.Shop.BuyerAsync();
        var (google, now) = (_shop.Google, _shop.Shop.Now);
        var token = await _shop.PayAsync(buyer);
        switch (what)
        {
            case "made up": token = "abcdefghijk.AO-J1OxMadeUp"; break;
            case "one letter changed": token = token[..^1] + (char)(token[^1] ^ 1); break;
            case "of another app": token = google.Sell("crystals_13", await buyer.StartAsync(), now, package: "com.example.other"); break;
            case "points elsewhere": token = ".."; break;
            case "far too long": token = new('a', 1001); break;
            case "no longer known": google.Before = (_, http) => StandInGoogle.NoAsync(http, 410, "purchaseTokenNoLongerValid"); break;
            case "a test purchase in the real shop": token = google.Sell("crystals_13", await buyer.StartAsync(), now, test: true); break;
            case "a test purchase without a kind": google.Now(token, one => one["testPurchaseContext"] = new JsonObject()); break;
            case "cancelled": google.Now(token, one => one["purchaseStateContext"]!["purchaseState"] = "CANCELLED"); break;
            case "paid back whole": google.Now(token, one => StandInGoogle.Details(one)["refundableQuantity"] = 0); break;
            case "a product of nobody": google.Now(token, one => StandInGoogle.Line(one)["productId"] = "crystals_999"); break;
            case "another product than started": google.Now(token, one => StandInGoogle.Line(one)["productId"] = "crystals_300"); break;
            case "an id that we never gave": google.Now(token, one => one["obfuscatedExternalAccountId"] = Guid.NewGuid().ToString()); break;
            case "an id that is none": google.Now(token, one => one["obfuscatedExternalAccountId"] = "me"); break;
        }

        for (var i = 0; i < 2; i++)
        {
            if (outcome is null) await GoogleShop.NotGoodAsync(buyer, token);
            else Assert.Equal((outcome.Value, 0, false), await GoogleShop.DeliverAsync(buyer, token) is var receipt ? (receipt.Outcome, receipt.Crystals, receipt.Finish) : default);
        }
        Assert.Equal((0, 0), await buyer.CrystalsAsync());
        Assert.Equal(outcome == PurchaseOutcome.Held ? 1 : 0, await _shop.RowsAsync("purchase_payments", buyer));
        await _shop.Shop.Closings.RunOnceAsync(CancellationToken.None);
        Assert.Equal((0, 0), (google.Count("consume", token), google.Calls.Count(call => call.StartsWith("refund", StringComparison.Ordinal))));
        if (what is "points elsewhere" or "far too long") Assert.Equal(0, google.Count("look", token));
        Assert.DoesNotContain(_shop.Shop.Log.Lines, line => token.Length > 2 && line.Contains(token, StringComparison.Ordinal));
    }

    [Fact]
    public async Task AnotherPlayersIdGivesToThatPlayer()
    {
        using var buyer = await _shop.Shop.BuyerAsync();
        using var thief = await _shop.Shop.BuyerAsync();
        var token = await _shop.PayAsync(buyer);
        Assert.Equal((PurchaseOutcome.OtherAccount, 0), await GoogleShop.DeliverAsync(thief, token) is var receipt ? (receipt.Outcome, receipt.Crystals) : default);
        Assert.Equal(((0, 0), (26, 0)), (await thief.CrystalsAsync(), await buyer.CrystalsAsync()));
    }

    [Fact]
    public async Task WaitingGivesNothing()
    {
        using var buyer = await _shop.Shop.BuyerAsync();
        var token = await _shop.PayAsync(buyer, state: "PENDING");
        for (var i = 0; i < 2; i++) Assert.Equal((PurchaseOutcome.Waiting, false), await GoogleShop.DeliverAsync(buyer, token) is var receipt ? (receipt.Outcome, receipt.Finish) : default);
        await _shop.LaterAsync();
        Assert.Equal(((0, 0), 0, 0), (await buyer.CrystalsAsync(), await _shop.RowsAsync("purchase_payments", buyer), _shop.Google.Count("consume", token)));
        Assert.True((await buyer.OfferAsync()).Waits);

        // The three days begin now, not when the cash was promised.
        _shop.Shop.Now += TimeSpan.FromHours(40);
        _shop.Google.Pays(token, _shop.Shop.Now);
        for (var i = 0; i < 2; i++) Assert.Equal((PurchaseOutcome.Given, 26), await GoogleShop.DeliverAsync(buyer, token) is var receipt ? (receipt.Outcome, receipt.Crystals) : default);
        await _shop.ToldAsync(buyer);
        Assert.Equal(((26, 0), _shop.Shop.Now, 1), (await buyer.CrystalsAsync(), await PaidAtAsync(buyer), _shop.Google.Count("consume", token)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task WorksWithoutOrderNumber(bool started)
    {
        using var buyer = await _shop.Shop.BuyerAsync();
        var token = _shop.Google.Sell("crystals_13", started ? await buyer.StartAsync() : null, _shop.Shop.Now, order: false); // a promo code
        _shop.Google.Now(token, one => StandInGoogle.Details(one)["refundableQuantity"] = 0); // nobody paid, so there is nothing to pay back
        for (var i = 0; i < 2; i++) Assert.Equal((PurchaseOutcome.Given, 26), await GoogleShop.DeliverAsync(buyer, token) is var receipt ? (receipt.Outcome, receipt.Crystals) : default);
        await _shop.ToldAsync(buyer);
        Assert.Equal(((26, 0), true), (await buyer.CrystalsAsync(), _shop.Google.Of(token).Consumed));
    }

    [Theory]
    [InlineData(3, 26 + 13 + 13)]
    [InlineData(10, 26 + (9 * 13))]
    [InlineData(null, 26)] // "If not present, the quantity is 1"
    public async Task CountsPieces(int? quantity, long crystals)
    {
        using var buyer = await _shop.Shop.BuyerAsync();
        var token = await _shop.PayAsync(buyer, quantity: quantity);
        for (var i = 0; i < 2; i++) Assert.Equal((PurchaseOutcome.Given, crystals), await GoogleShop.DeliverAsync(buyer, token) is var receipt ? (receipt.Outcome, receipt.Crystals) : default);
        Assert.Equal((crystals, 0), await buyer.CrystalsAsync());
        Assert.Equal(499 * (quantity ?? 1), await buyer.UsedAsync());
    }

    /// <summary>
    /// One of three pieces was paid back before we heard of any. The book gives all three and takes the share of that one again, as if it had been
    /// paid back later. So the piece comes when Google takes its refund back: the player has paid for it.
    /// </summary>
    [Fact]
    public async Task APiecePaidBackBeforeComesIfTheRefundIsTakenBack()
    {
        using var buyer = await _shop.Shop.BuyerAsync();
        var token = await _shop.PayAsync(buyer, quantity: 3);
        _shop.Google.Now(token, one => StandInGoogle.Details(one)["refundableQuantity"] = 2);
        for (var i = 0; i < 2; i++)
        {
            Assert.Equal(PurchaseOutcome.Given, (await GoogleShop.DeliverAsync(buyer, token)).Outcome);
            await HasAsync(52 - 17, 2 * 499); // 17 1/3 of 26 + 13 + 13
        }

        _shop.Shop.Now += TimeSpan.FromMinutes(1);
        _shop.Google.Now(token, one => StandInGoogle.Details(one)["refundableQuantity"] = 3);
        await GoogleShop.DeliverAsync(buyer, token); // or a notice, or the job: they all ask in the same way
        await HasAsync(52, 3 * 499);

        async Task HasAsync(long crystals, long cents)
        {
            await Data.Waits.UntilAsync(async () => await buyer.CrystalsAsync() == (crystals, 0), $"{crystals} crystals");
            Assert.Equal(cents, await buyer.UsedAsync());
        }
    }

    /// <summary>What is on no page of Google: nothing is given and nothing written, and once Google speaks clearly the purchase arrives.</summary>
    [Theory]
    [InlineData("no state")]
    [InlineData("a new state")]
    [InlineData("the state that is never set")]
    [InlineData("no product")]
    [InlineData("two products")]
    [InlineData("a product without a name")]
    [InlineData("no time")]
    [InlineData("a time that is none")]
    [InlineData("no pieces")]
    [InlineData("fewer than no pieces")]
    [InlineData("more left than bought")]
    [InlineData("too many pieces")]
    [InlineData("empty")]
    [InlineData("null")]
    [InlineData("a page")]
    [InlineData("half an answer")]
    [InlineData("another kind of answer")]
    public async Task WhatNobodyExpectedIsAskedAgain(string what)
    {
        using var buyer = await _shop.Shop.BuyerAsync();
        var token = await _shop.PayAsync(buyer);
        var google = _shop.Google;
        JsonNode? good = null;
        google.Now(token, one =>
        {
            good = one.DeepClone();
            var (line, details) = (StandInGoogle.Line(one), StandInGoogle.Details(one));
            switch (what)
            {
                case "no state": GoogleShop.Set(one, "purchaseStateContext", null); break;
                case "a new state": one["purchaseStateContext"]!["purchaseState"] = "PURCHASED_LATER"; break;
                case "the state that is never set": one["purchaseStateContext"]!["purchaseState"] = "PURCHASE_STATE_UNSPECIFIED"; break;
                case "no product": one["productLineItem"] = new JsonArray(); break;
                case "two products": one["productLineItem"] = new JsonArray(line.DeepClone(), line.DeepClone()); break;
                case "a product without a name": GoogleShop.Set(line, "productId", null); break;
                case "no time": GoogleShop.Set(one, "purchaseCompletionTime", null); break;
                case "a time that is none": one["purchaseCompletionTime"] = "yesterday"; break;
                case "no pieces": details["quantity"] = 0; break;
                case "fewer than no pieces": details["quantity"] = -1; break;
                case "more left than bought": details["refundableQuantity"] = 2; break;
                case "too many pieces": (details["quantity"], details["refundableQuantity"]) = (1_000_000, 1_000_000); break;
            }
        });
        var answer = what switch { "empty" => "", "null" => "null", "a page" => "<html>Sign in</html>", "half an answer" => """{ "productLineItem": [""", "another kind of answer" => "[]", _ => null };
        if (answer != null) google.Before = async (call, http) => call == "look" && await StandInGoogle.SayAsync(http, answer);

        await GoogleShop.AwayAsync(buyer, token);
        Assert.Equal(((0, 0), 0, 499), (await buyer.CrystalsAsync(), await _shop.RowsAsync("purchase_payments", buyer), await buyer.UsedAsync()));
        Assert.DoesNotContain(_shop.Shop.Log.Lines, line => line.Contains(token, StringComparison.Ordinal));

        google.Before = null;
        google.Now(token, one =>
        {
            one.Clear();
            foreach (var (name, value) in good!.AsObject()) one[name] = value?.DeepClone();
        });
        Assert.Equal(PurchaseOutcome.Given, (await GoogleShop.DeliverAsync(buyer, token)).Outcome);
        Assert.Equal((26, 0), await buyer.CrystalsAsync());
    }

    private Task<DateTimeOffset> PaidAtAsync(Buyer buyer) => PostgresFixture.ScalarAsync<DateTime>(_shop.Shop.Server.Database, "SELECT paid_at FROM purchase_payments WHERE player_id = @me", ("me", buyer.Id))
        .ContinueWith(at => new DateTimeOffset(at.Result), TaskScheduler.Default);
}
