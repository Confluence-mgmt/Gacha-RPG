using Game.Config;
using Game.Contracts;
using Game.Server.Data;
using Game.Server.Refunds;
using Game.Server.Wallet;
using Npgsql;

namespace Game.Server.Purchases;

/// <summary>
/// What one kind of offer gives. A kind without one cannot be started, and money that comes for it all the same is held. Registered with
/// AddScoped&lt;IOfferGoods, ...&gt;. Everything here came through money, so its crystals are bought ones.
/// </summary>
public interface IOfferGoods
{
    OfferKind Kind { get; }

    /// <summary>Before anything of a start is written. It refuses by throwing, for what only this kind knows, such as a banner that is over.</summary>
    Task MayStartAsync(Change change, StartPurchaseRequest request, MoneyOffer offer) => Task.CompletedTask;

    /// <summary>The start is written. What the player was shown is kept here, for when the money comes.</summary>
    Task StartedAsync(Change change, StartPurchaseRequest request, Guid start, MoneyOffer offer) => Task.CompletedTask;

    /// <summary>How many crystals GiveAsync will make. It is written down with the payment, for a refund.</summary>
    long CrystalsOf(MoneyOffer offer, int pieces, bool isDouble);

    /// <summary>
    /// The same where it depends on more than the offer. This is what the desk asks and writes down, in the change of GiveAsync and before it.
    /// It only looks.
    /// </summary>
    /// <param name="start">As in GiveAsync.</param>
    /// <param name="paidAt">Says the store, never later than now.</param>
    Task<long> CrystalsAsync(Change change, MoneyOffer offer, int pieces, bool isDouble, Guid? start, DateTimeOffset paidAt) => Task.FromResult(CrystalsOf(offer, pieces, isDouble));

    /// <summary>
    /// The player @me may have no more of it. Then a start is refused before the store is asked, and money that comes all the same is given
    /// back or held, whatever was started.
    /// </summary>
    /// <param name="pieces">So many are asked for at once.</param>
    Task<bool> IsOneTooManyAsync(Func<string, NpgsqlCommand> command, int pieces, CancellationToken cancel) => Task.FromResult(false);

    /// <summary>
    /// The player @me may not begin one now. Then a start is refused with this code before the store is asked, and the screen knows it before the
    /// tap. What was begun before is booked all the same.
    /// </summary>
    Task<string?> WhyNotNowAsync(Func<string, NpgsqlCommand> command, CancellationToken cancel) => Task.FromResult<string?>(null);

    /// <summary>In the change of the player who gets it, once for each payment.</summary>
    /// <param name="payment">Which one it is, for whatever has to be found again after a refund.</param>
    /// <param name="start">The start that it paid. Null: none, or one that was paid before.</param>
    Task GiveAsync(Change change, IChangeRequest request, StoreKey payment, Guid? start, MoneyOffer offer, int pieces, bool isDouble);

    /// <summary>
    /// What a refund of all of it takes, in crystals, and what else ends with it. A part takes its share of that, and the code in Refunds/ does the taking. It asks in the
    /// change of whoever got the goods, each time that the store says something else about the money. A kind that still runs, or has something
    /// unused, ends that here, or lets it go on when <see cref="RefundedShare.IsNone"/>. Units, items and gold always stay.
    /// </summary>
    Task<RefundTakes> RefundAsync(Change change, RefundedPurchase purchase);

    /// <summary>True: what <see cref="RefundAsync"/> says is for the share of now, not for all of it, and nobody takes a share of that again.</summary>
    bool CountsTheShare => false;
}

/// <param name="Days">So many days of a card do not come any more, for the mail. Below zero: they come after all. Always only what is new.</param>
/// <param name="Tickets">The same with a ticket that was not used.</param>
public readonly record struct RefundTakes(long Crystals, int Days = 0, int Tickets = 0);

/// <param name="Crystals">All that CrystalsOf said when it was booked.</param>
/// <param name="Share">So much of the money is back now.</param>
public sealed record RefundedPurchase(StoreKey Payment, MoneyOffer Offer, int Pieces, long Crystals, RefundedShare Share);

internal sealed class CrystalPacks(PlayerWallet wallet) : IOfferGoods
{
    public OfferKind Kind => OfferKind.CrystalPack;

    /// <summary>Of several pieces only the first is the first.</summary>
    public long CrystalsOf(MoneyOffer offer, int pieces, bool isDouble) => checked(offer.Gives.Sum(gain => (long)gain.Count) * (pieces + (isDouble ? 1 : 0)));

    public Task GiveAsync(Change change, IChangeRequest request, StoreKey payment, Guid? start, MoneyOffer offer, int pieces, bool isDouble) =>
        wallet.GivePaidCrystalsAsync(change, request, "Purchases.CrystalPack", CrystalsOf(offer, pieces, isDouble));

    public Task<RefundTakes> RefundAsync(Change change, RefundedPurchase purchase) => Task.FromResult(new RefundTakes(purchase.Crystals));
}
