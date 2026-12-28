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

    private readonly WebApplication app;
    private readonly RSA pair = RSA.Create(2048);
    private readonly ConcurrentDictionary<string, JsonObject> purchases = new();
    private readonly ConcurrentDictionary<string, JsonObject> orders = new();
    private readonly ConcurrentDictionary<string, bool> passes = new();
    private int last;

    private StandInGoogle(WebApplication app) => this.app = app;

    public string Address => app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();

    /// <summary>What was asked, without the login: "look", "consume", "order" or "refund", and of which token or order.</summary>
    public ConcurrentQueue<string> Calls { get; } = new();

    /// <summary>Runs before each answer, with "login" too. True: it has answered already.</summary>
    public Func<string, HttpContext, Task<bool>>? Before { get; set; }

    /// <summary>Runs after the work was done and instead of the answer: the word that gets lost.</summary>
    public Func<string, HttpContext, Task<bool>>? After { get; set; }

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
            _ => ("nothing that there is", path),
        };
        which = Uri.UnescapeDataString(which);
        Calls.Enqueue($"{what} {which}");
        if (Before is { } before && await before(what, http)) return;
        if (!passes.ContainsKey(http.Request.Headers.Authorization.ToString()))
        {
            await NoAsync(http, 401, "authError");
            return;
        }
        var (status, reason, answer) = words.Length > 5 || what is "order" or "refund" ? Work(what, Uri.UnescapeDataString(words[3]), which, words, query) : (404, "notFound", null);
        if (After is { } after && await after(what, http)) return;
        if (status != 200) await NoAsync(http, status, reason);
        else if (answer != null) await SayAsync(http, answer);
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
            || JsonNode.Parse(Base64Url.DecodeFromChars(parts[1])) is not { } says || (string?)says["iss"] != Account || (string?)says["scope"] != "https://www.googleapis.com/auth/androidpublisher")
        {
            http.Response.StatusCode = 400;
            await SayAsync(http, """{ "error": "invalid_grant", "error_description": "Invalid JWT Signature." }""");
            return;
        }
        var pass = $"ya29.{Guid.NewGuid():N}";
        passes[$"Bearer {pass}"] = true;
        await SayAsync(http, new JsonObject { ["access_token"] = pass, ["expires_in"] = 3599, ["token_type"] = "Bearer" }.ToJsonString());
    }
}
