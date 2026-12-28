using System.Net;
using Game.Contracts;
using Game.Server.Purchases;
using Game.Server.StoreApple;
using Game.Server.Tests.Admin;
using Game.Server.Tests.StoreApple;
using Game.Server.Tests.StoreNotices;
using Microsoft.Extensions.Time.Testing;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.PurchaseDesks;

/// <summary>The page of support with our real code for Apple, and a stand-in for Apple behind the wire.</summary>
[Collection(ServerTests.Name)]
public sealed class AppleDeskTests(PostgresFixture postgres)
{
    private static readonly DateTimeOffset Now = new(2027, 3, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task AppleIsAskedForReceiptsAndHeldOnes()
    {
        await using var shop = await NoticeShop.StartAsync(postgres, ("Admin:Secret", AdminServer.Secret), ("Admin:Port", "0"), ("Admin:LoginTries", "1000"));
        using var browser = await shop.Shop.Server.LoggedInAsync();
        using var buyer = await shop.Shop.BuyerAsync();
        var (held, good, never) = (shop.Apple.Sell("crystals_13", Guid.NewGuid()), await shop.PayAppleAsync(buyer, "crystals_5"), shop.Apple.Sell("crystals_27"));
        Assert.Equal(PurchaseOutcome.Held, (await buyer.DeliverAsync(shop.Apple.Proof(held), PurchaseStore.Apple)).Outcome);
        Assert.Equal(PurchaseOutcome.Given, (await buyer.DeliverAsync(shop.Apple.Proof(good), PurchaseStore.Apple)).Outcome);
        (shop.Apple.Orders["MK5TTTVWJH"], shop.Apple.Orders["MK5TNEVER1"]) = ([held, good, never], [never]);

        var found = await FindAsync(" mk5tttvwjh ");
        Assert.Equal(HttpStatusCode.OK, found.Status);
        var part = found.Text.Split("Held purchases")[0];
        Assert.Contains("it names a start that we never gave", part);
        Assert.Contains("crystals_5", part);
        Assert.DoesNotContain(StandInApple.IdOf(held), found.Text, StringComparison.Ordinal);
        Assert.Contains("does not know this order number", (await FindAsync("MK5TOTHER1")).Text);
        Assert.Contains("the app never brought it here", (await FindAsync("MK5TNEVER1")).Text);
        shop.Apple.Trouble = async http =>
        {
            await StandInApple.SayAsync(http, 500, "{}");
            return true;
        };
        Assert.Contains("could not be asked just now", (await FindAsync("MK5TTTVWJH")).Text);
        shop.Apple.Trouble = null;

        // A part went back meanwhile: it is given whole, and support reads that this share goes again.
        shop.Apple.Refund(held, 50_000);
        var id = await ScalarAsync<Guid>(shop.Shop.Server.Database, "SELECT id FROM purchase_payments WHERE player_id = @me AND step = 2", ("me", buyer.Id));
        var given = await browser.PostAsync("/Purchases", "/Purchases?handler=give", ("purchase", id.ToString()));
        Assert.Equal(HttpStatusCode.OK, given.Status);
        Assert.Contains("with 26 crystals", given.Text);
        Assert.Contains("paid a part of the money back before", given.Text);
        await shop.SettleAsync();
        Assert.Equal((10 + 13, 0), await buyer.CrystalsAsync());

        Task<AdminAnswer> FindAsync(string order) => browser.PostAsync("/Purchases", "/Purchases?handler=find", ("order", order));
    }

    /// <summary>By what Apple signed and nothing else, and only at the address of the real purchases: the sandbox has no such question.</summary>
    [Fact]
    public async Task OnlyWhatAppleSigned()
    {
        await using var apple = await StandInApple.StartAsync(Now);
        var (store, api) = apple.Checker(new LogCatcher(), new FakeTimeProvider(Now));
        using var end = api;
        var (one, two, foreign, test) = (apple.Sell(), apple.Sell("crystals_5"), apple.Sell(), apple.Sell(sandbox: true));
        foreign["bundleId"] = "org.example.other";
        apple.Orders["ORDER1"] = [one, two, one, foreign, test];
        Assert.Equal([new StoreKey(PurchaseStore.Apple, false, StandInApple.IdOf(one)), new(PurchaseStore.Apple, false, StandInApple.IdOf(two)), new(PurchaseStore.Apple, true, StandInApple.IdOf(test))],
            await store.FindOrderAsync("ORDER1", default));
        Assert.Empty(await store.FindOrderAsync("ORDER2", default));
        Assert.All(apple.Calls, call => Assert.Equal("order real", call));
        Assert.Empty(apple.Wrong);
    }

    /// <summary>An order with many purchases, each with all its certificates, is larger than the answer about one purchase may be.</summary>
    [Fact]
    public async Task ALargeOrder()
    {
        await using var apple = await StandInApple.StartAsync(Now);
        var (store, api) = apple.Checker(new LogCatcher(), new FakeTimeProvider(Now));
        using var end = api;
        var many = Enumerable.Range(0, 120).Select(_ => apple.Sell()).ToArray();
        Assert.True(many.Sum(one => (long)apple.Proof(one).Length) > 300 * 1024, "that is no large answer");
        apple.Orders["ORDER1"] = many;
        Assert.Equal(many.Select(StandInApple.IdOf), (await store.FindOrderAsync("ORDER1", default)).Select(key => key.Key));
    }

    [Theory]
    [InlineData(200, "{}")]
    [InlineData(200, "[]")]
    [InlineData(200, "")]
    [InlineData(200, """{"status":0}""")]
    [InlineData(200, """{"status":0,"signedTransactions":[]}""")]
    [InlineData(200, """{"status":0,"signedTransactions":7}""")]
    [InlineData(200, """{"status":0,"signedTransactions":[7]}""")]
    [InlineData(200, """{"status":0,"signedTransactions":["a.b.c"]}""")]
    [InlineData(200, """{"status":2,"signedTransactions":[]}""")]
    [InlineData(200, """{"status":"0"}""")]
    [InlineData(200, """{"status":1.5}""")]
    [InlineData(400, """{"errorCode":4000000}""")]
    [InlineData(401, "")]
    [InlineData(404, "")]
    [InlineData(429, "")]
    [InlineData(500, "")]
    public async Task AStrangeAnswerIsNoAnswer(int status, string body)
    {
        await using var apple = await StandInApple.StartAsync(Now);
        var (store, api) = apple.Checker(new LogCatcher(), new FakeTimeProvider(Now));
        using var end = api;
        apple.Trouble = async http =>
        {
            await StandInApple.SayAsync(http, status, body);
            return true;
        };
        await Assert.ThrowsAsync<StrangeAnswerException>(() => store.FindOrderAsync("ORDER1", default));
    }
}
