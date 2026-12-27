using System.Buffers;
using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Game.Contracts;
using Game.Server.Hosting;
using Game.Server.Linking;
using Grpc.Core;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using static Game.Server.Tests.PostgresFixture;
using static Game.Server.Tests.Linking.StandInProvider;

namespace Game.Server.Tests.Linking;

[Collection(ServerTests.Name)]
public sealed class LinkTokenTests(LinkServer world) : IClassFixture<LinkServer>
{
    private const string Subject = "001234.abcdef.0815", Number = "a-number-of-this-test";

    private static readonly DateTimeOffset Start = new(2026, 12, 27, 12, 0, 0, TimeSpan.Zero);

    private readonly FakeTimeProvider _clock = new(Start);

    /// <summary>Each differs from a good one in one thing only, and the good one passes each time.</summary>
    [Fact]
    public async Task RefusesEveryForgery()
    {
        await using var provider = await StandInProvider.StartAsync();
        using var desk = new Desk(provider, _clock);
        using var stranger = new StandInKey("Apple-1");
        using var weak = new StandInKey("weak", 1024);
        using var secret = new StandInKey("secret");
        using var other = new StandInKey("other");
        provider.Keys[LoginProvider.Apple] = [.. provider.Keys[LoginProvider.Apple], weak];
        var own = provider.Keys[LoginProvider.Apple][0];
        var good = provider.Token(LoginProvider.Apple, Good());

        foreach (var apple in new[] { good, Says(says => says["aud"] = AppleClient + ".web"), Says(says => says["aud"] = new JsonArray(AppleClient)), Says(says => says["exp"] = At(1)), Says(says => says["iat"] = At(100)) })
            Assert.Equal(new("apple", Subject), await desk.CheckAsync(LoginProvider.Apple, apple, Number));
        foreach (var iss in new[] { "accounts.google.com", "https://accounts.google.com" })
        {
            var google = StandInProvider.Says(LoginProvider.Google, Subject, TokenCheck.NonceOf(Number), Start);
            google["iss"] = iss;
            google["azp"] = "an-android-client"; // another one of ours in the same project: normal for Android
            Assert.Equal(new("google", Subject), await desk.CheckAsync(LoginProvider.Google, provider.Token(LoginProvider.Google, google), Number));
        }

        var parts = good.Split('.');
        var forged = new Dictionary<string, string>
        {
            // Signature
            ["another key under the same name"] = provider.Token(LoginProvider.Apple, Good(), stranger),
            ["a key that nobody has"] = provider.Token(LoginProvider.Apple, Good(), secret),
            ["a key with 1024 bits"] = provider.Token(LoginProvider.Apple, Good(), weak),
            ["no name of a key"] = Head(head => head.Remove("kid")),
            ["an empty name of a key"] = Head(head => head["kid"] = ""),
            ["the second key's name"] = Head(head => head["kid"] = "Apple-2"),
            ["no signature"] = $"{parts[0]}.{parts[1]}.",
            ["half a signature"] = good[..^40],
            ["one letter of the signature"] = $"{parts[0]}.{parts[1]}.{parts[2][..9]}{(parts[2][9] == 'A' ? 'B' : 'A')}{parts[2][10..]}",
            ["the content of another one"] = $"{parts[0]}.{Encode(With(says => says["sub"] = "somebody.else"))}.{parts[2]}",
            ["alg none"] = StandInProvider.Signed(new() { ["alg"] = "none", ["kid"] = own.Id }, Good(), _ => []),
            ["alg None with a name"] = StandInProvider.Signed(new() { ["alg"] = "None", ["kid"] = own.Id }, Good(), _ => []),
            ["no alg"] = Head(head => head.Remove("alg")),
            ["alg rs256"] = Head(head => head["alg"] = "rs256"),
            ["our open key as a shared secret"] = StandInProvider.Signed(new() { ["alg"] = "HS256", ["kid"] = own.Id }, Good(), bytes => HMACSHA256.HashData(Encoding.UTF8.GetBytes(own.Pair.ExportSubjectPublicKeyInfoPem()), bytes)),
            ["the modulus as a shared secret"] = StandInProvider.Signed(new() { ["alg"] = "HS256", ["kid"] = own.Id }, Good(), bytes => HMACSHA256.HashData(own.Pair.ExportParameters(false).Modulus!, bytes)),
            ["the right key with RS512"] = StandInProvider.Signed(new() { ["alg"] = "RS512", ["kid"] = own.Id }, Good(), bytes => own.Pair.SignData(bytes, HashAlgorithmName.SHA512, RSASignaturePadding.Pkcs1)),
            ["the right key with PS256"] = StandInProvider.Signed(new() { ["alg"] = "PS256", ["kid"] = own.Id }, Good(), bytes => own.Pair.SignData(bytes, HashAlgorithmName.SHA256, RSASignaturePadding.Pss)),
            ["its own key in the header"] = provider.Token(LoginProvider.Apple, Good(), other, head => head["jwk"] = other.Public),
            ["its own key at an address"] = provider.Token(LoginProvider.Apple, Good(), other, head => head["jku"] = provider.Address(LoginProvider.Google)),
            ["something critical"] = Head(head => head["crit"] = new JsonArray("b64")),
            // Sender
            ["a token of Google"] = provider.Token(LoginProvider.Google, StandInProvider.Says(LoginProvider.Google, Subject, TokenCheck.NonceOf(Number), Start)),
            ["Apple's name on Google's key"] = provider.Token(LoginProvider.Google, Good()),
            ["another sender"] = Says(says => says["iss"] = "https://appleid.apple.com.example.com"),
            ["the sender with a slash"] = Says(says => says["iss"] = "https://appleid.apple.com/"),
            ["no sender"] = Says(says => says.Remove("iss")),
            // Receiver
            ["for another app"] = Says(says => says["aud"] = "com.example.other"),
            ["for an app that begins like ours"] = Says(says => says["aud"] = AppleClient + "2"),
            ["our name in capitals"] = Says(says => says["aud"] = AppleClient.ToUpperInvariant()),
            ["our name with a slash"] = Says(says => says["aud"] = AppleClient + "/"),
            ["for both our names in one"] = Says(says => says["aud"] = $"{AppleClient};{AppleClient}.web"),
            ["for us and another app"] = Says(says => says["aud"] = new JsonArray(AppleClient, "com.example.other")),
            ["for nobody"] = Says(says => says.Remove("aud")),
            ["for an empty list"] = Says(says => says["aud"] = new JsonArray()),
            ["for the client at Google"] = Says(says => says["aud"] = GoogleClient),
            // Time
            ["over just now"] = Says(says => says["exp"] = At(0)),
            ["over for long"] = Says(says => (says["exp"], says["iat"]) = (At(-3600), At(-7200))),
            ["without an end"] = Says(says => says.Remove("exp")),
            ["an end that is a word"] = Says(says => says["exp"] = "never"),
            ["not yet good"] = Says(says => says["nbf"] = At(600)),
            ["made tomorrow"] = Says(says => says["iat"] = At(86_400)),
            ["made nobody knows when"] = Says(says => says.Remove("iat")),
            // Our number
            ["for another number"] = Says(says => says["nonce"] = TokenCheck.NonceOf("another")),
            ["the number itself"] = Says(says => says["nonce"] = Number),
            ["the nonce in capitals"] = Says(says => says["nonce"] = TokenCheck.NonceOf(Number).ToUpperInvariant()),
            ["a list of nonces"] = Says(says => says["nonce"] = new JsonArray(TokenCheck.NonceOf(Number))),
            ["no nonce"] = Says(says => says.Remove("nonce")),
            ["an empty nonce"] = Says(says => says["nonce"] = ""),
            // User
            ["no user"] = Says(says => says.Remove("sub")),
            ["an empty user"] = Says(says => says["sub"] = ""),
            ["a user of 256 letters"] = Says(says => says["sub"] = new string('a', 256)),
            ["a user with a line end"] = Says(says => says["sub"] = Subject + "\n"),
            ["a user with a zero"] = Says(says => says["sub"] = Subject + "\0"),
            ["a user with other letters"] = Says(says => says["sub"] = "0012\u0430"),
            // No token at all
            ["nothing"] = "",
            ["a word"] = "token",
            ["dots"] = "..",
            ["no JSON"] = "a.b.c",
            ["two parts"] = $"{parts[0]}.{parts[1]}",
            ["five parts"] = $"{good}.{parts[1]}.{parts[2]}",
            ["far too long"] = Says(says => says["more"] = new string('x', 9000)),
        };
        foreach (var (what, token) in forged)
        {
            var refused = await Record.ExceptionAsync(() => desk.CheckAsync(LoginProvider.Apple, token, Number));
            Assert.True(refused is RefusedException { Message: LinkingErrorCodes.NotProven }, $"{what}: {refused?.GetType().Name ?? "it passed"} {refused?.Message}");
        }
        Assert.Equal(new("apple", Subject), await desk.CheckAsync(LoginProvider.Apple, good, Number)); // it was not the good one that broke

        JsonObject Good() => StandInProvider.Says(LoginProvider.Apple, Subject, TokenCheck.NonceOf(Number), Start);
        JsonObject With(Action<JsonObject> change)
        {
            var says = Good();
            change(says);
            return says;
        }
        string Says(Action<JsonObject> change) => provider.Token(LoginProvider.Apple, With(change));
        string Head(Action<JsonObject> change) => provider.Token(LoginProvider.Apple, Good(), header: change);
        static long At(int seconds) => Start.AddSeconds(seconds).ToUnixTimeSeconds();
    }

