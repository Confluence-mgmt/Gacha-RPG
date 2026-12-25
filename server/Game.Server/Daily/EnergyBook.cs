namespace Game.Server.Daily;

/// <summary>Spec section 11.2 as /config has it. Every number comes from there, none has a default here.</summary>
public sealed record EnergyRules
{
    /// <summary>One point comes back in this time.</summary>
    public required int RegenMs { get; init; }

    public required int CapAtRankOne { get; init; }

    public required int CapPerRank { get; init; }

    /// <summary>The cap stops growing here.</summary>
    public required int HighestCap { get; init; }

    public required int RefillPoints { get; init; }

    /// <summary>For one refill.</summary>
    public required IReadOnlyList<ItemAmount> RefillPrice { get; init; }

    public required int RefillsPerDay { get; init; }

    /// <summary>So many times 24 hours after an account was made its story costs nothing.</summary>
    public required int FreeStoryDays { get; init; }
}

/// <summary>What the energy is for.</summary>
public enum EnergyUse { Story, Battle, JoinRoom }

/// <summary>What is saved. It is right for one moment only: ask <see cref="EnergyBook.Look"/> what it is now.</summary>
/// <param name="Points">At <paramref name="CountedAt"/>. Can be above the cap after a refill, then it does not grow.</param>
/// <param name="CountedAt">Up to here all time is turned into points. The wait for the next point began here.</param>
/// <param name="RegenMs">
/// How long a point took when this was saved. The time since then is counted with it, so a slower one in the config takes
/// away no point that the player has seen already.
/// </param>
/// <param name="Cap">Where energy stopped growing when this was saved. The time since then is counted with it too.</param>
/// <param name="RefillDay">The day of the last refill. Null: there was none.</param>
/// <param name="Refills">How many on that day.</param>
public sealed record EnergyState(int Points, DateTimeOffset CountedAt, int RegenMs, int Cap, DateOnly? RefillDay = null, int Refills = 0);

/// <param name="Points">After the cap was lowered in the config these go on up to the old one until the next change.</param>
/// <param name="NextPointAt">Null: full.</param>
public sealed record EnergyNow(int Points, int Cap, DateTimeOffset? NextPointAt, int RefillsLeft);

/// <param name="Costs">Each item once. Empty when only energy is used.</param>
public sealed record EnergyChange(EnergyState After, IReadOnlyList<ItemAmount> Costs);

/// <summary>
/// Works out energy from the time that passed. No timer, no clock and no database in here, and nothing is changed: "now" is
/// the time of the server. A "now" before the last count gives nothing and takes nothing. The time of a point goes on from
/// where the last point came, so a wait that has begun is never lost. A new speed or cap in the config counts from the next
/// change. An exception means broken content or a broken caller.
/// </summary>
/// <remarks>For the service: read the rank and the energy under the same lock, that of the player.</remarks>
public sealed class EnergyBook
{
    private readonly EnergyRules rules;
    private readonly GameCalendar calendar;
    private readonly ItemAmount[] price;

    /// <exception cref="ArgumentException">The rules make no sense.</exception>
    public EnergyBook(EnergyRules rules, GameCalendar calendar)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(calendar);
        Need(rules.RegenMs >= 1, "a point takes no time");
        Need(rules.CapAtRankOne >= 1 && rules.CapPerRank >= 0 && rules.HighestCap >= rules.CapAtRankOne, "no cap, or one that shrinks");
        Need(rules.RefillPoints >= 1 && rules.RefillsPerDay >= 0 && rules.FreeStoryDays >= 0, "a number is too low");
        Need(Amounts.Good(rules.RefillPrice), "a refill has no price or a broken one");
        this.rules = rules;
        this.calendar = calendar;
        price = Amounts.Merge(rules.RefillPrice);

