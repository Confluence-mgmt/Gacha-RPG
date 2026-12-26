using Game.Config;
using Game.Server.Drops;

namespace Game.Server.Summon;

/// <summary>What banners.json says about a banner besides its chances and its price.</summary>
/// <param name="StartsAt">Open from this moment on. Null: always was.</param>
/// <param name="EndsAt">Closed from this moment on. Null: no end.</param>
/// <param name="ChoiceAfter">After so many pulls the player picks one from the pool. Null: no choice.</param>
public sealed record BannerTerms(DateTimeOffset? StartsAt, DateTimeOffset? EndsAt, int? ChoiceAfter);

/// <summary>When banners are open, and the Luck of what comes out of them.</summary>
public sealed record SummonTerms
{
    public required Func<Banner, BannerTerms> Of { get; init; }

    /// <summary>The Luck of a freshly summoned unit, as in Drops.LuckRules.</summary>
    public required int StartLuckLowest { get; init; }

    public required int StartLuckHighest { get; init; }

    /// <exception cref="InvalidOperationException">The config is from before drops.json had rules.</exception>
    public static SummonTerms From(GameConfig config)
    {
        var luck = LuckRules.From(config);
        return new()
        {
            // One with the mark "closed" never begins.
            Of = banner => new(banner.Closed != null ? DateTimeOffset.MaxValue : TimeOf(banner.StartsAt), TimeOf(banner.EndsAt), banner.ChoiceAfter),
            StartLuckLowest = luck.StartLowest,
            StartLuckHighest = luck.StartHighest,
        };

        static DateTimeOffset? TimeOf(string? text) => text == null ? null : Moment.Read(text);
    }
}

/// <summary>Where the numbers of all rolls come from. See SummonBanner for what it must do.</summary>
public sealed record SummonDice(Func<int, int> Below);
