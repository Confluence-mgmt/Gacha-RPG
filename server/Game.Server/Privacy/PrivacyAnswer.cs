namespace Game.Server.Privacy;

/// <summary>Why a change to the player's own settings is refused. Only this player may see it.</summary>
public enum PrivacyRefusal
{
    /// <summary>A month is 1 to 12.</summary>
    NoSuchMonth,
    NotBornYet,
    /// <summary>Nobody is that old: a typing mistake.</summary>
    TooLongAgo,
    /// <summary>An earlier answer said younger. Only support can change that.</summary>
    OlderThanBefore,

    /// <summary>A limit is 0 or more, or none.</summary>
    NoSuchLimit,
    OverLimit,
    /// <summary><see cref="AccessTable"/> did not allow it, or the answer was about another question.</summary>
    NotAllowed,
    /// <summary>A purchase with this id was started or paid before.</summary>
    AlreadyCounted,
    UnknownPurchase,
    /// <summary>It is paid, so it can be refunded but not cancelled.</summary>
    AlreadyPaid,

    /// <summary>Neither after the wait nor at once.</summary>
    NoSuchWay,
    /// <summary>The player has not seen what will be lost.</summary>
    NotWarned,
    /// <summary>What will be lost is not what the player saw. Show the new warning.</summary>
    WarningChanged,
    AlreadyAsked, NotAsked, TooEarly,
    /// <summary>A payment is on its way, and its extra time is not over.</summary>
    PaymentOpen,
    /// <summary>The player chose at once.</summary>
    NoWayBack,
    AlreadyDeleted,
}

/// <param name="Refused">Null: it can be done.</param>
/// <param name="Change">What to save. Null when refused: then nothing.</param>
public sealed record PrivacyAnswer<T>(PrivacyRefusal? Refused, T? Change)
    where T : class
{
    internal static PrivacyAnswer<T> Yes(T change) => new(null, change);

    internal static PrivacyAnswer<T> No(PrivacyRefusal reason) => new(reason, null);
}
