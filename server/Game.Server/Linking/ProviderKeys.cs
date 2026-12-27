using System.Net;
using System.Security.Cryptography;
using Game.Contracts;
using Game.Server.Hosting;
using Grpc.Core;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Game.Server.Linking;

/// <summary>
/// The public keys with which Apple and Google sign. Both change them now and then: a token with a key that we do not have makes us
/// ask again, but not more often than the pause allows, or anybody could make us flood them. Never called inside a change of the
/// database, and with no connection to it in hand.
/// </summary>
public sealed class ProviderKeys : IDisposable
{
    private const int MostBytes = 256 * 1024;
    private const int FewestBits = 2048;

    private readonly LinkingSettings settings;
    private readonly TimeProvider clock;
    private readonly ILogger<ProviderKeys> log;
    private readonly HttpClient http;
    private readonly Dictionary<LoginProvider, Shelf> shelves;

    public ProviderKeys(IOptions<LinkingSettings> options, TimeProvider clock, ILogger<ProviderKeys> log)
    {
        (settings, this.clock, this.log) = (options.Value, clock, log);
        shelves = LoginMaker.All.ToDictionary(maker => maker.Provider, _ => new Shelf());
        // No redirect: the keys come from the address that was written down and from nowhere else.
        http = new(new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false, PooledConnectionLifetime = TimeSpan.FromMinutes(15) })
        {
            Timeout = TimeSpan.FromSeconds(settings.KeysTimeoutSeconds),
            MaxResponseContentBufferSize = MostBytes,
        };
    }

    /// <returns>Null: the provider has no such key, so the token is not one of its.</returns>
    /// <exception cref="RefusedException">Nobody can say now: the provider cannot be reached.</exception>
    internal async Task<SecurityKey?> FindAsync(LoginMaker maker, string id, CancellationToken cancel)
    {
        var shelf = shelves[maker.Provider];
        if (shelf.Now is { } now && clock.GetUtcNow() < now.FreshUntil && now.ById.TryGetValue(id, out var quick)) return quick;

        await shelf.Gate.WaitAsync(cancel); // one asks, the others wait for the answer
        try
        {
            var before = shelf.Now;
            if (before == null || clock.GetUtcNow() >= before.FreshUntil || !before.ById.ContainsKey(id))
            {
                var pause = TimeSpan.FromSeconds(shelf.IsAway ? settings.KeysRetrySeconds : settings.KeysPauseSeconds);
                if (shelf.TriedAt is not { } tried || (clock.GetUtcNow() - tried).Duration() >= pause) await FetchAsync(maker, shelf);
            }
            if (shelf.Now is { } keys && clock.GetUtcNow() - keys.FetchedAt < TimeSpan.FromHours(settings.KeysMostHours))
            {
                if (keys.ById.TryGetValue(id, out var key)) return key;
                if (!shelf.IsAway) return null;
            }
            throw new RefusedException(StatusCode.Unavailable, LinkingErrorCodes.ProviderAway);
        }
        finally
        {
            shelf.Gate.Release();
        }
    }

    public void Dispose()
    {
        http.Dispose();
        foreach (var shelf in shelves.Values) shelf.Gate.Dispose();
    }

    /// <summary>Whoever asked may hang up, but the answer is for all who wait. So it ends only by its own time limit.</summary>
    private async Task FetchAsync(LoginMaker maker, Shelf shelf)
    {
        var address = settings.Of(maker.Provider).KeysAddress is { Length: > 0 } standIn ? standIn : maker.KeysAddress;
        try
        {
            using var answer = await http.GetAsync(address, CancellationToken.None);
            if (answer.StatusCode != HttpStatusCode.OK) throw new HttpRequestException($"status {(int)answer.StatusCode}");
            var keys = Read(await answer.Content.ReadAsStringAsync(CancellationToken.None));
            if (keys.Count == 0) throw new HttpRequestException("no key in it");
            var now = clock.GetUtcNow();
            var fresh = TimeSpan.FromMinutes(settings.KeysFreshMinutes);
            // Google says how long its keys are good (Cache-Control). Apple says nothing that helps.
            if (answer.Headers.CacheControl?.MaxAge is { } most && most - (answer.Headers.Age ?? TimeSpan.Zero) is var left && left < fresh) fresh = left;
            (shelf.Now, shelf.IsAway) = (new(keys, now, now + fresh), false);
        }
        catch (Exception e)
        {
            shelf.IsAway = true;
            log.LogWarning("The keys of {Provider} could not be read: {Reason}. Playing goes on, linking waits", maker.Provider, e is HttpRequestException ? e.Message : e.GetType().Name);
        }
        shelf.TriedAt = clock.GetUtcNow();
    }

    /// <summary>Only what signs with RS256, the one algorithm that both name in their openid-configuration.</summary>
    private static Dictionary<string, SecurityKey> Read(string text)
    {
        var keys = new Dictionary<string, SecurityKey>(StringComparer.Ordinal);
        foreach (var one in new JsonWebKeySet(text).Keys)
        {
            if (one.Kty != JsonWebAlgorithmsKeyTypes.RSA || one.Use is not (null or "" or "sig") || one.Alg is not (null or "" or SecurityAlgorithms.RsaSha256)) continue;
            if (string.IsNullOrEmpty(one.Kid) || string.IsNullOrEmpty(one.N) || string.IsNullOrEmpty(one.E)) continue;
            var key = new RsaSecurityKey(new RSAParameters { Modulus = Base64UrlEncoder.DecodeBytes(one.N), Exponent = Base64UrlEncoder.DecodeBytes(one.E) })
            {
                KeyId = one.Kid,
                CryptoProviderFactory = new() { CacheSignatureProviders = false }, // it goes when the key goes
            };
            if (key.KeySize >= FewestBits) keys[one.Kid] = key;
        }
        return keys;
    }

    private sealed class Shelf
    {
        private volatile Keys? now;

        public SemaphoreSlim Gate { get; } = new(1, 1);

        public Keys? Now { get => now; set => now = value; }

        // Only with the gate held.
        public DateTimeOffset? TriedAt { get; set; }

        /// <summary>The last try brought nothing.</summary>
        public bool IsAway { get; set; }
    }

    private sealed record Keys(IReadOnlyDictionary<string, SecurityKey> ById, DateTimeOffset FetchedAt, DateTimeOffset FreshUntil);
}
