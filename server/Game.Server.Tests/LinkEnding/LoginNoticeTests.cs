using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Game.Contracts;
using Game.Server.StoreNotices;
using Game.Server.Tests.Linking;
using Game.Server.Tests.StoreApple;
using Grpc.Core;
using Microsoft.Extensions.DependencyInjection;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.LinkEnding;

/// <summary>
/// What Apple says about logins, from the web door to the phones of the player. Everybody on the internet can knock there, so nothing that
/// comes in may give an account to a stranger or take it from its owner.
/// </summary>
[Collection(ServerTests.Name)]
public sealed class LoginNoticeTests(LinkServer world) : IClassFixture<LinkServer>, IAsyncLifetime
{
    private const LoginProvider Apple = LoginProvider.Apple, Google = LoginProvider.Google;
    private const string Revoked = "consent-revoked", Deleted = "account-deleted";

    private readonly HttpClient browser = new(new SocketsHttpHandler { UseProxy = false });
    private StandInApple store = null!;
    private TestServer server = null!;

    public async Task InitializeAsync()
    {
        store = await StandInApple.StartAsync(DateTimeOffset.UtcNow);
        server = await world.StartAsync(Door);
    }

    public async Task DisposeAsync()
    {
        browser.Dispose();
        await server.DisposeAsync();
        await store.DisposeAsync();
    }

    private (string, string)[] Door => [.. store.ServerSettings, ("StoreNotices:ApplePort", "0")];

    [Theory]
    [InlineData(Revoked)]
    [InlineData(Deleted)]
    [InlineData("account-delete")] // as it is called outside of Apple's page
    public async Task DoesWhatTheTableSays(string kind)
    {
        var (one, subject) = await LinkedAsync();
        using var first = one;
        using var second = await world.SignInAsync(Apple, subject, server);
        await SeenAsync(first, second);
        Assert.Equal(HttpStatusCode.OK, await KnockAsync(await OfNowAsync(kind, subject)));

        // Taken off and kept, and every phone hears it. The account is as it was.
        foreach (var phone in new[] { first, second })
        {
            await phone.IsInAsync();
            var info = await phone.LookAsync();
            var news = Assert.Single(info.News);
            Assert.Equal((LinkNewsKind.EndedByProvider, Apple), (news.Kind, news.Provider));
            var login = Assert.Single(info.Logins);
            Assert.False(login.IsLinked);
            Assert.InRange((DateTimeOffset.FromUnixTimeMilliseconds(login.KeptUntilMs!.Value) - DateTimeOffset.UtcNow).TotalDays, 13.9, 14.1);
            var deletion = (await phone.Client.Service<IPrivacyService>().GetPrivacy()).Deletion;
            Assert.False(deletion.IsRunning);
            Assert.Empty(deletion.LiveLinks);
        }
        // Only a login whose account at Apple goes keeps no new one out.
        if (kind == Revoked) await LinkRefusal.IsAsync(LinkingErrorCodes.KeptLogin, () => first.LinkAsync(Apple, LinkServer.NewSubject()));
        else Assert.True((await first.LinkAsync(Apple, LinkServer.NewSubject())).Providers.Single(provider => provider.Provider == Apple).IsLinked);

        // Apple's, and nothing for us to do: it hears "good", for the next time would be no better.
        var (two, other) = await LinkedAsync();
        using var untouched = two;
        string[] idle =
        [
            await OfNowAsync("email-disabled", other), await OfNowAsync("email-enabled", other), await OfNowAsync("something-new", other),
            await OfNowAsync(kind, LinkServer.NewSubject()), Body(LinkEndingTests.Says(kind, other, DateTimeOffset.UtcNow.AddDays(-6))),
        ];
        var before = await StateAsync();
        foreach (var body in idle) Assert.Equal(HttpStatusCode.OK, await KnockAsync(body));
        Assert.Equal(before, await StateAsync());
    }

