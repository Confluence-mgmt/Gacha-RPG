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
/// The App Store Server API: five questions of it. Whatever is not the good answer is an error and means "later". No error holds the key, the
/// token, the number of a purchase or what Apple wrote, because errors go into the log.
/// </summary>
internal sealed class AppleApi : IDisposable
{
    private const int MostBytes = 256 * 1024;

    /// <summary>Of a page with 20 signed texts, each with all its certificates.</summary>
    private const int MostBytesOfAPage = 4 * 1024 * 1024;

    /// <summary>Of a token. Apple takes up to 60 minutes; each question gets a new one.</summary>
    private static readonly TimeSpan TokenHolds = TimeSpan.FromMinutes(5);

    /// <summary>Our clock may be ahead of Apple's by so much.</summary>
    private static readonly TimeSpan ClocksApart = TimeSpan.FromMinutes(1);

    /// <summary>After "too many questions": when Apple does not say how long, and at most, whatever it says.</summary>
    private static readonly TimeSpan Pause = TimeSpan.FromMinutes(1), LongestPause = TimeSpan.FromMinutes(10);

    private readonly AppleSettings settings;
    private readonly TimeProvider clock;
    private readonly HttpClient http, pages;

    /// <summary>Apple counts each question and each of its two sides apart.</summary>
    private readonly ConcurrentDictionary<(bool Sandbox, Question What), DateTimeOffset> quietUntil = new();

