using Game.Config;
using Game.Contracts;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Privacy;
using Grpc.Core;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Game.Server.Purchases;

/// <summary>
/// Books what a store has said about a purchase, all of it in one change: the payment, the start, the monthly count, the goods, and the
/// note that the store has to be told. Whoever brings the same purchase later, from anywhere, finds the payment and gets the first answer.
/// </summary>
public sealed class PurchaseDesk(
    GameConfig config, IEnumerable<IOfferGoods> goods, Stores stores, PurchaseStarts starts, PrivacyRules rules, PlayersWho players, PlayerAccess access, PlayerSpending spending,
    IOptions<PurchasesSettings> settings, TimeProvider clock, ILogger<PurchaseDesk> log)
{
    /// <summary>Whose it is, if somebody else brings it. It never changes: neither the player of a payment nor that of a start does.</summary>
    public static async Task<Guid?> OwnerAsync(Func<string, NpgsqlCommand> command, StorePurchase purchase, CancellationToken cancel) =>
        (await PurchaseRows.PaymentAsync(command, purchase.Key, cancel))?.Player
        ?? (purchase.PurchaseId is { } id ? (await PurchaseRows.StartAsync(command, id, cancel))?.Player : null);

    /// <param name="mine">Of the player who brings it.</param>
    /// <param name="other">Of <see cref="OwnerAsync"/>, if that is another one.</param>
    /// <param name="purchase">Fresh from the store.</param>
    /// <param name="bySupport">
    /// Somebody looked at a held one and gives it to whom it is held for. A start that is unknown, or of another offer, then holds it no longer:
    /// it counts as one that nobody started. Age, country and a running deletion are asked as always.
    /// </param>
    public async Task<PurchaseReceipt> BookAsync(Change mine, Change? other, IChangeRequest request, StorePurchase purchase, bool bySupport = false)
    {
        var known = await PurchaseRows.PaymentAsync(mine.Command, purchase.Key, mine.Cancel);
        if (known is { Step: not PaymentStep.Held }) return Receipt(known, mine.PlayerId);

        var start = purchase.PurchaseId is { } id ? await PurchaseRows.StartAsync(mine.Command, id, mine.Cancel) : null;
        var owner = known?.Player ?? start?.Player ?? mine.PlayerId;
        if (bySupport && (start == null || start.Offer != OfferOf(purchase)?.Id)) (purchase, start) = (purchase with { PurchaseId = null }, null);
        // Held for somebody since we looked: the next try finds that player.
        var change = owner == mine.PlayerId ? mine : other?.PlayerId == owner ? other : throw new RefusedException(StatusCode.Unavailable, ErrorCodes.TryAgain);
        if (purchase.Key.Sandbox && !settings.Value.IsTester(owner) && !await PurchaseRows.IsTesterAsync(change.Command, change.Cancel))
        {
            log.LogWarning("A purchase in the sandbox of {Store} came from {Player}, and account {Owner} is no tester. Nothing was given", purchase.Key.Store, mine.PlayerId, owner);
            throw NotGood();
        }
        if (purchase.State != StoreState.Paid) return await NotYetAsync(change, purchase, start);
        // Else a store whose clock is ahead would put off the alarm for as long.
        var now = clock.GetUtcNow();
        if (purchase.PaidAt > now) purchase = purchase with { PaidAt = now };

        var payment = await JudgeAsync(change, change == mine && !bySupport, purchase, start);
        // First of all, so that of two who bring it at once only one goes on.
        if (!await PurchaseRows.ClaimAsync(change.Command, payment, now, change.Cancel))
            return Receipt(await PurchaseRows.PaymentAsync(change.Command, purchase.Key, change.Cancel) ?? throw new InvalidOperationException("A payment that is there is gone"), mine.PlayerId);

        if (payment.Step == PaymentStep.Given)
        {
            var offer = config.Tables.MoneyOfferTable.FindById(payment.Offer!);
            if (payment.Start is { } paid) await PurchaseRows.MoveAsync(change.Command, paid, StartStep.Paid, change.Cancel);
            await spending.PaidAsync(change, payment.CountId!.Value.ToString(), payment.Cents);
            await GoodsOf(offer)!.GiveAsync(change, request, payment.Key, payment.Start, offer, payment.Pieces, payment.Doubled);
        }
        else if (payment.Step == PaymentStep.Held && known?.Why != payment.Why)
        {
            log.LogCritical("A purchase at {Store} was paid and gives nothing: {Why}. Product {Product}, account {Player}. Somebody has to look at it", purchase.Key.Store, payment.Why, purchase.Product, owner);
        }
        // It never becomes anything, so it holds no part of the limit.
        if (payment.Why == WhyHeld.OnlyOnce && start is { IsHeld: true }) await starts.EndAsync(change, start);
        if (payment.Step != PaymentStep.Held) await PurchaseRows.TellLaterAsync(change.Command, payment, now, change.Cancel);
        return Receipt(payment, mine.PlayerId);
    }

    public static RefusedException NotGood() => new(StatusCode.FailedPrecondition, PurchasesErrorCodes.NotGood);

    /// <summary>A repeat gets this from the row, so it is the same after years.</summary>
    private static PurchaseReceipt Receipt(PaymentRow payment, Guid viewer) => payment.Step switch
    {
        PaymentStep.Given when payment.Player == viewer =>
            new() { Outcome = PurchaseOutcome.Given, Offer = payment.Offer!, Crystals = payment.Crystals, WasDouble = payment.Doubled, Finish = true },
        PaymentStep.Given => new() { Outcome = PurchaseOutcome.OtherAccount, Offer = payment.Offer!, Finish = true },
        // Not finished: Google gives back by itself what nobody consumed in three days, should our own word not get through.
        PaymentStep.MoneyBack => new() { Outcome = PurchaseOutcome.MoneyBack, Offer = payment.Offer ?? "" },
        _ => new() { Outcome = PurchaseOutcome.Held, Offer = payment.Offer ?? "" },
    };

    private async Task<PurchaseReceipt> NotYetAsync(Change change, StorePurchase purchase, StartRow? start)
    {
        var offer = OfferOf(purchase);
        var its = start is { } one && one.Offer == offer?.Id ? one : null; // else it is not that start which waits
        if (purchase.State == StoreState.Over)
        {
            if (its is { IsHeld: true }) await starts.EndAsync(change, its);
            return new() { Outcome = PurchaseOutcome.NotPaid, Offer = offer?.Id ?? "" };
        }
        if (its != null) await starts.WaitsAsync(change, its, purchase.Pieces);
        return new() { Outcome = PurchaseOutcome.Waiting, Offer = offer?.Id ?? "" };
    }

    /// <summary>What happens with money that was taken. It is never dropped without a row.</summary>
    /// <param name="isHere">The player who gets it is the one who brings it.</param>
    private async Task<PaymentRow> JudgeAsync(Change change, bool isHere, StorePurchase purchase, StartRow? start)
    {
        var offer = OfferOf(purchase);
        // One start is good for one payment. A second one with the same id counts as one that nobody started.
        var paid = start is { Step: not StartStep.Paid } ? start : null;
        var why = await WhyNotAsync(change, isHere, purchase, start, paid, offer);
        var cents = checked((paid?.Cents ?? offer?.UsCents ?? 0) * purchase.Pieces);
        var none = new PaymentRow(purchase.Key, change.PlayerId, null, null, purchase.Product, offer?.Id, purchase.Pieces, PaymentStep.Held, why, cents, 0, false, purchase.PaidAt);
        if (why is WhyHeld.NotAllowed or WhyHeld.AccountGone or WhyHeld.OnlyOnce && stores.Find(purchase.Key.Store) is { GivesMoneyBack: true }) return none with { Step = PaymentStep.MoneyBack };
        if (why != null) return none;

        var isDouble = offer!.FirstDouble && !(await PurchaseRows.DoubledAsync(change.Command, change.Cancel)).Contains(offer.Id);
        return none with
        {
            Step = PaymentStep.Given,
            Start = paid?.Id,
            CountId = paid?.Id ?? Guid.NewGuid(),
            Doubled = isDouble,
            Crystals = await GoodsOf(offer)!.CrystalsAsync(change, offer, purchase.Pieces, isDouble, paid?.Id, purchase.PaidAt),
        };
    }

    private async Task<WhyHeld?> WhyNotAsync(Change change, bool isHere, StorePurchase purchase, StartRow? start, StartRow? paid, MoneyOffer? offer)
    {
        if (purchase.PurchaseId != null && start == null) return WhyHeld.UnknownStart;
        var who = await players.ReadAsync(change.Command, change.PlayerId, change.Cancel);
        if (who.Deletion.IsDone) return WhyHeld.AccountGone;
        if (offer == null) return WhyHeld.UnknownProduct;
        if (paid != null && paid.Offer != offer.Id) return WhyHeld.OtherProduct; // a start that was used says only whose it is
        if (GoodsOf(offer) is not { } kind) return WhyHeld.NoGoods;
        if (await kind.IsOneTooManyAsync(change.Command, purchase.Pieces, change.Cancel)) return WhyHeld.OnlyOnce;
        if (paid != null) return null; // whoever was let in before the store took the money gets it, whatever changed since
        var feature = offer.Random ? Feature.PaidPull : Feature.Purchase;
        // The connection is that of whoever brings it, and says nothing about where somebody else is. It must not be written down there either.
        if (!isHere) return rules.Access.Ask(feature, who, clock.GetUtcNow()).Allows(feature) ? null : WhyHeld.NotAllowed;
        try
        {
            await access.NeedAsync(change, feature);
            return null;
        }
        catch (RefusedException)
        {
            return WhyHeld.NotAllowed;
        }
    }

    /// <summary>A closed offer too: what was bought before it closed gives what stands there.</summary>
    private MoneyOffer? OfferOf(StorePurchase purchase) => config.Tables.MoneyOfferTable.All.FirstOrDefault(offer =>
        (purchase.Key.Store == PurchaseStore.Apple ? offer.Apple : offer.Google) == purchase.Product);

    private IOfferGoods? GoodsOf(MoneyOffer offer) => goods.FirstOrDefault(one => one.Kind == offer.Kind);
}