    /// <summary>The same through the real calls: what the check refuses opens nothing and links nothing.</summary>
    [Fact]
    public async Task AForgedOneOpensNothing()
    {
        var (phone, subject) = await world.LinkedAsync();
        using var mine = phone;
        using var thief = new StandInKey("Apple-1");
        var secret = TestServer.NewSecret();
        var number = await world.BeginAsync(LoginProvider.Apple, secret);
        var request = new SignInRequest
        {
            RequestId = Guid.NewGuid(),
            DeviceSecret = secret,
            Login = new() { Provider = LoginProvider.Apple, Number = number.Number, Token = world.Provider.Token(LoginProvider.Apple, StandInProvider.Says(LoginProvider.Apple, subject, number.Nonce), thief) },
        };
        await LinkRefusal.IsAsync(LinkingErrorCodes.NotProven, async () => await world.SignInAsync(request));

        using var guest = await world.PlayerAsync();
        var proof = await guest.ProveAsync(LoginProvider.Google, LinkServer.NewSubject());
        proof.Provider = LoginProvider.Apple; // Google's token for Apple's door
        await LinkRefusal.IsAsync(LinkingErrorCodes.NotProven, async () => await guest.Links.Link(new() { RequestId = Guid.NewGuid(), Login = proof }));
        Assert.Equal(0L, await ScalarAsync<long>(world.Server.Database, "SELECT count(*) FROM account_links WHERE player_id = @me", ("me", guest.Id)));
        Assert.Equal(0L, await ScalarAsync<long>(world.Server.Database, "SELECT count(*) FROM logins WHERE secret_hash = @secret", ("secret", SHA256.HashData(secret))));

        // Broken shapes are bad requests, never a fault of the server.
        foreach (var broken in new LoginProof?[] { null, new() { Provider = LoginProvider.Apple, Number = null!, Token = "a" }, new() { Provider = LoginProvider.Apple, Number = "a", Token = null! } })
            await Refusal.IsAsync(StatusCode.InvalidArgument, ErrorCodes.BadRequest, async () => await guest.Links.Link(new() { RequestId = Guid.NewGuid(), Login = broken! }));
        await LinkRefusal.IsAsync(LinkingErrorCodes.Off, async () => await guest.Links.Link(new() { RequestId = Guid.NewGuid(), Login = new() { Provider = (LoginProvider)9 } }));
    }