    [Fact]
    public async Task Forged()
    {
        var said = world.Log.Lines.Count;
        var (one, subject) = await LinkedAsync();
        using var phone = one;
        var real = await OfNowAsync(Deleted, subject);
        var text = (string)JsonNode.Parse(real)!["payload"]!;
        var parts = text.Split('.');
        using var stranger = new StandInKey("Apple-1"); // the name of a good key
        using var unknown = new StandInKey("Apple-9");
        JsonObject Says() => LinkEndingTests.Says(Deleted, subject);
        string With(Action<JsonObject> spoil)
        {
            var says = Says();
            spoil(says);
            return Body(says);
        }
        string Head(Action<JsonObject> spoil) => Wrap(world.Provider.Token(Apple, Says(), header: spoil));
        string Raw(string head, string content)
        {
            var signed = $"{Encode(head)}.{Encode(content)}";
            return Wrap($"{signed}.{Encode(world.Provider.Keys[Apple][0].Pair.SignData(Encoding.ASCII.GetBytes(signed), System.Security.Cryptography.HashAlgorithmName.SHA256, System.Security.Cryptography.RSASignaturePadding.Pkcs1))}");
        }
        const string goodHead = """{"alg":"RS256","kid":"Apple-1"}""";
        var forgeries = new Dictionary<string, string>
        {
            ["nothing"] = "",
            ["no JSON"] = "{",
            ["a list"] = "[]",
            ["a number"] = """{"payload":1}""",
            ["empty"] = Wrap(""),
            ["no letters"] = "{\"payload\":\"\\ud800\"}",
            ["the field of the purchases"] = new JsonObject { ["signedPayload"] = text }.ToJsonString(),
            ["twice the field"] = $$"""{"payload":"{{text}}","payload":"{{text}}"}""",
            ["very long"] = Wrap(new string('a', 100_000)),
            ["a stranger's key under a good name"] = Wrap(world.Provider.Token(Apple, Says(), stranger)),
            ["a key that Apple does not have"] = Wrap(world.Provider.Token(Apple, Says(), unknown)),
            ["signed by Google"] = Wrap(world.Provider.Token(Google, Says())),
            ["no algorithm"] = Wrap(StandInProvider.Signed(new() { ["alg"] = "none", ["kid"] = "Apple-1" }, Says(), _ => [])),
            ["the public key as a secret"] = Wrap(StandInProvider.Signed(new() { ["alg"] = "HS256", ["kid"] = "Apple-1" }, Says(),
                bytes => System.Security.Cryptography.HMACSHA256.HashData(world.Provider.Keys[Apple][0].Pair.ExportSubjectPublicKeyInfo(), bytes))),
            ["no signature"] = Wrap($"{parts[0]}.{parts[1]}."),
            ["another content under a good signature"] = Wrap($"{parts[0]}.{StandInProvider.Encode(Says())}.{parts[2]}"),
            ["its key inside"] = Wrap(world.Provider.Token(Apple, Says(), stranger, head => head["jwk"] = stranger.Public)),
            ["something critical"] = Head(head => head["crit"] = new JsonArray("exp")),
            ["half a letter in the head"] = Raw("""{"alg":"RS256","kid":"\ud800"}""", "{}"),
            ["no JSON in the head"] = Raw("{", "{}"),
            ["half a letter in the content"] = Raw(goodHead, """{"iss":"\ud800"}"""),
            ["no JSON in the content"] = Raw(goodHead, "{"),
            ["a list as content"] = Raw(goodHead, "[]"),
            ["for another app"] = With(says => says["aud"] = "com.other.app"),
            ["for another app too"] = With(says => says["aud"] = new JsonArray(StandInProvider.AppleClient, "com.other.app")),
            ["of another sender"] = With(says => says["iss"] = "https://accounts.google.com"),
            ["of tomorrow"] = With(says => says["iat"] = DateTimeOffset.UtcNow.AddDays(1).ToUnixTimeSeconds()),
            ["over"] = With(says => says["exp"] = DateTimeOffset.UtcNow.AddHours(-1).ToUnixTimeSeconds()),
            ["without a day"] = With(says => says.Remove("iat")),
            ["a huge day"] = With(says => says["iat"] = long.MaxValue),
            ["a day in words"] = With(says => says["iat"] = "today"),
            ["without a number"] = With(says => says.Remove("jti")),
            ["about nobody"] = With(says => says["events"]!.AsObject().Remove("sub")),
            ["about nothing"] = With(says => says.Remove("events")),
            // What an app or a proxy could have caught of the player.
            ["a sign-in"] = Wrap(world.Provider.Token(Apple, StandInProvider.Says(Apple, subject, "n"))),
            ["a purchase"] = Wrap(store.Chain.Sign(Says())),
        };
        var before = await StateAsync();
        foreach (var (what, body) in forgeries)
        {
            var answer = await KnockAsync(body);
            Assert.True(answer == HttpStatusCode.BadRequest, $"{what}: {answer}");
        }
        // And whatever chance does to a real one.
        var chance = new Random(186);
        for (var i = 0; i < 300; i++)
        {
            var spoiled = text.ToCharArray();
            var place = chance.Next(text.Length - 2); // the last letter holds bits that mean nothing
            spoiled[place] = spoiled[place] == 'A' ? 'B' : 'A';
            var answer = await KnockAsync(Wrap(new(spoiled)));
            while (answer == HttpStatusCode.TooManyRequests)
            {
                await Task.Delay(200);
                answer = await KnockAsync(Wrap(new(spoiled)));
            }
            Assert.True(answer == HttpStatusCode.BadRequest, $"letter {place}: {answer}");
        }
        Assert.Equal(before, await StateAsync());
        Assert.True(Assert.Single((await phone.LookAsync()).Logins).IsLinked);
        // Neither does the log tell, nor can a flood fill it.
        Assert.DoesNotContain(world.Log.Lines, line => line.Contains(subject, StringComparison.Ordinal) || line.Contains(parts[1], StringComparison.Ordinal));
        Assert.DoesNotContain(world.Log.Lines.Skip(said), line => line.StartsWith("Error What Apple told us", StringComparison.Ordinal));

        // The address knows nothing else, and the one for purchases takes none of these.
        foreach (var path in new[] { "/apple/logins/", "/apple/logins?x=1", "/apple/Login", "/logins" }) Assert.Equal(HttpStatusCode.NotFound, await KnockAsync(real, path));
        Assert.Equal(HttpStatusCode.MethodNotAllowed, await KnockAsync(real, method: HttpMethod.Get));
        Assert.Equal(HttpStatusCode.BadRequest, await KnockAsync(real, AppleDoor.Path));
        Assert.Equal(HttpStatusCode.BadRequest, await KnockAsync(Wrap(text).Replace("payload", "signedPayload", StringComparison.Ordinal), AppleDoor.Path));
        Assert.Equal(before, await StateAsync());

        // The real one was never the trouble.
        Assert.Equal(HttpStatusCode.OK, await KnockAsync(real));
        Assert.False(Assert.Single((await phone.LookAsync()).Logins).IsLinked);
    }

