using Game.Contracts;
using Game.Server.Purchases;

namespace Game.Server.Tests.Purchases;

/// <summary>The limit that a player set holds for whatever can still be paid, not only for the newest window.</summary>
[Collection(ServerTests.Name)]
public sealed class SpendingLimitTests(PurchaseServer shop) : IClassFixture<PurchaseServer>
{
    [Theory]
    [InlineData(PurchaseStore.Apple)]
    [InlineData(PurchaseStore.Google)]
    public async Task TwoWindowsOneLimit(PurchaseStore store)
    {
        using var buyer = await shop.BuyerAsync();
        using var second = buyer.SecondPhone();
        await buyer.Player.Privacy.SetSpendingLimit(new() { RequestId = Guid.NewGuid(), LimitCents = 499 + 498 });
        var first = await buyer.PayAsync(store: store);

        // A second window of the same pack, here or on another phone, would go over it.
        Assert.Equal(PrivacyErrorCodes.OverLimit, (await buyer.OfferAsync(store: store)).Refused);
        var now = await buyer.RefusedAsync(PrivacyErrorCodes.OverLimit, () => buyer.StartAsync(store: store));
        Assert.Equal(PrivacyErrorCodes.OverLimit, now.Offers.Single(one => one.Id == "crystals_13").Refused);
        await buyer.RefusedAsync(PrivacyErrorCodes.OverLimit, async () => await buyer.On(second).StartPurchase(await buyer.RequestAsync("crystals_13", store)));
        Assert.Equal((499, null), (await buyer.UsedAsync(), (await buyer.OfferAsync("crystals_5", store)).Refused));

        // The app says that the window was closed: free at once.
        await buyer.Purchases.CancelPurchase(new() { RequestId = Guid.NewGuid(), PurchaseId = shop.Store(store).Of(first).PurchaseId!.Value, Store = store });
        await buyer.StartAsync(store: store);
        await buyer.RefusedAsync(PrivacyErrorCodes.OverLimit, () => buyer.StartAsync(store: store));

        // It never says so: free when the time is over, with the job or without, and not a minute before.
        shop.Now += TimeSpan.FromMinutes(59);
        await shop.Starts.RunOnceAsync(default);
        await buyer.RefusedAsync(PrivacyErrorCodes.OverLimit, () => buyer.StartAsync(store: store));
        shop.Now += TimeSpan.FromMinutes(1);
        var last = await buyer.PayAsync(store: store);
        Assert.Equal(PurchaseOutcome.Given, (await buyer.DeliverAsync(last)).Outcome);
        Assert.Equal(499, await buyer.UsedAsync());
        await buyer.RefusedAsync(PrivacyErrorCodes.OverLimit, () => buyer.StartAsync(store: store));
    }

    /// <summary>With room for both, both can be paid, and both count from the start on.</summary>
    [Fact]
    public async Task TwoThatFitAreBothPaid()
    {
        using var buyer = await shop.BuyerAsync();
        await buyer.Player.Privacy.SetSpendingLimit(new() { RequestId = Guid.NewGuid(), LimitCents = 2 * 499 });
        var (one, two) = (await buyer.PayAsync(), await buyer.PayAsync());
        await buyer.RefusedAsync(PrivacyErrorCodes.OverLimit, () => buyer.StartAsync("crystals_5"));
        foreach (var proof in new[] { two, one }) Assert.Equal(PurchaseOutcome.Given, (await buyer.DeliverAsync(proof)).Outcome);
        Assert.Equal(((39, 0), 2 * 499), (await buyer.CrystalsAsync(), await buyer.UsedAsync()));
    }

    /// <summary>Many taps at one moment on two phones: only as many begin as fit.</summary>
    [Fact]
    public async Task AtOneMoment()
    {
        using var buyer = await shop.BuyerAsync();
        using var second = buyer.SecondPhone();
        await buyer.Player.Privacy.SetSpendingLimit(new() { RequestId = Guid.NewGuid(), LimitCents = 1_000 });
        var requests = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => buyer.RequestAsync("crystals_13")));
        var ends = await Task.WhenAll(requests.Select((request, i) => Record.ExceptionAsync(async () => await buyer.On(i % 2 == 0 ? second : buyer.Player.Phone).StartPurchase(request))));
        Assert.Equal((2, 2 * 499), (ends.Count(end => end == null), await buyer.UsedAsync()));
    }
}
