namespace Game.Server.Privacy;

/// <summary>What the player loses. Read under the player's lock.</summary>
/// <param name="CardDays">Paid days of a monthly card that are still to come.</param>
/// <param name="OpenPayments">Payments the store has not ended.</param>
/// <param name="Ticket">A paid ticket that was not used.</param>
public sealed record Losses(long PaidCrystals, long FreeCrystals, int CardDays, int OpenPayments, bool LeadsGuild, bool Ticket = false);

/// <summary>Two buttons with a confirmation each. The value goes with the call, so the first button twice is never the second.</summary>
public enum DeletionWay
{
    /// <summary>What a forgotten value is. Refused.</summary>
    Unnamed,
    /// <summary>With a wait in which it can be taken back.</summary>
    AfterWait,
    /// <summary>With no way back, as Apple asks for.</summary>
    Now,
}

/// <summary>
/// For the screen, before the player says yes, and again at each login while the wait runs. The screen also says that
/// purchases stay in our books without a name, and that a refund is a matter of the store.
/// </summary>
/// <param name="Wait">So long it can be taken back. Zero: never.</param>
public sealed record DeletionWarning(DeletionWay Way, Losses Loses, TimeSpan Wait);

/// <param name="EndsAt">The account goes then. Null: nobody asked.</param>
/// <param name="LatestAt">With a payment still open it goes then.</param>
/// <param name="IsFinal">It cannot be taken back.</param>
/// <param name="IsDone">It is gone. Nothing leads back.</param>
public sealed record DeletionState(DateTimeOffset? EndsAt, DateTimeOffset? LatestAt, bool IsFinal, bool IsDone)
{
    public static DeletionState None { get; } = new(null, null, false, false);

    public bool IsRunning => EndsAt != null && !IsDone;
}

/// <summary>
/// Deleting an account: warn, wait, delete. Or at once, then only an open payment is waited for. In the wait the player can log in, play, pull with free crystals, get a payment
/// that was on its way, export and take the deletion back. Everything in <see cref="AccessTable"/> is closed: nothing new is
/// bought or linked, and no new friend, guild or room begins.
/// </summary>
/// <remarks>
/// For the service: tell every linked device and address at once when somebody asks, with the way back. That is what helps
/// against a stolen phone. The time is the server's and is fixed when the player asks, so a new config never makes it shorter.
/// </remarks>
public sealed class DeletionBook
{
    /// <summary>GDPR article 12(3): within one month of the request. The shortest month has 28 days.</summary>
    private static readonly TimeSpan OneMonth = TimeSpan.FromDays(28);

    private readonly TimeSpan wait;
    private readonly TimeSpan paymentWait;

    /// <param name="wait">In which it can be taken back.</param>
    /// <param name="paymentWait">So much longer when a payment is open.</param>
    /// <exception cref="ArgumentException">There is no time to take it back, or it takes longer than the law allows.</exception>
    public DeletionBook(TimeSpan wait, TimeSpan paymentWait)
    {
        if (wait <= TimeSpan.Zero) throw new ArgumentException("no time to take it back", nameof(wait));
        if (paymentWait < TimeSpan.Zero) throw new ArgumentException("the extra time is below zero", nameof(paymentWait));
        if (wait > OneMonth || paymentWait > OneMonth - wait) throw new ArgumentException("longer than a month", nameof(wait));
        this.wait = wait;
        this.paymentWait = paymentWait;
    }

    public DeletionWarning Warn(Losses losses, DeletionWay way)
    {
        if (!IsWay(way)) throw new ArgumentOutOfRangeException(nameof(way), "no such way");
        ArgumentNullException.ThrowIfNull(losses);
        if (losses.PaidCrystals < 0 || losses.FreeCrystals < 0 || losses.CardDays < 0 || losses.OpenPayments < 0) throw new ArgumentOutOfRangeException(nameof(losses), "below zero");
        return new(way, losses, WaitOf(way));
    }

    /// <summary>Asked with a wait, it can still become at once. Not the other way round.</summary>
    /// <param name="losses">As they are now.</param>
    /// <param name="seen">What the app showed. From the phone: it is only compared.</param>
    public PrivacyAnswer<DeletionState> Ask(DeletionState state, DeletionWay way, Losses losses, DeletionWarning? seen, DateTimeOffset now)
    {
        Check(state);
        if (state.IsDone) return PrivacyAnswer<DeletionState>.No(PrivacyRefusal.AlreadyDeleted);
        if (!IsWay(way)) return PrivacyAnswer<DeletionState>.No(PrivacyRefusal.NoSuchWay);
        if (state.IsFinal || (state.IsRunning && way == DeletionWay.AfterWait)) return PrivacyAnswer<DeletionState>.No(PrivacyRefusal.AlreadyAsked);
        if (seen == null) return PrivacyAnswer<DeletionState>.No(PrivacyRefusal.NotWarned);
        if (seen != Warn(losses, way)) return PrivacyAnswer<DeletionState>.No(PrivacyRefusal.WarningChanged);
        var ends = now + WaitOf(way);
        var latest = ends + paymentWait;
        return PrivacyAnswer<DeletionState>.Yes(new(
            state.EndsAt < ends ? state.EndsAt : ends, // never later than was promised before
            state.LatestAt < latest ? state.LatestAt : latest,
            way == DeletionWay.Now,
            false));
    }

    /// <summary>Until the account is really gone, also when the job that deletes is late.</summary>
    public PrivacyAnswer<DeletionState> TakeBack(DeletionState state)
    {
        Check(state);
        return state.IsDone ? PrivacyAnswer<DeletionState>.No(PrivacyRefusal.AlreadyDeleted)
            : state.IsFinal ? PrivacyAnswer<DeletionState>.No(PrivacyRefusal.NoWayBack)
            : state.IsRunning ? PrivacyAnswer<DeletionState>.Yes(DeletionState.None)
            : PrivacyAnswer<DeletionState>.No(PrivacyRefusal.NotAsked);
    }

    /// <summary>
    /// In the same change that removes everything: for the job, and right after <see cref="Ask"/> for whoever chose at once.
    /// </summary>
    public PrivacyAnswer<DeletionState> Finish(DeletionState state, int openPayments, DateTimeOffset now)
    {
        Check(state);
        ArgumentOutOfRangeException.ThrowIfNegative(openPayments);
        if (state.IsDone) return PrivacyAnswer<DeletionState>.No(PrivacyRefusal.AlreadyDeleted);
        if (!state.IsRunning) return PrivacyAnswer<DeletionState>.No(PrivacyRefusal.NotAsked);
        if (now < state.EndsAt) return PrivacyAnswer<DeletionState>.No(PrivacyRefusal.TooEarly);
        return openPayments > 0 && now < state.LatestAt
            ? PrivacyAnswer<DeletionState>.No(PrivacyRefusal.PaymentOpen)
            : PrivacyAnswer<DeletionState>.Yes(state with { IsDone = true });
    }

    private TimeSpan WaitOf(DeletionWay way) => way == DeletionWay.Now ? TimeSpan.Zero : wait;

    private static bool IsWay(DeletionWay way) => way is DeletionWay.AfterWait or DeletionWay.Now;

    private static void Check(DeletionState state)
    {
        if (state.EndsAt == null != (state.LatestAt == null) || state.LatestAt < state.EndsAt || ((state.IsDone || state.IsFinal) && state.EndsAt == null)) throw new ArgumentException("no such deletion can be saved", nameof(state));
    }
}