    [Theory]
    [InlineData(Revoked)]
    [InlineData(Deleted)]
    public async Task Twice(string kind)
    {
        await using var second = await TestServer.StartAsync(server.Database, world.Log, [.. world.Provider.Settings, .. Door]);
        var (one, subject) = await LinkedAsync();
        using var phone = one;
        await SeenAsync(phone);
        var notice = await OfNowAsync(kind, subject);

        // Six at one moment, at two servers: it happens once.
        var answers = await Task.WhenAll(Enumerable.Range(0, 6).Select(i => KnockAsync(notice, on: i % 2 == 0 ? server : second)));
        Assert.All(answers, answer => Assert.Equal(HttpStatusCode.OK, answer));
        Assert.Single((await phone.LookAsync()).News);

        // The owner has signed in again: it is about the time before. Also where nobody remembers that it came.
        using var back = await world.SignInAsync(Apple, subject, server);
        Assert.Equal(phone.Id, back.Id);
        await SeenAsync(phone, back);
        foreach (var forget in new[] { false, true })
        {
            if (forget) await ExecuteAsync(server.Database, "DELETE FROM requests WHERE call LIKE 'Job:LinkEnding.%'");
            Assert.Equal(HttpStatusCode.OK, await KnockAsync(notice));
            Assert.True(Assert.Single((await phone.LookAsync()).Logins).IsLinked);
            Assert.Empty((await phone.LookAsync()).News);
        }

        // The login opens another account by now. That one is not touched either.
        await ExecuteAsync(server.Database, "UPDATE account_links SET kept_until = now() - interval '1 day' WHERE subject = @subject", ("subject", subject));
        using var other = await world.PlayerAsync(on: server);
        await other.LinkAsync(Apple, subject);
        Assert.Equal(HttpStatusCode.OK, await KnockAsync(notice));
        Assert.True(Assert.Single((await other.LookAsync()).Logins).IsLinked);

        // An old one that nobody repeated: signed long ago, and the player has signed in since.
        Assert.Equal(HttpStatusCode.OK, await KnockAsync(Body(LinkEndingTests.Says(kind, subject, DateTimeOffset.UtcNow.AddHours(-3)))));
        Assert.True(Assert.Single((await other.LookAsync()).Logins).IsLinked);
    }

