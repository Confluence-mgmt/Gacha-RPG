using Game.Server.Purchases;

namespace Game.Server.Refunds;

/// <summary>
/// How much of one purchase is paid back, as a store says it. Always all of it together and never only the newest part, so hearing it twice, or
/// from a notice and from the nightly job, changes nothing. Zero: a refund was taken back.
/// </summary>
public sealed record StoreRefund
{
    /// <summary>Apple counts in thousandths of a percent (revocationPercentage).</summary>
    public const int Whole = 100_000;

    /// <summary>As in the check of a purchase.</summary>
    private const int MostPieces = 1000;

    private StoreRefund(StoreKey key, int? share, int? piecesLeft, DateTimeOffset asOf) => (Key, Share, PiecesLeft, AsOf) = (key, share, piecesLeft, asOf);

    public StoreKey Key { get; }

    /// <summary>Of the whole purchase. Null: <see cref="PiecesLeft"/> says it.</summary>
    public int? Share { get; }

    public int? PiecesLeft { get; }

    /// <summary>When it was so, by the clock of the database (<see cref="StoreMoments"/>). What is older than the newest that we know is not heard.</summary>
    public DateTimeOffset AsOf { get; }

    /// <param name="share">0 to 100,000, of all that was paid.</param>
    /// <param name="asOf">When the store was asked. A notice can be old, or signed anew: let it only make you ask.</param>
    public static StoreRefund OfShare(StoreKey key, int share, DateTimeOffset asOf)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(share);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(share, Whole);
        return new(key, share, null, asOf);
    }

    /// <param name="left">So many pieces are still paid for (Google's refundableQuantity). 0: none.</param>
    /// <param name="asOf">When the store was asked.</param>
    public static StoreRefund OfPiecesLeft(StoreKey key, int left, DateTimeOffset asOf)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(left);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(left, MostPieces);
        return new(key, null, left, asOf);
    }
}

/// <summary>So much of a booked purchase is paid back.</summary>
public readonly record struct RefundedShare
{
    private readonly long part;
    private readonly long of;

    private RefundedShare(long part, long of) => (this.part, this.of) = (part, of);

    public bool IsAll => part == of;

    /// <summary>Nothing any more: the refund was taken back.</summary>
    public bool IsNone => part == 0;

    /// <param name="booked">How many pieces were given. A piece that was paid back before that was never given, and is not among them.</param>
    internal static RefundedShare From(int? share, int? piecesLeft, int booked) =>
        share is { } said ? new(said, StoreRefund.Whole) : new(booked - Math.Min(booked, piecesLeft!.Value), booked);

    /// <summary>Its share of a number, rounded down: to the good of the player.</summary>
    public long Of(long whole) => checked(whole * part) / of;
}
