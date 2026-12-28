using Game.Contracts;
using Game.Server.Refunds;

namespace Game.Server.Purchases;

/// <summary>
/// Apple or Google, as the book of purchases needs them. Each real one registers itself with AddSingleton&lt;IStore&gt;, and without it
/// nothing can be started there. None of these is ever called inside a change. Whatever these throw means: the store did not answer
/// rightly, so nothing happened and it is tried again later. Never put a proof or a key into an error: it goes into the log.
/// </summary>
public interface IStore
{
    PurchaseStore Store { get; }

    /// <summary>Whether this server has what it needs to ask it. Else it is as if the store were not there.</summary>
    bool IsOn => true;

    /// <summary>Whether we can give money back by ourselves. Else such a purchase is held for support.</summary>
    bool GivesMoneyBack { get; }

    /// <summary>
    /// Asks the store what this is. The signature, our app and our own servers' part of the proof are checked here, everything about
    /// our players and offers by the caller.
    /// </summary>
    /// <param name="proof">From a phone: anything can be in it.</param>
    /// <returns>Null: forged, altered, unknown to the store, or from another app.</returns>
    Task<StorePurchase?> CheckAsync(string proof, CancellationToken cancel);

    /// <summary>The same question when nobody brought a proof: a notice or a job of ours has only the number.</summary>
    /// <param name="key">What <see cref="StoreKey.Key"/> holds.</param>
    /// <param name="sandbox">Where to ask. Google does not need it and says it itself, in the answer.</param>
    /// <returns>Null: the store says that there is no such purchase in our app.</returns>
    Task<StorePurchase?> LookAsync(string key, bool sandbox, CancellationToken cancel);

    /// <summary>The same question about a purchase that is in the book already, without a phone: support asks before it gives a held one.</summary>
    /// <returns>Null: the store does not know it any more.</returns>
    Task<StorePurchase?> CheckKnownAsync(StoreKey purchase, CancellationToken cancel) => LookAsync(purchase.Key, purchase.Sandbox, cancel);

    /// <summary>
    /// What belongs to the order number on a player's receipt. It is not the key, so only the store can say it. Apple: Look Up Order ID
    /// (inApps/v1/lookup/{orderId}), which can name several. Google: orders.get, which has the token.
    /// </summary>
    /// <param name="order">Typed by somebody: letters, digits, dots and hyphens.</param>
    /// <returns>Empty: the store has no such order.</returns>
    Task<IReadOnlyList<StoreKey>> FindOrderAsync(string order, CancellationToken cancel) => throw new NotSupportedException($"{Store} cannot be asked about an order yet");

    /// <summary>Tells the store that the purchase arrived. It can come twice, and "done already" is good.</summary>
    Task CloseAsync(StoreKey purchase, string product, CancellationToken cancel);

    /// <summary>Gives the money back. The same: twice does no harm.</summary>
    Task GiveMoneyBackAsync(StoreKey purchase, string product, CancellationToken cancel);
}

/// <summary>What makes a purchase the same one, for ever (docs/decisions/0105-purchases.md).</summary>
/// <param name="Sandbox">No money was paid.</param>
/// <param name="Key">Apple: the transaction id. Google: the purchase token.</param>
public sealed record StoreKey(PurchaseStore Store, bool Sandbox, string Key)
{
    /// <summary>Not the key: whoever has a token could ask the store with it.</summary>
    public override string ToString() => $"{Store}{(Sandbox ? " (sandbox)" : "")}";
}

public enum StoreState
{
    None,
    Paid,
    /// <summary>For cash, or for a parent. Only Google says so with something that can be checked: Apple's .pending brings no transaction.</summary>
    Waits,
    /// <summary>Declined, ran out, or paid back.</summary>
    Over,
}

/// <summary>What the store says about one purchase.</summary>
/// <param name="Product">The store's name for the offer.</param>
/// <param name="Pieces">How many of it were bought at once.</param>
/// <param name="PurchaseId">Our id, as it came back. Null: there was none in it. Something that is no id of ours is Guid.Empty.</param>
/// <param name="PaidAt">When the days of the store began.</param>
public sealed record StorePurchase(StoreKey Key, StoreState State, string Product, int Pieces, Guid? PurchaseId, DateTimeOffset PaidAt)
{
    /// <summary>
    /// So much of it is already paid back, in thousandths of a percent (Apple's revocationPercentage). The rest was paid: it is booked whole, and
    /// Refunds/ takes this share again. All of it is not <see cref="StoreState.Paid"/> but <see cref="StoreState.Over"/>.
    /// </summary>
    public int PaidBack { get; init; }

    /// <summary>
    /// The same in pieces (Google's refundableQuantity): so many of <see cref="Pieces"/> are still paid for. Null: all of them, or
    /// <see cref="PaidBack"/> says it.
    /// </summary>
    public int? PiecesLeft { get; init; }

    /// <summary>What a store can mean. Anything else counts as no answer.</summary>
    internal bool IsSane(PurchaseStore name) =>
        Key.Store == name && IsWord(Key.Key, 1000) && IsWord(Product, 200)
        && State is StoreState.Paid or StoreState.Waits or StoreState.Over && Pieces is > 0 and <= 1000
        && PaidBack is >= 0 and < StoreRefund.Whole && (PiecesLeft is not { } left || (left > 0 && left < Pieces && PaidBack == 0))
        && (State == StoreState.Paid || (PaidBack == 0 && PiecesLeft == null));

    private static bool IsWord(string? text, int most) => text is { Length: > 0 } && text.Length <= most && text.All(letter => letter is >= '!' and <= '~');
}
