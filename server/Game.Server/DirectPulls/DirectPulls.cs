using System.ComponentModel.DataAnnotations;
using Game.Config;
using Game.Contracts;
using Game.Server.Box;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Purchases;
using Game.Server.Summon;
using Game.Server.Switches;
using Game.Server.Wallet;
using Grpc.Core;
using Microsoft.Extensions.Options;

namespace Game.Server.DirectPulls;

/// <summary>The "DirectPulls" section of the settings.</summary>
public sealed class DirectPullsSettings
{
    /// <summary>In the mail that says why crystals came and no pull. The mailbox carries none without a thing in it.</summary>
    [Range(1, 1_000)] public int MailGold { get; set; } = 1;
}

/// <summary>
/// A pull that money pays. It is rolled in the change that books the payment, on the banner that was shown when the purchase began. If a pull
/// for crystals would no longer be let through there, the player gets the price of the pull in bought crystals instead, never other odds.
/// </summary>
internal sealed class DirectPulls(
    SummonBook book, SummonRoller roller, PlayerWallet wallet, PlayerBox box, IOptions<DirectPullsSettings> settings, TimeProvider clock) : IOfferGoods
{
    // In the histories of the wallet and the box, and in the mail, where the app has a text for each. Stored: never rename one.
    private const string Rolled = "DirectPulls.Roll", Late = "DirectPulls.Late";

    public OfferKind Kind => OfferKind.DirectPull;

    /// <summary>For a payment that no start of ours belongs to: nobody was shown a banner, so all of it comes as its price.</summary>
    public long CrystalsOf(MoneyOffer offer, int pieces, bool isDouble) => checked((long)offer.Pull!.WorthCrystals * pieces);

    /// <summary>The same questions as before a pull for crystals. Age and country were asked before.</summary>
    public async Task MayStartAsync(Change change, StartPurchaseRequest request, MoneyOffer offer)
    {
        if (string.IsNullOrEmpty(request.Banner)) throw RefusedException.BadRequest();
        var banner = book.Find(request.Banner, clock.GetUtcNow());
        if (request.BannerVersion != banner.Version) throw Refused(SummonErrorCodes.BannerChanged);
        if (!IsSoldFor(banner, offer)) throw Refused(PurchasesErrorCodes.NotForSale);
        if (request.SeenPulls != (await SummonStore.StateAsync(change)).Of(banner).Pulls) throw Refused(SummonErrorCodes.CountersMoved);
    }

    public Task StartedAsync(Change change, StartPurchaseRequest request, Guid start, MoneyOffer offer)
    {
        var now = clock.GetUtcNow();
        var banner = book.Find(request.Banner, now);
        // A standard banner is another one from the moment on at which a hero joins it, and that can be this one.
        if (request.BannerVersion != banner.Version) throw Refused(SummonErrorCodes.BannerChanged);
        return DirectPullRows.AddAsync(change, start, new(request.Banner, request.BannerVersion, DirectOffers.OddsOf(banner), request.SeenPulls, offer.Pull!.Count, offer.Pull.WorthCrystals, now));
    }

    /// <summary>
    /// One page was shown, for one pull or one multi pull. So of several pieces bought at once only the first is rolled, and the others come as
    /// their price.
    /// </summary>
    public async Task<long> CrystalsAsync(Change change, MoneyOffer offer, int pieces, bool isDouble, Guid? start, DateTimeOffset paidAt)
    {
        if (start is not { } id || await DirectPullRows.ShownAsync(change, id) is not { } shown) return CrystalsOf(offer, pieces, isDouble);
        var all = checked(shown.Worth * pieces);
        if (AsShown(shown, paidAt) is not { } banner) return all;
        // The player pulled meanwhile, so the guarantee that was shown may be used up.
        if ((await SummonStore.StateAsync(change)).Of(banner).Pulls != shown.SeenPulls) return all;
        // Whatever closes a pull for crystals. The founder may have closed it because something is wrong with it.
        SwitchKey[] switches = [SwitchKey.All, new(SwitchKinds.Feature, "Summon"), new(SwitchKinds.Banner, shown.Banner)];
        return await SwitchStore.FirstAsync(change.Command, switches, change.Cancel) == null ? all - shown.Worth : all;
    }

    public async Task GiveAsync(Change change, IChangeRequest request, StoreKey payment, Guid? start, MoneyOffer offer, int pieces, bool isDouble)
    {
        // Decided once, by CrystalsAsync, and written down with the payment.
        var row = await PurchaseRows.PaymentAsync(change.Command, payment, change.Cancel) ?? throw new InvalidOperationException("A payment that was just written is gone");
        if (start is { } id && await DirectPullRows.ShownAsync(change, id) is { } shown && row.Crystals < shown.Worth * pieces)
        {
            var banner = AsShown(shown, row.PaidAt) ?? throw new InvalidOperationException("The banner is another one than a moment ago");
            var counters = (await SummonStore.StateAsync(change)).Of(banner);
            var now = clock.GetUtcNow();
            var result = await roller.RollAsync(change, request, Rolled, banner, counters, shown.Pulls, null, now);
            await DirectPullRows.RolledAsync(change, request, id, result, now);
        }
        if (row.Crystals == 0) return;
        await wallet.GivePaidCrystalsAsync(change, request, Late, row.Crystals);
        await box.MailAsync(change, request, Late, [Gift.Goods(WalletItems.Gold, settings.Value.MailGold)], [new() { Name = "crystals", Count = row.Crystals }]);
    }

    /// <summary>What was rolled stays, so its price of then is owed. If crystals came instead, they go: the same number.</summary>
    public async Task<long> RefundAsync(Change change, RefundedPurchase purchase) =>
        (await PurchaseRows.PaymentAsync(change.Command, purchase.Payment, change.Cancel))?.Start is { } start && await DirectPullRows.ShownAsync(change, start) is { } shown
            ? checked(shown.Worth * purchase.Pieces) : purchase.Crystals;

    /// <summary>
    /// The banner as it was when the store took the money, if it was open then and had the odds that the player saw. Else null. A clock of a
    /// store that is behind ours cannot have been paid before the start.
    /// </summary>
    private OpenBanner? AsShown(ShownPull shown, DateTimeOffset paidAt)
    {
        try
        {
            var banner = book.Find(shown.Banner, paidAt > shown.StartedAt ? paidAt : shown.StartedAt);
            return DirectOffers.OddsOf(banner) == shown.Odds && Fits(banner, shown) ? banner : null;
        }
        catch (RefusedException)
        {
            return null;
        }
    }

    /// <summary>
    /// The very offer that the page shows. When the banners of a new config do not go live (BannerShelf), its offers do all the same: then one
    /// of the same name can sell something else, or cost something else, than the player sees.
    /// </summary>
    private static bool IsSoldFor(OpenBanner banner, MoneyOffer offer) => banner.Direct.Any(one => (one.Id, one.Pull, one.UsCents) == (offer.Id, offer.Pull, offer.UsCents));

    /// <summary>Else the roller would refuse, and money that was paid could never be booked. MayStartAsync lets no such start through.</summary>
    private static bool Fits(OpenBanner banner, ShownPull shown) => shown.Pulls == 1 || shown.Pulls == banner.Row.MultiCount;

    private static RefusedException Refused(string code) => new(StatusCode.FailedPrecondition, code);
}
