namespace Game.Server.Matching;

/// <summary>How far a player looks after so long a wait. The last step is the widest there will ever be.</summary>
/// <param name="AfterMs">From this wait on. The first step begins at 0.</param>
/// <param name="PowerBp">The stronger may have so much more power than the weaker. 2,500 is 25%, then it holds both ways.</param>
/// <param name="DelayMs">Regions with at most this delay are good enough. The closest one always is, so 0 is "only the closest".</param>
public sealed record MatchStep(int AfterMs, int PowerBp, int DelayMs);

/// <summary>Spec section 13.1. Every number comes from the config, none has a default here.</summary>
public sealed record MatchRules
{
    /// <summary>The search tries groups of every size, so there is an end to it.</summary>
    public const int MostSeats = 8;

    private const int Whole = 10_000;

    /// <summary>Units in a battle, and so the most players.</summary>
    public required int Seats { get; init; }

    public required IReadOnlyList<MatchStep> Steps { get; init; }

    /// <summary>After this wait comes the offer to fill the seats with borrowed units, and again each time so much later.</summary>
    public required int OfferAfterMs { get; init; }

    /// <summary>So often a player may leave within <see cref="LeaveWindowMs"/>. Each time more costs a pause.</summary>
    public required int FreeLeaves { get; init; }

    /// <summary>
    /// The same for a connection that was lost after the group was shown, or closing the app would be the free way to choose the
    /// others. Never fewer than the free leaves, because most losses are bad networks. In the line a loss is always free.
    /// </summary>
    public required int FreeLosses { get; init; }

    public required int LeaveWindowMs { get; init; }

    public required int PauseMs { get; init; }

    /// <summary>
    /// The longest list of blocked players. Long lists make a round slow. The place where people block each other must hold the
    /// same limit, or somebody could not play with others any more.
    /// </summary>
    public required int MostBlocked { get; init; }

    /// <summary>Units are borrowed from players who played at most so long ago.</summary>
    public required int RecentMs { get; init; }

    /// <summary>The power of a borrowed unit against that of every player in the group, as in <see cref="MatchStep.PowerBp"/>.</summary>
    public required int BorrowPowerBp { get; init; }

    /// <summary>The same rules with a list that nobody can change any more.</summary>
    /// <exception cref="ArgumentException">The numbers make no sense.</exception>
    internal MatchRules Checked()
    {
        Need(Seats is >= 2 and <= MostSeats, $"a raid has 2 to {MostSeats} seats, not {Seats}");
        Need(Steps is { Count: > 0 } && Steps.All(step => step != null), "no steps, or an empty one");
        Need(Steps[0].AfterMs == 0, "the first step must begin at 0");
        Need(Steps.All(step => step.PowerBp is >= 0 and <= Whole), "a range of power must be from 0 to 100%");
        Need(Steps.All(step => step.DelayMs >= 0), "a delay is below 0");
        for (var i = 1; i < Steps.Count; i++)
        {
            Need(Steps[i].AfterMs > Steps[i - 1].AfterMs, "the steps are not in the order of their time");
            Need(Steps[i].PowerBp >= Steps[i - 1].PowerBp && Steps[i].DelayMs >= Steps[i - 1].DelayMs, "a later step looks less far");
        }
        Need(OfferAfterMs >= 1, "the offer needs a time above 0");
        Need(FreeLeaves >= 0, "the free leaves are below 0");
        Need(FreeLosses >= FreeLeaves, "a lost connection costs more than leaving");
        Need(MostBlocked >= 0, "the longest list of blocked players is below 0");
        Need(LeaveWindowMs >= 1, "the window for leaving needs a time above 0");
        Need(PauseMs >= 0, "the pause is below 0");
        Need(RecentMs >= 1, "recent players need a time above 0");
        Need(BorrowPowerBp is >= 0 and <= Whole, "the range of power for borrowed units must be from 0 to 100%");
        return this with { Steps = [.. Steps] };

        static void Need(bool good, string problem)
        {
            if (!good) throw new ArgumentException(problem);
        }
    }

    internal MatchStep StepAt(TimeSpan waited) => Steps.Last(step => step.AfterMs == 0 || step.AfterMs <= waited.TotalMilliseconds);

    /// <summary>
    /// The power of everybody who is near. Both ways: neither is further from the other than this part of their own power, so
    /// upwards it is a part of this power, and downwards a part of the other one.
    /// </summary>
    internal static (long Low, long High) Near(int power, int rangeBp) =>
        ((((long)power * Whole) + Whole + rangeBp - 1) / (Whole + rangeBp), (long)power * (Whole + rangeBp) / Whole);

    internal static bool AreNear(int one, int other, int rangeBp) => Near(one, rangeBp) is var (low, high) && other >= low && other <= high;
}
