using System.Text.Json;
using Game.Contracts;
using Game.Server.StoreApple;
using Microsoft.Extensions.Options;

namespace Game.Server.StoreNotices;

/// <summary>
/// Reads one of Apple's notices (responseBodyV2DecodedPayload), from the door or from Apple's history. Who signed it is all that is believed.
/// </summary>
internal sealed class AppleNotices(AppleSignature signature, IOptions<AppleSettings> settings, TimeProvider clock, ILogger<AppleNotices> log)
{
    private const string Question = "CONSUMPTION_REQUEST", NoConsent = "RESCIND_CONSENT";

    /// <param name="text">What Apple calls signedPayload.</param>
    /// <exception cref="NotFromAppleException">It is not signed by Apple, or not for our app.</exception>
    public StoreNotice Read(string text)
    {
        try
        {
            return ReadIt(text);
        }
        catch (InvalidOperationException)
        {
            throw new NotFromAppleException("it has letters that are none"); // half of a sign, in a name
        }
    }

    private StoreNotice ReadIt(string text)
    {
        // Apple sends one again for days, and its history has them for months: the day of the signature counts. That is no danger: a notice
        // only makes us ask Apple.
        var says = signature.Read(text, isFresh: false);
        if (Text(says, "notificationUUID") is not { Length: <= 100 } id || !id.All(letter => char.IsAsciiLetterOrDigit(letter) || letter == '-') || Text(says, "notificationType") is not { } type)
            throw new NotFromAppleException("it is no notice"); // Apple signs purchases too
        var (app, isOurs) = AppOf(says);
        if (!isOurs) throw new NotFromAppleException("it is for another app");

        var kind = StoreNotice.Plain(type);
        var notice = new StoreNotice(PurchaseStore.Apple, id, kind, SaidAt(says)) { Detail = Text(says, "subtype") is { } more ? StoreNotice.Plain(more) : "", IsQuestion = kind is Question or NoConsent };
        if (app is not { } data) return notice;
        if (Text(data, "consumptionRequestReason") is { } why) notice = notice with { Detail = StoreNotice.Plain(why) };
        if (Text(data, "signedTransactionInfo") is not { } purchase) return notice;
        try
        {
            if (AppleTransaction.KeyOf(signature.Read(purchase, isFresh: false), settings.Value.BundleId) is { } key) return notice with { Key = key.Key, Sandbox = key.Sandbox };
        }
        catch (Exception e) when (e is NotFromAppleException or StrangeAnswerException)
        {
            // Said below: Apple signed the notice, so to refuse it would only bring the same one again.
        }
        log.LogCritical("A notice of Apple, {Kind}, names a purchase that cannot be read. It is kept. Somebody has to look at it", kind);
        return notice with { IsQuestion = true };
    }

    /// <returns>The part that names an app (data, appData, summary ...), and whether that is ours. No part names any: a kind that we do not know, and Apple's all the same.</returns>
    private (JsonElement?, bool) AppOf(JsonElement says)
    {
        foreach (var part in says.EnumerateObject())
            if (part.Value.ValueKind == JsonValueKind.Object && part.Value.TryGetProperty("bundleId", out _))
                return (part.Value, Text(part.Value, "bundleId") == settings.Value.BundleId);
        return (null, true);
    }

    private DateTimeOffset SaidAt(JsonElement says)
    {
        var now = clock.GetUtcNow();
        return says.TryGetProperty("signedDate", out var at) && at.ValueKind == JsonValueKind.Number && at.TryGetInt64(out var then) && then > 0 && then < now.ToUnixTimeMilliseconds()
            ? DateTimeOffset.FromUnixTimeMilliseconds(then) : now;
    }

    private static string? Text(JsonElement says, string name)
    {
        try
        {
            return says.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String && value.GetString() is { Length: > 0 } text ? text : null;
        }
        catch (InvalidOperationException)
        {
            return null; // letters that are none
        }
    }
}
