using System.Security.Cryptography;
using System.Text;
using Game.Contracts;
using Game.Server.Hosting;
using Grpc.Core;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Game.Server.Linking;

/// <summary>A login that was proven. Only <see cref="LoginProofs"/> hands one out.</summary>
/// <param name="Provider">As the database calls it.</param>
/// <param name="Subject">The number by which the provider calls the user.</param>
public sealed record ProvenLogin(string Provider, string Subject)
{
    /// <summary>When the provider signed it, by its clock. It says nothing about whose login it is, so two that differ only here are the same.</summary>
    public DateTimeOffset SignedInAt { get; init; }

    public bool Equals(ProvenLogin? other) => other is not null && (Provider, Subject) == (other.Provider, other.Subject);

    public override int GetHashCode() => HashCode.Combine(Provider, Subject);

    /// <summary>So that no log holds the number of a user.</summary>
    public override string ToString() => $"{nameof(ProvenLogin)} at {Provider}";
}

/// <summary>
/// Whether a token is really one of Apple or Google, for us, now, and for this one-time number. Microsoft's library checks signature,
/// sender, receiver and time. The rest is here. Nothing of a token goes into a log, and nobody hears which part was wrong.
/// </summary>
public sealed class TokenCheck(ProviderKeys keys, IOptions<LinkingSettings> settings, TimeProvider clock)
{
    private const int MostLetters = 8 * 1024; // those of today have less than 2,000
    private const int MostSubjectLetters = 255;

    /// <summary>How far ahead the clock of the provider may be. For the end of a token there is no such grace: both say "before exp".</summary>
    private static readonly TimeSpan ClocksApart = TimeSpan.FromMinutes(2);

    private static readonly JsonWebTokenHandler Handler = new() { MaximumTokenSizeInBytes = MostLetters, MapInboundClaims = false };

    internal async Task<ProvenLogin> CheckAsync(LoginMaker maker, string token, string number, CancellationToken cancel)
    {
        var good = await SignedAsync(maker, token, needsEnd: true, cancel);
        try
        {
            if (!good.TryGetPayloadValue<string>(JwtRegisteredClaimNames.Nonce, out var nonce) || !IsNonceOf(number, nonce)
                || !good.TryGetPayloadValue<string>(JwtRegisteredClaimNames.Sub, out var subject) || !IsSubject(subject))
                throw NotProven();
            return new(maker.Name, subject) { SignedInAt = new(good.IssuedAt, TimeSpan.Zero) };
        }
        catch (Exception e) when (e is not RefusedException)
        {
            throw NotProven();
        }
    }

    /// <summary>Signed by this maker, for us and for nobody else, and at a time that can be. What it says is still to be read.</summary>
    /// <param name="needsEnd">A sign-in runs out. A notice of Apple has no end (LinkEnding/AppleNotices.cs).</param>
    internal async Task<JsonWebToken> SignedAsync(LoginMaker maker, string token, bool needsEnd, CancellationToken cancel)
    {
        // Three parts: one with five is encrypted, and neither sends such.
        if (token.Length > MostLetters || token.Count(letter => letter == '.') != 2) throw NotProven();
        JsonWebToken read;
        try
        {
            read = Handler.ReadJsonWebToken(token);
            // "crit": something that whoever reads it must understand (RFC 7515, 4.1.11). We understand nothing beyond the standard.
            if (read.Alg != SecurityAlgorithms.RsaSha256 || string.IsNullOrEmpty(read.Kid) || read.TryGetHeaderValue<object>("crit", out _)) throw NotProven();
        }
        catch (Exception e) when (e is not RefusedException) // whatever a stranger's bytes do to the reader
        {
            throw NotProven();
        }

        var key = await keys.FindAsync(maker, read.Kid, cancel) ?? throw NotProven();
        var now = clock.GetUtcNow().UtcDateTime;
        var result = await Handler.ValidateTokenAsync(token, new TokenValidationParameters
        {
            IssuerSigningKey = key,
            TryAllIssuerSigningKeys = false,
            ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
            ValidIssuers = maker.Issuers,
            ValidAudiences = settings.Value.Of(maker.Provider).ClientIdList,
            IgnoreTrailingSlashWhenValidatingAudience = false,
            LifetimeValidator = (from, until, _, _) => (until > now || (until == null && !needsEnd)) && (from == null || from <= now + ClocksApart),
        });
        if (!result.IsValid || result.SecurityToken is not JsonWebToken good) throw NotProven();

        try
        {
            if (good.Audiences.Count() != 1 // one of ours beside a stranger's: it was made for somebody else too
                || !good.TryGetPayloadValue<long>(JwtRegisteredClaimNames.Iat, out _) || good.IssuedAt > now + ClocksApart)
                throw NotProven();
            return good;
        }
        catch (Exception e) when (e is not RefusedException)
        {
            throw NotProven();
        }
    }

    /// <summary>The number of a user, as both makers describe it.</summary>
    internal static bool IsSubject([System.Diagnostics.CodeAnalysis.NotNullWhen(true)] string? text) => text is { Length: > 0 and <= MostSubjectLetters } && !text.Any(letter => letter is < '!' or > '~');

    /// <summary>What goes into the window of the provider. Its token comes back with it, and does not give the number away.</summary>
    internal static string NonceOf(string number) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(number)));

    internal static RefusedException NotProven() => new(StatusCode.PermissionDenied, LinkingErrorCodes.NotProven);

    private static bool IsNonceOf(string number, string? nonce) =>
        nonce != null && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(nonce), Encoding.UTF8.GetBytes(NonceOf(number)));
}
