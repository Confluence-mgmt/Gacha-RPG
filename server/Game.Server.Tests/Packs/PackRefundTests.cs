using Game.Contracts;
using Game.Server.Refunds;
using Game.Server.Tests.Box;
using Game.Server.Tests.Purchases;
using Microsoft.Extensions.DependencyInjection;
using static Game.Server.Tests.Packs.PackSteps;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Packs;

[Collection(ServerTests.Name)]
public sealed class PackRefundTests(PostgresFixture postgres)
{
    [Fact]
    public async Task TakesWhatWasReceived()
    {
        await using var shop = await PurchaseServer.OwnAsync(postgres);
        using var buyer = await shop.BuyerAsync();
        var card = await buyer.BuyAsync(Card);
        shop.Now += TimeSpan.FromDays(4);
        await buyer.TakeAsync(); // 10 and five days
        shop.Now += TimeSpan.FromDays(3); // three more that nobody took
        await CrystalsOwedTests.TradeAsync(buyer.Player.Phone, take: 14);
        Assert.Equal("6, 0, 0", await buyer.HasAsync());

        await shop.RefundAsync(card, 100_000);
        Assert.Equal(("0, 0, 14", "0, 0"), (await buyer.HasAsync(), await buyer.CardAsync()));
        shop.Now += TimeSpan.FromDays(5);
        Assert.Equal((0, "0, 0, 14"), ((await buyer.TakeAsync()).Crystals, await buyer.HasAsync()));
        Assert.Equal(0, await buyer.UsedAsync());

        // The starter pack: its crystals pay the debt first. An unused ticket goes with the money.
        var starter = await buyer.BuyAsync(Starter);
        Assert.Equal("16, 0, 0", await buyer.HasAsync());
        await shop.RefundAsync(starter, 100_000);
        Assert.Equal("0, 0, 14", await buyer.HasAsync());
        Assert.Equal(TicketState.TakenBack, (await NoAsync(PacksErrorCodes.NoTicket, () => buyer.UseAsync("u02"))).Ticket.State);
        Assert.Empty((await buyer.Player.Phone.BoxAsync()).Units);
        var goods = (await buyer.Player.Phone.Service<IWalletService>().GetWallet()).Items.ToDictionary(item => item.Item, item => item.Count);
        Assert.Equal((10, 20), (goods["xp_big"], goods["enhance_small"]));

        // A unit that was chosen stays.
        using var other = await shop.BuyerAsync();
        starter = await other.BuyAsync(Starter);
        await other.UseAsync("u04");
        await CrystalsOwedTests.TradeAsync(other.Player.Phone, take: 30);
        await shop.RefundAsync(starter, 100_000);
        Assert.Equal(("0, 0, 30", "u04"), (await other.HasAsync(), Assert.Single((await other.Player.Phone.BoxAsync()).Units).Unit));
        Assert.Equal(TicketState.Used, (await other.Packs().GetPacks()).Ticket.State);
        Assert.Empty(await LedgerProofTests.ProofAsync(shop.Server));
    }

    /// <summary>What was taken comes back, and what had not been given yet goes on from there. No day is lost and none comes twice.</summary>
    [Fact]
    public async Task ARefundThatIsTakenBack()
    {
        await using var shop = await PurchaseServer.OwnAsync(postgres);
        using var buyer = await shop.BuyerAsync();
        var card = await buyer.BuyAsync(Card);
        var starter = await buyer.BuyAsync(Starter);
        shop.Now += TimeSpan.FromDays(2);
        await buyer.TakeAsync(); // three days
        shop.Now += TimeSpan.FromDays(2); // two that nobody took, today is one of them
        await shop.RefundAsync(card, 100_000);
        await shop.RefundAsync(starter, 100_000);
        Assert.Equal("0, 0, 0", await buyer.HasAsync());
        shop.Now += TimeSpan.FromDays(50);
        Assert.Equal("0, 0", await buyer.CardAsync());

        await shop.RefundAsync(card, 0);
        await shop.RefundAsync(starter, 0);
        Assert.Equal("46, 0, 0", await buyer.HasAsync());
        Assert.Equal("2, 25", await buyer.CardAsync()); // the one before the refund, and today
        shop.Now += TimeSpan.FromDays(100);
        Assert.Equal((27 * 2, "100, 0, 0"), ((await buyer.TakeAsync()).Crystals, await buyer.HasAsync()));
        await buyer.UseAsync("u02");
    }

    /// <summary>The next card moves up when the one before it ends.</summary>
    [Fact]
    public async Task TheOtherCardGoesOn()
    {
        await using var shop = await PurchaseServer.OwnAsync(postgres);
        using var buyer = await shop.BuyerAsync();
        var (first, second) = (await buyer.BuyAsync(Card), await buyer.BuyAsync(Card));
        shop.Now += TimeSpan.FromDays(9);
        await buyer.TakeAsync();
        Assert.Equal("40, 0, 0", await buyer.HasAsync());
        await shop.RefundAsync(first, 100_000);
        Assert.Equal(("10, 0, 0", "0, 30"), (await buyer.HasAsync(), await buyer.CardAsync()));
        for (var day = 0; day < 3; day++)
        {
            shop.Now += TimeSpan.FromDays(1);
            Assert.Equal(2, (await buyer.TakeAsync()).Crystals);
        }
        // One whose days have not begun gave only its first crystals.
        using var other = await shop.BuyerAsync();
        (first, second) = (await other.BuyAsync(Card), await other.BuyAsync(Card));
        await other.TakeAsync();
        await shop.RefundAsync(second, 100_000);
        Assert.Equal(("12, 0, 0", "0, 29"), (await other.HasAsync(), await other.CardAsync()));
    }

