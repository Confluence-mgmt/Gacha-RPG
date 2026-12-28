using Game.Server.Daily;

namespace Game.Server.Privacy;

public enum PurchaseStep
{
    /// <summary>Started, and the store has not said how it ended. It counts.</summary>
    Open,
    Paid, Cancelled, Refunded,
}

/// <param name="Cents">US cents as the shop in /config has it, whatever currency the store took. So a journey changes nothing.</param>
/// <param name="Month">Its first day. The month in which it was started, also when it is paid in the next one.</param>
public sealed record CountedPurchase(string Id, long Cents, DateOnly Month, PurchaseStep Step);

/// <param name="To">Null: no limit.</param>
/// <param name="From">From then on it holds.</param>
public sealed record LimitRaise(long? To, DateTimeOffset From);

/// <param name="Limit">In cents a month. Null: none. 0: nothing at all.</param>
/// <param name="Raise">Asked for, and still waiting. Ask <see cref="SpendingBook.Look"/> what holds now.</param>
/// <param name="Purchases">
/// At least those of this month and all open ones. A purchase that is missing here and paid again counts again, so the service
/// first looks into its own table, where the id is a unique key.
/// </param>
public sealed record SpendingState(long? Limit, LimitRaise? Raise, IReadOnlyList<CountedPurchase> Purchases)
{
    public static SpendingState None { get; } = new(null, null, []);
}

/// <param name="Waiting">The part of what is used that is not paid yet.</param>
/// <param name="Left">Null: no limit. Never below 0.</param>
/// <param name="Raise">Null: none is waiting.</param>
/// <param name="NextMonthAt">Then the count starts again.</param>
public sealed record SpendingNow(long? Limit, long Used, long Waiting, long? Left, LimitRaise? Raise, DateTimeOffset NextMonthAt);

/// <summary>
/// The monthly limit that players set for themselves. Lower holds at once, higher only after a wait, however short ago it was
/// lowered. It stops purchases before they start. Money that was taken is always counted and never refused. A month is one of
/// the game calendar, the same for everybody.
/// </summary>
public sealed class SpendingBook
{
    /// <summary>
    /// For one purchase, far above any price. It is no rule of the game: with it, no number of purchases can become a sum that
    /// does not fit, which would make every later look at this player fail.
    /// </summary>
    public const long HighestCents = int.MaxValue;

    private readonly TimeSpan raiseWait;
    private readonly GameCalendar calendar;

    /// <exception cref="ArgumentException">A raise would hold at once.</exception>
    public SpendingBook(TimeSpan raiseWait, GameCalendar calendar)
    {
        ArgumentNullException.ThrowIfNull(calendar);
        if (raiseWait <= TimeSpan.Zero) throw new ArgumentException("a raise has no wait", nameof(raiseWait));
        this.raiseWait = raiseWait;
        this.calendar = calendar;
    }

    public SpendingNow Look(SpendingState state, DateTimeOffset now)
    {
        var settled = Settle(state, now);
        var month = MonthOf(state, now);
        var used = Used(state, month);
        return new(settled.Limit, used, Used(state, month, PurchaseStep.Open), settled.Limit is { } limit ? Math.Max(0, limit - used) : null, settled.Raise, calendar.StartOf(month.AddMonths(1)));
    }

    /// <param name="wanted">Null: no limit.</param>
    public PrivacyAnswer<SpendingState> SetLimit(SpendingState state, long? wanted, DateTimeOffset now)
    {
        if (wanted < 0) return PrivacyAnswer<SpendingState>.No(PrivacyRefusal.NoSuchLimit);
        var settled = Settle(state, now);
        if (AtMost(wanted, settled.Limit)) return PrivacyAnswer<SpendingState>.Yes(settled with { Limit = wanted, Raise = null });
        var from = now + raiseWait;
        if (settled.Raise is { } waiting && (AtMost(wanted, waiting.To) || waiting.From > from)) from = waiting.From; // asking for less does not start the wait again
        return PrivacyAnswer<SpendingState>.Yes(settled with { Raise = new(wanted, from) });
    }

