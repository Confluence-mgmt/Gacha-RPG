using System.Collections.Frozen;

namespace Game.Server.Privacy;

/// <summary>A row of regions.json.</summary>
/// <param name="Country">Two letters, ISO 3166-1 alpha-2, large or small.</param>
/// <param name="PaidRandomItems">Whether things with a random content may be bought there.</param>
public sealed record RegionRule(string Country, bool PaidRandomItems);

/// <param name="Last">When there was last a sign of it.</param>
public sealed record SeenCountry(string Country, DateTimeOffset Last);

/// <summary>What is saved. Only countries and times, no address and no place.</summary>
/// <param name="Seen">Each country once.</param>
/// <param name="LookedAt">Null: never.</param>
/// <param name="Known">At the last look every sign was a country.</param>
public sealed record RegionState(IReadOnlyList<SeenCountry> Seen, DateTimeOffset? LookedAt, bool Known)
{
    public static RegionState None { get; } = new([], null, false);
}

/// <summary>
/// Whether paid random items are allowed where the player is. Several signs may differ, such as the country of the store and
/// that of the connection: every one of them must allow it. A country that forbids counts at once and goes on counting for a
/// while after the last sign of it, so a new country at each login opens nothing. No sign, a broken one and a country that is
/// not in the config forbid.
/// </summary>
public sealed class RegionBook
{
    private readonly FrozenDictionary<string, bool> paidRandom;
    private readonly TimeSpan keep;

    /// <param name="keep">So long a country counts after the last sign of it.</param>
    /// <exception cref="ArgumentException">The rules make no sense.</exception>
    public RegionBook(IReadOnlyList<RegionRule> rules, TimeSpan keep)
    {
        ArgumentNullException.ThrowIfNull(rules);
        Need(rules.All(rule => rule != null), "an empty entry in the list of regions");
        Need(rules.All(rule => Read(rule.Country) != null), "a region is not a country code of two letters");
        Need(rules.DistinctBy(rule => Read(rule.Country)).Count() == rules.Count, "a region is there twice");
        Need(keep > TimeSpan.Zero, "a country is forgotten at once");
        paidRandom = rules.ToFrozenDictionary(rule => Read(rule.Country)!, rule => rule.PaidRandomItems);
        this.keep = keep;

        static void Need(bool good, string problem)
        {
            if (!good) throw new ArgumentException(problem, nameof(rules));
        }
    }

    /// <summary>At every login and before every purchase.</summary>
    /// <param name="signs">
    /// One for each source. A source that does not know gives null, so turn its own "unknown" (XX, ZZ) into null. Apple's
    /// Storefront.countryCode has three letters (ISO alpha-3): translate it first, or nobody with an iPhone may pull.
    /// </param>
    public RegionState See(RegionState state, IReadOnlyList<string?> signs, DateTimeOffset now)
    {
        var at = state.LookedAt > now ? state.LookedAt.Value : now; // a clock that goes back makes nothing older
        var countries = signs.Select(Read).ToArray();
        var here = countries.OfType<string>().Distinct().ToArray();
        return new(
            [
                .. state.Seen.Where(seen => !here.Contains(seen.Country) && at - seen.Last < keep),
                .. here.Select(country => new SeenCountry(country, at)),
            ],
            at,
            countries.Length > 0 && !countries.Contains(null));
    }

    /// <summary>
    /// At a paid pull itself: where this one connection comes from. It never opens what the last look left closed, and does
    /// not count as a look, or the country of the store would be forgotten after some days without one.
    /// </summary>
    /// <param name="connection">Null: nobody can say it.</param>
    public RegionState SeeConnection(RegionState state, string? connection, DateTimeOffset now) => Read(connection) is { } here
        ? state with { Seen = [.. state.Seen.Where(seen => seen.Country != here), new(here, state.LookedAt > now ? state.LookedAt.Value : now)] }
        : state with { Known = false };

    /// <summary>With the rules of today, also for crystals that were bought when others held.</summary>
    public bool AllowsPaidRandom(RegionState state, DateTimeOffset now) =>
        state.Known
        && state.Seen.Count > 0
        && state.Seen.All(seen => (seen.Last < state.LookedAt && now - seen.Last >= keep) || paidRandom.GetValueOrDefault(seen.Country));

    private static string? Read(string? country) =>
        country is { Length: 2 } && country.All(char.IsAsciiLetter) ? country.ToUpperInvariant() : null;
}
