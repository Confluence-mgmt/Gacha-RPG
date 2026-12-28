using System.Collections.Frozen;

namespace Game.Server.Privacy;

/// <summary>What has a gate. Something new gets a name here, and stays closed for everybody until the config has a row for it.</summary>
public enum Feature
{
    /// <summary>What a forgotten value is. Always closed.</summary>
    Unnamed,
    Linking, Friends, Guild, CoopWithStrangers,
    /// <summary>Paying money for something whose content is known. From 16 on, ruling R46: one row in the config opens it at 13.</summary>
    Purchase,
    /// <summary>
    /// Everything random that was paid for: a pull bought with money, a pack with random content, a pull with crystals that
    /// were bought. Whoever may do this may do <see cref="Purchase"/> too, so one question is enough.
    /// </summary>
    PaidPull,
    ChatSigns,
    /// <summary>
    /// A name of the player's own. Nobody has one at the start, and nothing shows why somebody has none, or it tells others who is a
    /// child: PlayerNames/NameBook.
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
    /// <summary>This is between two players, and only one was asked about: a fault of ours. <see cref="AccessTable.AskWith"/> is the question.</summary>
    OtherNotAsked,
}

/// <summary>
/// The one place that says what age, country and a running deletion allow. Ask at every use, not only when something begins:
/// a player can become younger, and then a friendship or a guild from before is closed too.
/// </summary>
public sealed class AccessTable
{
    // Everything that is missing here is between two players, so that a new feature begins with the stricter question.
    private static readonly FrozenSet<Feature> ForOneAlone = new[] { Feature.Linking, Feature.Purchase, Feature.PaidPull, Feature.NameChoice }.ToFrozenSet();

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

    /// <summary>May this player? Never a yes for what is between two players: there <see cref="AskWith"/> is the question.</summary>
    public Answer Ask(Feature feature, Who who, DateTimeOffset now) =>
        new Given(feature, WhyNot(feature, who, now) ?? (ForOneAlone.Contains(feature) ? null : AccessRefusal.OtherNotAsked), false);

    /// <summary>May these two? For an invitation, a request, a message, a room, with each other player in it.</summary>
    public Answer AskWith(Feature feature, Who who, Who other, DateTimeOffset now)
    {
        var others = WhyNot(feature, other, now);
        return new Given(feature, WhyNot(feature, who, now) ?? (others == null ? null : AccessRefusal.OtherNotAvailable), true);
    }

    /// <summary>
    /// A pull for crystals. The wallet spends free ones first, so it is a paid pull as soon as they are not enough.
    /// <see cref="Answer.Allows"/> is then true for <see cref="Feature.PaidPull"/>, else for <see cref="Feature.FreePull"/>.
    /// </summary>
    /// <param name="price">In crystals.</param>
    /// <param name="free">
    /// Free crystals held, read under the player's lock in the same change that takes them. Free is only what came from play.
    /// Crystals from a purchase, a bonus on it, a gift or a gift card are paid ones, and so is a ticket bought with them.
    /// </param>
    public Answer AskPull(Who who, long price, long free, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(who);
        ArgumentOutOfRangeException.ThrowIfNegative(price);
        ArgumentOutOfRangeException.ThrowIfNegative(free);
        return price <= free ? new Given(Feature.FreePull, null, false) : Ask(Feature.PaidPull, who, now);
    }

    private AccessRefusal? WhyNot(Feature feature, Who who, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(who);
        return !from.TryGetValue(feature, out var band) ? AccessRefusal.Closed
            : who.Age.Band < band ? AccessRefusal.Age
            : feature == Feature.PaidPull && !regions.AllowsPaidRandom(who.Region, now) ? AccessRefusal.Region
            : who.Deletion.IsRunning || who.Deletion.IsDone ? AccessRefusal.AccountLeaves
            : null;
    }

    /// <summary>
    /// What the table said, for one question. Use it in the same change in which it was asked and never keep it: a minute later
    /// the player may be younger, elsewhere or leaving. A rule that takes one as a parameter cannot be called by somebody who
    /// forgot to ask. Only the table makes real ones: its private <see cref="Given"/> is the only kind that ever says yes.
    /// </summary>
    public abstract class Answer
    {
        private protected Answer()
        {
        }

        /// <summary>Null: allowed.</summary>
        public AccessRefusal? Refused => this is Given given ? given.Reason : AccessRefusal.Closed;

        /// <summary>Whether the question was about both players.</summary>
        public bool OtherAsked => this is Given { Both: true };

        /// <summary>
        /// Nothing about this player stands in the way. Only for showing a button or making something empty, such as a guild
        /// without members. To do it with somebody, <see cref="Allows"/> must say yes.
        /// </summary>
        public bool OwnSideIsOpen => Refused is null or AccessRefusal.OtherNotAsked or AccessRefusal.OtherNotAvailable;

        /// <param name="asked">What is about to be done, once more.</param>
        public bool Allows(Feature asked) => this is Given given && given.Reason == null && given.Feature == asked;
    }

    private sealed class Given(Feature feature, AccessRefusal? reason, bool both) : Answer
    {
        public Feature Feature => feature;

        public AccessRefusal? Reason => reason;

        public bool Both => both;
    }
}