    /// <summary>
    /// A thief holds the open phone, and with it the window of Apple: they end the owner's login there. The account does not become theirs,
    /// and the owner comes back on the thirteenth day.
    /// </summary>
    [Theory]
    [InlineData(Revoked)]
    [InlineData(Deleted)]
    public async Task TheOwnerComesBack(string kind)
    {
        var (one, subject) = await LinkedAsync();
        using var thief = one;
        var notice = await OfNowAsync(kind, subject);
        Assert.Equal(HttpStatusCode.OK, await KnockAsync(notice));
        await thief.SignOutOthersAsync();

        // Not at once, and nobody else gets in with a login of their own.
        var privacy = thief.Client.Service<IPrivacyService>();
        Assert.Equal(PrivacyErrorCodes.HasLogin, (await privacy.GetDeletionWarning(new() { Choice = DeletionChoice.Now })).Refused);
        var refusal = await Assert.ThrowsAsync<RpcException>(async () => await privacy.DeleteAccount(new() { RequestId = Guid.NewGuid(), Choice = DeletionChoice.Now }));
        Assert.Equal(PrivacyErrorCodes.HasLogin, refusal.Status.Detail);
        var theirs = LinkServer.NewSubject();
        Assert.False((await world.SignInAsync(await world.SignInRequestAsync(Apple, theirs, on: server), server)).Found);
        if (kind == Revoked) await LinkRefusal.IsAsync(LinkingErrorCodes.KeptLogin, () => thief.LinkAsync(Apple, theirs));
        else await thief.LinkAsync(Apple, theirs); // the owner's cannot be proven any more, so a new one is let in. It shuts nobody out
        using (var stranger = await world.PlayerAsync(on: server)) await LinkRefusal.IsAsync(LinkingErrorCodes.LoginTaken, () => stranger.LinkAsync(Apple, subject));

        // Notices that go on coming do not shorten the days, and neither does asking for the deletion.
        await ExecuteAsync(server.Database, "UPDATE account_links SET kept_until = kept_until - interval '13 days' WHERE subject = @subject", ("subject", subject));
        var until = await ScalarAsync<DateTime>(server.Database, "SELECT kept_until FROM account_links WHERE subject = @subject", ("subject", subject));
        Assert.Equal(HttpStatusCode.OK, await KnockAsync(notice));
        Assert.Equal(HttpStatusCode.OK, await KnockAsync(await OfNowAsync(Revoked, subject)));
        Assert.Equal(until, await ScalarAsync<DateTime>(server.Database, "SELECT kept_until FROM account_links WHERE subject = @subject", ("subject", subject)));
        await privacy.DeleteAccount(new() { RequestId = Guid.NewGuid(), Choice = DeletionChoice.AfterWait, Seen = await privacy.GetDeletionWarning(new() { Choice = DeletionChoice.AfterWait }) });

        using var owner = await world.SignInAsync(Apple, subject, server);
        Assert.Equal(thief.Id, owner.Id);
        Assert.False((await owner.Client.Service<IPrivacyService>().KeepAccount(new() { RequestId = Guid.NewGuid() })).IsRunning);
        Assert.Contains((await owner.LookAsync()).Logins, login => login.IsLinked);
        await owner.SignOutOthersAsync();
        await thief.IsOutAsync();
        await owner.IsInAsync();
    }

