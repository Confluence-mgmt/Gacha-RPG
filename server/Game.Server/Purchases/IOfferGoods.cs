using Game.Config;
using Game.Contracts;
using Game.Server.Data;
using Game.Server.Wallet;

namespace Game.Server.Purchases;

/// <summary>
/// What one kind of offer gives. A kind without one cannot be started, and money that comes for it all the same is held. Registered with
/// AddScoped&lt;IOfferGoods, ...&gt;. Everything here came through money, so its crystals are bought ones.
/// </summary>
public interface IOfferGoods
{
    OfferKind Kind { get; }

    /// <summary>How many crystals GiveAsync will make. It is written down with the payment, for a refund.</summary>
    long CrystalsOf(MoneyOffer offer, int pieces, bool isDouble);

    /// <summary>In the change of the player who gets it, once for each payment.</summary>
    /// <param name="payment">Which one it is, for whatever has to be found again after a refund.</param>
    /// <param name="start">The start that it paid. Null: none, or one that was paid before.</param>
    Task GiveAsync(Change change, IChangeRequest request, StoreKey payment, Guid? start, MoneyOffer offer, int pieces, bool isDouble);
}

internal sealed class CrystalPacks(PlayerWallet wallet) : IOfferGoods
{
    public OfferKind Kind => OfferKind.CrystalPack;

    /// <summary>Of several pieces only the first is the first.</summary>
    public long CrystalsOf(MoneyOffer offer, int pieces, bool isDouble) => checked(offer.Gives.Sum(gain => (long)gain.Count) * (pieces + (isDouble ? 1 : 0)));

    public Task GiveAsync(Change change, IChangeRequest request, StoreKey payment, Guid? start, MoneyOffer offer, int pieces, bool isDouble) =>
        wallet.GivePaidCrystalsAsync(change, request, "Purchases.CrystalPack", CrystalsOf(offer, pieces, isDouble));
}
