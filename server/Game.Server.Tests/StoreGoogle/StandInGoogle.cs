using System.Buffers.Text;
using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Game.Server.Tests.StoreGoogle;

/// <summary>
/// Plays Google on 127.0.0.1: its login for servers, productsv2, consume, orders.get and orders.refund, as the pages named in
/// StoreGoogle/README.md describe them. Its refusals are not on those pages, so what it says there is a guess until T-123. The key of
/// the service account is made for each run and is in no file.
/// </summary>
internal sealed class StandInGoogle : IAsyncDisposable
{
    public const string Package = "com.example.game";
    private const string Account = "server@example.iam.gserviceaccount.com";

    private const string Purchases = "https://www.googleapis.com/auth/androidpublisher", Notices = "https://www.googleapis.com/auth/pubsub";

    private readonly WebApplication app;
    private readonly RSA pair = RSA.Create(2048);
    private readonly ConcurrentDictionary<string, JsonObject> purchases = new();
    private readonly ConcurrentDictionary<string, JsonObject> orders = new();
    private readonly ConcurrentDictionary<string, string> passes = new();
    private readonly List<JsonObject> voided = [];
    private readonly ConcurrentDictionary<string, string> waiting = new();
    private int last;

    private StandInGoogle(WebApplication app) => this.app = app;

    public string Address => app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();

    /// <summary>What was asked, without the login: "look", "consume", "order" or "refund", and of which token or order.</summary>
    public ConcurrentQueue<string> Calls { get; } = new();

    /// <summary>Runs before each answer, with "login" too. True: it has answered already.</summary>
    public Func<string, HttpContext, Task<bool>>? Before { get; set; }

    /// <summary>Runs after the work was done and instead of the answer: the word that gets lost.</summary>
    public Func<string, HttpContext, Task<bool>>? After { get; set; }

    public const string Subscription = "projects/example/subscriptions/game-server";

    /// <summary>So many voided purchases come at once, and so many notices.</summary>
    public int Page { get; set; } = 1000;

    /// <summary>What the voided purchases were asked for: from and to, in milliseconds, or "next".</summary>
    public ConcurrentQueue<string> VoidedAsked { get; } = new();

    /// <summary>Notices that we did not say we have.</summary>
    public int Waiting => waiting.Count;

    /// <summary>Something comes to the subscription, as Google writes it.</summary>
    public string Tell(JsonNode says, string? id = null)
    {
        id ??= Interlocked.Increment(ref last).ToString("D16", CultureInfo.InvariantCulture);
        waiting[id] = Convert.ToBase64String(Encoding.UTF8.GetBytes(says.ToJsonString()));
        return id;
    }

    public void TellRaw(string data) => waiting[Interlocked.Increment(ref last).ToString("D16", CultureInfo.InvariantCulture)] = data;

    public static JsonObject Bought(string token, int type, DateTimeOffset at) => Notice(at, "oneTimeProductNotification", new() { ["version"] = "1.0", ["notificationType"] = type, ["purchaseToken"] = token, ["sku"] = "crystals_13" });

    public static JsonObject Voided(string token, string order, int type, DateTimeOffset at) => Notice(at, "voidedPurchaseNotification", new() { ["purchaseToken"] = token, ["orderId"] = order, ["productType"] = 2, ["refundType"] = type });