    /// <summary>
    /// While Apple's keys cannot be had, nobody can say what is real: "later", and nothing changes. Whoever sends many of them then holds up
    /// no purchase and fills no log.
    /// </summary>
    [Fact]
    public async Task WithoutApplesKeysNothingIsDecided()
    {
        var (one, subject) = await LinkedAsync();
        using var phone = one;
        var real = await OfNowAsync(Revoked, subject);
        // A server that has not asked for the keys yet.
        await using var fresh = await TestServer.StartAsync(server.Database, world.Log, [.. world.Provider.Settings, .. Door, ("Linking:KeysTimeoutSeconds", "10")]);
        var gate = new TaskCompletionSource();
        world.Provider.Trouble = async http =>
        {
            await gate.Task;
            http.Response.StatusCode = 500;
        };
        try
        {
            var lines = Lines("without Apple's keys");
            var twelve = Enumerable.Range(0, 12).Select(_ => KnockAsync(real, on: fresh)).ToArray();
            await Data.Waits.UntilAsync(() => Task.FromResult(twelve.Count(one => one.IsCompleted) == 4), "four are sent away");
            Assert.Equal(HttpStatusCode.OK, await KnockAsync(store.Notice("TEST", null), AppleDoor.Path, on: fresh));
            gate.SetResult();
            Assert.Equal((8, 4), (Count(await Task.WhenAll(twelve), HttpStatusCode.ServiceUnavailable), Count(await Task.WhenAll(twelve), HttpStatusCode.TooManyRequests)));
            for (var i = 0; i < 20; i++) Assert.Equal(HttpStatusCode.ServiceUnavailable, await KnockAsync(real, on: fresh));
            Assert.InRange(Lines("without Apple's keys") - lines, 1, 10);
            Assert.True(Assert.Single((await phone.LookAsync()).Logins).IsLinked);
        }
        finally
        {
            world.Provider.Trouble = null;
            gate.TrySetResult();
        }
        Assert.Equal(HttpStatusCode.OK, await KnockAsync(real));
        Assert.False(Assert.Single((await phone.LookAsync()).Logins).IsLinked);

        static int Count(HttpStatusCode[] answers, HttpStatusCode which) => answers.Count(one => one == which);
        int Lines(string text) => world.Log.Lines.Count(line => line.Contains(text, StringComparison.Ordinal));
    }

