using System.Buffers.Text;
using System.Collections.Concurrent;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Game.Contracts;
using Game.Server.Linking;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Game.Server.Tests.Linking;

/// <summary>A key pair that is made for this run and is in no file.</summary>
internal sealed class StandInKey(string id, int bits = 2048) : IDisposable
{
    public string Id { get; } = id;

    public RSA Pair { get; } = RSA.Create(bits);

    /// <summary>As Apple and Google publish theirs.</summary>
    public JsonObject Public
    {
        get
        {
            var open = Pair.ExportParameters(false);
            return new() { ["kty"] = "RSA", ["kid"] = Id, ["use"] = "sig", ["alg"] = "RS256", ["n"] = Base64Url.EncodeToString(open.Modulus!), ["e"] = Base64Url.EncodeToString(open.Exponent!) };
        }
    }

    public void Dispose() => Pair.Dispose();
}

/// <summary>
/// Stands in for Apple and Google, on 127.0.0.1 only. It publishes keys and signs tokens as their pages describe. It writes the tokens
/// by hand and not with the library that checks them, so that a test can bend every part. What it cannot prove is that the pages are
/// right: that needs their real accounts.
/// </summary>
internal sealed class StandInProvider : IAsyncDisposable
{
    public const string AppleClient = "com.example.game", GoogleClient = "123-example.apps.googleusercontent.com";

    private readonly WebApplication app;
    private readonly ConcurrentDictionary<LoginProvider, int> asked = new();

    private StandInProvider(WebApplication app) => this.app = app;

    public ConcurrentDictionary<LoginProvider, StandInKey[]> Keys { get; } = new();

    /// <summary>What it answers instead of the keys.</summary>
    public Func<HttpContext, Task>? Trouble { get; set; }

    /// <summary>For Cache-Control and other headers.</summary>
    public Action<HttpContext>? Before { get; set; }

    public string Address(LoginProvider provider) =>
        $"{app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single()}/{provider}/keys";

    public int Asked(LoginProvider provider) => asked.GetValueOrDefault(provider);

    public static async Task<StandInProvider> StartAsync()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        // The settings file of the game server lies beside the tests and allows only HTTP/2.
        builder.WebHost.ConfigureKestrel(kestrel => kestrel.Listen(IPAddress.Loopback, 0, listen => listen.Protocols = HttpProtocols.Http1));
        var app = builder.Build();
        var made = new StandInProvider(app);
        app.MapGet("/{provider}/keys", async (HttpContext http, LoginProvider provider) =>
        {
            made.asked.AddOrUpdate(provider, 1, (_, count) => count + 1);
            if (made.Trouble is { } trouble)
            {
                await trouble(http);
                return;
            }
            made.Before?.Invoke(http);
            http.Response.ContentType = "application/json;charset=UTF-8";
            await http.Response.WriteAsync(new JsonObject { ["keys"] = new JsonArray([.. made.Keys[provider].Select(key => (JsonNode)key.Public)]) }.ToJsonString());
        });
        await app.StartAsync();
        foreach (var provider in new[] { LoginProvider.Apple, LoginProvider.Google }) made.Keys[provider] = [new($"{provider}-1"), new($"{provider}-2")];
        return made;
    }

    /// <summary>For a test server.</summary>
    public (string Name, string Value)[] Settings =>
    [
        LinkKnobsFeature.Allowed,
        ("Linking:Apple:ClientIds", $"{AppleClient};{AppleClient}.web"), ("Linking:Apple:KeysAddress", Address(LoginProvider.Apple)),
        ("Linking:Google:ClientIds", GoogleClient), ("Linking:Google:KeysAddress", Address(LoginProvider.Google)),
        ("Linking:TriesPerMinutePerPlayer", "100000"), ("Linking:TriesPerMinutePerAddress", "100000"),
    ];

    /// <summary>What a good token says, with things that we never asked for and must not keep.</summary>
    public static JsonObject Says(LoginProvider provider, string subject, string nonce, DateTimeOffset? now = null)
    {
        var at = (now ?? DateTimeOffset.UtcNow).ToUnixTimeSeconds();
        return new()
        {
            ["iss"] = provider == LoginProvider.Apple ? "https://appleid.apple.com" : "https://accounts.google.com",
            ["aud"] = provider == LoginProvider.Apple ? AppleClient : GoogleClient,
            ["exp"] = at + 3600,
            ["iat"] = at,
            ["sub"] = subject,
            ["nonce"] = nonce,
            ["email"] = "someone.private@example.com",
            ["email_verified"] = true,
            ["name"] = "Some Private Name",
        };
    }

    public string Token(LoginProvider provider, JsonObject says, StandInKey? key = null, Action<JsonObject>? header = null)
    {
        key ??= Keys[provider][0];
        var head = new JsonObject { ["alg"] = "RS256", ["kid"] = key.Id, ["typ"] = "JWT" };
        header?.Invoke(head);
        return Signed(head, says, bytes => key.Pair.SignData(bytes, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));
    }

    public string Token(LoginProvider provider, string subject, SignInNumber number) => Token(provider, Says(provider, subject, number.Nonce));

    public static string Signed(JsonObject head, JsonObject says, Func<byte[], byte[]> sign)
    {
        var content = $"{Encode(head)}.{Encode(says)}";
        return $"{content}.{Base64Url.EncodeToString(sign(Encoding.ASCII.GetBytes(content)))}";
    }

    public static string Encode(JsonObject part) => Base64Url.EncodeToString(JsonSerializer.SerializeToUtf8Bytes(part));

    public async ValueTask DisposeAsync()
    {
        await app.StopAsync();
        await app.DisposeAsync();
        foreach (var key in Keys.Values.SelectMany(keys => keys)) key.Dispose();
    }
}
