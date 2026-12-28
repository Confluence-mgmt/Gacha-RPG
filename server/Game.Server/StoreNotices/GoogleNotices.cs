using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Game.Contracts;
using Game.Server.StoreGoogle;
using Google.Apis.Pubsub.v1;
using Google.Apis.Pubsub.v1.Data;
using Microsoft.Extensions.Options;

namespace Game.Server.StoreNotices;

/// <summary>
/// Fetches Google's notices (Real-time developer notifications) from Cloud Pub/Sub, with Google's own client. So no second door is open to the
/// internet. Whatever is not understood is kept all the same: "Don't strictly parse" them, says Google.
/// </summary>
internal sealed class GoogleNotices(IOptions<NoticeSettings> options, IOptions<GoogleSettings> google, TimeProvider clock, ILogger<GoogleNotices> log) : IDisposable
{
    private const int Bite = 100, LongestToken = 1000;

    /// <summary>A pull waits for a while on Google's side until there is something.</summary>
    private static readonly TimeSpan MostToWait = TimeSpan.FromMinutes(2);

    /// <summary>The one right for notices, and not the one for purchases. Made when it is needed: most servers have no Google.</summary>
    private readonly Lazy<PubsubService> service = new(() => new(GoogleWay.To(google.Value, MostToWait, PubsubService.Scope.Pubsub)));

    public bool IsOn => options.Value.GoogleSubscription.Length > 0;

    public void Dispose()
    {
        if (service.IsValueCreated) service.Value.Dispose();
    }

    /// <returns>Each notice, and the word with which Google is told that we have them.</returns>
    public async Task<(List<StoreNotice> Notices, List<string> Heard)> FetchAsync(CancellationToken cancel)
    {
        var said = await GoogleStore.AskAsync("pull", service.Value.Projects.Subscriptions.Pull(new() { MaxMessages = Bite }, options.Value.GoogleSubscription), cancel);
        var messages = (said.ReceivedMessages ?? []).Where(one => !string.IsNullOrEmpty(one.AckId)).ToList();
        return ([.. messages.Where(one => one.Message != null).Select(one => Read(one.Message))], [.. messages.Select(one => one.AckId)]);
    }

    /// <summary>Only after they are kept: what Google is not told of comes again.</summary>
    public async Task HeardAsync(List<string> words, CancellationToken cancel) =>
        await GoogleStore.AskAsync("acknowledge", service.Value.Projects.Subscriptions.Acknowledge(new() { AckIds = words }, options.Value.GoogleSubscription), cancel);

    private StoreNotice Read(PubsubMessage message)
    {
        var id = message.MessageId is { Length: > 0 and <= 200 } own && own.All(char.IsAsciiLetterOrDigit) ? own
            : $"sha256:{Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(message.MessageId + " " + message.Data)))}"; // no page says how it looks
        var strange = new StoreNotice(PurchaseStore.Google, id, "strange", clock.GetUtcNow());
        try
        {
            using var read = JsonDocument.Parse(Encoding.UTF8.GetString(Convert.FromBase64String(message.Data ?? "")));
            var says = read.RootElement;
            if (says.ValueKind != JsonValueKind.Object) throw new JsonException();
            if (Text(says, "packageName") is { } app && app != google.Value.Package)
            {
                log.LogCritical("A notice of Google is for another app. Two apps must not share a subscription: what one fetches the other never hears of");
                return strange with { Kind = "other_app" };
            }
            var at = Number(says, "eventTimeMillis") is { } then and > 0 && then < clock.GetUtcNow().ToUnixTimeMilliseconds() ? DateTimeOffset.FromUnixTimeMilliseconds(then) : clock.GetUtcNow();
            return Read(says, strange with { SaidAt = at });
        }
        catch (Exception e) when (e is JsonException or FormatException or InvalidOperationException)
        {
            log.LogCritical("A notice of Google cannot be read. The job asks Google for what was voided, so no refund is lost by it");
            return strange;
        }
    }