    /// <summary>What the database refuses is not called done: Apple hears "later", and the next try does it.</summary>
    [Fact]
    public async Task WhatFailedIsNotCalledDone()
    {
        var (one, subject) = await LinkedAsync();
        using var phone = one;
        await SeenAsync(phone);
        var notice = await OfNowAsync(Revoked, subject);
        await ExecuteAsync(server.Database,
            """
            CREATE FUNCTION fails() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'no'; END $$;
            CREATE TRIGGER fails BEFORE INSERT ON link_news FOR EACH ROW EXECUTE FUNCTION fails()
            """);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, await KnockAsync(notice));
        Assert.True(Assert.Single((await phone.LookAsync()).Logins).IsLinked);
        await ExecuteAsync(server.Database, "DROP TRIGGER fails ON link_news");
        Assert.Equal(HttpStatusCode.OK, await KnockAsync(notice));
        Assert.Equal(LinkNewsKind.EndedByProvider, Assert.Single((await phone.LookAsync()).News).Kind);
    }

    /// <summary>With logins of Apple switched off the address is not there, and nobody can make us ask Apple for keys. With no door somebody is told.</summary>
    [Fact]
    public async Task OnlyWhereLoginsOfAppleAreOn()
    {
        var asked = world.Provider.Asked(Apple);
        await using (var off = await world.StartAsync([.. Door, ("Linking:Apple:ClientIds", "")]))
        {
            Assert.Equal(HttpStatusCode.NotFound, await KnockAsync(Body(LinkEndingTests.Says(Revoked, "x")), on: off));
            Assert.Equal(HttpStatusCode.OK, await KnockAsync(store.Notice("TEST", null), AppleDoor.Path, on: off));
        }
        Assert.Equal(asked, world.Provider.Asked(Apple));
        await using var without = await world.StartAsync();
        Assert.Contains(world.Log.Lines, line => line.StartsWith("Warning", StringComparison.Ordinal) && line.Contains("ends their login at Apple is not heard", StringComparison.Ordinal));
    }

    private Task<(LinkPhone, string)> LinkedAsync() => world.LinkedAsync(on: server);

    private static string Wrap(string text) => new JsonObject { ["payload"] = text }.ToJsonString();

    private string Body(JsonObject says) => Wrap(world.Provider.Token(Apple, says));

    private static string Encode(string text) => Encode(Encoding.UTF8.GetBytes(text));

    private static string Encode(byte[] bytes) => System.Buffers.Text.Base64Url.EncodeToString(bytes);

    /// <summary>What Apple sends now. Whoever it is about signed in for the last time before it: the tests are quicker than people.</summary>
    private async Task<string> OfNowAsync(string kind, string subject)
    {
        await ExecuteAsync(server.Database, "UPDATE account_links SET signed_in_at = least(signed_in_at, now() - interval '1 hour') WHERE subject = @subject", ("subject", subject));
        return Body(LinkEndingTests.Says(kind, subject));
    }

    private async Task<HttpStatusCode> KnockAsync(string body, string path = AppleDoor.LoginPath, HttpMethod? method = null, TestServer? on = null)
    {
        var door = (on ?? server).Services.GetRequiredService<AppleDoor>().Address!;
        using var question = new HttpRequestMessage(method ?? HttpMethod.Post, new Uri(door, path)) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        using var answer = await browser.SendAsync(question);
        Assert.Equal("", await answer.Content.ReadAsStringAsync()); // nobody ever learns more than the number
        Assert.DoesNotContain(answer.Headers, header => header.Key is not ("Date" or "Connection"));
        return answer.StatusCode;
    }

    /// <summary>Everything that a notice could change.</summary>
    private async Task<string> StateAsync()
    {
        var all = new StringBuilder();
        foreach (var table in new[] { "account_links", "link_news", "link_left", "logins", "players", "privacy_deletions", "requests", "store_notices" })
            all.Append(await ScalarAsync<string>(server.Database, $"SELECT '{table} ' || coalesce(string_agg(t::text, E'\n' ORDER BY t::text), '') || E'\n' FROM {table} t"));
        return all.ToString();
    }

    private static async Task SeenAsync(params LinkPhone[] phones)
    {
        foreach (var phone in phones) await phone.Links.SeeNews(new() { RequestId = Guid.NewGuid(), UpTo = long.MaxValue });
    }
}
