namespace Game.Config.Validator;

/// <summary>money.json. A mistake here costs a player real money, so also a closed offer is held to it: what was bought may still arrive.</summary>
internal sealed partial class LinkCheck
{
    /// <summary>
    /// How many times dearer or cheaper than in the smallest pack a crystal may be. The spec's list goes from 40 cents down to 33, so
    /// this lets every sensible discount through and stops a number with a digit too many or too few.
    /// </summary>
    private const int MostApart = 2;

    [Check]
    private void Money()
    {
        var offers = tables.MoneyOfferTable.All;
        var open = offers.Where(o => o.Closed == null).ToList();
        foreach (var (store, product) in new (string, Func<MoneyOffer, string>)[] { ("apple", o => o.Apple), ("google", o => o.Google) })
            foreach (var same in offers.GroupBy(product, StringComparer.Ordinal))
                foreach (var twice in same.Skip(1)) Bad("money", twice.Id, $"{store}: \"{same.Key}\" is also the product of {same.First().Id}");
        foreach (var offer in offers) CheckOffer(offer);
        foreach (var kind in new[] { OfferKind.MonthlyCard, OfferKind.StarterPack })
            foreach (var second in open.Where(o => o.Kind == kind).Skip(1)) Bad("money", second.Id, $"is the second {Words(kind)} for sale, each player gets one");
        MoneyOffer[] packs = [.. open.Where(IsPack).OrderBy(o => o.Gives[0].Count).ThenBy(o => o.Id, StringComparer.Ordinal)];
        MoneyOffer[] pulls = [.. open.Where(o => o is { Kind: OfferKind.DirectPull, Pull: not null }).OrderBy(o => o.Pull!.Count)];
        Packs(packs);
        // Where nothing at all is sold for money, a pull is not either.
        if (offers.Count > 0) DirectPulls(pulls);
        if (packs.Length > 0) Prices(packs[0], [.. packs.Skip(1).Select(o => (o, o.Gives[0].Count)), .. pulls.Select(o => (o, o.Pull!.WorthCrystals))]);
        Times();
    }

    /// <summary>An account that leaves waits for its payments only so long, and then what comes for it gives nothing.</summary>
    private void Times()
    {
        if (config is { Money: { } money, Privacy: { } privacy } && money.WaitingOpenHours > privacy.PaymentWaitDays * 24)
            Bad("money", "rules", $"waitingOpenHours: a purchase may wait {money.WaitingOpenHours} hours, and an account that is deleted waits for it only {privacy.PaymentWaitDays * 24} (paymentWaitDays in regions.json)");
    }

    private void Prices(MoneyOffer smallest, IEnumerable<(MoneyOffer Offer, int Crystals)> others)
    {
        foreach (var (offer, crystals) in others)
        {
            var (here, there) = ((long)offer.UsCents * smallest.Gives[0].Count, (long)smallest.UsCents * crystals);
            if (here > there * MostApart) Bad("money", offer.Id, $"usCents: a crystal costs more than {MostApart} times as much as in {smallest.Id}");
            if (here * MostApart < there) Bad("money", offer.Id, $"usCents: a crystal costs less than 1/{MostApart} of what it costs in {smallest.Id}");
        }
    }

