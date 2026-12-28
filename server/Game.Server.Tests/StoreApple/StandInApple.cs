using System.Buffers.Text;
using System.Collections.Concurrent;
using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Game.Server.Hosting;
using Game.Server.StoreApple;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Game.Server.Tests.StoreApple;

/// <summary>Only a server of the tests has this. A real one takes a stand-in only as Development.</summary>
internal sealed class AppleKnobsFeature : IFeature
{
    public static readonly (string Name, string Value) Allowed = ("Test:AppleStandIns", "yes");

    public void AddServices(IServiceCollection services) =>
        services.AddSingleton(s => new AppleStandIns(s.GetRequiredService<IConfiguration>()[Allowed.Name] is not null));
}

/// <summary>A root, a middle one and a signer like Apple's, made for this run and in no file. Every part can be bent.</summary>
internal sealed class StandInChain : IDisposable
{
    private readonly bool ownsRoot;

    public const string SignerMark = "1.2.840.113635.100.6.11.1", MiddleMark = "1.2.840.113635.100.6.2.1";

    public X509Certificate2 Root { get; }

    public X509Certificate2 Middle { get; }

    public X509Certificate2 Signer { get; }

    public ECDsa Key { get; }

    public StandInChain(DateTimeOffset now, string? signerMark = SignerMark, string? middleMark = MiddleMark, bool middleIsAuthority = true,
        ECCurve? curve = null, DateTimeOffset? signerEnds = null, DateTimeOffset? signerStarts = null, DateTimeOffset? middleEnds = null, StandInChain? under = null, string? moreAt = null)
    {
        using var rootKey = ECDsa.Create(ECCurve.NamedCurves.nistP384);
        ownsRoot = under == null;
        Root = under?.Root ?? Request("Stand-in Root", rootKey, null, true).CreateSelfSigned(now.AddYears(-12), now.AddYears(12));
        using var middleKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using var middle = Request("Stand-in Relations", middleKey, middleMark, middleIsAuthority).Create(Root, now.AddYears(-10), middleEnds ?? now.AddYears(10), Number());
        Middle = middle.CopyWithPrivateKey(middleKey);
        Key = ECDsa.Create(curve ?? ECCurve.NamedCurves.nistP256);
        var signer = Request("Stand-in Signer", Key, signerMark, false);
        if (moreAt != null) signer.CertificateExtensions.Add(new X509AuthorityInformationAccessExtension(null, [moreAt]));
        Signer = signer.Create(Middle.SubjectName, X509SignatureGenerator.CreateForECDsa(middleKey), signerStarts ?? now.AddYears(-1), signerEnds ?? now.AddYears(1), Number());
    }

    public string[] Texts => [.. new[] { Signer, Middle, Root }.Select(one => Convert.ToBase64String(one.RawData))];

    public string Sign(JsonObject says, Action<JsonObject>? bend = null, Func<byte[], byte[]>? sign = null)
    {
        var head = new JsonObject { ["alg"] = "ES256", ["x5c"] = new JsonArray([.. Texts.Select(one => (JsonNode)one)]) };
        bend?.Invoke(head);
        return SignText(head.ToJsonString(), says.ToJsonString(), sign);
    }

    public string SignText(string head, string says, Func<byte[], byte[]>? sign = null)
    {
        var text = $"{Base64Url.EncodeToString(Encoding.UTF8.GetBytes(head))}.{Base64Url.EncodeToString(Encoding.UTF8.GetBytes(says))}";
        var bytes = Encoding.ASCII.GetBytes(text);
        return $"{text}.{Base64Url.EncodeToString(sign?.Invoke(bytes) ?? Key.SignData(bytes, HashAlgorithmName.SHA256))}";
    }

    public void Dispose()
    {
        if (ownsRoot) Root.Dispose();
        Middle.Dispose();
        Signer.Dispose();
        Key.Dispose();
    }

