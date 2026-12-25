namespace Game.Server.Summon;

/// <summary>The public page of a banner. It is only ever made by the banner that rolls.</summary>
/// <param name="Rows">
/// For a player without the promise of the featured one. Whoever holds it has other chances for the units of the best tier:
/// show those from <see cref="ShownNext"/>. The first is for pull 1. Each holds until the pull of the next one, the last for ever.
/// </param>
/// <param name="SureAt">The best tier comes on this pull at the latest. Null: never for sure.</param>
/// <param name="FeaturedWithin">The worst case in pulls for the featured one, from nothing.</param>
public sealed record ShownBanner(
    string Id, IReadOnlyList<ShownRow> Rows, string? Featured, string FeaturedSharePercent, long? SureAt, long? FeaturedWithin, int MultiCount, int? ChoiceAfter);

/// <param name="FromPull">Counted from 1 after the last best one.</param>
/// <param name="LastOfMulti">The same pull when it is the last of a 10+1.</param>
public sealed record ShownRow(long FromPull, IReadOnlyList<ShownTier> Each, IReadOnlyList<ShownTier> LastOfMulti);

/// <summary>The chances of one player now, with the promise if the player holds it.</summary>
/// <param name="Sure">It is the best tier for sure.</param>
/// <param name="FeaturedSure">If it is the best tier, it is the featured one for sure.</param>
/// <param name="Tiers">The very next pull.</param>
/// <param name="LastOfMulti">The last pull of a 10+1 bought now, if none before it is of the best tier. After one, the counter and the promise are new.
/// Empty when one before it is of the best tier for sure: "100%" would be read as if the sure one came last.</param>
public sealed record ShownNext(long Pull, bool Sure, bool FeaturedSure, IReadOnlyList<ShownTier> Tiers, IReadOnlyList<ShownTier> LastOfMulti);

/// <param name="Percent">Exact, for example "7.60": two places and a point.</param>
public sealed record ShownTier(PullTier Tier, int ChanceBp, string Percent, IReadOnlyList<ShownItem> Items);

/// <param name="Chance">Exact: so many of <paramref name="Of"/> pulls.</param>
/// <param name="Percent">The same with four places, rounded to the nearest.</param>
public sealed record ShownItem(string Id, bool Featured, long Chance, long Of, string Percent);