    private void CheckOffer(MoneyOffer o)
    {
        // Both stores have such a price for every dollar. Any other one is a slip of the finger.
        if (o.UsCents % 100 != 99) Bad("money", o.Id, $"usCents: {o.UsCents} does not end in 99 cents");
        void Only(string key, bool there, OfferKind kind) { if (there != (o.Kind == kind)) Bad("money", o.Id, $"{key}: is only and always at a {Words(kind)}"); }
        Only("pull", o.Pull != null, OfferKind.DirectPull);
        Only("daily", o.Daily != null, OfferKind.MonthlyCard);
        Only("choiceOf", o.ChoiceOf.Count > 0, OfferKind.StarterPack);
        if (o.FirstDouble && o.Kind != OfferKind.CrystalPack) Bad("money", o.Id, "firstDouble: is only for crystal packs");
        // The key that closes it for children and in some countries.
        if (o.Kind == OfferKind.DirectPull && !o.Random) Bad("money", o.Id, "random: it is a pull, so its content is random");
        if (o.Kind != OfferKind.DirectPull && o.Random) Bad("money", o.Id, "random: nothing in it is random");

        if (o.Kind == OfferKind.DirectPull && o.Gives.Count > 0) Bad("money", o.Id, "gives: a direct pull gives its pull and nothing else");
        if (o.Kind is OfferKind.CrystalPack or OfferKind.MonthlyCard && !(o.Gives.Count == 1 && AreCrystals(o.Gives[0]))) Bad("money", o.Id, $"a {Words(o.Kind)} gives crystals and nothing else");
        if (o.Kind == OfferKind.StarterPack && o.Gives.Count == 0) Bad("money", o.Id, "gives: is missing");
        Once("money", o.Id, o.Gives.Select(gain => gain.Id ?? ""));
        foreach (var gain in o.Gives)
        {
            CheckReward("money", o.Id, gain);
            var useless = gain.Kind == RewardKind.Material ? tables.MaterialTable.TryFindById(gain.Id ?? "", out var material) && material.Unspendable != null
                : tables.CurrencyTable.TryFindById(gain.Id ?? "", out var currency) && currency.Unspendable != null;
            if (useless && o.Closed == null) Bad("money", o.Id, $"sells {gain.Id}, which nobody can use");
            if (gain.Kind == RewardKind.Currency && tables.CurrencyTable.TryFindById(gain.Id ?? "", out var its) && its.Kind == CurrencyKind.Event) Bad("money", o.Id, $"{gain.Id} is the currency of an event, which ends");
        }
        foreach (var id in o.ChoiceOf)
        {
            Need("money", o.Id, Exists(RewardKind.Unit, id), $"unit \"{id}\"");
            if (!Exists(RewardKind.Unit, id)) continue;
            if (TierOf(RewardKind.Unit, id) is not Tier.Star5 and var tier) Bad("money", o.Id, $"{id} is {tier}, the ticket is for 5-star units");
            if (o.Closed == null && tables.BannerTable.All.FirstOrDefault(b => b.Kind == BannerKind.Limited && b.Featured == id) is { } banner) Bad("money", o.Id, $"{id} is the featured unit of {banner.Id}, which is won only there");
        }
    }

    /// <summary>From the smallest to the biggest: each costs more and is no worse for each crystal.</summary>
    private void Packs(IReadOnlyList<MoneyOffer> packs)
    {
        foreach (var (small, big) in packs.Zip(packs.Skip(1)))
        {
            if (big.UsCents <= small.UsCents) Bad("money", big.Id, $"costs no more than {small.Id}, which gives no more crystals");
            else if ((long)big.UsCents * small.Gives[0].Count > (long)small.UsCents * big.Gives[0].Count) Bad("money", big.Id, $"is worse for each crystal than {small.Id}");
        }
        // One of them alone would be a trap: the shop says "the first of each size is double".
        foreach (var other in packs.Where(o => o.FirstDouble != packs[0].FirstDouble)) Bad("money", other.Id, $"firstDouble: is not the same as at {packs[0].Id}");
    }

    /// <summary>Spec 11.4 and 18.4: a pull can be bought directly on every banner, and it is the same pull as the one for crystals.</summary>
    private void DirectPulls(IReadOnlyList<MoneyOffer> pulls)
    {
        if (pulls.FirstOrDefault(o => o.Pull!.Count == 1) is { } single)
            foreach (var many in pulls.Where(o => o.UsCents > (long)o.Pull!.Count * single.UsCents)) Bad("money", many.Id, $"usCents: costs more than {many.Pull!.Count} times {single.Id}");
        foreach (var banner in tables.BannerTable.All)
        {
            var sizes = new Dictionary<int, int> { [1] = banner.CrystalsSingle, [banner.MultiCount] = banner.CrystalsMulti };
            foreach (var offer in pulls)
            {
                if (!sizes.TryGetValue(offer.Pull!.Count, out var crystals)) Bad("money", offer.Id, $"{banner.Id} has no {offer.Pull.Count} pulls at once");
                else if (crystals != offer.Pull.WorthCrystals) Bad("money", offer.Id, $"pull.worthCrystals: is {offer.Pull.WorthCrystals}, {banner.Id} wants {crystals}");
            }
            foreach (var count in sizes.Keys)
                if (pulls.Count(o => o.Pull!.Count == count) is not 1 and var found)
                    Bad("money", "offers", found == 0 ? $"nobody can buy {count} pulls directly on {banner.Id}" : $"{found} offers sell {count} pulls directly");
        }
    }

    private bool IsPack(MoneyOffer o) => o.Kind == OfferKind.CrystalPack && o.Gives.Count == 1 && AreCrystals(o.Gives[0]);

    private bool AreCrystals(Reward gain) => gain.Kind == RewardKind.Currency && tables.CurrencyTable.TryFindById(gain.Id ?? "", out var its) && its.Kind == CurrencyKind.Crystals;

    private static string Words(OfferKind kind) => kind switch
    {
        OfferKind.CrystalPack => "crystal pack",
        OfferKind.DirectPull => "direct pull",
        OfferKind.MonthlyCard => "monthly card",
        _ => "starter pack",
    };
}
