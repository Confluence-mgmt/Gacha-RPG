using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Security.Cryptography;
using System.Security.Claims;
using System.Text.RegularExpressions;
using Game.Contracts;
using Game.Server.Admin;
using Game.Server.Box;
using Game.Server.Hosting;
using Game.Server.Tests.Box;
using MagicOnion;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Admin;

[Collection(ServerTests.Name)]
public sealed partial class AdminSecurityTests(AdminServer admin, PostgresFixture postgres) : IClassFixture<AdminServer>
{
    private readonly TestServer _server = admin.Server;

    [Fact]
    public void OffUnlessASecretIsSet()
    {
        Assert.False(new AdminSettings().IsOn);
        Assert.Null(postgres.Server.Host().Address);
        Assert.Null(postgres.Server.Host().App);
        Assert.NotNull(_server.Host().Address);
        Assert.True(_server.Host().Address!.IsLoopback);
        Assert.NotEqual(5900, _server.Host().Address!.Port);
    }

    /// <summary>What would open the page further than somebody thinks stops the start, and the reason never repeats the secret.</summary>
    [Theory]
    [InlineData("Secret", "short")]
    [InlineData("Secret", "                                                  ")]
    [InlineData("Secret", "a long sentence that somebody made up 1234567890")]
    [InlineData("Secret", "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    [InlineData("Address", "0.0.0.0")]
    [InlineData("Address", "::")]
    [InlineData("Address", "everywhere")]
    [InlineData("Port", "70000")]
    [InlineData("Hosts", "*")]
    [InlineData("Hosts", " ; ")]
    [InlineData("IdleMinutes", "100000")]
    public async Task BadSettingsStopTheStart(string name, string value)
    {
        var e = await Assert.ThrowsAnyAsync<Exception>(() => AdminServer.StartAsync(postgres.Shared, ("Admin:" + name, value)));
        Assert.Contains(name, e.ToString());
        if (name == "Secret") Assert.DoesNotContain(value, e.ToString());
        Assert.DoesNotContain(AdminServer.Secret, e.ToString());
    }

    /// <summary>One byte less than needed, and enough of them in another form.</summary>
    [Fact]
    public async Task ASecretThatIsNoneOfOursStopsTheStart()
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
        foreach (var value in new[] { Convert.ToBase64String(bytes.AsSpan(1)), Convert.ToBase64String(bytes) + " ", Convert.ToBase64String(bytes)[..^1] })
        {
            var e = await Assert.ThrowsAnyAsync<Exception>(() => AdminServer.StartAsync(postgres.Shared, ("Admin:Secret", value)));
            Assert.Contains("openssl rand -base64 32", e.ToString());
            Assert.DoesNotContain(value, e.ToString());
        }
    }

    /// <summary>Also on another address of this machine, where the system would allow it.</summary>
    [Theory]
    [InlineData("127.0.0.1")]
    [InlineData("127.0.0.2")]
    public async Task ThePortOfTheGameIsRefused(string address)
    {
        // The game takes any free port, so it is asked again and again until both would be the same: here simply by giving it one.
        using var free = new TcpListener(IPAddress.Loopback, 0);
        free.Start();
        var port = ((IPEndPoint)free.LocalEndpoint).Port;
        free.Stop();
        var e = await Assert.ThrowsAnyAsync<Exception>(() => AdminServer.StartAsync(postgres.Shared,
            ("Admin:Port", port.ToString()), ("Admin:Address", address), ("Kestrel:Endpoints:Game:Url", $"http://127.0.0.1:{port}")));
        Assert.Contains("the port of the game", e.ToString());
    }

    [Fact]
    public async Task EveryPageNeedsALogin()
    {
        var pages = Endpoints(_server).Select(endpoint => "/" + endpoint.RoutePattern.RawText!.TrimStart('/')).ToArray();
        Assert.Superset(new HashSet<string> { "/", "/Player", "/NewGift", "/Gift", "/Log", "/Login", "/Logout" }, pages.ToHashSet());
        var player = await _server.NewPlayerAsync();
        var token = AdminBrowser.Token((await _server.Browser().GetAsync("/Login")).Text);
        foreach (var page in pages.Except(["/Login", "/style.css"]).Append("/nothing"))
            foreach (var cookie in new[] { "", "x", player.Token })
            {
                using var browser = new AdminBrowser(_server.Host().Address!) { Cookies = { ["admin"] = cookie } };
                foreach (var answer in new[] { await browser.GetAsync(page), await browser.SubmitAsync(page, token, ("typed", player.Id.ToString())) })
                {
                    Assert.Equal((HttpStatusCode.Redirect, "/Login"), (answer.Status, answer.Location));
                    Assert.Empty(answer.Text);
                }
            }
        // Nothing but the login and the colours is open.
        Assert.Equal(["Login", "style.css"], Endpoints(_server).Where(e => e.Metadata.GetMetadata<IAllowAnonymous>() != null).Select(e => e.RoutePattern.RawText!.TrimStart('/')).Order());
    }

    [Fact]
    public async Task LoginHasLimitedTriesAndAFloodDoesNotFillTheLog()
    {
        await using var server = await AdminServer.StartAsync(await postgres.NewDatabaseAsync(), ("Admin:LoginTries", "3"));
        using var browser = server.Browser();
        foreach (var wrong in new[] { "", AdminServer.Secret[..^1], AdminServer.Secret + "a" })
            Assert.Equal(HttpStatusCode.Unauthorized, (await browser.LoginAsync(wrong)).Status);
        for (var i = 0; i < 100; i++) Assert.Equal(HttpStatusCode.TooManyRequests, (await browser.LoginAsync("x")).Status);
        for (var i = 0; i < 100; i++) await browser.SubmitAsync("/Player", null, ("typed", "x"));
        for (var i = 0; i < 100; i++) await browser.SubmitAsync("/Login", null, ("secret", "x"));
        var log = await server.LogAsync();
        Assert.Equal(3, log.Count(line => line == "login.try false wrong_secret"));
        Assert.Contains("login.try false too_many_tries", log);
        Assert.Equal(3 + 10, log.Length); // the tries, and the first ten of all the rest

        // A stranger who tries for ever does not lock the founder out: behind HTTPS both have one address.
        for (var i = 0; i < 10; i++) using (await server.LoggedInAsync()) { }
        using var founder = await server.LoggedInAsync();
        var after = await server.LogEndAsync();
        for (var i = 0; i < 15; i++) await founder.SubmitAsync("/Player", null, ("typed", "x"));
        Assert.Equal(Enumerable.Repeat("page.form false foreign_form", 15), await server.LogAsync(after)); // whoever is logged in has no such limit
    }

    /// <summary>A sign that no form of ours can send still leaves a line for each time.</summary>
    [Fact]
    public async Task ABrokenFormOfTheFounderIsWrittenDown()
    {
        using var browser = await _server.LoggedInAsync();
        var player = (await _server.NewPlayerAsync()).Id.ToString();
        foreach (var (what, count, to, note) in new[] { ("Goods:\0", "1", player, ""), ("Goods:gold", "\0", player, ""), ("Goods:gold", "1", "\0", ""), ("Goods:gold", "1", player, "\0") })
        {
            var before = await _server.LogEndAsync();
            var answer = await browser.PostAsync("/NewGift", "/NewGift",
                ("id", Guid.NewGuid().ToString()), ("whom", "one"), ("player", to), ("what", what), ("count", count), ("note", note));
            Assert.Equal(HttpStatusCode.BadRequest, answer.Status);
            Assert.Single(await _server.LogAsync(before));
        }
        foreach (var page in new[] { "/Player", "/Player?handler=older", "/Gift", "/Gift?handler=stop" })
        {
            var before = await _server.LogEndAsync();
            await browser.PostAsync("/NewGift", page, ("typed", "\0"), ("id", "\0"), ("player", "\0"), ("panel", "\0"), ("before", "\0"));
            Assert.Single(await _server.LogAsync(before));
        }
    }

    /// <summary>The players come first: without its port there is no admin page, but there is a game.</summary>
    [Fact]
    public async Task ATakenPortDoesNotStopTheGame()
    {
        using var other = new TcpListener(IPAddress.Loopback, 0);
        other.Start();
        var log = new LogCatcher();
        await using var server = await AdminServer.StartAsync(await postgres.NewDatabaseAsync(), log, ("Admin:Port", ((IPEndPoint)other.LocalEndpoint).Port.ToString()));
        Assert.Null(server.Host().Address);
        Assert.Single(log.Lines, line => line.StartsWith("Critical There is no admin page", StringComparison.Ordinal));
        await server.NewPlayerAsync();

        // The old server has gone, as in every deploy: the page comes by itself.
        other.Stop();
        await AdminSteps.UntilAsync("the page", () => Task.FromResult(server.Host().Address != null));
        using var browser = await server.LoggedInAsync();
        Assert.Contains("The newest gifts", (await browser.GetAsync("/")).Text);
    }

    [Fact]
    public async Task ConnectionsThatSayNothingDoNotShutTheFounderOut()
    {
        await using var server = await AdminServer.StartAsync(await postgres.NewDatabaseAsync());
        var address = server.Host().Address!;
        var silent = new List<TcpClient>();
        try
        {
            for (var i = 0; i < 300; i++)
            {
                silent.Add(new());
                await silent[^1].ConnectAsync(address.Host, address.Port);
            }
            using (await server.LoggedInAsync()) { }
            // And they do not stay: the server closes them, so the read ends.
            Assert.Equal(0, await silent[0].GetStream().ReadAsync(new byte[1]).AsTask().WaitAsync(TimeSpan.FromSeconds(60)));
        }
        finally
        {
            foreach (var client in silent) client.Dispose();
        }
    }

    /// <summary>Changing the address does not help for ever: all together have a limit too.</summary>
    [Fact]
    public void LoginHasALimitForAllAddressesTogether()
    {
        using var tries = new AdminTries(Options.Create(new AdminSettings { LoginTries = 3, Secret = AdminServer.Secret }));
        Assert.Equal(12, Enumerable.Range(1, 200).Count(i => tries.MayTryAgain(new IPAddress([10, 0, 0, (byte)i]))));
        Assert.True(tries.IsSecret(AdminServer.Secret));
        foreach (var wrong in new[] { null, "", AdminServer.Secret.ToLowerInvariant(), AdminServer.Secret + "\0", new string('x', 1_000_000) }) Assert.False(tries.IsSecret(wrong));
    }

    /// <summary>A copy of the cookie is worth nothing once the session is over.</summary>
    [Fact]
    public async Task SessionsEndOnTheServer()
    {
        await using var server = await AdminServer.StartAsync(await postgres.NewDatabaseAsync());
        using var browser = await server.LoggedInAsync();
        using var thief = new AdminBrowser(server.Host().Address!) { Cookies = new(browser.Cookies) };
        Assert.Equal(HttpStatusCode.OK, (await thief.GetAsync("/")).Status);
        Assert.Equal("/Login", (await browser.PostAsync("/", "/Logout")).Location);
        Assert.Equal("/Login", (await thief.GetAsync("/")).Location);

        // Logging in again in the same browser is a new session with a new key, so a copy of the old one is worth nothing.
        await browser.LoginAsync(AdminServer.Secret);
        using var copy = new AdminBrowser(server.Host().Address!) { Cookies = new(browser.Cookies) };
        Assert.Equal(HttpStatusCode.OK, (await copy.GetAsync("/")).Status);
        Assert.Equal("/", (await browser.LoginAsync(AdminServer.Secret)).Location);
        Assert.Equal("/Login", (await copy.GetAsync("/")).Location);
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/")).Status);

        // One session at a time: a new login ends the one before.
        using var second = await server.LoggedInAsync();
        using var third = await server.LoggedInAsync();
        Assert.Equal("/Login", (await second.GetAsync("/")).Location);
        Assert.Equal(HttpStatusCode.OK, (await third.GetAsync("/")).Status);
    }

    [Fact]
    public async Task SessionsAreShort()
    {
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var sessions = new AdminSessions(Options.Create(new AdminSettings()), clock);
        var ticket = new AuthenticationTicket(new ClaimsPrincipal(new ClaimsIdentity("test")), "test");

        var idle = await sessions.StoreAsync(ticket);
        clock.Advance(TimeSpan.FromMinutes(14));
        Assert.NotNull(await sessions.RetrieveAsync(idle));
        clock.Advance(TimeSpan.FromMinutes(15));
        Assert.Null(await sessions.RetrieveAsync(idle));

        var busy = await sessions.StoreAsync(ticket);
        var minutes = 0;
        for (; await sessions.RetrieveAsync(busy) != null; minutes += 10) clock.Advance(TimeSpan.FromMinutes(10));
        Assert.Equal(4 * 60, minutes);
        Assert.Null(await sessions.RetrieveAsync(idle));
        Assert.Null(await sessions.RetrieveAsync(""));
    }

    /// <summary>CSRF: a page of somebody else that sends a form with the founder's browser. Every form is tried.</summary>
    [Fact]
    public async Task ForeignFormsDoNothing()
    {
        var player = (await _server.NewPlayerAsync()).Id.ToString();
        using var browser = await _server.LoggedInAsync();
        using var other = _server.Browser();
        var foreign = AdminBrowser.Token((await other.GetAsync("/Login")).Text); // from another browser
        var gifts = await ScalarAsync<long>(_server.Database, "SELECT count(*) FROM admin_gifts");
        foreach (var page in new[] { "/Player", "/Player?handler=older", "/NewGift", "/NewGift?handler=for", "/Gift", "/Gift?handler=stop", "/Login", "/Logout" })
            foreach (var token in new[] { null, "", "x", foreign })
            {
                var answer = await browser.SubmitAsync(page, token,
                    ("id", Guid.NewGuid().ToString()), ("whom", "one"), ("player", player), ("what", "Goods:gold"), ("count", "1"), ("typed", player), ("secret", AdminServer.Secret));
                Assert.Equal(HttpStatusCode.BadRequest, answer.Status);
                Assert.Contains("Nothing was done", answer.Text);
            }
        Assert.Equal(gifts, await ScalarAsync<long>(_server.Database, "SELECT count(*) FROM admin_gifts"));
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/")).Status); // and nobody was logged out by it
    }

    [Fact]
    public async Task CookiesAndHeaders()
    {
        using var browser = _server.Browser();
        var login = await browser.LoginAsync(AdminServer.Secret);
        foreach (var cookie in (await _server.Browser().GetAsync("/Login")).Raw.Headers.GetValues("Set-Cookie").Concat(login.Raw.Headers.GetValues("Set-Cookie")))
        {
            Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("expires", cookie, StringComparison.OrdinalIgnoreCase); // gone with the browser
        }
        foreach (var page in new[] { "/", "/Login", "/Player", "/nothing", "/style.css", "/Log?before=x", "/Gift?id=x" })
        {
            var answer = await browser.GetAsync(page);
            Assert.Equal("default-src 'none'; style-src 'self'; form-action 'self'; base-uri 'none'; frame-ancestors 'none'", answer.Raw.Headers.GetValues("Content-Security-Policy").Single());
            Assert.True(answer.Raw.Headers.CacheControl?.NoStore);
            Assert.Equal(["nosniff", "DENY", "no-referrer"], new[] { "X-Content-Type-Options", "X-Frame-Options", "Referrer-Policy" }.Select(name => answer.Raw.Headers.GetValues(name).Single()));
            Assert.False(answer.Raw.Headers.Contains("Server"));
        }

        // With HTTPS in front the browser gets cookies that go nowhere else.
        await using var behind = await AdminServer.StartAsync(await postgres.NewDatabaseAsync(), ("Admin:BehindHttps", "true"));
        using var secure = await behind.LoggedInAsync();
        Assert.Equal(["__Host-admin", "__Host-admin-form"], secure.Cookies.Keys.Order(StringComparer.Ordinal));
        Assert.Contains("secure", (await behind.Browser().GetAsync("/Login")).Raw.Headers.GetValues("Set-Cookie").Single(), StringComparison.OrdinalIgnoreCase);
        Assert.Equal(HttpStatusCode.OK, (await secure.GetAsync("/")).Status);
    }

    /// <summary>DNS rebinding: a name of a stranger that leads to this machine opens nothing.</summary>
    [Fact]
    public async Task OtherHostNamesAreRefused()
    {
        using var browser = _server.Browser();
        foreach (var (host, status) in new[] { ("evil.example", HttpStatusCode.BadRequest), ("localhost.evil.example", HttpStatusCode.BadRequest), ("localhost", HttpStatusCode.OK) })
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "/Login");
            request.Headers.Host = host;
            Assert.Equal(status, (await browser.SendAsync(request)).Status);
        }
    }

    /// <summary>XSS: whatever comes from a player or a database is text, everywhere.</summary>
    [Fact]
    public async Task ScriptsInNamesAreOnlyText()
    {
        var player = (await _server.NewPlayerAsync()).Id;
        var gift = Guid.NewGuid();
        using var browser = await _server.LoggedInAsync();
        await browser.PostAsync("/NewGift", "/NewGift", ("id", gift.ToString()), ("whom", "one"), ("player", player.ToString()), ("what", "Goods:gold"), ("count", "10001"), ("note", SeamFeature.Hostile));
        await ExecuteAsync(_server.Database,
            """
            INSERT INTO mail (player_id, id, contents, reason, request_id)
            SELECT @me, nextval('box_id'), jsonb_build_array(jsonb_build_object('id', @text, 'count', @text)), @text, gen_random_uuid();
            INSERT INTO mail (player_id, id, contents, reason, request_id) SELECT @me, nextval('box_id'), to_jsonb(@text::text), 'x', gen_random_uuid();
            INSERT INTO units (player_id, id, unit, tier, luck) SELECT @me, nextval('box_id'), @text, 1, 1
            """, ("me", player), ("text", SeamFeature.Hostile));

        var form = await browser.PostAsync("/NewGift", "/NewGift", ("id", gift.ToString()), ("whom", SeamFeature.Hostile), ("player", SeamFeature.Hostile), ("what", SeamFeature.Hostile), ("count", SeamFeature.Hostile), ("note", SeamFeature.Hostile));
        var found = await browser.FindAsync(player.ToString());
        Assert.Equal(1, Regex.Count(found.Text, "could not be read")); // only the part that breaks on purpose, so the rest is really looked at
        Assert.Equal(1 + 3 + 1, Regex.Count(found.Text, "&lt;script&gt;")); // the name, a mail three times, the unit
        foreach (var page in new[] { found, await browser.GetAsync($"/Gift?id={gift}"), form })
        {
            Assert.Contains("&lt;script&gt;", page.Text);
            Assert.DoesNotMatch(Script(), page.Text);
        }
        foreach (var page in new[] { "/", "/Log", "/Login", "/NewGift", "/Player" }) Assert.DoesNotMatch(Script(), (await browser.GetAsync(page)).Text);
    }

    [Fact]
    public async Task NoSecretInTheLogAndNoPlayerInAnAddress()
    {
        var log = new LogCatcher();
        await using var server = await AdminServer.StartAsync(await postgres.NewDatabaseAsync(), log);
        var player = (await server.NewPlayerAsync()).Id.ToString();
        using var browser = await server.LoggedInAsync();
        await browser.LoginAsync("a wrong secret");
        var gift = Guid.NewGuid();
        var pages = new List<AdminAnswer> { await browser.FindAsync(player), await browser.GiftAsync(gift, player, ("Goods:gold", "10001")), await browser.GetAsync($"/Gift?id={gift}"), await browser.GetAsync("/Log"), await browser.GetAsync("/") };
        await browser.PostAsync("/NewGift", "/NewGift", ("id", "x"), ("note", "a private note"), ("player", player));
        foreach (var page in pages)
        {
            Assert.DoesNotContain(player, page.Location ?? "");
            Assert.DoesNotContain(Address().Matches(page.Text), address => address.Value.Contains(player, StringComparison.Ordinal));
        }

        var lines = string.Join('\n', log.Lines);
        Assert.Contains("The admin page listens on", lines);
        Assert.DoesNotContain(log.Lines, line => line.StartsWith("Warning", StringComparison.Ordinal) && line.Contains("Cache-Control", StringComparison.Ordinal)); // one for each page
        foreach (var hidden in (string[])[AdminServer.Secret, "a wrong secret", "a private note", player, .. browser.Cookies.Values]) Assert.DoesNotContain(hidden, lines);
        var rows = await ScalarAsync<string>(server.Database, "SELECT string_agg(l::text || coalesce(a::text, ''), ' ') FROM admin_log l LEFT JOIN admin_log_addresses a ON a.log_id = l.id");
        foreach (var hidden in (string[])[AdminServer.Secret, "a wrong secret", "a private note", .. browser.Cookies.Values]) Assert.DoesNotContain(hidden, rows);
    }

    /// <summary>
    /// Two applications that share only the services behind them. No address of one is known to the other, no login of one is
    /// worth anything in the other, and the admin page has no way to a balance but the mail.
    /// </summary>
    [Fact]
    public async Task TwoWorlds()
    {
        // The game's side: nothing of the admin page answers there, also not for the founder's own browser.
        var game = _server.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>().ToArray();
        var ours = Endpoints(_server);
        Assert.NotEmpty(game);
        Assert.Empty(game.Select(e => e.RoutePattern.RawText).Intersect(ours.Select(e => e.RoutePattern.RawText)));
        Assert.DoesNotContain(game, e => e.DisplayName?.Contains("Admin", StringComparison.OrdinalIgnoreCase) == true);
        Assert.DoesNotContain(typeof(IAccountService).Assembly.GetTypes(), type => type.FullName!.Contains("Admin", StringComparison.OrdinalIgnoreCase));
        using var founder = await _server.LoggedInAsync();
        var cookies = string.Join("; ", founder.Cookies.Select(c => $"{c.Key}={c.Value}"));
        using var http = new HttpClient(new SocketsHttpHandler { UseProxy = false }) { DefaultRequestVersion = HttpVersion.Version20, DefaultVersionPolicy = HttpVersionPolicy.RequestVersionExact };
        var address = _server.Services.GetRequiredService<Microsoft.AspNetCore.Hosting.Server.IServer>().Features.Get<Microsoft.AspNetCore.Hosting.Server.Features.IServerAddressesFeature>()!.Addresses.Single();
        foreach (var page in ours.Select(e => "/" + e.RoutePattern.RawText!.TrimStart('/')))
            foreach (var method in new[] { HttpMethod.Get, HttpMethod.Post })
            {
                using var request = new HttpRequestMessage(method, address + page) { Version = HttpVersion.Version20, VersionPolicy = HttpVersionPolicy.RequestVersionExact };
                request.Headers.Add("Cookie", cookies);
                using var answer = await http.SendAsync(request);
                Assert.Empty(await answer.Content.ReadAsStringAsync());
                Assert.False(answer.Headers.Contains("Content-Security-Policy"));
            }

        // The admin side: no call of the game, also not with the session of a player.
        var player = await _server.NewPlayerAsync();
        foreach (var call in game.Select(e => e.RoutePattern.RawText!))
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, call.TrimStart('/').Insert(0, "/")) { Headers = { { "Authorization", "Bearer " + player.Token } } };
            using var browser = _server.Browser();
            Assert.Equal("/Login", (await browser.SendAsync(request)).Location);
        }

        // No service of the game knows the admin page. Whoever needs something from it must not get it in a player's call.
        var calls = typeof(ServerApp).Assembly.GetTypes().Where(type => type.IsAssignableTo(typeof(IServiceMarker)));
        Assert.All(calls, call => Assert.DoesNotContain(call.GetConstructors().SelectMany(c => c.GetParameters()), p => p.ParameterType.Namespace == typeof(AdminHost).Namespace));

        // And of everything that can give, the admin page uses only the mail. OnlyTheWalletWritesTheWallet guards the tables.
        var code = Directory.EnumerateFiles(Path.Combine(FeatureTests.ServerSource(), "Admin"), "*.cs*", SearchOption.AllDirectories).Select(File.ReadAllText).ToArray();
        Assert.All(code, text => Assert.DoesNotMatch(Giving(), text));
        Assert.Single(code, text => text.Contains(".MailAsync(", StringComparison.Ordinal));
        Assert.Single(code, text => Writes().IsMatch(text));
        Assert.Matches(Giving(), "await wallet.GiveAsync(change, request)");
    }

    /// <summary>Only the job writes the tables of the page, and nobody else in the server does.</summary>
    [Fact]
    public void OnlyTheJobWritesItsTables() => Assert.Equal(["AdminJob.cs"], Directory.EnumerateFiles(FeatureTests.ServerSource(), "*.cs", SearchOption.AllDirectories)
        .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal) && Writes().IsMatch(File.ReadAllText(file))).Select(Path.GetFileName));

    private static RouteEndpoint[] Endpoints(TestServer server) =>
        [.. server.Host().App!.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>().DistinctBy(e => e.RoutePattern.RawText)];

    [GeneratedRegex("<script|<img|onerror=[^&]*>|javascript:", RegexOptions.IgnoreCase)]
    private static partial Regex Script();

    [GeneratedRegex("(?:href|action|src)=\"[^\"]*\"")]
    private static partial Regex Address();

    [GeneratedRegex(@"PlayerWallet|\.(GiveAsync|ExchangeAsync|TakeAsync|UseUpAsync|SaveAsync|WearAsync|ClaimAsync|GivePaidCrystalsAsync)\((change|context)")]
    private static partial Regex Giving();

    [GeneratedRegex(@"\b(INSERT\s+INTO|UPDATE|DELETE\s+FROM|MERGE\s+INTO|COPY|TRUNCATE)\s+(ONLY\s+)?admin_\w+", RegexOptions.IgnoreCase)]
    private static partial Regex Writes();
}
