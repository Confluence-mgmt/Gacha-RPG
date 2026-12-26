namespace Game.Server.Shops;

public enum EventTemplate
{
    /// <summary>One free unit to full Limit Break: levels and a co-op boss of its own, and enough copies in its shop.</summary>
    Unit,
    /// <summary>Currency from every stage of the game. The last line of its shop is gold without end.</summary>
    Collection,
}

/// <param name="Currency">What one win gives.</param>
public sealed record EventStage(string Stage, int Currency, bool CoopBoss = false);

/// <summary>One event. Publishing one is one of these, a shop and a currency in /config, and nothing else.</summary>
/// <param name="Start">The first moment.</param>
/// <param name="End">The first moment that is too late. A battle begun before it still counts. From here on the event is no longer compared with the rest of the config.</param>
/// <param name="Shop">Its own shop: it opens with the event and closes some days after it.</param>
/// <param name="Currency">
/// Its own currency, never that of another event, also not of one long over. So nothing of two events can mix, and what was
/// left over from one is never spent in the next. Nothing else in the game may give or take it: all of it turns into gold.
/// </param>
/// <param name="LeftoverGold">Gold for one piece of currency that is left when the shop closes.</param>
/// <param name="Stages">Unit events only.</param>
/// <param name="CurrencyPerEnergy">Collection events only: for each point of energy that a stage costs.</param>
/// <param name="Unit">Unit events only: the item that is one copy of the unit.</param>
public sealed record EventPlan(
    string Id, EventTemplate Template, DateTimeOffset Start, DateTimeOffset End, string Shop, string Currency, int LeftoverGold,
    IReadOnlyList<EventStage> Stages, int CurrencyPerEnergy = 0, string? Unit = null);

/// <summary>What the events need to know of a stage.</summary>
/// <param name="GoldWorth">All that one win gives without any event, counted in gold.</param>
/// <param name="EventOnly">Closed whenever no event with this stage is on.</param>
public sealed record StageFacts(string Id, int Energy, int GoldWorth, bool EventOnly = false);

/// <param name="ShopStaysOpen">After the end of the event.</param>
/// <param name="Gold">The item that left-over currency turns into.</param>
/// <param name="UnitLevels">Stages of a unit event without its boss.</param>
/// <param name="UnitCopies">Copies of the unit for full Limit Break, the first one counted too.</param>
public sealed record EventRules(TimeSpan ShopStaysOpen, string Gold, int UnitLevels, int UnitBosses, int UnitCopies);

public enum EventRefusal
{
    UnknownStage,
    /// <summary>The event of this stage has not begun. When it does is in the answer.</summary>
    NotStarted,
    Over,
    /// <summary>A stage for events that is in none.</summary>
    NoEvent,
}

/// <param name="OnlyFirstWin">Given only when the player had not won the stage before (ruling R57).</param>
public sealed record EventEarning(string Event, ItemAmount Gives, bool OnlyFirstWin = false);

/// <param name="Earns">What a win gives on top. Empty: no event is on, or this stage has no part in it.</param>
/// <param name="Starts">With NotStarted.</param>
public sealed record EventEntry(EventRefusal? Refused, IReadOnlyList<EventEarning> Earns, DateTimeOffset? Starts = null)
{
    /// <summary>With NotStarted: the stage was in an event before, so players know it. Else nobody may hear that it exists.</summary>
    public bool WasOn { get; init; }

    /// <summary>The events that are on and without which this stage would be closed. Empty for a stage that is always open.</summary>
    public IReadOnlyList<string> OpenThrough { get; init; } = [];
}

/// <param name="Earning">False: over, only the shop is still open.</param>
/// <param name="ShopCloses">Then what is left turns into gold.</param>
public sealed record EventPage(EventPlan Event, bool Earning, DateTimeOffset ShopCloses);
