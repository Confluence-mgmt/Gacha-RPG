using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Game.Contracts;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Linking;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Npgsql;

namespace Game.Server.LinkEnding;

public enum NoticeEnd
{
    /// <summary>Not signed by Apple for us, or not a notice at all. Nothing was looked up.</summary>
    NotApples,
    /// <summary>It is Apple's, and there is nothing to do: another kind, a login that opens nothing here, or known already.</summary>
    Nothing,
    /// <summary>A login was taken off, and the phones of the player hear of it.</summary>
    TakenOff,
    /// <summary>So old that nobody knows any more whether it was handled before.</summary>
    TooOld,
}

/// <summary>
/// What Apple tells our server about logins: that a player stopped using theirs for this game, or that the account at Apple is gone. It
/// never deletes an account of the game. StoreNotices/AppleDoor.cs is the web door that Apple sends to, and calls this. Rules:
/// developer.apple.com/documentation/signinwithapple/processing-changes-for-sign-in-with-apple-accounts, read on 28 December 2026.
/// </summary>
public sealed class AppleNotices(TokenCheck tokens, LinkDesk desk, ChangeHandler changes, NpgsqlDataSource database, IOptions<ServerSettings> settings, TimeProvider clock, ILogger<AppleNotices> log)
{
    private const string Job = "LinkEnding.AppleNotice.";

    /// <summary>Apple's page writes the first one. Libraries of others know the second, and it costs nothing to understand both.</summary>
    private static readonly string[] Gone = ["account-deleted", "account-delete"];

    /// <summary>A notice can be ahead of our clock by so much (<see cref="TokenCheck"/>), and its day must never lie in the future.</summary>
    private static readonly TimeSpan ClocksApart = TimeSpan.FromMinutes(2);

    /// <param name="signed">The text in "payload" of what Apple sent.</param>
    /// <exception cref="RefusedException">Apple's keys cannot be had now, or the database is busy. The door answers with an error: nothing was done, and Apple may send it again.</exception>
    public async Task<NoticeEnd> TakeAsync(string signed, CancellationToken cancel)
    {
        var maker = LoginMaker.Of(LoginProvider.Apple)!;
        Notice? notice;
        try
        {
            notice = Read(await tokens.SignedAsync(maker, signed, needsEnd: false, cancel), maker);
        }
        catch (RefusedException e) when (e.Message == LinkingErrorCodes.NotProven)
        {
            notice = null;
        }
        if (notice == null) return NoticeEnd.NotApples;
        var isGone = Gone.Contains(notice.Kind);
        if (!isGone && notice.Kind != "consent-revoked") return NoticeEnd.Nothing; // about mail, and we have no address

        // Its day belongs to its name, so that one that is sent twice is done once.
        var at = notice.At - ClocksApart;
        if (clock.GetUtcNow() - at > TimeSpan.FromDays(Math.Max(1, settings.Value.RequestDays - 2)))
        {
            log.LogError("A notice of Apple about a login is from {At:O}, and was not used. Whether it was handled before is no longer known", notice.At);
            return NoticeEnd.TooOld;
        }
        Guid? owner;
        await using (var connection = await database.OpenConnectionAsync(cancel))
            owner = await LinkDesk.OwnerAsync(sql => new(sql, connection), notice.Login, cancel);
        if (owner is not { } player) return NoticeEnd.Nothing;
        var changed = await changes.RunForJobAsync(Job + notice.Name, DateOnly.FromDateTime(at.UtcDateTime), player,
            (change, _) => desk.EndedByProviderAsync(change, notice.Login, notice.HappenedAt, isGone), cancel);
        return changed ? NoticeEnd.TakenOff : NoticeEnd.Nothing;
    }

    /// <returns>Null: it is signed by Apple, but no notice. A sign-in for example.</returns>
    private static Notice? Read(JsonWebToken token, LoginMaker maker)
    {
        try
        {
            using var says = JsonDocument.Parse(Microsoft.IdentityModel.Tokens.Base64UrlEncoder.DecodeBytes(token.EncodedPayload));
            if (!says.RootElement.TryGetProperty("events", out var events) || says.RootElement.TryGetProperty("nonce", out _)) return null;
            if (Text(says.RootElement, "jti") is not { Length: > 0 } id) return null;
            // The page shows an object. Apple is known to send a text with that object in it, so both are read.
            using var inside = JsonDocument.Parse(events.ValueKind == JsonValueKind.String ? events.GetString()! : events.GetRawText());
            if (Text(inside.RootElement, "type") is not { } kind || Text(inside.RootElement, "sub") is not { } subject || !TokenCheck.IsSubject(subject)) return null;
            return new(Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(id))), kind, new(maker.Name, subject), new(token.IssuedAt, TimeSpan.Zero), HappenedAt(inside.RootElement, token));
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or FormatException)
        {
            return null;
        }

        // The page shows seconds. Milliseconds are read too, in whole seconds as a sign-in has them. Nothing happens after it was told.
        static DateTimeOffset HappenedAt(JsonElement events, JsonWebToken token)
        {
            var told = new DateTimeOffset(token.IssuedAt, TimeSpan.Zero).ToUnixTimeSeconds();
            var at = events.TryGetProperty("event_time", out var time) && time.ValueKind == JsonValueKind.Number && time.TryGetInt64(out var number) && number > 0 ? number : told;
            return DateTimeOffset.FromUnixTimeSeconds(Math.Min(told, at > 100_000_000_000 ? at / 1000 : at));
        }
        static string? Text(JsonElement of, string name) => of.TryGetProperty(name, out var text) && text.ValueKind == JsonValueKind.String ? text.GetString() : null;
    }

    /// <param name="Name">A check sum of Apple's number for it.</param>
    /// <param name="At">When Apple signed it.</param>
    /// <param name="HappenedAt">What it is about.</param>
    private sealed record Notice(string Name, string Kind, ProvenLogin Login, DateTimeOffset At, DateTimeOffset HappenedAt);
}
