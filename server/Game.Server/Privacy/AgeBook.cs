namespace Game.Server.Privacy;

/// <summary>The youngest first, so that everything left empty is a child. The ages are those of <see cref="AgeLimits"/>.</summary>
public enum AgeBand
{
    /// <summary>Under 13 in the spec.</summary>
    Child,
    /// <summary>Under 16.</summary>
    YoungTeen,
    /// <summary>Under 18.</summary>
    OldTeen,
    Adult,
}

/// <summary>From which birthday on somebody is in a band. Every number comes from /config.</summary>
public sealed record AgeLimits
{
    public required int YoungTeenFrom { get; init; }

    public required int OldTeenFrom { get; init; }

    public required int AdultFrom { get; init; }

    /// <summary>A higher age is a typing mistake.</summary>
    public required int Oldest { get; init; }
}

/// <summary>
/// What the player typed. It lives as long as the call and is never saved. It cannot be read from outside and says nothing
/// about itself, so that no log, error or JSON can hold it: therefore no record and no public property.
/// </summary>
public sealed class BirthMonth(int year, int month)
{
    internal int Month => month;

    /// <summary>Months since the year 0.</summary>
    internal long Count => (year * 12L) + month - 1;

    public override string ToString() => nameof(BirthMonth);
}

/// <summary>All that is saved about the age.</summary>
/// <param name="Answer">Null: not asked yet, or no answer.</param>
/// <param name="Correction">How often support has put the band right. No player and no phone can raise it.</param>
public sealed record AgeState(AgeBand? Answer, int Correction = 0)
{
    public static AgeState None { get; } = new(null, 0);

    /// <summary>Without an answer, or with one this version does not know, a child.</summary>
    public AgeBand Band => Answer is { } band && Enum.IsDefined(band) ? band : AgeBand.Child;

    /// <summary>
    /// When two accounts come together: the one that support corrected more often wins, else the youngest answer. Both must come
    /// from our own database, never from a phone. Not for what a device remembers: a correction does not travel with it.
    /// </summary>
    public AgeState Join(AgeState other) =>
        Answer == null ? other
        : other.Answer == null || Correction > other.Correction ? this
        : Correction < other.Correction || other.Band < Band ? other
        : this;

    /// <summary>
    /// What comes from outside, and what privacy_devices remembers: the band from before the app was installed again or the account
    /// was lost, or one from Apple or Google. It only makes younger, and does nothing after a correction by support, or a mistyped
    /// answer would come back for ever.
    /// </summary>
    /// <param name="said">Null: nothing.</param>
    public AgeState JoinPhone(AgeBand? said) => Join(new(said));
}

/// <summary>
/// The age question of spec 18.4. Only the month is known, not the day, so somebody counts as a year older when the month of
/// the birthday is over, and over everywhere on earth. Until then the younger band holds. That also settles 29 February.
/// </summary>
/// <remarks>
/// For the app: the question starts empty, not at some year, says nothing about what depends on it, and shows month and year
/// once more before they are sent, since an answer that is too young can only be put right by support.
/// A band does not grow by itself: only the band is saved, so nobody can know when a child is 13.
/// </remarks>
public sealed class AgeBook
{
    // The first and the last clock on earth: UTC+14 and UTC-12.
    private const int FirstClock = 14;
    private const int LastClock = -12;

    // Spec 18.4. The config may only be stricter. 13 is COPPA (16 CFR 312.2). 16 is from the FTC's order in the Genshin case,
    // which asks for more than no paid pulls: no spending at all from 13 to 15 without the consent of a parent. We have no such
    // consent, so ruling R46 opens Feature.Purchase at 16 too. That is a row of the config, not a floor here.
    private const int LowestYoungTeen = 13;
    private const int LowestOldTeen = 16;
    private const int LowestAdult = 18;

    private readonly AgeLimits limits;

    /// <exception cref="ArgumentException">The limits make no sense or are lower than the spec allows.</exception>
    public AgeBook(AgeLimits limits)
    {
        ArgumentNullException.ThrowIfNull(limits);
        Need(limits.YoungTeenFrom >= LowestYoungTeen && limits.OldTeenFrom >= LowestOldTeen && limits.AdultFrom >= LowestAdult, "an age is lower than spec 18.4 allows");
        Need(limits.YoungTeenFrom < limits.OldTeenFrom && limits.OldTeenFrom < limits.AdultFrom, "the ages do not rise");
        Need(limits.Oldest > limits.AdultFrom, "nobody can be an adult");
        this.limits = limits;

        static void Need(bool good, string problem)
        {
            if (!good) throw new ArgumentException(problem, nameof(limits));
        }
    }

    /// <summary>
    /// Only for the admin page, after support has looked at it: the one way to an older band. The player answers again as before
    /// afterwards, and can only become younger.
    /// </summary>
    public static AgeState CorrectBySupport(AgeState state, AgeBand band) =>
        Enum.IsDefined(band) ? new(band, state.Correction + 1) : throw new ArgumentOutOfRangeException(nameof(band), "no such band");

    /// <summary>The first answer counts. A later one can only make the band younger.</summary>
    public PrivacyAnswer<AgeState> Answer(AgeState state, BirthMonth birth, DateTimeOffset now)
    {
        if (birth.Month is < 1 or > 12) return PrivacyAnswer<AgeState>.No(PrivacyRefusal.NoSuchMonth);
        if (birth.Count > MonthAt(FirstClock)) return PrivacyAnswer<AgeState>.No(PrivacyRefusal.NotBornYet);
        var over = MonthAt(LastClock) - birth.Count;
        if (IsOver(limits.Oldest + 1L)) return PrivacyAnswer<AgeState>.No(PrivacyRefusal.TooLongAgo);
        var band = IsOver(limits.AdultFrom) ? AgeBand.Adult
            : IsOver(limits.OldTeenFrom) ? AgeBand.OldTeen
            : IsOver(limits.YoungTeenFrom) ? AgeBand.YoungTeen
            : AgeBand.Child;
        return state.Answer != null && band > state.Band
            ? PrivacyAnswer<AgeState>.No(PrivacyRefusal.OlderThanBefore)
            : PrivacyAnswer<AgeState>.Yes(state with { Answer = band });

        long MonthAt(int hours)
        {
            var there = now.UtcDateTime.AddHours(hours);
            return (there.Year * 12L) + there.Month - 1;
        }

        bool IsOver(long age) => over > age * 12;
    }
}