    public static JsonObject Notice(DateTimeOffset at, string name, JsonObject what) =>
        new() { ["version"] = "1.0", ["packageName"] = Package, ["eventTimeMillis"] = at.ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture), [name] = what };

    /// <summary>All the money goes back, or that of some pieces. It stands in the list of voided purchases from then on.</summary>
    /// <param name="left">So many pieces are still paid for.</param>
    /// <param name="source">0 the user, 1 the developer, 2 Google.</param>
    public void Refund(string token, DateTimeOffset at, int left = 0, int source = 0, int reason = 1)
    {
        Now(token, purchase =>
        {
            var was = (int?)Details(purchase)["refundableQuantity"] ?? 1;
            Details(purchase)["refundableQuantity"] = left;
            if (left == 0) purchase["purchaseStateContext"]!["purchaseState"] = "CANCELLED";
            var one = new JsonObject
            {
                ["kind"] = "androidpublisher#voidedPurchase",
                ["purchaseToken"] = token,
                ["purchaseTimeMillis"] = "1503349566168",
                ["voidedTimeMillis"] = at.ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture),
                ["orderId"] = purchase["orderId"]?.DeepClone(),
                ["voidedSource"] = source,
                ["voidedReason"] = reason,
            };
            if (left > 0) one["voidedQuantity"] = was - left;
            voided.Add(one);
        });
    }

    /// <summary>Google took the refund back. Nothing says so but the purchase itself.</summary>
    public void Restore(string token) => Now(token, purchase =>
        (purchase["purchaseStateContext"]!["purchaseState"], Details(purchase)["refundableQuantity"]) = ("PURCHASED", Details(purchase)["quantity"]?.DeepClone()));

    public string PrivateKey => pair.ExportPkcs8PrivateKeyPem();

    public JsonObject KeyFile => new()
    {
        ["type"] = "service_account",
        ["project_id"] = "example",
        ["private_key_id"] = "key-1",
        ["private_key"] = PrivateKey,
        ["client_email"] = Account,
        ["token_uri"] = "https://oauth2.googleapis.com/token",
    };

    public (string Name, string Value)[] Settings =>
    [
        GoogleKnobsFeature.StandIn, GoogleKnobsFeature.RealStores,
        ("StoreGoogle:Package", Package), ("StoreGoogle:Key", KeyFile.ToJsonString()), ("StoreGoogle:Address", Address),
    ];

    /// <summary>Somebody buys in the window of Google.</summary>
    /// <returns>The token that the phone gets.</returns>
    public string Sell(string product, Guid? start, DateTimeOffset at, string state = "PURCHASED", int? quantity = 1, string package = Package, bool test = false, bool order = true)
    {
        var number = Interlocked.Increment(ref last);
        var token = $"token{number}.AO-J1O{Guid.NewGuid():N}_/+=%{number}"; // nothing on Google's pages says which letters a token has
        var details = new JsonObject { ["consumptionState"] = "CONSUMPTION_STATE_YET_TO_BE_CONSUMED" };
        if (quantity is { } count) (details["quantity"], details["refundableQuantity"]) = (count, count);
        var purchase = new JsonObject
        {
            ["kind"] = "androidpublisher#productPurchaseV2",
            ["productLineItem"] = new JsonArray(new JsonObject { ["productId"] = product, ["productOfferDetails"] = details }),
            ["purchaseStateContext"] = new JsonObject { ["purchaseState"] = state },
            ["acknowledgementState"] = "ACKNOWLEDGEMENT_STATE_PENDING",
            ["regionCode"] = "DE",
            ["somethingNew"] = new JsonObject { ["of"] = "next year" },
        };
        if (state == "PURCHASED") purchase["purchaseCompletionTime"] = Time(at);
        if (start is { } id) purchase["obfuscatedExternalAccountId"] = id.ToString();
        if (test) purchase["testPurchaseContext"] = new JsonObject { ["fopType"] = "TEST" };
        if (order)
        {
            var name = $"GPA.{number:D4}-{Random.Shared.Next(1000, 9999)}-1234-12345";
            purchase["orderId"] = name;
            orders[$"{package}/{name}"] = new() { ["orderId"] = name, ["purchaseToken"] = token, ["state"] = state == "PURCHASED" ? "PROCESSED" : "PENDING" };
        }
        purchases[$"{package}/{token}"] = purchase;
        return token;
    }

    /// <summary>The cash was paid, or a guardian said yes.</summary>
    public void Pays(string token, DateTimeOffset at) => Now(token, purchase =>
    {
        (purchase["purchaseStateContext"]!["purchaseState"], purchase["purchaseCompletionTime"]) = ("PURCHASED", Time(at));
        OrderOf(token)["state"] = "PROCESSED";
    });

    public void Now(string token, Action<JsonObject> change)
    {
        lock (purchases) change(purchases[$"{Package}/{token}"]);
    }

    public static JsonObject Line(JsonObject purchase) => purchase["productLineItem"]![0]!.AsObject();

    public static JsonObject Details(JsonObject purchase) => Line(purchase)["productOfferDetails"]!.AsObject();

    public JsonObject OrderOf(string token) => orders[$"{Package}/{purchases[$"{Package}/{token}"]["orderId"]}"];

    public (string State, bool Consumed) Of(string token)
    {
        lock (purchases)
        {
            var purchase = purchases[$"{Package}/{token}"];
            return ((string)purchase["purchaseStateContext"]!["purchaseState"]!, (string?)Details(purchase)["consumptionState"] == "CONSUMPTION_STATE_CONSUMED");
        }
    }

    public int Count(string call, string token) => Calls.Count(one => one == $"{call} {token}");

    /// <summary>In the form of Google's older interfaces, which its client reads.</summary>
    public static async Task<bool> NoAsync(HttpContext http, int status, string reason, string message = "no")
    {
        (http.Response.StatusCode, http.Response.ContentType) = (status, "application/json; charset=UTF-8");
        await http.Response.WriteAsync(new JsonObject
        {
            ["error"] = new JsonObject { ["code"] = status, ["message"] = message, ["errors"] = new JsonArray(new JsonObject { ["message"] = message, ["domain"] = "androidpublisher", ["reason"] = reason }) },
        }.ToJsonString());
        return true;
    }

    public static async Task<bool> SayAsync(HttpContext http, string text, string type = "application/json")
    {
        http.Response.ContentType = type;
        await http.Response.WriteAsync(text);
        return true;
    }

    public static async Task<StandInGoogle> StartAsync()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        // The settings file of the game server lies beside the tests and allows only HTTP/2.
        builder.WebHost.ConfigureKestrel(kestrel => kestrel.Listen(IPAddress.Loopback, 0, listen => listen.Protocols = HttpProtocols.Http1));
        var app = builder.Build();
        var made = new StandInGoogle(app);
        app.Run(made.AnswerAsync);
        await app.StartAsync();
        return made;
    }

    public async ValueTask DisposeAsync()
    {
        await app.StopAsync(new CancellationToken(canceled: true)); // what still hangs is cut off
        await app.DisposeAsync();
        pair.Dispose();
    }

    private static string Time(DateTimeOffset at) => at.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);

    private async Task AnswerAsync(HttpContext http)
    {
        // As it came over the wire, so that a token which was not escaped would be noticed.
        var target = http.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpRequestFeature>()!.RawTarget;
        var (path, query) = target.Split('?', 2) is [var front, var back] ? (front, back) : (target, "");
        if (path == "/token")
        {
            if (Before is { } first && await first("login", http)) return;
            await LoginAsync(http);
            return;
        }
        var words = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        var (what, which) = (http.Request.Method, words) switch
        {
            ("GET", ["androidpublisher", "v3", "applications", _, "purchases", "productsv2", "tokens", var token]) => ("look", token),
            ("POST", ["androidpublisher", "v3", "applications", _, "purchases", "products", _, "tokens", var token]) when token.EndsWith(":consume", StringComparison.Ordinal) => ("consume", token[..^":consume".Length]),
            ("GET", ["androidpublisher", "v3", "applications", _, "orders", var order]) => ("order", order),
            ("POST", ["androidpublisher", "v3", "applications", _, "orders", var order]) when order.EndsWith(":refund", StringComparison.Ordinal) => ("refund", order[..^":refund".Length]),
            ("GET", ["androidpublisher", "v3", "applications", _, "purchases", "voidedpurchases"]) => ("voided", ""),
            ("POST", ["v1", "projects", "example", "subscriptions", "game-server:pull"]) => ("pull", ""),
            ("POST", ["v1", "projects", "example", "subscriptions", "game-server:acknowledge"]) => ("ack", ""),
            _ => ("nothing that there is", path),
        };
        which = Uri.UnescapeDataString(which);
        Calls.Enqueue($"{what} {which}");
        if (Before is { } before && await before(what, http)) return;
        // Each pass opens what it was asked for and nothing else.
        if (!passes.TryGetValue(http.Request.Headers.Authorization.ToString(), out var right) || right != (what is "pull" or "ack" ? Notices : Purchases))
        {
            await NoAsync(http, 401, "authError");
            return;
        }
        if (what is "voided" or "pull" or "ack")
        {
            var said = what == "voided" ? VoidedPage(http.Request.Query) : await NoticesAsync(what, http);
            if (After is { } lost && await lost(what, http)) return;
            if (said == null) await NoAsync(http, 400, "invalid");
            else await SayAsync(http, said.ToJsonString());
            return;
        }
        var (status, reason, answer) = words.Length > 5 || what is "order" or "refund" ? Work(what, Uri.UnescapeDataString(words[3]), which, words, query) : (404, "notFound", null);
        if (After is { } after && await after(what, http)) return;
        if (status != 200) await NoAsync(http, status, reason);
        else if (answer != null) await SayAsync(http, answer);
    }

    /// <returns>Null: a question that Google refuses.</returns>
    private JsonObject? VoidedPage(IQueryCollection query)
    {
        lock (purchases)
        {
            var token = (string?)query["token"];
            VoidedAsked.Enqueue(token == null ? $"{query["startTime"]} {query["endTime"]}" : "next");
            // The page names them "token" and "pageSelection.token". Google's own client sends the first.
            var (from, to, skip) = token?.Split('-') is [var a, var b, var c] ? (long.Parse(a), long.Parse(b), int.Parse(c)) : (long.Parse(query["startTime"]!), long.Parse(query["endTime"]!), 0);
            if (token == null && (from < Clock().AddDays(-30).ToUnixTimeMilliseconds() || to > Clock().ToUnixTimeMilliseconds() || from >= to)) return null;
            var all = voided.Where(one => long.Parse((string)one["voidedTimeMillis"]!) is var at && at >= from && at < to
                && (one["voidedQuantity"] == null || query["includeQuantityBasedPartialRefund"] == "true")).ToArray();
            var answer = new JsonObject();
            if (all.Length > skip) answer["voidedPurchases"] = new JsonArray([.. all.Skip(skip).Take(Page).Select(one => one.DeepClone())]);
            if (all.Length > skip + Page) answer["tokenPagination"] = new JsonObject { ["nextPageToken"] = $"{from}-{to}-{skip + Page}" };
            return answer;
        }
    }

    /// <summary>For what depends on the day.</summary>
    public Func<DateTimeOffset> Clock { get; set; } = () => DateTimeOffset.UtcNow;

    private async Task<JsonObject?> NoticesAsync(string what, HttpContext http)
    {
        // Google's client packs what it sends.
        await using var body = http.Request.Headers.ContentEncoding == "gzip" ? new System.IO.Compression.GZipStream(http.Request.Body, System.IO.Compression.CompressionMode.Decompress) : http.Request.Body;
        using var reader = new StreamReader(body);
        var asked = JsonNode.Parse(await reader.ReadToEndAsync())!;
        if (what == "ack")
        {
            if (asked["ackIds"]?.AsArray() is not { Count: > 0 } ids) return null;
            foreach (var id in ids) waiting.TryRemove(((string)id!)["ack-".Length..], out _);
            return [];
        }
        if ((int?)asked["maxMessages"] is not > 0) return null;
        var some = waiting.OrderBy(one => one.Key, StringComparer.Ordinal).Take(Page).Select(one => (JsonNode)new JsonObject
        {
            ["ackId"] = $"ack-{one.Key}",
            ["message"] = new JsonObject { ["data"] = one.Value, ["messageId"] = one.Key, ["publishTime"] = "2026-12-28T10:00:00.123Z" },
        }).ToArray();
        return some.Length == 0 ? [] : new() { ["receivedMessages"] = new JsonArray(some) }; // "can be entirely empty"
    }

    private (int Status, string Reason, string? Answer) Work(string what, string package, string which, string[] words, string query)
    {
        lock (purchases)
        {
            var key = $"{package}/{which}";
            if (what is "look" or "consume")
            {
                if (!purchases.TryGetValue(key, out var purchase)) return (404, "purchaseTokenNotFound", null);
                if (what == "look") return (200, "", purchase.ToJsonString());
                if ((string)Line(purchase)["productId"]! != Uri.UnescapeDataString(words[6])) return (400, "invalid", null);
                if (Of(which) is not ("PURCHASED", false)) return (400, "invalidPurchaseState", null);
                Details(purchase)["consumptionState"] = "CONSUMPTION_STATE_CONSUMED";
                purchase["acknowledgementState"] = "ACKNOWLEDGEMENT_STATE_ACKNOWLEDGED";
                return (200, "", null);
            }
            if (!orders.TryGetValue(key, out var order)) return (404, "orderNotFound", null);
            if (what == "order") return (200, "", order.ToJsonString());
            if ((string)order["state"]! is not ("PROCESSED" or "PARTIALLY_REFUNDED")) return (400, "orderNotRefundable", null);
            order["state"] = "REFUNDED";
            if (query.Contains("revoke=true", StringComparison.OrdinalIgnoreCase)) purchases[$"{package}/{order["purchaseToken"]}"]["purchaseStateContext"]!["purchaseState"] = "CANCELLED";
            return (200, "", null);
        }
    }

    /// <summary>As in "Using OAuth 2.0 for Server to Server Applications": a word signed with the key of the service account gets a pass for a while.</summary>
    private async Task LoginAsync(HttpContext http)
    {
        var form = await http.Request.ReadFormAsync();
        var parts = form["assertion"].ToString().Split('.');
        if (parts.Length != 3 || !pair.VerifyData(Encoding.ASCII.GetBytes($"{parts[0]}.{parts[1]}"), Base64Url.DecodeFromChars(parts[2]), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)
            || JsonNode.Parse(Base64Url.DecodeFromChars(parts[1])) is not { } says || (string?)says["iss"] != Account || (string?)says["scope"] is not (Purchases or Notices))
        {
            http.Response.StatusCode = 400;
            await SayAsync(http, """{ "error": "invalid_grant", "error_description": "Invalid JWT Signature." }""");
            return;
        }
        var pass = $"ya29.{Guid.NewGuid():N}";
        passes[$"Bearer {pass}"] = (string)says["scope"]!;
        await SayAsync(http, new JsonObject { ["access_token"] = pass, ["expires_in"] = 3599, ["token_type"] = "Bearer" }.ToJsonString());
    }
}