    private static byte[] Number() => [1, .. RandomNumberGenerator.GetBytes(8)];

    private static CertificateRequest Request(string name, ECDsa key, string? mark, bool isAuthority)
    {
        var request = new CertificateRequest($"CN={name}", key, HashAlgorithmName.SHA256);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(isAuthority, false, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(isAuthority ? X509KeyUsageFlags.KeyCertSign | X509KeyUsageFlags.CrlSign : X509KeyUsageFlags.DigitalSignature, true));
        if (mark != null) request.CertificateExtensions.Add(new X509Extension(mark, [5, 0], false)); // ASN.1 NULL, as in Apple's
        return request;
    }
}

/// <summary>
/// Plays the App Store Server API, on 127.0.0.1 only: one port for the real shop and one for the sandbox, with the answers and errors of
/// Apple's pages (README.md of StoreApple). What it cannot prove is that the pages are right: that is T-122.
/// </summary>
internal sealed class StandInApple : IAsyncDisposable
{
    public const string App = "com.example.game", KeyId = "2X9R4HXF34", Issuer = "57246542-96fe-1a63-e053-0824d011072a";

    private readonly WebApplication app;
    private readonly Uri[] addresses;
    private readonly ConcurrentDictionary<(bool Sandbox, string Id), JsonObject> sold = new();
    private readonly List<(bool Sandbox, long At, string Text)> told = [];
    private int last;

    private StandInApple(WebApplication app, DateTimeOffset now)
    {
        (this.app, Now, Chain) = (app, now, new(now));
        addresses = [.. app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Select(one => new Uri(one))];
        PrivateKey = Account.ExportPkcs8PrivateKeyPem();
    }

    public DateTimeOffset Now { get; set; }

    public StandInChain Chain { get; }

    /// <summary>The In-App Purchase key of our account.</summary>
    public ECDsa Account { get; } = ECDsa.Create(ECCurve.NamedCurves.nistP256);

    public string PrivateKey { get; }

    /// <summary>"get" or "finish", "real" or "sandbox", and which, in the order in which they came.</summary>
    public ConcurrentQueue<string> Calls { get; } = new();

    public ConcurrentQueue<string> Tokens { get; } = new();

    /// <summary>Whoever came for something that Apple does not have.</summary>
    public ConcurrentQueue<string> Lost { get; } = new();

    /// <summary>What was wrong with a call. Apple only says 401.</summary>
    public ConcurrentQueue<string> Wrong { get; } = new();

    /// <summary>Answers instead, if it says true.</summary>
    public Func<HttpContext, Task<bool>>? Trouble { get; set; }

    /// <summary>What Apple signs instead of what it knows.</summary>
    public Func<JsonObject, string>? Answer { get; set; }

    public string Address(bool sandbox) => addresses[sandbox ? 1 : 0].ToString();

