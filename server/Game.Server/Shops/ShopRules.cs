namespace Game.Server.Shops;

/// <param name="Count">In the rules always from 1 up to int.MaxValue. In a change always 1 or more.</param>
public sealed record ItemAmount(string Item, long Count);

/// <summary>How often the stock of a line is new. It is new for each player, not for all together.</summary>
public enum StockPer
{
    Day, Week, Month,
    /// <summary>Once for the whole event. Only in the shop of an event.</summary>
    Event,
    /// <summary>Once for ever.</summary>
    Ever,
}

public sealed record Stock(int Count, StockPer Per);

/// <param name="Id">
/// Of its own in all shops together, and never used again for something else: what a player bought is kept under it. So a line
/// that moves to another shop, or is taken out and comes back, still knows what was bought.
/// </param>
/// <param name="Stock">Null: without end.</param>
public sealed record ShopLine(string Id, IReadOnlyList<ItemAmount> Gives, IReadOnlyList<ItemAmount> Price, Stock? Stock = null);

/// <summary>One class for all shops: medals, tokens, marks, event currency, box space with crystals.</summary>
/// <param name="Opens">The first moment. Null: always was open. The shop of an event has the times of its event, so null here.</param>
/// <param name="Closes">The first moment at which it is closed. Null: never.</param>
public sealed record Shop(string Id, IReadOnlyList<ShopLine> Lines, DateTimeOffset? Opens = null, DateTimeOffset? Closes = null);

/// <param name="MostAtOnce">The most pieces in one purchase.</param>
/// <param name="MostHeld">For items with a limit, such as the space in the box: more is not sold.</param>
public sealed record ShopRules(int MostAtOnce, IReadOnlyDictionary<string, long> MostHeld);

/// <summary>What one player bought of one line on one day of the game. Rows of the same day may be added up.</summary>
public sealed record Bought(string Line, DateOnly Day, long Count);

/// <summary>What the player asks for. No price in it, only the mark of the line that was on the screen.</summary>
public sealed record ShopOrder(string Shop, string Line, int Count, string Mark);

/// <summary>The moment of the call, and when the day and the week of the game began. All three from one look at the clock.</summary>
public sealed record ShopTime
{
    /// <exception cref="ArgumentException">The three do not fit together.</exception>
    public ShopTime(DateTimeOffset now, DateTimeOffset dayStart, DateTimeOffset weekStart)
    {
        if (now < dayStart || now >= dayStart.AddDays(1)) throw new ArgumentException($"{now:O} is not in the day from {dayStart:O}", nameof(dayStart));
        var before = dayStart - weekStart;
        if (before < TimeSpan.Zero || before.Days >= 7 || before != TimeSpan.FromDays(before.Days))
            throw new ArgumentException($"the day from {dayStart:O} is not in the week from {weekStart:O}", nameof(weekStart));
        (Now, DayStart, WeekStart) = (now, dayStart, weekStart);
    }

    public DateTimeOffset Now { get; }

    public DateTimeOffset DayStart { get; }

    public DateTimeOffset WeekStart { get; }

    /// <summary>A day has the date on which it starts.</summary>
    public DateOnly Day => DateOnly.FromDateTime(DayStart.UtcDateTime);
}

public enum ShopRefusal
{
    UnknownShop,
    /// <summary>The line is not in this shop, or not any more. Load the shop again.</summary>
    UnknownLine,
    NotOpenYet, Closed,
    /// <summary>Fewer than one piece.</summary>
    BadCount,
    /// <summary>More pieces than one purchase may have.</summary>
    TooManyAtOnce,
    /// <summary>Price, goods, stock or what is left of it are not what the player saw. Load the shop again.</summary>
    PriceChanged,
    /// <summary>Nothing is left.</summary>
    SoldOut,
    /// <summary>Something is left, but not that many.</summary>
    NotEnoughLeft,
    /// <summary>The player could not hold it all, so they would pay for nothing.</summary>
    NoRoom,
    /// <summary>The player cannot pay. What is missing is in the answer.</summary>
    NotEnough,
}

/// <param name="Costs">Take this.</param>
/// <param name="Gives">Give this.</param>
/// <param name="Bought">Add this to what is kept, also for a line without end: it may get a stock later.</param>
/// <param name="Left">How many the player can still buy until the stock is new. Null: without end.</param>
public sealed record ShopChange(IReadOnlyList<ItemAmount> Costs, IReadOnlyList<ItemAmount> Gives, Bought Bought, long? Left);

/// <summary>Both the preview and the change itself: there is only this one way to work it out.</summary>
/// <param name="Refused">Null: it can be done.</param>
/// <param name="Shown">For the screen. Also there when only items are missing, else null when refused.</param>
public sealed record ShopAnswer(ShopRefusal? Refused, ShopChange? Shown)
{
    /// <summary>What to charge, give and save. Null when refused: then nothing.</summary>
    public ShopChange? Change => Refused == null ? Shown : null;

    /// <summary>How many more the player needs.</summary>
    public IReadOnlyList<ItemAmount> Missing { get; init; } = [];

    /// <summary>With NotEnoughLeft: how many can be bought.</summary>
    public long? Left { get; init; }

    /// <summary>
    /// With NotOpenYet when it opens, with SoldOut and NotEnoughLeft when the stock is new. Null: not again, also when the shop
    /// closes before.
    /// </summary>
    public DateTimeOffset? ComesBack { get; init; }

    /// <summary>With NoRoom: the item of which it would be too much.</summary>
    public string? Full { get; init; }
}

/// <param name="Mark">Send it back in the order.</param>
/// <param name="Left">Null: without end.</param>
/// <param name="NewStock">When the stock is new. Null: never, or not before the shop closes.</param>
/// <param name="One">What buying one piece now would do, or why it cannot be done.</param>
/// <param name="Becomes">Which units of one piece do not arrive as units.</param>
public sealed record ShownLine(
    string Id, IReadOnlyList<ItemAmount> Gives, IReadOnlyList<ItemAmount> Price, string Mark, Stock? Stock, long? Left, DateTimeOffset? NewStock, ShopAnswer One,
    IReadOnlyList<Becoming> Becomes);

/// <summary>The player has a copy of this unit with every break it can have. So these come as something else (spec 7.5).</summary>
/// <param name="Gives">For all of this unit in one piece of the line.</param>
public sealed record Becoming(string Unit, ItemAmount Gives);

/// <summary>When a shop of no event is open.</summary>
internal sealed record ShopEnd(string Id, DateTimeOffset? Opens, DateTimeOffset? Closes);

/// <param name="Refused">NotOpenYet or Closed, then without lines. Null: open.</param>
/// <param name="Closes">The real end: at this moment nothing is sold any more.</param>
public sealed record ShopPage(string Id, ShopRefusal? Refused, DateTimeOffset? Opens, DateTimeOffset? Closes, IReadOnlyList<ShownLine> Lines);

/// <summary>Left-over currency of an event that turns into gold. Tell the player all of it.</summary>
public sealed record Leftover(string Event, ItemAmount Takes, ItemAmount Gives);
