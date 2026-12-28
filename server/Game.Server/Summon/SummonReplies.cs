using Game.Config;
using Game.Contracts;
using Game.Server.DirectPulls;

namespace Game.Server.Summon;

/// <summary>Turns what the rules show into what is sent. It copies and works nothing out, so the page stays the one of the rules.</summary>
internal static class SummonReplies
{
    public static BannerInfo Info(OpenBanner banner, SummonState state)
    {
        var (row, terms, counters, shown) = (banner.Row, banner.Terms, state.Of(banner), banner.Rules.Show());
        var next = banner.Rules.ShowNext(counters);
        return new()
        {
            Id = row.Id,
            Version = banner.Version,
            Kind = row.Kind switch
            {
                BannerKind.Limited => SummonKind.Limited,
                BannerKind.Standard => SummonKind.Standard,
                BannerKind.Equipment => SummonKind.Equipment,
                _ => throw new InvalidOperationException($"{row.Id}: the contract has no {row.Kind}"),
            },
            Featured = shown.Featured,
            StartsAtMs = terms.StartsAt?.ToUnixTimeMilliseconds() ?? 0,
            EndsAtMs = terms.EndsAt?.ToUnixTimeMilliseconds() ?? 0,
            PriceSingle = row.CrystalsSingle,
            PriceMulti = row.CrystalsMulti,
            MultiCount = shown.MultiCount,
            Counters = Counters(counters),
            Next = new() { Pull = next.Pull, Sure = next.Sure, FeaturedSure = next.FeaturedSure, Tiers = Tiers(next.Tiers), LastOfMulti = Tiers(next.LastOfMulti) },
            SureAt = shown.SureAt ?? 0,
            FeaturedWithin = shown.FeaturedWithin ?? 0,
            FeaturedSharePercent = shown.FeaturedSharePercent,
            StandardFromMs = banner.StandardFrom?.ToUnixTimeMilliseconds() ?? 0,
            Choice = new() { After = shown.ChoiceAfter ?? 0, Taken = state.ChoiceTaken, Ready = banner.Rules.CanChoose(counters, state.ChoiceTaken) },
            Direct = DirectOffers.Show(banner.Direct, shown),
        };
    }

    public static ChanceRow[] Rows(OpenBanner banner) =>
        [.. banner.Rules.Show().Rows.Select(row => new ChanceRow { FromPull = row.FromPull, Each = Tiers(row.Each), LastOfMulti = Tiers(row.LastOfMulti) })];

    public static PullCounters Counters(SummonCounters counters) =>
        new() { SinceBest = counters.SinceBest, FeaturedSure = counters.FeaturedSure, Pulls = counters.Pulls };

    public static PulledOne One(Pulled pulled) => new() { Id = pulled.Id, Tier = Tier(pulled.Tier), Featured = pulled.Featured };

    public static SummonTier Tier(PullTier tier) => SummonBook.ShownAs(tier) switch
    {
        PullTier.Star3 => SummonTier.Star3,
        PullTier.Star4 => SummonTier.Star4,
        PullTier.Star5 => SummonTier.Star5,
        PullTier.Ascended => SummonTier.Ascended,
        _ => throw new ArgumentOutOfRangeException(nameof(tier), tier, "the contract has no such tier"),
    };

    private static TierChance[] Tiers(IReadOnlyList<ShownTier> tiers) => [.. tiers.Select(tier => new TierChance
    {
        Tier = Tier(tier.Tier),
        Percent = tier.Percent,
        OfBanner = tier.Tier == PullTier.Hero,
        Items = [.. tier.Items.Select(item => new ItemChance { Id = item.Id, Featured = item.Featured, Percent = item.Percent })],
    })];
}
