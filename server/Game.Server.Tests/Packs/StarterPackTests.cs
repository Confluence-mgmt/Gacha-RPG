using Game.Config;
using Game.Contracts;
using Game.Server.Box;
using Game.Server.Purchases;
using Game.Server.Tests.Box;
using Game.Server.Tests.Purchases;
using Microsoft.Extensions.DependencyInjection;
using static Game.Server.Tests.Packs.PackSteps;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Packs;

[Collection(ServerTests.Name)]
public sealed class StarterPackTests(PurchaseServer shop, PostgresFixture postgres) : IClassFixture<PurchaseServer>
{
    [Theory]
    [InlineData(PurchaseStore.Google)]
    [InlineData(PurchaseStore.Apple)]
    public async Task OnlyOnce(PurchaseStore store)
    {
        using var buyer = await shop.BuyerAsync();
        // Two are paid before either is brought: the window of the store was open on two phones.
        var (first, second, open) = (await buyer.PayAsync(Starter, store), await buyer.PayAsync(Starter, store), await buyer.PayAsync(Starter, store));
        Assert.Equal((PurchaseOutcome.Given, 30, true), await buyer.DeliverAsync(first) is var given ? (given.Outcome, given.Crystals, given.Finish) : default);
        var goods = (await buyer.Player.Phone.Service<IWalletService>().GetWallet()).Items.ToDictionary(item => item.Item, item => item.Count);
        Assert.Equal((10, 20), (goods["xp_big"], goods["enhance_small"]));

        // Refused before the store is asked, and the screen says so before the tap.
        Assert.Equal(PurchasesErrorCodes.OnlyOnce, (await buyer.OfferAsync(Starter, store)).Refused);
        var now = await buyer.RefusedAsync(PurchasesErrorCodes.OnlyOnce, () => buyer.StartAsync(Starter, store));
        Assert.Equal(PurchasesErrorCodes.OnlyOnce, now.Offers.Single(offer => offer.Id == Starter).Refused);
        Assert.Null(now.Offers.Single(offer => offer.Id == Card).Refused);

        // The money that comes all the same, with a start that was let in, with one that is over, and without one.
        var without = shop.Store(store).Sell(Starter, null, shop.Now);
        foreach (var proof in new[] { second, open, without, open })
        {
            var receipt = await buyer.DeliverAsync(proof);
            Assert.Equal((store == PurchaseStore.Google ? PurchaseOutcome.MoneyBack : PurchaseOutcome.Held, 0, false), (receipt.Outcome, receipt.Crystals, receipt.Finish));
        }
        Assert.Equal(PurchaseOutcome.Given, (await buyer.DeliverAsync(first)).Outcome);
        Assert.Equal(("30, 0, 0", 499), (await buyer.HasAsync(), await buyer.UsedAsync()));
        await shop.AllToldAsync();
        foreach (var proof in new[] { second, open, without })
        {
            var back = $"back {shop.Store(store).Of(proof).Key.Key}";
            Assert.Equal(store == PurchaseStore.Google ? 1 : 0, shop.Store(store).Calls.Count(call => call == back));
            Assert.DoesNotContain($"close {shop.Store(store).Of(proof).Key.Key}", shop.Store(store).Calls);
        }
        // Support hears of each that is held, once.
        Assert.Equal(store == PurchaseStore.Apple ? 3 : 0, shop.Log.Lines.Count(line => line.StartsWith("Critical", StringComparison.Ordinal) && line.Contains("OnlyOnce", StringComparison.Ordinal) && line.Contains(buyer.Id.ToString(), StringComparison.Ordinal)));

        // Not after a refund either: the units would be free.
        await shop.RefundAsync(first, 100_000);
        await buyer.RefusedAsync(PurchasesErrorCodes.OnlyOnce, () => buyer.StartAsync(Starter, store));
        Assert.NotEqual(PurchaseOutcome.Given, (await buyer.DeliverAsync(shop.Store(store).Sell(Starter, null, shop.Now))).Outcome);
    }

    /// <summary>Two payments of one player at one moment, on two servers.</summary>
    [Fact]
    public async Task OnlyOnceInARace()
    {
        await using var one = await PurchaseServer.OwnAsync(postgres);
        await using var two = await PurchaseServer.OwnAsync(postgres, one.Server.Database);
        for (var round = 0; round < 8; round++)
        {
            using var buyer = await one.BuyerAsync();
            using var phone = two.Server.Connect(buyer.Player.Account.Token);
            var (here, id) = (await buyer.PayAsync(Starter), await buyer.StartAsync(Starter));
            var there = two.Google.Sell(Starter, id, two.Now);
            var receipts = await Task.WhenAll(Task.Run(() => buyer.DeliverAsync(here)), Task.Run(() => buyer.DeliverAsync(there, phone: phone)));
            Assert.Equal([PurchaseOutcome.Given, PurchaseOutcome.MoneyBack], receipts.Select(receipt => receipt.Outcome).Order());
            Assert.Equal(("30, 0, 0", 499), (await buyer.HasAsync(), await buyer.UsedAsync()));
        }
    }

