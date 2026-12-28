using System.Security.Cryptography;
using System.Text.Json;
using Game.Config;
using Game.Contracts;
using Game.Server.Summon;

namespace Game.Server.DirectPulls;

/// <summary>What sells the pulls of a banner for money, and what of the banner decides whether it is still the same one. No database in here.</summary>
internal static class DirectOffers
{
    /// <summary>The smallest first. Only those that are worth what the same pull costs here in crystals: that is what a late one gives and a refunded one owes.</summary>
    public static MoneyOffer[] Of(GameConfig config, Banner banner) =>
        [.. config.Tables.MoneyOfferTable.All.Where(offer => offer is { Kind: OfferKind.DirectPull, Closed: null, Pull: { } pull }
                && ((pull.Count == 1 && pull.WorthCrystals == banner.CrystalsSingle) || (pull.Count == banner.MultiCount && pull.WorthCrystals == banner.CrystalsMulti)))
            .OrderBy(offer => offer.Pull!.Count).ThenBy(offer => offer.Id, StringComparer.Ordinal)];

    public static DirectPullInfo? Show(IReadOnlyList<MoneyOffer> offers, ShownBanner shown)
    {
        if (offers.Count == 0) return null;
        var pulls = (shown.Featured == null ? shown.SureAt : shown.FeaturedWithin) ?? 0;
        return new()
        {
            Offers = [.. offers.Select(offer => new DirectPullOffer { Id = offer.Id, Pulls = offer.Pull!.Count, UsCents = offer.UsCents })],
            WorstCasePulls = pulls,
            // Nobody buys a part of a multi pull, so that can be the dearest way although each of its pulls is cheaper.
            WorstCaseCents = offers.Max(offer => (pulls + offer.Pull!.Count - 1) / offer.Pull.Count * offer.UsCents),
        };
    }

    /// <summary>
    /// A check sum of all chances and of which counter they go by. Not of times and prices: an end that moves later takes nothing from somebody
    /// who has paid (R52).
    /// </summary>
    public static string OddsOf(OpenBanner banner) =>
        Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { Shown = banner.Rules.Show(), banner.Row.Kind, banner.Row.CarryGroup })).AsSpan(0, 16));
}
