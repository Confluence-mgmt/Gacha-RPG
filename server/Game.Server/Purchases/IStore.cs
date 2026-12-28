using Game.Contracts;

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

    /// <summary>The same question about a purchase that is in the book already, without a phone: support asks before it gives a held one.</summary>
    /// <returns>Null: the store does not know it any more.</returns>
    Task<StorePurchase?> CheckKnownAsync(StoreKey purchase, CancellationToken cancel) => throw new NotSupportedException($"{Store} cannot be asked about a known purchase yet");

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
}