    [Fact]
    public async Task NumberWorksOnce()
    {
        var (phone, subject) = await world.LinkedAsync();
        using var mine = phone;
        var request = await world.SignInRequestAsync(LoginProvider.Apple, subject);
        var first = await world.SignInAsync(request);
        // A repeat after a lost answer is the same request, and gets the same answer.
        Assert.Equal(first.Session!.SessionToken, (await world.SignInAsync(request)).Session!.SessionToken);

        // Another request with the same number and token: a second one of the same phone, and one of a thief who saw all of it but the secret.
        foreach (var secret in new[] { request.DeviceSecret, TestServer.NewSecret() })
            await OverAsync(new() { RequestId = Guid.NewGuid(), DeviceSecret = secret, Login = request.Login });

        // Used up also when it brought nothing.
        var nobody = await world.SignInRequestAsync(LoginProvider.Apple, LinkServer.NewSubject());
        Assert.False((await world.SignInAsync(nobody)).Found);
        await OverAsync(new() { RequestId = Guid.NewGuid(), DeviceSecret = nobody.DeviceSecret, Login = nobody.Login });

        // Two at one moment.
        for (var round = 0; round < 10; round++)
        {
            var once = await world.SignInRequestAsync(LoginProvider.Apple, subject);
            var ends = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => Record.ExceptionAsync(() =>
                world.SignInAsync(new() { RequestId = Guid.NewGuid(), DeviceSecret = once.DeviceSecret, Login = once.Login }))));
            Assert.Single(ends, end => end == null);
            Assert.All(ends.OfType<Exception>(), end => Assert.Equal(LinkingErrorCodes.NumberOver, Assert.IsType<RpcException>(end).Status.Detail));
        }

        // Not used yet, but in the hands of another phone, with everything else right. It is not used up by that.
        var stolen = await world.SignInRequestAsync(LoginProvider.Apple, subject);
        await OverAsync(new() { RequestId = Guid.NewGuid(), DeviceSecret = TestServer.NewSecret(), Login = stolen.Login });
        Assert.True((await world.SignInAsync(stolen)).Found);

        // Made for a new phone, a player, a provider or a call: good for nothing else.
        using var guest = await world.PlayerAsync();
        var (linked, owned) = await world.LinkedAsync(); // the first one has had more than MostPhones sign-ins by now
        using var owner = linked;
        var forPhone = await world.SignInRequestAsync(LoginProvider.Apple, LinkServer.NewSubject());
        await LinkRefusal.IsAsync(LinkingErrorCodes.NumberOver, async () => await guest.Links.Link(new() { RequestId = Guid.NewGuid(), Login = forPhone.Login }));
        await OverAsync(new() { RequestId = Guid.NewGuid(), DeviceSecret = TestServer.NewSecret(), Login = await owner.ProveAsync(LoginProvider.Apple, owned) });
        await LinkRefusal.IsAsync(LinkingErrorCodes.NumberOver, async () => await guest.Links.Link(new() { RequestId = Guid.NewGuid(), Login = await owner.ProveAsync(LoginProvider.Google, LinkServer.NewSubject()) }));
        var number = await guest.Links.BeginProof(new() { RequestId = Guid.NewGuid(), Provider = LoginProvider.Google });
        await LinkRefusal.IsAsync(LinkingErrorCodes.NumberOver, async () => await guest.Links.Link(new() { RequestId = Guid.NewGuid(), Login = world.Proof(LoginProvider.Apple, LinkServer.NewSubject(), number) }));
        await LinkRefusal.IsAsync(LinkingErrorCodes.NumberOver, async () => await guest.Links.Link(new() { RequestId = Guid.NewGuid(), Login = world.Proof(LoginProvider.Apple, LinkServer.NewSubject(), new() { Number = "made up", Nonce = TokenCheck.NonceOf("made up") }) }));

        // And only for some minutes.
        var late = await world.SignInRequestAsync(LoginProvider.Apple, subject);
        var minutes = await ScalarAsync<double>(world.Server.Database, "SELECT extract(epoch FROM max(ends_at) - now())::float8 / 60 FROM link_numbers");
        Assert.InRange(minutes, 9, 10);
        await ExecuteAsync(world.Server.Database, "UPDATE link_numbers SET ends_at = now() - interval '1 second' WHERE used_by IS NULL");
        await OverAsync(late);
        await OverAsync(late);

        Task OverAsync(SignInRequest one) => LinkRefusal.IsAsync(LinkingErrorCodes.NumberOver, async () => await world.SignInAsync(one));
    }

    /// <summary>The same bytes in another call are another request, or a number for looking would be good for deleting (T-117, T-118).</summary>
    [Fact]
    public async Task ANumberIsForOneCall()
    {
        using var guest = await world.PlayerAsync();
        var proofs = world.Server.Services.GetRequiredService<LoginProofs>();
        var wire = new Wire().Create(MethodType.Unary, null);
        var sent = new ArrayBufferWriter<byte>();
        wire.Serialize(sent, new LinkRequest { RequestId = Guid.NewGuid(), Login = await guest.ProveAsync(LoginProvider.Apple, Subject) });
        var request = wire.Deserialize<LinkRequest>(new(sent.WrittenMemory));
        for (var i = 0; i < 2; i++) Assert.Equal(Subject, (await ProveAsync("One.Call")).Subject);
        Assert.Equal(LinkingErrorCodes.NumberOver, (await Assert.ThrowsAsync<RefusedException>(() => ProveAsync("Another.Call"))).Message);

        Task<ProvenLogin> ProveAsync(string call) => proofs.ProveAsync(request.Login, NumberFor.ThisPlayer(guest.Id), call, request, default);
    }

    [Fact]
    public async Task OldNumbersAreClearedAway()
    {
        using var guest = await world.PlayerAsync();
        await guest.ProveAsync(LoginProvider.Apple, "a");
        await guest.ProveAsync(LoginProvider.Apple, "b");
        await ExecuteAsync(world.Server.Database, "UPDATE link_numbers SET ends_at = now() WHERE number_hash = (SELECT number_hash FROM link_numbers WHERE player_id = @me LIMIT 1)", ("me", guest.Id));
        await world.Server.Services.GetRequiredService<LinkNumbersJob>().RunOnceAsync(default);
        Assert.Equal(1L, await ScalarAsync<long>(world.Server.Database, "SELECT count(*) FROM link_numbers WHERE player_id = @me", ("me", guest.Id)));
    }

    [Fact]
    public async Task KeysChange()
    {
        await using var provider = await StandInProvider.StartAsync();
        using var desk = new Desk(provider, _clock);
        await GoodAsync();
        await GoodAsync();
        Assert.Equal(1, provider.Asked(LoginProvider.Apple)); // kept

        // A new key: a token with it makes the server look again, but a flood of made-up names does not make it flood the provider.
        _clock.Advance(TimeSpan.FromSeconds(31));
        var old = provider.Keys[LoginProvider.Apple][0];
        provider.Keys[LoginProvider.Apple] = [new("Apple-3")];
        await GoodAsync();
        Assert.Equal(2, provider.Asked(LoginProvider.Apple));
        using var nobodys = new StandInKey("nobodys");
        for (var i = 0; i < 20; i++) await EndsAsync(LinkingErrorCodes.NotProven, nobodys);
        Assert.Equal(2, provider.Asked(LoginProvider.Apple));
        await EndsAsync(LinkingErrorCodes.NotProven, old); // taken back by the provider

        // Many at once ask once.
        _clock.Advance(TimeSpan.FromMinutes(61));
        await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => GoodAsync()));
        Assert.Equal(3, provider.Asked(LoginProvider.Apple));

        // Down: what is known goes on for a day, what is not known waits, and nothing else happens.
        _clock.Advance(TimeSpan.FromMinutes(61));
        provider.Trouble = http =>
        {
            http.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            return Task.CompletedTask;
        };
        await GoodAsync();
        await EndsAsync(LinkingErrorCodes.ProviderAway, nobodys);
        Assert.Equal(4, provider.Asked(LoginProvider.Apple)); // not at each call
        _clock.Advance(TimeSpan.FromHours(24));
        await EndsAsync(LinkingErrorCodes.ProviderAway, provider.Keys[LoginProvider.Apple][0]);

        // Nonsense, an empty list, a redirect and an endless answer count as down, too.
        foreach (var trouble in new Func<HttpContext, Task>[]
        {
            http => http.Response.WriteAsync("<html>"),
            http => http.Response.WriteAsync("""{"keys":[]}"""),
            http => http.Response.WriteAsync("""{"keys":[{"kty":"RSA","kid":"Apple-3","n":"!","e":"AQAB"}]}"""),
            http => http.Response.WriteAsync(new string(' ', 300_000)),
            http =>
            {
                http.Response.Redirect(provider.Address(LoginProvider.Google));
                return Task.CompletedTask;
            },
        })
        {
            _clock.Advance(TimeSpan.FromSeconds(6));
            var before = provider.Asked(LoginProvider.Apple);
            provider.Trouble = trouble;
            await EndsAsync(LinkingErrorCodes.ProviderAway, provider.Keys[LoginProvider.Apple][0]);
            Assert.Equal(before + 1, provider.Asked(LoginProvider.Apple));
        }
        Assert.Equal(0, provider.Asked(LoginProvider.Google));

        // Back again, some seconds later.
        provider.Trouble = null;
        _clock.Advance(TimeSpan.FromSeconds(6));
        await GoodAsync();

        // What the provider says about the time counts when it is shorter than ours.
        _clock.Advance(TimeSpan.FromMinutes(61));
        provider.Before = http => (http.Response.Headers.CacheControl, http.Response.Headers.Age) = ("public, max-age=600, must-revalidate", "300");
        await GoodAsync();
        var count = provider.Asked(LoginProvider.Apple);
        _clock.Advance(TimeSpan.FromSeconds(299));
        await GoodAsync();
        Assert.Equal(count, provider.Asked(LoginProvider.Apple));
        _clock.Advance(TimeSpan.FromSeconds(2));
        await GoodAsync();
        Assert.Equal(count + 1, provider.Asked(LoginProvider.Apple));

        async Task GoodAsync() => Assert.Equal(new("apple", Subject), await desk.CheckAsync(LoginProvider.Apple, Token(provider.Keys[LoginProvider.Apple][0]), Number));
        async Task EndsAsync(string code, StandInKey key) => Assert.Equal(code, (await Assert.ThrowsAsync<RefusedException>(() => desk.CheckAsync(LoginProvider.Apple, Token(key), Number))).Message);
        string Token(StandInKey key) => provider.Token(LoginProvider.Apple, StandInProvider.Says(LoginProvider.Apple, Subject, TokenCheck.NonceOf(Number), _clock.GetUtcNow()), key);
    }

    /// <summary>On a real server: the login waits, the number is not lost, and the game does not notice.</summary>
    [Fact]
    public async Task WhenTheProviderIsDownPlayingGoesOn()
    {
        await using var provider = await StandInProvider.StartAsync();
        await using var server = await world.StartAsync([.. provider.Settings, ("Linking:KeysRetrySeconds", "1")]);
        using var guest = await world.PlayerAsync(on: server);
        var number = await guest.Links.BeginProof(new() { RequestId = Guid.NewGuid(), Provider = LoginProvider.Google });
        var request = new LinkRequest { RequestId = Guid.NewGuid(), Login = new() { Provider = LoginProvider.Google, Number = number.Number, Token = provider.Token(LoginProvider.Google, "me", number) } };
        provider.Trouble = http => Task.Delay(Timeout.Infinite, http.RequestAborted); // it takes the call and says nothing
        var link = guest.Links.Link(request).ResponseAsync;
        await guest.IsInAsync();
        await guest.LogInAsync();
        await LinkRefusal.IsAsync(LinkingErrorCodes.ProviderAway, () => link);
        provider.Trouble = null;
        await Task.Delay(TimeSpan.FromSeconds(1.1)); // the pause. The answer has the full time limit, so a slow machine does not count as an outage
        using var back = await guest.LogInAsync();
        Assert.Contains((await back.Links.Link(request)).Providers, one => one is { Provider: LoginProvider.Google, IsLinked: true });
    }

    private sealed class Desk : IDisposable
    {
        private readonly ProviderKeys _keys;
        private readonly TokenCheck _check;

        public Desk(StandInProvider provider, TimeProvider clock)
        {
            var settings = Options.Create(new LinkingSettings
            {
                Apple = new() { ClientIds = $"{AppleClient};{AppleClient}.web", KeysAddress = provider.Address(LoginProvider.Apple) },
                Google = new() { ClientIds = GoogleClient, KeysAddress = provider.Address(LoginProvider.Google) },
            });
            _keys = new(settings, clock, new LogCatcher().CreateLoggerOf<ProviderKeys>());
            _check = new(_keys, settings, clock);
        }

        public Task<ProvenLogin> CheckAsync(LoginProvider provider, string token, string number) => _check.CheckAsync(LoginMaker.Of(provider)!, token, number, default);

        public void Dispose() => _keys.Dispose();
    }
}

internal static class LogCatcherOf
{
    public static ILogger<T> CreateLoggerOf<T>(this LogCatcher log)
    {
        var factory = LoggerFactory.Create(builder => builder.AddProvider(log));
        return factory.CreateLogger<T>();
    }
}
