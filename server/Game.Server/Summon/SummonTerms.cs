using Game.Config;

namespace Game.Server.Summon;

/// <summary>What banners.json cannot say yet about a banner.</summary>
/// <param name="StartsAt">Open from this moment on. Null: always was.</param>
/// <param name="EndsAt">Closed from this moment on. Null: no end.</param>
/// <param name="Guaranteed">Null for hardAt cannot be written in the config yet. False: hardAt means nothing.</param>
/// <param name="ChoiceAfter">After so many pulls the player picks one from the pool. Null: no choice.</param>
public sealed record BannerTerms(DateTimeOffset? StartsAt, DateTimeOffset? EndsAt, bool Guaranteed, int? ChoiceAfter);

/// <summary>What /config does not say yet about summoning.</summary>
public sealed record SummonTerms
{
    public required Func<Banner, BannerTerms> Of { get; init; }

    /// <summary>The Luck of a freshly summoned unit, as in Drops.LuckRules, which the config cannot fill yet.</summary>
    public required int StartLuckLowest { get; init; }

    public required int StartLuckHighest { get; init; }

    /// <summary>
    /// The one place to change when the config has these (T-055). The standard banner: spec 9.2. Luck: spec 10. A limited or an
    /// equipment banner stays closed, because without its times nobody could show when it ends.
    /// </summary>
    public static SummonTerms From(GameConfig config) => new()
    {
        Of = banner => banner.Kind == BannerKind.Standard
            ? new(null, null, Guaranteed: false, ChoiceAfter: 60)
            : new(DateTimeOffset.MaxValue, null, Guaranteed: true, ChoiceAfter: null),
        StartLuckLowest = 1,
        StartLuckHighest = 5,
    };
}

/// <summary>Where the numbers of all rolls come from. See SummonBanner for what it must do.</summary>
public sealed record SummonDice(Func<int, int> Below);
