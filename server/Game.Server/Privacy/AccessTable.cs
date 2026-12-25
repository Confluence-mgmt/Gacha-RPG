using System.Collections.Frozen;

namespace Game.Server.Privacy;

/// <summary>What has a gate. Something new gets a name here, and stays closed for everybody until the config has a row for it.</summary>
public enum Feature
{
    /// <summary>What a forgotten value is. Always closed.</summary>
    Unnamed,
    Linking, Friends, Guild, CoopWithStrangers,
    /// <summary>Paying money for something whose content is known.</summary>
    Purchase,
    /// <summary>
    /// Everything random that was paid for: a pull bought with money, a pack with random content, a pull with crystals that
    /// were bought. It includes <see cref="Purchase"/>, so one question is enough.
    /// </summary>
    PaidPull,
    ChatSigns,
    /// <summary>
    /// A name of the player's own. Give everybody a made-up name at the start and let nothing show whose is still that one, or
    /// it tells others who is a child.
    /// </summary>
    NameChoice,
    /// <summary>A pull with nothing in it that was bought. It has no row: only <see cref="AccessTable.AskPull"/> answers it.</summary>
    FreePull,
}

/// <param name="From">The youngest band that may.</param>
public sealed record AccessRow(Feature Feature, AgeBand From);

/// <summary>Everything about a player that a gate depends on. All of it, so that nobody forgets a part.</summary>
public sealed record Who(AgeState Age, RegionState Region, DeletionState Deletion);

/// <summary>Why not. For the player who asked, never for another one.</summary>
public enum AccessRefusal
{
    /// <summary>There is no such feature, or the config has no row for it.</summary>
    Closed,
    Age, Region,
    /// <summary>The account is about to be deleted. Taking that back opens it again.</summary>
    AccountLeaves,
    /// <summary>
    /// The other player cannot. Never why: the app must get the same answer as for a player who does not exist, who blocks,
    /// or whose list is full.
    /// </summary>
    OtherNotAvailable,
}

/// <summary>
/// Only <see cref="AccessTable"/> can make one. A rule that takes it as a parameter cannot be called by somebody who forgot to
/// ask, and <see cref="Allows"/> sees when the question was about something else.
/// </summary>
public sealed class AccessAnswer
{
    private readonly Feature feature;

    internal AccessAnswer(Feature feature, AccessRefusal? refused)
    {
        this.feature = feature;
        Refused = refused;
    }

    /// <summary>Null: allowed.</summary>
    public AccessRefusal? Refused { get; }

    /// <param name="asked">What is about to be done, once more.</param>
    public bool Allows(Feature asked) => Refused == null && asked == feature;
}

/// <summary>
/// The one place that says what age, country and a running deletion allow. Ask at every use, not only when something begins:
/// a player can become younger, and then a friendship or a guild from before is closed too.
/// </summary>
public sealed class AccessTable
{
    private readonly FrozenDictionary<Feature, AgeBand> from;
    private readonly RegionBook regions;

    /// <param name="rows">A feature without a row is closed for everybody.</param>
    /// <exception cref="ArgumentException">The rows make no sense or allow more than spec 18.4.</exception>
    public AccessTable(IReadOnlyList<AccessRow> rows, RegionBook regions)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(regions);
        Need(rows.All(row => row != null), "an empty entry in the list of features");
        Need(rows.All(row => Enum.IsDefined(row.Feature) && row.Feature is not (Feature.Unnamed or Feature.FreePull)), "a row for no feature");
        Need(rows.All(row => Enum.IsDefined(row.From)), "a row for no band");
        Need(rows.DistinctBy(row => row.Feature).Count() == rows.Count, "a feature is there twice");
        Need(rows.All(row => row.From >= (row.Feature == Feature.PaidPull ? AgeBand.OldTeen : AgeBand.YoungTeen)), "a feature is open to a band that spec 18.4 forbids");
        from = rows.ToFrozenDictionary(row => row.Feature, row => row.From);
        Need(!from.TryGetValue(Feature.PaidPull, out var pull) || (from.TryGetValue(Feature.Purchase, out var buy) && buy <= pull), "somebody could buy a pull but nothing else");
        this.regions = regions;

        static void Need(bool good, string problem)
        {
            if (!good) throw new ArgumentException(problem, nameof(rows));
        }
    }

    /// <summary>May this player? If another player takes part, <see cref="AskWith"/> is the question.</summary>
    public AccessAnswer Ask(Feature feature, Who who, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(who);
        AccessRefusal? refused =
            !from.TryGetValue(feature, out var band) ? AccessRefusal.Closed
            : who.Age.Band < band ? AccessRefusal.Age
            : feature == Feature.PaidPull && !regions.AllowsPaidRandom(who.Region, now) ? AccessRefusal.Region
            : who.Deletion.IsRunning || who.Deletion.IsDone ? AccessRefusal.AccountLeaves
            : null;
        return new(feature, refused);
    }

    /// <summary>May these two? For an invitation, a request, a message, a room.</summary>
    public AccessAnswer AskWith(Feature feature, Who who, Who other, DateTimeOffset now)
    {
        var mine = Ask(feature, who, now);
        return mine.Refused == null && Ask(feature, other, now).Refused != null ? new(feature, AccessRefusal.OtherNotAvailable) : mine;
    }

    /// <summary>
    /// A pull for crystals. The wallet spends free ones first, so it is a paid pull as soon as they are not enough.
    /// <see cref="AccessAnswer.Allows"/> is then true for <see cref="Feature.PaidPull"/>, else for <see cref="Feature.FreePull"/>.
    /// </summary>
    /// <param name="price">In crystals.</param>
    /// <param name="free">
    /// Free crystals held, read under the player's lock in the same change that takes them. Free is only what came from play.
    /// Crystals from a purchase, a bonus on it, a gift or a gift card are paid ones, and so is a ticket bought with them.
    /// </param>
    public AccessAnswer AskPull(Who who, long price, long free, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(who);
        ArgumentOutOfRangeException.ThrowIfNegative(price);
        ArgumentOutOfRangeException.ThrowIfNegative(free);
        return price <= free ? new(Feature.FreePull, null) : Ask(Feature.PaidPull, who, now);
    }
}