    /// <summary>A second one that comes for another player's start, and two pieces in one purchase.</summary>
    [Fact]
    public async Task NoWayAround()
    {
        using var buyer = await shop.BuyerAsync();
        using var friend = await shop.BuyerAsync();
        var pair = shop.Google.Sell(Starter, await buyer.StartAsync(Starter), shop.Now, pieces: 2);
        Assert.Equal(PurchaseOutcome.MoneyBack, (await buyer.DeliverAsync(pair)).Outcome);
        Assert.Equal(("0, 0, 0", 0), (await buyer.HasAsync(), await buyer.UsedAsync()));

        // Nothing was given for that, so one can still be bought.
        var second = await buyer.PayAsync(Starter);
        await buyer.BuyAsync(Starter);
        Assert.Equal((PurchaseOutcome.MoneyBack, false), await friend.DeliverAsync(second) is var receipt ? (receipt.Outcome, receipt.Finish) : default);
        Assert.Equal(("30, 0, 0", "0, 0, 0"), (await buyer.HasAsync(), await friend.HasAsync()));
        Assert.Null((await friend.OfferAsync(Starter)).Refused);
    }

    [Fact]
    public async Task ChoiceTicket()
    {
        using var buyer = await shop.BuyerAsync();
        await using var scope = shop.Server.Services.CreateAsyncScope();
        var pool = scope.ServiceProvider.GetRequiredService<GameConfig>().Tables.MoneyOfferTable.FindById(Starter).ChoiceOf;
        Assert.True(pool.Count > 1);

        // Before the purchase it shows what it will offer, and gives nothing.
        var before = (await buyer.Packs().GetPacks()).Ticket;
        Assert.Equal((TicketState.None, Starter, null), (before.State, before.Offer, before.Chosen));
        Assert.Equal(pool, before.Units);
        Assert.Equal(TicketState.None, (await NoAsync(PacksErrorCodes.NoTicket, () => buyer.UseAsync(pool[0]))).Ticket.State);

        await buyer.BuyAsync(Starter);
        Assert.Empty((await buyer.Player.Phone.BoxAsync()).Units);
        Assert.Equal((TicketState.Ready, Starter), (await buyer.Packs().GetPacks()).Ticket is var ready ? (ready.State, ready.Offer) : default);
        foreach (var unit in new[] { "u01", "", "nobody", pool[1].ToUpperInvariant(), null! })
            Assert.Equal(TicketState.Ready, (await NoAsync(PacksErrorCodes.NotOffered, () => buyer.UseAsync(unit))).Ticket.State);

        // Two phones, many taps, different wishes: one unit.
        using var phone = buyer.SecondPhone();
        var same = new UseTicketRequest { RequestId = Guid.NewGuid(), Unit = pool[1] };
        var replies = await Task.WhenAll(Enumerable.Range(0, 8).Select(i => Task.Run(async () =>
        {
            try
            {
                return i < 4 ? await buyer.Packs(i % 2 == 0 ? phone : null).UseTicket(same) : await buyer.UseAsync(pool[i % pool.Count], i % 2 == 0 ? phone : null);
            }
            catch (Grpc.Core.RpcException e) when (e.Status.Detail == PacksErrorCodes.TicketUsed)
            {
                return null;
            }
        })));
        var mine = Assert.Single((await buyer.Player.Phone.BoxAsync()).Units);
        Assert.All(replies.OfType<UseTicketReply>(), reply => Assert.Equal(mine.Id, Assert.Single(reply.Received.Lines).Unit!.Id));
        Assert.NotEmpty(replies.OfType<UseTicketReply>());
        Assert.Contains(mine.Unit, pool);
        Assert.InRange(mine.Luck, 1, 100);
        var after = (await NoAsync(PacksErrorCodes.TicketUsed, () => buyer.UseAsync(pool[0]))).Ticket;
        Assert.Equal((TicketState.Used, mine.Unit), (after.State, after.Chosen));
        Assert.Equal(pool, after.Units);
    }

    /// <summary>A full box is no reason to lose it.</summary>
    [Fact]
    public async Task AFullBoxSendsItByMail()
    {
        using var buyer = await shop.BuyerAsync();
        await buyer.BuyAsync(Starter);
        await using var scope = shop.Server.Services.CreateAsyncScope();
        var places = scope.ServiceProvider.GetRequiredService<BoxRules>().UnitPlaces;
        foreach (var units in Enumerable.Repeat(Gift.Unit("u01", 1), places).Chunk(100)) await buyer.Player.Phone.GiveAsync(units);
        // Later copies of one unit may have become tokens, so fill up what is left with others.
        for (var free = places - (await buyer.Player.Phone.BoxAsync()).Units.Length; free > 0; free--) await buyer.Player.Phone.GiveAsync(Gift.Unit("u06", 1));
        var line = Assert.Single((await buyer.UseAsync("u04")).Received.Lines);
        Assert.Equal((ReceivedAs.UnitInMail, "u04"), (line.As, line.Id));
        Assert.Equal("Packs.UseTicket", (await buyer.Player.Phone.MailAsync()).Single(mail => mail.Id == line.MailId).Reason);
    }
}
