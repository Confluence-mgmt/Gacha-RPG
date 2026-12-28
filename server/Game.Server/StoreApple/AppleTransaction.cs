using System.Text.Json;
using Game.Contracts;
using Game.Server.Purchases;

namespace Game.Server.StoreApple;

/// <summary>Apple said something that its pages do not describe. Nothing is given, and it is asked again later. The message holds nothing of a purchase.</summary>
internal sealed class StrangeAnswerException(string what) : Exception($"Apple's answer: {what}");

/// <summary>One purchase as Apple tells it (JWSTransactionDecodedPayload). Only what we use is kept: no price, no country.</summary>
/// <param name="OriginalId">Another one than the id: a restored purchase, or a renewal. Nobody paid for this one here.</param>
/// <param name="PurchaseId">Our id. Guid.Empty: something that is none.</param>
/// <param name="IsOwn">False: shared by the family or by a group, and paid by somebody else.</param>
/// <param name="TakenBackAt">When Apple refunded or revoked it. Null: it did not, or took that back.</param>
/// <param name="TakenBackMilli">How much of it, in thousandths of a percent: 100,000 is all.</param>
internal sealed record AppleTransaction(
    StoreKey Key, string OriginalId, string Product, int Pieces, Guid? PurchaseId, DateTimeOffset PaidAt, bool IsOwn, DateTimeOffset? TakenBackAt, int TakenBackMilli)
{
    public const int All = 100_000;

    private const int LongestId = 100;

    /// <summary>Which purchase a text of Apple is about. More of what a phone brings is not needed: Apple tells the rest.</summary>
    /// <returns>Null: no purchase, or not in our app. Apple signs other things too, and those of all apps.</returns>
    public static StoreKey? KeyOf(JsonElement says, string app)
    {
        if (Text(says, "bundleId") != app || Text(says, "transactionId") is not { } id) return null;
        // It becomes a part of an address.
        if (id.Length > LongestId || !id.All(char.IsAsciiLetterOrDigit)) throw new StrangeAnswerException("a transactionId of another form");
        return Text(says, "environment") switch
        {
            "Production" => new(PurchaseStore.Apple, false, id),
            "Sandbox" => new(PurchaseStore.Apple, true, id),
            null => throw new StrangeAnswerException("no environment"),
            _ => null, // Xcode and tests on a developer's machine
        };
    }

    /// <exception cref="StrangeAnswerException"></exception>
    public static AppleTransaction Read(JsonElement says, StoreKey key)
    {
        var share = Number(says, "revocationPercentage");
        var takenBack = Number(says, "revocationDate");
        var kind = Text(says, "revocationType");
        if (takenBack == null && (share != null || kind != null)) throw new StrangeAnswerException("taken back, but not when");
        if (share is < 0 or > All) throw new StrangeAnswerException("a share of more than all");
        if (share == null && kind == "REFUND_PRORATED") throw new StrangeAnswerException("a part was taken back, but not how much");
        return new(
            key,
            Text(says, "originalTransactionId") ?? throw new StrangeAnswerException("no originalTransactionId"),
            Text(says, "productId") ?? throw new StrangeAnswerException("no productId"),
            Number(says, "quantity") is { } pieces and > 0 and <= 1000 ? (int)pieces : throw new StrangeAnswerException("no quantity that makes sense"),
            !Has(says, "appAccountToken", out var token) ? null
                : token.ValueKind == JsonValueKind.String && Guid.TryParseExact(token.GetString(), "D", out var id) ? id : Guid.Empty,
            Time(Number(says, "purchaseDate") ?? throw new StrangeAnswerException("no purchaseDate")),
            Text(says, "inAppOwnershipType") switch
            {
                "PURCHASED" => true,
                "FAMILY_SHARED" or "ASSIGNED" => false,
                _ => throw new StrangeAnswerException("an owner of another kind"),
            },
            takenBack is { } then ? Time(then) : null,
            takenBack == null ? 0 : (int)(share ?? All));
    }

    /// <summary>For the book. What was taken back, or never paid here, gives nothing.</summary>
    /// <exception cref="StrangeAnswerException">A part was taken back. The rest was paid, but the book knows only all or nothing. So it stays open.</exception>
    public StorePurchase ToPurchase()
    {
        if (TakenBackAt != null && TakenBackMilli < All) throw new StrangeAnswerException("only a part was taken back, and somebody has to decide about the rest");
        var isPaid = IsOwn && TakenBackAt == null && OriginalId == Key.Key;
        return new(Key, isPaid ? StoreState.Paid : StoreState.Over, Product, Pieces, PurchaseId, PaidAt);
    }

    private static bool Has(JsonElement says, string name, out JsonElement value) => says.TryGetProperty(name, out value) && value.ValueKind != JsonValueKind.Null;

    /// <returns>Null: it is not there.</returns>
    private static string? Text(JsonElement says, string name)
    {
        if (!Has(says, name, out var value)) return null;
        try
        {
            if (value.GetString() is { Length: > 0 } text) return text;
        }
        catch (InvalidOperationException)
        {
            // Another kind, or letters that are none.
        }
        throw new StrangeAnswerException($"{name} is no text");
    }

    private static long? Number(JsonElement says, string name) =>
        !Has(says, name, out var value) ? null : value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var number) ? number : throw new StrangeAnswerException($"{name} is no whole number");

    private static DateTimeOffset Time(long milliseconds)
    {
        try
        {
            return DateTimeOffset.FromUnixTimeMilliseconds(milliseconds);
        }
        catch (ArgumentOutOfRangeException)
        {
            throw new StrangeAnswerException("a day that does not exist");
        }
    }
}