    private static StoreNotice Read(JsonElement says, StoreNotice notice)
    {
        if (Part(says, "oneTimeProductNotification") is { } bought) return Of(bought, $"one_time_{Number(bought, "notificationType") ?? 0}", "");
        if (Part(says, "voidedPurchaseNotification") is { } voided) return Of(voided, $"voided_{Number(voided, "refundType") ?? 0}", Order(voided));
        if (Part(says, "pendingRefundReviewNotification") is { } review)
            // Its token would only be needed for an answer, and we give none.
            return notice with { Kind = "refund_review", Detail = Order(review), Start = Guid.TryParse(Text(review, "obfuscatedAccountId"), out var start) ? start : null, IsQuestion = true };
        // A test, a subscription, or something new. It has a name, and maybe a purchase.
        foreach (var part in says.EnumerateObject())
            if (part.Value.ValueKind == JsonValueKind.Object) return Of(part.Value, StoreNotice.Plain(part.Name), Order(part.Value));
        return notice;

        StoreNotice Of(JsonElement part, string kind, string detail) => notice with
        {
            Kind = kind,
            Detail = detail,
            Key = Text(part, "purchaseToken") is { Length: <= LongestToken } token && token.All(letter => letter is >= '!' and <= '~') ? token : null,
        };
    }

    private static string Order(JsonElement part) => Text(part, "orderId") is { } order ? StoreNotice.Plain(order) : "";

    private static JsonElement? Part(JsonElement says, string name) => says.TryGetProperty(name, out var part) && part.ValueKind == JsonValueKind.Object ? part : null;

    private static string? Text(JsonElement says, string name) =>
        says.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String && value.GetString() is { Length: > 0 } text ? text : null;

    /// <summary>Google's page says "long" and shows a text.</summary>
    private static long? Number(JsonElement says, string name) => !says.TryGetProperty(name, out var value) ? null
        : value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var number) ? number
        : value.ValueKind == JsonValueKind.String && long.TryParse(value.GetString(), out number) ? number : null;
}

/// <summary>Asks for new ones all the time. Google gives each message to one of our servers, and once more if that one dies before it was kept.</summary>
internal sealed class GoogleNoticeJob(
    GoogleNotices google, NoticeJob notices, IOptions<GoogleSettings> settings, IOptions<Purchases.PurchasesSettings> pace, TimeProvider clock, ILogger<GoogleNoticeJob> log) : BackgroundService
{
    private const int MostPulls = 1000;

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        if (!google.IsOn)
        {
            if (!settings.Value.IsOff) log.LogWarning("Nobody fetches the notices of Google (StoreNotices:GoogleSubscription). A purchase that was paid in cash comes only when the app is opened");
            return;
        }
        using var often = new PeriodicTimer(TimeSpan.FromSeconds(pace.Value.LookEverySeconds), clock);
        try
        {
            while (await often.WaitForNextTickAsync(stop))
            {
                try
                {
                    await RunOnceAsync(stop);
                }
                catch (Exception e) when (!stop.IsCancellationRequested)
                {
                    log.LogError(e, "The notices of Google were not fetched. Google keeps them, and it goes on at the next look");
                }
            }
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
            // The server is stopping.
        }
    }

    /// <summary>Until there are none.</summary>
    /// <returns>How many came.</returns>
    public async Task<int> RunOnceAsync(CancellationToken cancel)
    {
        var count = 0;
        // Not for ever, should Google bring the same ones again and again. The next look goes on.
        for (var pulls = 0; pulls < MostPulls && await google.FetchAsync(cancel) is { Heard.Count: > 0 } some; pulls++)
        {
            await notices.KeepAsync(some.Notices, cancel);
            await google.HeardAsync(some.Heard, cancel);
            count += some.Heard.Count;
        }
        return count;
    }
}
