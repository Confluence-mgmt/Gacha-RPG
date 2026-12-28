using System.Buffers.Text;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Game.Server.Purchases;
using Microsoft.Extensions.Options;

namespace Game.Server.StoreApple;

/// <summary>
/// The App Store Server API: two questions of it. Whatever is not the good answer is an error and means "later". No error holds the key, the
/// token, the number of a purchase or what Apple wrote, because errors go into the log.
/// </summary>
internal sealed class AppleApi : IDisposable
{
    private const int MostBytes = 256 * 1024;

    /// <summary>Of a token. Apple takes up to 60 minutes; each question gets a new one.</summary>
    private static readonly TimeSpan TokenHolds = TimeSpan.FromMinutes(5);

    /// <summary>Our clock may be ahead of Apple's by so much.</summary>
    private static readonly TimeSpan ClocksApart = TimeSpan.FromMinutes(1);

    /// <summary>After "too many questions": when Apple does not say how long, and at most, whatever it says.</summary>
    private static readonly TimeSpan Pause = TimeSpan.FromMinutes(1), LongestPause = TimeSpan.FromMinutes(10);

    private readonly AppleSettings settings;
    private readonly TimeProvider clock;
    private readonly HttpClient http;

    /// <summary>Apple counts each question and each of its two sides apart.</summary>
    private readonly ConcurrentDictionary<(bool Sandbox, bool Finish), DateTimeOffset> quietUntil = new();

    public AppleApi(IOptions<AppleSettings> options, TimeProvider clock)
    {
        (settings, this.clock) = (options.Value, clock);
        // No redirect: our token goes to the address that was written down and to nobody else.
        http = new(new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false, PooledConnectionLifetime = TimeSpan.FromMinutes(15) }) { MaxResponseContentBufferSize = MostBytes };
    }

    /// <summary>Get Transaction Info.</summary>
    /// <returns>The signed text. It still has to be checked.</returns>
    public async Task<string> GetAsync(StoreKey purchase, CancellationToken cancel)
    {
        using var answer = await SendAsync(purchase, finish: false, cancel);
        if (answer.StatusCode != HttpStatusCode.OK) throw new StrangeAnswerException($"status {(int)answer.StatusCode}");
        try
        {
            using var body = JsonDocument.Parse(await answer.Content.ReadAsByteArrayAsync(cancel));
            if (body.RootElement.GetProperty("signedTransactionInfo").GetString() is { Length: > 0 } text) return text;
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or KeyNotFoundException)
        {
            // Said below, without what was in it.
        }
        throw new StrangeAnswerException("no signed transaction in it");
    }

    /// <summary>Finish Transaction.</summary>
    public async Task FinishAsync(StoreKey purchase, CancellationToken cancel) => (await SendAsync(purchase, finish: true, cancel)).Dispose();

    public void Dispose() => http.Dispose();

    /// <returns>Only an answer of success.</returns>
    private async Task<HttpResponseMessage> SendAsync(StoreKey purchase, bool finish, CancellationToken cancel)
    {
        var line = (purchase.Sandbox, finish);
        if (quietUntil.TryGetValue(line, out var until) && clock.GetUtcNow() < until && until - clock.GetUtcNow() <= LongestPause) throw new StrangeAnswerException("too many questions, it is left alone for a while");

        var path = $"/inApps/v1/transactions/{Uri.EscapeDataString(purchase.Key)}{(finish ? "/finish" : "")}";
        using var question = new HttpRequestMessage(finish ? HttpMethod.Post : HttpMethod.Get, new Uri(settings.AddressOf(purchase.Sandbox), path));
        question.Headers.Authorization = new("Bearer", Token());
        var answer = await http.SendAsync(question, cancel);
        if (answer.IsSuccessStatusCode) return answer;
        using (answer)
        {
            if (answer.StatusCode == HttpStatusCode.TooManyRequests) quietUntil[line] = clock.GetUtcNow() + PauseOf(answer.Headers);
            throw new StrangeAnswerException($"status {(int)answer.StatusCode}, error {await ErrorOfAsync(answer, cancel)}");
        }
    }

    /// <summary>Apple writes the moment into Retry-After, in milliseconds since 1970, and not the seconds that HTTP knows.</summary>
    private TimeSpan PauseOf(HttpResponseHeaders headers)
    {
        if (!headers.TryGetValues("Retry-After", out var values) || !long.TryParse(values.First(), out var moment)) return Pause;
        var now = clock.GetUtcNow().ToUnixTimeMilliseconds();
        return moment <= now ? Pause : TimeSpan.FromMilliseconds(Math.Min(moment - now, (long)LongestPause.TotalMilliseconds));
    }

    /// <summary>Only the number: the words could hold anything.</summary>
    private static async Task<string> ErrorOfAsync(HttpResponseMessage answer, CancellationToken cancel)
    {
        try
        {
            using var body = JsonDocument.Parse(await answer.Content.ReadAsByteArrayAsync(cancel));
            return body.RootElement.GetProperty("errorCode").GetInt64().ToString();
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
        {
            return "unknown";
        }
    }

    /// <summary>"Generating JSON Web Tokens for API requests": ES256, and these five words.</summary>
    private string Token()
    {
        var now = clock.GetUtcNow() - ClocksApart;
        var text = $"{Part(new { alg = "ES256", kid = settings.KeyId, typ = "JWT" })}.{Part(new
        {
            iss = settings.IssuerId,
            iat = now.ToUnixTimeSeconds(),
            exp = (now + ClocksApart + TokenHolds).ToUnixTimeSeconds(),
            aud = AppleItself.Audience,
            bid = settings.BundleId,
        })}";
        using var key = ECDsa.Create(); // one for each, because one alone is not made for many at once
        key.ImportFromPem(settings.PrivateKey);
        return $"{text}.{Base64Url.EncodeToString(key.SignData(Encoding.ASCII.GetBytes(text), HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation))}";
    }

    private static string Part<T>(T content) => Base64Url.EncodeToString(JsonSerializer.SerializeToUtf8Bytes(content));
}