    public AppleApi(IOptions<AppleSettings> options, TimeProvider clock)
    {
        (settings, this.clock) = (options.Value, clock);
        // No redirect: our token goes to the address that was written down and to nobody else.
        var handler = new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false, PooledConnectionLifetime = TimeSpan.FromMinutes(15) };
        http = new(handler) { MaxResponseContentBufferSize = MostBytes };
        pages = new(handler) { MaxResponseContentBufferSize = MostBytesOfAPage };
    }

    /// <summary>Get Transaction Info.</summary>
    /// <returns>The signed text. It still has to be checked.</returns>
    public async Task<string> GetAsync(StoreKey purchase, CancellationToken cancel)
    {
        using var answer = await SendAsync(purchase.Sandbox, Question.Get, PathOf(purchase), null, cancel);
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
    public async Task FinishAsync(StoreKey purchase, CancellationToken cancel) => (await SendAsync(purchase.Sandbox, Question.Finish, $"{PathOf(purchase)}/finish", null, cancel)).Dispose();

    /// <summary>Get Notification History: all notices that Apple made in this time, whether they reached us or not.</summary>
    /// <param name="page">Null: the first one.</param>
    /// <returns>The signed texts, as in a notice, and the next page. They still have to be checked.</returns>
    public Task<(List<string> Texts, string? Next)> NoticesAsync(bool sandbox, DateTimeOffset from, DateTimeOffset to, string? page, CancellationToken cancel) =>
        PageAsync(sandbox, Question.Notices, $"/inApps/v1/notifications/history{(page == null ? "" : $"?paginationToken={Uri.EscapeDataString(page)}")}",
            new { startDate = from.ToUnixTimeMilliseconds(), endDate = to.ToUnixTimeMilliseconds() }, "notificationHistory", one => one.ValueKind == JsonValueKind.Object && one.TryGetProperty("signedPayload", out var text) ? text : default, "paginationToken", cancel);

    /// <summary>Get Refund History: everything that the customer of this purchase was refunded in our app.</summary>
    public Task<(List<string> Texts, string? Next)> RefundsAsync(StoreKey purchase, string? page, CancellationToken cancel) =>
        PageAsync(purchase.Sandbox, Question.Refunds, $"/inApps/v2/refund/lookup/{Uri.EscapeDataString(purchase.Key)}{(page == null ? "" : $"?revision={Uri.EscapeDataString(page)}")}",
            null, "signedTransactions", one => one, "revision", cancel);

    /// <summary>Look Up Order ID: the purchases in our app that stand on one receipt. Apple has it for real ones only, not in the sandbox.</summary>
    /// <returns>The signed texts. Empty: Apple says that it is no order with something of our app. They still have to be checked.</returns>
    public async Task<List<string>> OrderAsync(string order, CancellationToken cancel)
    {
        using var answer = await SendAsync(sandbox: false, Question.Order, $"/inApps/v1/lookup/{Uri.EscapeDataString(order)}", null, cancel);
        try
        {
            using var read = JsonDocument.Parse(await answer.Content.ReadAsByteArrayAsync(cancel));
            switch (read.RootElement.GetProperty("status").GetInt32())
            {
                case 1: return [];
                case 0 when read.RootElement.GetProperty("signedTransactions").EnumerateArray().Select(one => one.GetString() ?? "").ToList() is { Count: > 0 } texts: return texts;
            }
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
        {
            // Said below, without what was in it.
        }
        throw new StrangeAnswerException("no list of the purchases of an order");
    }

    public void Dispose()
    {
        http.Dispose();
        pages.Dispose();
    }

    private static string PathOf(StoreKey purchase) => $"/inApps/v1/transactions/{Uri.EscapeDataString(purchase.Key)}";

    private async Task<(List<string>, string?)> PageAsync(
        bool sandbox, Question what, string path, object? body, string list, Func<JsonElement, JsonElement> textOf, string next, CancellationToken cancel)
    {
        using var answer = await SendAsync(sandbox, what, path, body, cancel);
        try
        {
            using var read = JsonDocument.Parse(await answer.Content.ReadAsByteArrayAsync(cancel));
            var root = read.RootElement;
            var texts = root.TryGetProperty(list, out var all) ? all.EnumerateArray().Select(one => textOf(one) is { ValueKind: JsonValueKind.String } text ? text.GetString()! : "").ToList() : [];
            var more = root.TryGetProperty("hasMore", out var has) && has.GetBoolean();
            // Without it the same page would come for ever.
            if (more && root.GetProperty(next).GetString() is not { Length: > 0 }) throw new StrangeAnswerException("there is more, but not where");
            return (texts, more ? root.GetProperty(next).GetString() : null);
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or KeyNotFoundException)
        {
            throw new StrangeAnswerException("no page of signed texts");
        }
    }

    /// <returns>Only an answer of success.</returns>
    private async Task<HttpResponseMessage> SendAsync(bool sandbox, Question what, string path, object? body, CancellationToken cancel)
    {
        var line = (sandbox, what);
        if (quietUntil.TryGetValue(line, out var until) && clock.GetUtcNow() < until && until - clock.GetUtcNow() <= LongestPause) throw new StrangeAnswerException("too many questions, it is left alone for a while");

        using var question = new HttpRequestMessage(what is Question.Finish or Question.Notices ? HttpMethod.Post : HttpMethod.Get, new Uri(settings.AddressOf(sandbox), path));
        if (body != null) question.Content = new ByteArrayContent(JsonSerializer.SerializeToUtf8Bytes(body)) { Headers = { ContentType = new("application/json") } };
        question.Headers.Authorization = new("Bearer", Token());
        var answer = await (what is Question.Notices or Question.Refunds or Question.Order ? pages : http).SendAsync(question, cancel);
        if (answer.IsSuccessStatusCode) return answer;
        using (answer)
        {
            if (answer.StatusCode == HttpStatusCode.TooManyRequests) quietUntil[line] = clock.GetUtcNow() + PauseOf(answer.Headers);
            throw new StrangeAnswerException($"status {(int)answer.StatusCode}, error {await ErrorOfAsync(answer, cancel)}", answer.StatusCode == HttpStatusCode.NotFound);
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

    private enum Question { Get, Finish, Notices, Refunds, Order }

    private static string Part<T>(T content) => Base64Url.EncodeToString(JsonSerializer.SerializeToUtf8Bytes(content));
}
