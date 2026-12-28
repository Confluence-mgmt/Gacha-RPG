using System.Text.RegularExpressions;
using Game.Contracts;
using Game.Server.Data;
using Game.Server.Packs;
using Game.Server.Refunds;
using Game.Server.Tests.Purchases;
using Grpc.Core;
using MagicOnion.Client;
using MessagePack;
using Microsoft.Extensions.DependencyInjection;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Packs;

/// <summary>What a buyer does with a card and a ticket, and what a store says of them later.</summary>
internal static class PackSteps
{
    public const string Card = "monthly_card", Starter = "starter_pack";

    /// <summary>The hour at which a day of the game begins, from missions.json. Noon of the first day is PrivacySamples.Now.</summary>
    public static readonly TimeSpan DayStart = TimeSpan.FromHours(4);

    public static IPacksService Packs(this Buyer buyer, TestClient? phone = null) => (phone ?? buyer.Player.Phone).Service<IPacksService>().WithHeaders(buyer.Player.Headers());

    public static async Task<CardDaysReply> TakeAsync(this Buyer buyer, TestClient? phone = null) => await buyer.Packs(phone).TakeCardDays(new() { RequestId = Guid.NewGuid() });

    public static async Task<UseTicketReply> UseAsync(this Buyer buyer, string unit, TestClient? phone = null) =>
        await buyer.Packs(phone).UseTicket(new() { RequestId = Guid.NewGuid(), Unit = unit });

    public static async Task<string> BuyAsync(this Buyer buyer, string offer, PurchaseStore store = PurchaseStore.Google)
    {
        var proof = await buyer.PayAsync(offer, store);
        var receipt = await buyer.DeliverAsync(proof);
        Assert.Equal((PurchaseOutcome.Given, offer, false), (receipt.Outcome, receipt.Offer, receipt.WasDouble));
        return proof;
    }

    /// <summary>Bought, free, owed.</summary>
    public static async Task<string> HasAsync(this Buyer buyer)
    {
        var now = await buyer.Player.Phone.Service<IWalletService>().GetWallet();
        return $"{now.CrystalsPaid}, {now.CrystalsFree}, {now.CrystalsOwed}";
    }

    /// <summary>Days ready and days to come.</summary>
    public static async Task<string> CardAsync(this Buyer buyer)
    {
        var card = (await buyer.Packs().GetPacks()).Card;
        Assert.Equal(card.DaysReady * 2, card.CrystalsReady);
        return $"{card.DaysReady}, {card.DaysToCome}";
    }

    public static async Task<PacksInfo> NoAsync(string code, Func<Task> call)
    {
        var refusal = await Assert.ThrowsAsync<RpcException>(call);
        Assert.Equal((StatusCode.FailedPrecondition, code), (refusal.StatusCode, refusal.Status.Detail));
        return MessagePackSerializer.Deserialize<PacksRefused>(refusal.Trailers.GetValueBytes(PacksRefused.Trailer)!, Game.Server.Hosting.Wire.Options).Now;
    }

    /// <summary>The store says how much of it is paid back now, and it is settled.</summary>
    public static async Task RefundAsync(this PurchaseServer shop, string proof, int share)
    {
        shop.Now += TimeSpan.FromSeconds(1);
        var store = shop.Store(proof.Contains("Apple", StringComparison.Ordinal) ? PurchaseStore.Apple : PurchaseStore.Google);
        await shop.Server.Services.GetRequiredService<RefundJob>().SayAsync(StoreRefund.OfShare(store.Of(proof).Key, share, shop.Now), default);
        await shop.SettledAsync();
    }

    public static Task SettledAsync(this PurchaseServer shop) => Data.Waits.UntilAsync(async () => await ScalarAsync<long>(shop.Server.Database,
        "SELECT count(*) FROM refunds JOIN purchase_payments p USING (store, sandbox, key) WHERE turn > done_turn AND p.step = 1") == 0, "a refund was not settled");
}