    /// <summary>Before the store is asked for money.</summary>
    /// <param name="random">What the shop in the config says about this item: its content is random. Never what the phone says.</param>
    /// <param name="allowed">The answer for <see cref="Feature.PaidPull"/> if the content is random, else for <see cref="Feature.Purchase"/>.</param>
    public PrivacyAnswer<SpendingState> Start(SpendingState state, string id, long cents, bool random, AccessTable.Answer allowed, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentOutOfRangeException.ThrowIfLessThan(cents, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(cents, HighestCents);
        if (!allowed.Allows(random ? Feature.PaidPull : Feature.Purchase)) return PrivacyAnswer<SpendingState>.No(PrivacyRefusal.NotAllowed);
        var settled = Settle(state, now);
        if (Find(state, id) != null) return PrivacyAnswer<SpendingState>.No(PrivacyRefusal.AlreadyCounted);
        var month = MonthOf(state, now);
        return settled.Limit is { } limit && cents > limit - Used(state, month)
            ? PrivacyAnswer<SpendingState>.No(PrivacyRefusal.OverLimit)
            : PrivacyAnswer<SpendingState>.Yes(settled with { Purchases = [.. state.Purchases, new(id, cents, month, PurchaseStep.Open)] });
    }

    /// <summary>
    /// The store took the money. This is never refused: not over the limit, not after it was lowered or the purchase was
    /// cancelled here, not for a purchase nobody started. The same word twice counts once.
    /// </summary>
    public SpendingState Paid(SpendingState state, string id, long cents, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentOutOfRangeException.ThrowIfLessThan(cents, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(cents, HighestCents);
        var settled = Settle(state, now);
        return Find(state, id) switch
        {
            null => settled with { Purchases = [.. state.Purchases, new(id, cents, MonthOf(state, now), PurchaseStep.Paid)] },
            { Step: PurchaseStep.Paid or PurchaseStep.Refunded } => settled,
            var started => Put(settled, started with { Cents = cents, Step = PurchaseStep.Paid }),
        };
    }

    /// <summary>
    /// The store says that the money may still come: for cash, or for a parent. Never refused, also over the limit. One that was cancelled here
    /// counts again, in the month of its start, and with the cents of now: the store may tell of more pieces. An account that leaves waits for it.
    /// </summary>
    public SpendingState Waits(SpendingState state, string id, long cents, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentOutOfRangeException.ThrowIfLessThan(cents, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(cents, HighestCents);
        var settled = Settle(state, now);
        return Find(state, id) switch
        {
            null => settled with { Purchases = [.. state.Purchases, new(id, cents, MonthOf(state, now), PurchaseStep.Open)] },
            { Step: PurchaseStep.Cancelled or PurchaseStep.Open } known => Put(settled, known with { Cents = cents, Step = PurchaseStep.Open }),
            _ => settled,
        };
    }

    /// <summary>The store says that nothing was taken. It counts no longer.</summary>
    public PrivacyAnswer<SpendingState> Cancel(SpendingState state, string id)
    {
        Check(state);
        return Find(state, id) switch
        {
            null => PrivacyAnswer<SpendingState>.No(PrivacyRefusal.UnknownPurchase),
            { Step: PurchaseStep.Paid or PurchaseStep.Refunded } => PrivacyAnswer<SpendingState>.No(PrivacyRefusal.AlreadyPaid),
            var open => PrivacyAnswer<SpendingState>.Yes(Put(state, open with { Step = PurchaseStep.Cancelled })),
        };
    }

    /// <summary>The money went back. It counts no longer in the month of the purchase, and never makes room in a later one.</summary>
    /// <param name="left">So many cents of it did not go back, and still count. As many as were paid: the refund was taken back.</param>
    public PrivacyAnswer<SpendingState> Refund(SpendingState state, string id, long left = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(left);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(left, HighestCents);
        Check(state);
        return Find(state, id) is { } known
            ? PrivacyAnswer<SpendingState>.Yes(Put(state, left == 0 ? known with { Step = PurchaseStep.Refunded } : known with { Cents = left, Step = PurchaseStep.Paid }))
            : PrivacyAnswer<SpendingState>.No(PrivacyRefusal.UnknownPurchase);
    }

    private static bool AtMost(long? wanted, long? limit) => limit == null || wanted <= limit;

    /// <summary>A raise whose wait is over becomes the limit, so a clock that goes back later does not take it away.</summary>
    private static SpendingState Settle(SpendingState state, DateTimeOffset now)
    {
        Check(state);
        return state.Raise is { } raise && now >= raise.From ? state with { Limit = raise.To, Raise = null } : state;
    }

    private static CountedPurchase? Find(SpendingState state, string id) => state.Purchases.FirstOrDefault(purchase => purchase.Id == id);

    private static SpendingState Put(SpendingState state, CountedPurchase changed) =>
        state with { Purchases = [.. state.Purchases.Select(purchase => purchase.Id == changed.Id ? changed : purchase)] };

    /// <param name="only">Null: all that counts.</param>
    private static long Used(SpendingState state, DateOnly month, PurchaseStep? only = null) => state.Purchases
        .Where(purchase => purchase.Month == month && purchase.Step is PurchaseStep.Open or PurchaseStep.Paid && (only == null || purchase.Step == only)).Sum(purchase => purchase.Cents);

    /// <summary>Never a month before the last purchase, or a clock that goes back would open that month again.</summary>
    private DateOnly MonthOf(SpendingState state, DateTimeOffset now)
    {
        var day = calendar.DayOf(now);
        var month = new DateOnly(day.Year, day.Month, 1);
        return state.Purchases.Select(purchase => purchase.Month).Append(month).Max();
    }

    private static void Check(SpendingState state)
    {
        if (state.Limit < 0 || (state.Raise != null && AtMost(state.Raise.To, state.Limit))) throw new ArgumentException("no such limit can be saved", nameof(state));
        if (state.Purchases.DistinctBy(purchase => purchase.Id).Count() != state.Purchases.Count) throw new ArgumentException("a purchase is there twice", nameof(state));
        if (state.Purchases.Any(purchase => purchase.Cents is < 1 or > HighestCents || purchase.Month.Day != 1 || !Enum.IsDefined(purchase.Step))) throw new ArgumentException("no such purchase can be saved", nameof(state));
    }
}