    public static async Task<StandInApple> StartAsync(DateTimeOffset now)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(kestrel =>
        {
            for (var side = 0; side < 2; side++) kestrel.Listen(IPAddress.Loopback, 0, listen => listen.Protocols = HttpProtocols.Http1);
        });
        var app = builder.Build();
        StandInApple? made = null;
        app.MapGet("/inApps/v1/transactions/{id}", (HttpContext http, string id) => made!.HearAsync(http, id, false));
        app.MapPost("/inApps/v1/transactions/{id}/finish", (HttpContext http, string id) => made!.HearAsync(http, id, true));
        app.MapPost("/inApps/v1/notifications/history", (HttpContext http) => made!.HistoryAsync(http));
        app.MapGet("/inApps/v2/refund/lookup/{id}", (HttpContext http, string id) => made!.RefundsAsync(http, id));
        app.MapGet("/inApps/v1/lookup/{order}", (HttpContext http, string order) => made!.OrderAsync(http, order));
        app.MapFallback("{*path}", (HttpContext http) => // without the pattern it would pass over whatever looks like a file
        {
            made!.Lost.Enqueue(http.Request.Path);
            http.Response.StatusCode = 404;
        });
        await app.StartAsync();
        return made = new(app, now);
    }

    public AppleSettings Settings => new()
    {
        BundleId = App,
        IssuerId = Issuer,
        KeyId = KeyId,
        PrivateKey = PrivateKey,
        Address = Address(false),
        SandboxAddress = Address(true),
        Root = Convert.ToBase64String(Chain.Root.RawData),
    };

    /// <summary>The same for a whole server.</summary>
    public (string, string)[] ServerSettings =>
    [
        AppleKnobsFeature.Allowed, ("StoreApple:BundleId", App), ("StoreApple:IssuerId", Issuer), ("StoreApple:KeyId", KeyId), ("StoreApple:PrivateKey", PrivateKey),
        ("StoreApple:Address", Address(false)), ("StoreApple:SandboxAddress", Address(true)), ("StoreApple:Root", Settings.Root),
    ];

    /// <summary>Somebody pays. Apple knows it from now on.</summary>
    /// <returns>What Apple says about it, as in the example values of its pages. Change it, and Apple says something else.</returns>
    public JsonObject Sell(string product = "crystals_13", Guid? id = null, bool sandbox = false)
    {
        var number = $"2000000{Interlocked.Increment(ref last):D8}";
        var says = new JsonObject
        {
            ["transactionId"] = number,
            ["originalTransactionId"] = number,
            ["bundleId"] = App,
            ["productId"] = product,
            ["purchaseDate"] = Now.AddMinutes(-2).ToUnixTimeMilliseconds(),
            ["originalPurchaseDate"] = Now.AddMinutes(-2).ToUnixTimeMilliseconds(),
            ["quantity"] = 1,
            ["type"] = "Consumable",
            ["inAppOwnershipType"] = "PURCHASED",
            ["signedDate"] = Now.AddMinutes(-1).ToUnixTimeMilliseconds(),
            ["environment"] = sandbox ? "Sandbox" : "Production",
            ["transactionReason"] = "PURCHASE",
            ["storefront"] = "DEU",
            ["storefrontId"] = "143443",
            ["price"] = 4990,
            ["currency"] = "EUR",
            ["appTransactionId"] = "704000000000000001",
        };
        if (id is { } ours) says["appAccountToken"] = ours.ToString();
        return sold[(sandbox, number)] = says;
    }

    public JsonObject Known(HttpContext http) => sold[(false, (string)http.Request.RouteValues["id"]!)];

    public static string IdOf(JsonObject says) => (string)says["transactionId"]!;

    /// <summary>So many come on one page.</summary>
    public int Page { get; set; } = 20;

    /// <param name="milli">Of the whole purchase, in thousandths of a percent. 0: the refund is taken back.</param>
    public void Refund(JsonObject says, int milli = 100_000)
    {
        lock (told)
        {
            foreach (var field in new[] { "revocationDate", "revocationReason", "revocationType", "revocationPercentage" }) says.Remove(field);
            if (milli > 0) (says["revocationDate"], says["revocationReason"], says["revocationType"], says["revocationPercentage"]) = (Now.ToUnixTimeMilliseconds(), 1, milli == 100_000 ? "REFUND_FULL" : "REFUND_PRORATED", milli);
        }
    }

    /// <summary>What Apple writes about something, with the purchase as it is now. It goes into the history too.</summary>
    /// <param name="bend">Changes it before it is signed.</param>
    /// <returns>What Apple sends to our door.</returns>
    public string Notice(string type, JsonObject? about, Action<JsonObject>? bend = null)
    {
        var sandbox = (string?)about?["environment"] == "Sandbox";
        var data = new JsonObject { ["appAppleId"] = 1234, ["bundleId"] = App, ["bundleVersion"] = "1", ["environment"] = sandbox ? "Sandbox" : "Production" };
        var says = new JsonObject { ["notificationType"] = type, ["notificationUUID"] = Guid.NewGuid().ToString(), ["version"] = "2.0", ["signedDate"] = Now.ToUnixTimeMilliseconds(), ["data"] = data };
        lock (told)
        {
            if (about != null) data["signedTransactionInfo"] = Chain.Sign(about);
            bend?.Invoke(says);
            var text = Chain.Sign(says);
            told.Add((sandbox, Now.ToUnixTimeMilliseconds(), text));
            return Body(text);
        }
    }

    public static string Body(string signed) => new JsonObject { ["signedPayload"] = signed }.ToJsonString();

    private async Task HistoryAsync(HttpContext http)
    {
        var sandbox = http.Connection.LocalPort == addresses[1].Port;
        Calls.Enqueue($"history {(sandbox ? "sandbox" : "real")}");
        if (await IsRefusedAsync(http)) return;
        var asked = JsonNode.Parse(await new StreamReader(http.Request.Body).ReadToEndAsync())!;
        var (from, to, token) = ((long)asked["startDate"]!, (long)asked["endDate"]!, (string?)http.Request.Query["paginationToken"]);
        if (from < Now.AddDays(sandbox ? -30 : -180).ToUnixTimeMilliseconds() || from >= to || (token != null && !token.StartsWith($"{from}-{to}-", StringComparison.Ordinal)))
        {
            await SayAsync(http, 400, """{"errorCode":4000016,"errorMessage":"no"}""");
            return;
        }
        var skip = token == null ? 0 : int.Parse(token.Split('-')[2]);
        (bool, long, string Text)[] all;
        lock (told) all = [.. told.Where(one => one.Sandbox == sandbox && one.At >= from && one.At < to)];
        var answer = new JsonObject
        {
            ["notificationHistory"] = new JsonArray([.. all.Skip(skip).Take(Page).Select(one => (JsonNode)new JsonObject { ["signedPayload"] = one.Text, ["sendAttempts"] = new JsonArray() })]),
            ["hasMore"] = all.Length > skip + Page,
        };
        if (all.Length > skip + Page) answer["paginationToken"] = $"{from}-{to}-{skip + Page}";
        await SayAsync(http, 200, answer.ToJsonString());
    }

    /// <summary>All refunds of the customer who made this purchase, in the order of their days.</summary>
    private async Task RefundsAsync(HttpContext http, string id)
    {
        Calls.Enqueue($"refunds {id}");
        if (await IsRefusedAsync(http)) return;
        if (!sold.TryGetValue((false, id), out var one))
        {
            await SayAsync(http, 404, """{"errorCode":4040010,"errorMessage":"Transaction id not found."}""");
            return;
        }
        var skip = int.Parse(((string?)http.Request.Query["revision"] ?? "r0")[1..]);
        string[] all;
        lock (told)
            all = [.. sold.Where(other => !other.Key.Sandbox && other.Value["revocationDate"] != null && (string?)other.Value["appTransactionId"] == (string?)one["appTransactionId"])
                .Select(other => other.Value).OrderBy(other => (long)other["revocationDate"]!).Select(other => Chain.Sign(other))];
        await SayAsync(http, 200, new JsonObject
        {
            ["signedTransactions"] = new JsonArray([.. all.Skip(skip).Take(Page).Select(text => (JsonNode)text)]),
            ["hasMore"] = all.Length > skip + Page,
            ["revision"] = $"r{Math.Min(all.Length, skip + Page)}",
        }.ToJsonString());
    }

    /// <summary>The number on a receipt, and what stands on it.</summary>
    public ConcurrentDictionary<string, JsonObject[]> Orders { get; } = new();

    /// <summary>Look Up Order ID. Apple's page: it is not there in the sandbox, and an order that it does not know is status 1 without a list.</summary>
    private async Task OrderAsync(HttpContext http, string order)
    {
        var sandbox = http.Connection.LocalPort == addresses[1].Port;
        Calls.Enqueue($"order {(sandbox ? "sandbox" : "real")}");
        if (await IsRefusedAsync(http)) return;
        if (sandbox) http.Response.StatusCode = 404;
        else if (!Orders.TryGetValue(order, out var bought)) await SayAsync(http, 200, "{\"status\":1}");
        else await SayAsync(http, 200, new JsonObject { ["status"] = 0, ["signedTransactions"] = new JsonArray([.. bought.Select(one => (JsonNode)Chain.Sign(one))]) }.ToJsonString());
    }

    /// <summary>What the phone gets.</summary>
    public string Proof(JsonObject says) => Chain.Sign(says);

    /// <summary>A checker of its own that asks here.</summary>
    public (AppleStore Store, AppleApi Api) Checker(LogCatcher log, TimeProvider clock, AppleSettings? settings = null)
    {
        var options = Options.Create(settings ?? Settings);
        var api = new AppleApi(options, clock);
        var logs = LoggerFactory.Create(builder => builder.SetMinimumLevel(LogLevel.Trace).AddProvider(log));
        return (new(new(options, clock), api, options, logs.CreateLogger<AppleStore>()), api);
    }

    public async ValueTask DisposeAsync()
    {
        await app.StopAsync();
        await app.DisposeAsync();
        Chain.Dispose();
        Account.Dispose();
    }

    public static Task SayAsync(HttpContext http, int status, string body)
    {
        (http.Response.StatusCode, http.Response.ContentType) = (status, "application/json");
        return http.Response.WriteAsync(body);
    }

    private async Task HearAsync(HttpContext http, string id, bool finish)
    {
        var sandbox = http.Connection.LocalPort == addresses[1].Port;
        Calls.Enqueue($"{(finish ? "finish" : "get")} {(sandbox ? "sandbox" : "real")} {id}");
        if (await IsRefusedAsync(http)) return;
        if (!sold.TryGetValue((sandbox, id), out var says)) await SayAsync(http, 404, """{"errorCode":4040010,"errorMessage":"Transaction id not found."}""");
        else if (!finish)
        {
            string text;
            lock (told) text = Answer?.Invoke(says) ?? Chain.Sign(says);
            await SayAsync(http, 200, new JsonObject { ["signedTransactionInfo"] = text }.ToJsonString());
        }
    }

    private async Task<bool> IsRefusedAsync(HttpContext http)
    {
        if (WhyNot(http.Request.Headers.Authorization.ToString()) is not { } wrong) return Trouble is { } trouble && await trouble(http);
        Wrong.Enqueue(wrong);
        http.Response.StatusCode = 401; // Apple sends no body with it
        return true;
    }

    private string? WhyNot(string header)
    {
        if (!header.StartsWith("Bearer ", StringComparison.Ordinal)) return "no token";
        Tokens.Enqueue(header[7..]);
        var parts = header[7..].Split('.');
        if (parts.Length != 3) return "no token";
        if (!Account.VerifyData(Encoding.ASCII.GetBytes($"{parts[0]}.{parts[1]}"), Base64Url.DecodeFromChars(parts[2]), HashAlgorithmName.SHA256)) return "signature";
        var (head, says) = (JsonNode.Parse(Base64Url.DecodeFromChars(parts[0]))!, JsonNode.Parse(Base64Url.DecodeFromChars(parts[1]))!);
        if ((string?)head["alg"] != "ES256" || (string?)head["kid"] != KeyId || (string?)head["typ"] != "JWT") return "head";
        if ((string?)says["iss"] != Issuer || (string?)says["aud"] != "appstoreconnect-v1" || (string?)says["bid"] != App) return "who";
        var (from, until, now) = ((long)says["iat"]!, (long)says["exp"]!, Now.ToUnixTimeSeconds());
        return from > now || until <= now || until - from > 3600 ? "time" : null;
    }
}