    /// <summary>For a part of the money a part of the 70, never the days that are still paid for.</summary>
    [Fact]
    public async Task APartTakesItsPart()
    {
        await using var shop = await PurchaseServer.OwnAsync(postgres);
        using var buyer = await shop.BuyerAsync();
        var card = await buyer.BuyAsync(Card);
        await shop.RefundAsync(card, 50_000);
        Assert.Equal(("5, 0, 0", "1, 14"), (await buyer.HasAsync(), await buyer.CardAsync()));
        shop.Now += TimeSpan.FromDays(40);
        await buyer.TakeAsync();
        Assert.Equal("35, 0, 0", await buyer.HasAsync());
        await shop.RefundAsync(card, 70_000); // 21 of the days went back: six more than before, and they were given
        Assert.Equal("21, 0, 0", await buyer.HasAsync());
        await shop.RefundAsync(card, 100_000);
        Assert.Equal("0, 0, 0", await buyer.HasAsync());
        await shop.RefundAsync(card, 1);
        Assert.Equal(("40, 0, 0", "0, 15"), (await buyer.HasAsync(), await buyer.CardAsync())); // the days that were not paid for come from tomorrow on

        // The ticket cannot be halved.
        var starter = await buyer.BuyAsync(Starter);
        await shop.RefundAsync(starter, 50_000);
        Assert.Equal(("55, 0, 0", TicketState.Ready), (await buyer.HasAsync(), (await buyer.Packs().GetPacks()).Ticket.State));

        // One of two pieces.
        using var other = await shop.BuyerAsync();
        var pair = shop.Google.Sell(Card, await other.StartAsync(Card), shop.Now, pieces: 2);
        await other.DeliverAsync(pair);
        shop.Now += TimeSpan.FromSeconds(1);
        await shop.Server.Services.GetRequiredService<RefundJob>().SayAsync(StoreRefund.OfPiecesLeft(shop.Google.Of(pair).Key, 1, shop.Now), default);
        await shop.SettledAsync();
        Assert.Equal(("10, 0, 0", "1, 29"), (await other.HasAsync(), await other.CardAsync()));
    }

    /// <summary>The same notice again and again on two servers, while the player takes the days and uses the ticket.</summary>
    [Fact]
    public async Task TwiceTakesOnceAlsoInARace()
    {
        await using var shop = await PurchaseServer.OwnAsync(postgres);
        await using var second = await PurchaseServer.OwnAsync(postgres, shop.Server.Database);
        for (var round = 0; round < 8; round++)
        {
            using var buyer = await shop.BuyerAsync();
            var (card, starter) = (await buyer.BuyAsync(Card), await buyer.BuyAsync(Starter));
            shop.Now = second.Now = shop.Now + TimeSpan.FromDays(3);
            var at = shop.Now;
            await Task.WhenAll(Enumerable.Range(0, 6).Select(i => Task.Run(async () =>
            {
                var job = (i % 2 == 0 ? shop : second).Server.Services.GetRequiredService<RefundJob>();
                foreach (var proof in new[] { card, starter }) await job.SayAsync(StoreRefund.OfShare(shop.Google.Of(proof).Key, 100_000, at.AddMilliseconds(i)), default);
                await job.RunOnceAsync(default);
            })).Append(Task.Run(() => buyer.TakeAsync())).Append(Task.Run(async () =>
            {
                try
                {
                    await buyer.UseAsync("u02");
                }
                catch (Grpc.Core.RpcException e) when (e.Status.Detail == PacksErrorCodes.NoTicket)
                {
                    // The refund was quicker.
                }
            })));
            await shop.SettledAsync();
            Assert.Equal(("0, 0, 0", "0, 0", 0), (await buyer.HasAsync(), await buyer.CardAsync(), await buyer.UsedAsync()));
            Assert.Equal((await buyer.Packs().GetPacks()).Ticket.State == TicketState.Used ? 1 : 0, (await buyer.Player.Phone.BoxAsync()).Units.Length);
        }
        Assert.Empty(await LedgerProofTests.ProofAsync(shop.Server));
    }

    /// <summary>The notice was here before the app brought the purchase.</summary>
    [Fact]
    public async Task EarlyNoticeWaits()
    {
        await using var shop = await PurchaseServer.OwnAsync(postgres);
        using var buyer = await shop.BuyerAsync();
        foreach (var offer in new[] { Card, Starter })
        {
            var proof = await buyer.PayAsync(offer);
            await shop.RefundAsync(proof, 100_000);
            await buyer.DeliverAsync(proof);
            await shop.SettledAsync();
        }
        Assert.Equal(("0, 0, 0", "0, 0", TicketState.TakenBack), (await buyer.HasAsync(), await buyer.CardAsync(), (await buyer.Packs().GetPacks()).Ticket.State));
    }
}
