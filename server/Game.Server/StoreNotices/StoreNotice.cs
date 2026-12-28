using Game.Contracts;

namespace Game.Server.StoreNotices;

/// <summary>
/// Something that a store told us, or that our own job heard when it asked. It only says about which purchase somebody has to ask: what is
/// true of that one, the store says when it is asked.
/// </summary>
/// <param name="Id">The store's own number of it, or one that says the same thing each time. The same one is kept once.</param>
/// <param name="Kind">What the store calls it. Any word: new ones come without a warning.</param>
/// <param name="SaidAt">Says the store.</param>
internal sealed record StoreNotice(PurchaseStore Store, string Id, string Kind, DateTimeOffset SaidAt)
{
    /// <summary>Only to look at a purchase of which nobody said anything: it waits, or it is held.</summary>
    public const string Asked = "ASKED";

    /// <summary>To look whether a refund still stands. Google has no notice for one that it took back.</summary>
    public const string AskedRefund = "ASKED_REFUND";

    /// <summary>One out of Google's list of what was voided. Its detail says whether we gave the money back ourselves (GoogleStore.IsAsked). Everything else counts as asked for.</summary>
    public const string VoidedList = "VOIDED_LIST", PlayerAsked = "player_asked", NotAsked = "not_asked";

    /// <summary>These tell of a purchase and not of money that went back.</summary>
    private static readonly HashSet<string> OfPurchases = [Asked, "ONE_TIME_CHARGE", "one_time_1", "one_time_3"];

    /// <summary>What <see cref="Purchases.StoreKey.Key"/> holds. Null: it is about no purchase.</summary>
    public string? Key { get; init; }

    /// <summary>Null: the store does not say it here.</summary>
    public bool? Sandbox { get; init; }

    /// <summary>Our id, where the store names that in place of the purchase.</summary>
    public Guid? Start { get; init; }

    /// <summary>For support, such as the number of the order.</summary>
    public string Detail { get; init; } = "";

    /// <summary>
    /// The store asks how much the player has used, or for a review of a chargeback. We answer none of them (decision 4 of the plan): it is
    /// there for support.
    /// </summary>
    public bool IsQuestion { get; init; }

    public static bool IsAboutMoneyBack(string kind) => !OfPurchases.Contains(kind);

    /// <summary>A word from outside, for a column and a log: only plain letters, and not many.</summary>
    public static string Plain(string? text) => text is { Length: > 0 and <= 100 } && text.All(letter => char.IsAsciiLetterOrDigit(letter) || letter is '_' or '-' or '.') ? text : "strange";
}