        static void Need(bool good, string problem)
        {
            if (!good) throw new ArgumentException(problem, nameof(rules));
        }
    }

    public int CapOf(int rank)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(rank, 1);
        return (int)Math.Min(rules.HighestCap, rules.CapAtRankOne + ((long)rules.CapPerRank * (rank - 1)));
    }

    /// <summary>For a new account: full.</summary>
    public EnergyState Start(int rank, DateTimeOffset now) => new(CapOf(rank), now, rules.RegenMs, CapOf(rank));

    /// <summary>For the screen. The app may count on by itself from here, the server never believes it.</summary>
    public EnergyNow Look(EnergyState state, int rank, DateTimeOffset now)
    {
        var counted = Count(state, now);
        DateTimeOffset? next = counted.Points >= counted.Cap ? null : counted.CountedAt.AddMilliseconds(counted.RegenMs);
        return new(counted.Points, CapOf(rank), next, Math.Max(0, rules.RefillsPerDay - RefillsOn(Today(state, now), state)));
    }

    /// <summary>What a stage costs this player now.</summary>
    /// <param name="cost">As the config has it for the stage.</param>
    public int CostOf(EnergyUse use, int cost, DateTimeOffset accountMadeAt, DateTimeOffset now)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(cost);
        return use switch
        {
            EnergyUse.JoinRoom => 0,
            EnergyUse.Story => IsStoryFree(accountMadeAt, now) ? 0 : cost,
            EnergyUse.Battle => cost,
            _ => throw new ArgumentOutOfRangeException(nameof(use), use, "no such use"),
        };
    }

    /// <summary>Whole days of 24 hours from the moment the account was made, so nobody's first day is a short one.</summary>
    public bool IsStoryFree(DateTimeOffset accountMadeAt, DateTimeOffset now) =>
        rules.FreeStoryDays > 0 && (now - accountMadeAt).Ticks / TimeSpan.TicksPerDay < rules.FreeStoryDays;

    /// <summary>The end of that. Null: it was never free.</summary>
    public DateTimeOffset? StoryFreeUntil(DateTimeOffset accountMadeAt) => rules.FreeStoryDays switch
    {
        0 => null,
        var days when days >= (DateTimeOffset.MaxValue - accountMadeAt).TotalDays => DateTimeOffset.MaxValue,
        var days => accountMadeAt.AddDays(days),
    };

    /// <param name="cost">From <see cref="CostOf"/>.</param>
    public DailyAnswer<EnergyChange> Spend(EnergyState state, int rank, int cost, DateTimeOffset now)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(cost);
        var counted = Settle(state, rank, now);
        return counted.Points < cost
            ? DailyAnswer<EnergyChange>.No(DailyRefusal.NotEnoughEnergy)
            : DailyAnswer<EnergyChange>.Yes(new(counted with { Points = counted.Points - cost }, []));
    }

    /// <summary>
    /// Points from an item, or back from a lost room. May go above the cap. For a room: give back what was really paid, which
    /// is 0 for a story in the free week, and only once. The service saves both with the battle.
    /// </summary>
    public DailyAnswer<EnergyChange> Give(EnergyState state, int rank, int points, DateTimeOffset now)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(points);
        var counted = Settle(state, rank, now);
        return counted.Points > int.MaxValue - points
            ? DailyAnswer<EnergyChange>.No(DailyRefusal.TooMuch)
            : DailyAnswer<EnergyChange>.Yes(new(counted with { Points = counted.Points + points }, []));
    }

    /// <summary>Buys one refill. May go above the cap.</summary>
    /// <param name="held">How many of an item the player has.</param>
    public DailyAnswer<EnergyChange> Refill(EnergyState state, int rank, Func<string, long> held, DateTimeOffset now)
    {
        var today = Today(state, now);
        var used = RefillsOn(today, state);
        if (used >= rules.RefillsPerDay) return DailyAnswer<EnergyChange>.No(DailyRefusal.RefillLimit);
        if (Give(state, rank, rules.RefillPoints, now).Change is not { } given) return DailyAnswer<EnergyChange>.No(DailyRefusal.TooMuch);
        var change = new EnergyChange(given.After with { RefillDay = today, Refills = used + 1 }, price);
        ItemAmount[] missing = [.. price.Select(line => new ItemAmount(line.Item, line.Count - Math.Max(0, held(line.Item)))).Where(line => line.Count > 0)];
        return new(missing.Length > 0 ? DailyRefusal.NotEnough : null, change, missing);
    }

    /// <summary>Fills up to the cap of the new rank. More than that stays.</summary>
    /// <param name="fromRank">The rank as it was saved until now.</param>
    public EnergyState RankUp(EnergyState state, int fromRank, int toRank, DateTimeOffset now)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(toRank, fromRank);
        var counted = Settle(state, fromRank, now);
        return counted with { Points = Math.Max(counted.Points, CapOf(toRank)), Cap = CapOf(toRank) };
    }

    /// <summary>
    /// Counts up to now as it was saved, and goes on with the speed and the cap of the config. The part of a wait that is
    /// over stays the same part. Every change does this. Save it at a login too, so that new numbers reach everybody.
    /// </summary>
    public EnergyState Settle(EnergyState state, int rank, DateTimeOffset now)
    {
        var counted = Count(state, now) with { Cap = CapOf(rank) };
        if (counted.RegenMs == rules.RegenMs || now < counted.CountedAt) return counted;
        var waited = (Int128)(now - counted.CountedAt).Ticks * rules.RegenMs / counted.RegenMs;
        return counted with { CountedAt = now.AddTicks(-(long)waited), RegenMs = rules.RegenMs };
    }

    private static EnergyState Count(EnergyState state, DateTimeOffset now)
    {
        if (state.Points < 0 || state.RegenMs < 1 || state.Cap < 1 || state.Refills < 0) throw new ArgumentException($"{state} cannot be", nameof(state));
        if (now <= state.CountedAt) return state;
        if (state.Points >= state.Cap) return state with { CountedAt = now };
        var regen = state.RegenMs * TimeSpan.TicksPerMillisecond;
        var came = (now - state.CountedAt).Ticks / regen;
        return came >= state.Cap - state.Points
            ? state with { Points = state.Cap, CountedAt = now }
            : state with { Points = state.Points + (int)came, CountedAt = state.CountedAt.AddTicks(came * regen) };
    }

    /// <summary>Never a day before the last refill, or a clock that goes back would open that day again.</summary>
    private DateOnly Today(EnergyState state, DateTimeOffset now)
    {
        var day = calendar.DayOf(now);
        return state.RefillDay > day ? state.RefillDay.Value : day;
    }

    private static int RefillsOn(DateOnly today, EnergyState state) => state.RefillDay == today ? state.Refills : 0;
}
