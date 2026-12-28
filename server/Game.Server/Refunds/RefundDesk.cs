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
    private const string Taken = "Refunds.Taken", Back = "Refunds.Back";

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
        var wanted = kind.CountsTheShare ? takes.Crystals : share.Of(takes.Crystals);
        await MoveAsync(change, request, key, wanted);
        await TellAsync(change, request, takes);
        if (await spending.RefundAsync(change, payment.CountId!.Value.ToString(), payment.Cents - share.Of(payment.Cents)) is { } unknown)
            throw new InvalidOperationException($"A payment that was given is not in the monthly count: {unknown}");
        await RefundRows.DoneAsync(change, key, said.Turn);
        return true;
    }

    /// <summary>
    /// What ended besides the crystals, in a letter of its own: also a part of the money that takes no crystal can take a day. It says only what
    /// is new since the last word of the store.
    /// </summary>
    private async Task TellAsync(Change change, IChangeRequest request, RefundTakes takes)
    {
        if (takes.Days != 0) await MailAsync(change, request, takes.Days > 0 ? "Refunds.DaysGone" : "Refunds.DaysBack", new MailFact { Name = "days", Count = Math.Abs(takes.Days) });
        if (takes.Tickets != 0) await MailAsync(change, request, takes.Tickets > 0 ? "Refunds.TicketGone" : "Refunds.TicketBack", new MailFact { Name = "tickets", Count = Math.Abs(takes.Tickets) });
    }

    private Task MailAsync(Change change, IChangeRequest request, string reason, params MailFact[] facts) =>
        box.MailAsync(change, request, reason, [Gift.Goods(WalletItems.Gold, settings.Value.MailGold)], facts);

    private async Task MoveAsync(Change change, IChangeRequest request, StoreKey key, long wanted)
    {
        var standing = await RefundRows.StandingAsync(change, key);
        var (before, now) = (standing.Sum(part => part.Crystals), standing.Sum(part => part.Crystals));
        var (gone, last) = (0L, (Balances?)null); // out of the wallet, below zero into it

        // Too much was taken: the newest comes back first, each exactly as the wallet had it.
        for (var i = standing.Count - 1; now > wanted; i--)
        {
            var back = await wallet.UndoTakeBackAsync(change, request, Back, standing[i].Id);
            await RefundRows.UndoneAsync(change, standing[i].Id, clock.GetUtcNow());
            (now, gone, last) = (now - standing[i].Crystals, gone - back.Paid - back.Free, back.Now);
        }
        if (now < wanted)
        {
            var id = Guid.NewGuid(); // each part is one of its own, also the same share again after it came back
            var taken = await wallet.TakeBackCrystalsAsync(change, request, Taken, id, wanted - now);
            await RefundRows.TakenAsync(change, key, id, wanted - now, clock.GetUtcNow());
            (gone, last) = (gone + taken.Paid + taken.Free, taken.Now);
        }
        if (wanted == before || last == null) return;

        // The wallet shows how much is owed, and only this says why. Each case has its own text: what was spent did not go back, and what
        // only made the debt smaller did not come back.
        var (all, moved, owes) = (Math.Abs(wanted - before), Math.Abs(gone), last.CrystalsOwed > 0);
        var reason = wanted > before
            ? moved == all ? Taken : moved > 0 ? "Refunds.PartOwed" : "Refunds.AllOwed"
            : moved == all ? Back : moved > 0 ? "Refunds.BackAndFree" : owes ? "Refunds.OwedLess" : "Refunds.Free";
        await MailAsync(change, request, reason,
            new MailFact { Name = "crystals", Count = all }, new MailFact { Name = "moved", Count = moved }, new MailFact { Name = "owed", Count = last.CrystalsOwed });
    }
}
