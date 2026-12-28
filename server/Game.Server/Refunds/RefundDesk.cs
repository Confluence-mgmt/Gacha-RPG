using Game.Config;
using Game.Contracts;
using Game.Server.Box;
using Game.Server.Data;
using Game.Server.Privacy;
using Game.Server.Purchases;
using Game.Server.Wallet;
using Microsoft.Extensions.Options;

namespace Game.Server.Refunds;

/// <summary>
/// Brings what was taken for a refund to what the store says now, all of it in one change of the player: the crystals, the monthly count, the
/// mail and the note that it is done. It works out the difference, so it does not matter how often it runs or what was said in between.
/// </summary>
public sealed class RefundDesk(
    GameConfig config, IEnumerable<IOfferGoods> goods, PlayerWallet wallet, PlayerBox box, PlayerSpending spending, IOptions<RefundsSettings> settings, TimeProvider clock)
{
    // In the histories of the wallet and in the mail, where the app has a text for each. Stored: never rename one.
    private const string Taken = "Refunds.Taken", Owed = "Refunds.Owed", Back = "Refunds.Back", StillOwed = "Refunds.StillOwed";

    /// <returns>False: there was nothing to do.</returns>
    public async Task<bool> SettleAsync(Change change, IChangeRequest request, StoreKey key)
    {
        var said = await RefundRows.HoldAsync(change, key);
        if (said.Turn == said.DoneTurn) return false;
        if (await PurchaseRows.PaymentAsync(change.Command, key, change.Cancel) is not { Step: PaymentStep.Given } payment || payment.Player != change.PlayerId)
            throw new InvalidOperationException("A refund is to be settled for somebody who was given nothing");
        if (!config.Tables.MoneyOfferTable.TryFindById(payment.Offer!, out var offer) || goods.FirstOrDefault(one => one.Kind == offer.Kind) is not { } kind)
            throw new InvalidOperationException($"Nobody can say what a refund of {payment.Offer} takes");

        var share = RefundedShare.From(said.Share, said.PiecesLeft, payment.Pieces);
        var takes = await kind.RefundAsync(change, new(key, offer, payment.Pieces, payment.Crystals, share));
        var wanted = kind.CountsTheShare ? takes : share.Of(takes);
        await MoveAsync(change, request, key, wanted);
        if (await spending.RefundAsync(change, payment.CountId!.Value.ToString(), payment.Cents - share.Of(payment.Cents)) is { } unknown)
            throw new InvalidOperationException($"A payment that was given is not in the monthly count: {unknown}");
        await RefundRows.DoneAsync(change, key, said.Turn);
        return true;
    }

    private async Task MoveAsync(Change change, IChangeRequest request, StoreKey key, long wanted)
    {
        var standing = await RefundRows.StandingAsync(change, key);
        var (before, now) = (standing.Sum(part => part.Crystals), standing.Sum(part => part.Crystals));
        var (gone, owed, last) = (0L, 0L, (Balances?)null);

        // Too much was taken: the newest comes back first, each exactly as the wallet had it.
        for (var i = standing.Count - 1; now > wanted; i--)
        {
            var back = await wallet.UndoTakeBackAsync(change, request, Back, standing[i].Id);
            await RefundRows.UndoneAsync(change, standing[i].Id, clock.GetUtcNow());
            (now, gone, owed, last) = (now - standing[i].Crystals, gone - back.Paid - back.Free, owed - back.Owed, back.Now);
        }
        if (now < wanted)
        {
            var id = Guid.NewGuid(); // each part is one of its own, also the same share again after it came back
            var taken = await wallet.TakeBackCrystalsAsync(change, request, Taken, id, wanted - now);
            await RefundRows.TakenAsync(change, key, id, wanted - now, clock.GetUtcNow());
            (gone, owed, last) = (gone + taken.Paid + taken.Free, owed + taken.Owed, taken.Now);
        }
        if (wanted == before || last == null) return;

        // The wallet shows how much is owed, and only this says why.
        var isBack = wanted < before;
        await box.MailAsync(change, request, isBack ? last.CrystalsOwed > 0 ? StillOwed : Back : last.CrystalsOwed > 0 ? Owed : Taken,
            [Gift.Goods(WalletItems.Gold, settings.Value.MailGold)],
            [new() { Name = "crystals", Count = Math.Abs(wanted - before) }, new() { Name = "taken", Count = Math.Max(0, gone) }, new() { Name = "owed", Count = last.CrystalsOwed }]);
    }
}
