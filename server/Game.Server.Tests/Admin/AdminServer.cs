using System.Net;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Game.Server.Admin;
using Game.Server.Tests.Box;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Admin;

/// <summary>One server with the admin page on, for the tests that do not need one of their own.</summary>
public sealed class AdminServer(PostgresFixture postgres) : IAsyncLifetime
{
    /// <summary>Made anew for each run, so that no secret is ever in a file.</summary>
    public static string Secret { get; } = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    public TestServer Server { get; private set; } = null!;

    public async Task InitializeAsync() => Server = await StartAsync(await postgres.NewDatabaseAsync());

    public async Task DisposeAsync() => await Server.DisposeAsync();

    public static Task<TestServer> StartAsync(string database, params (string Name, string Value)[] settings) => StartAsync(database, null, settings);

    public static Task<TestServer> StartAsync(string database, ILoggerProvider? log, params (string Name, string Value)[] settings) => TestServer.StartAsync(database, log,
        [BoxSamples.Content, ("Admin:Secret", Secret), ("Admin:Port", "0"), ("Admin:LoginTries", "1000"), ("Admin:SettleSeconds", "0"), ("Admin:GiftLimitGold", "10000"), .. settings]);
}

internal static class AdminSteps
{
    public static AdminHost Host(this TestServer server) => server.Services.GetRequiredService<AdminHost>();

    /// <summary>A browser that has not logged in.</summary>
    public static AdminBrowser Browser(this TestServer server) => new(server.Host().Address!);

    public static async Task<AdminBrowser> LoggedInAsync(this TestServer server)
    {
        var browser = server.Browser();
        var answer = await browser.LoginAsync(AdminServer.Secret);
        Assert.Equal((HttpStatusCode.Redirect, "/"), (answer.Status, answer.Location));
        return browser;
    }

    /// <summary>The log since a line, as "action done why".</summary>
    public static async Task<string[]> LogAsync(this TestServer server, long after = 0) => (await ScalarAsync<string[]>(server.Database,
        "SELECT coalesce(array_agg(rtrim(action || ' ' || done || ' ' || why) ORDER BY id), '{}') FROM admin_log WHERE id > @after", ("after", after)));

    public static Task<long> LogEndAsync(this TestServer server) => ScalarAsync<long>(server.Database, "SELECT coalesce(max(id), 0) FROM admin_log");

    public static async Task UntilAsync(string what, Func<Task<bool>> isSo)
    {
        for (var i = 0; i < 600; i++)
        {
            if (await isSo()) return;
            await Task.Delay(50);
        }
        Assert.Fail("It never came: " + what);
    }

    /// <summary>The same as if they had come through the game, but fast.</summary>
    public static Task ManyPlayersAsync(this TestServer server, int count) => ExecuteAsync(server.Database,
        """
        WITH made AS (INSERT INTO players (id) SELECT gen_random_uuid() FROM generate_series(1, @count) RETURNING id)
        INSERT INTO logins (player_id, secret_hash) SELECT id, sha256(id::text::bytea) FROM made
        """, ("count", count));

    /// <summary>Each player of a gift takes a while, so that a test can do something in the middle.</summary>
    public static Task SlowGiftsAsync(this TestServer server) => ExecuteAsync(server.Database,
        """
        CREATE FUNCTION slow() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN PERFORM pg_sleep(0.005); RETURN NEW; END $$;
        CREATE TRIGGER slow BEFORE INSERT ON admin_gift_players FOR EACH ROW EXECUTE FUNCTION slow()
        """);

    public static AdminJob Job(this TestServer server) => server.Services.GetRequiredService<AdminJob>();

    public static Task EndedAsync(this TestServer server, Guid gift) => UntilAsync("the end of the gift", () =>
        ScalarAsync<bool>(server.Database, "SELECT ended_at IS NOT NULL FROM admin_gifts WHERE id = @gift", ("gift", gift)));
}

internal sealed record AdminAnswer(HttpStatusCode Status, string? Location, string Text, HttpResponseMessage Raw);

/// <summary>As much of a browser as the admin page needs: cookies, and the hidden token of a form.</summary>
internal sealed partial class AdminBrowser(Uri address) : IDisposable
{
    private readonly HttpClient http = new(new SocketsHttpHandler { UseProxy = false, AllowAutoRedirect = false, UseCookies = false }) { BaseAddress = address };

    public Dictionary<string, string> Cookies { get; init; } = [];

    public Task<AdminAnswer> GetAsync(string page) => SendAsync(new(HttpMethod.Get, page));

    /// <summary>Opens the page the form is on, fills it in and sends it.</summary>
    public async Task<AdminAnswer> PostAsync(string from, string to, params (string Name, string? Value)[] fields)
    {
        var form = await GetAsync(from);
        return await SubmitAsync(to, Token(form.Text), fields);
    }

    /// <summary>Sends a form as it is, with this token or none.</summary>
    public Task<AdminAnswer> SubmitAsync(string to, string? token, params (string Name, string? Value)[] fields) => SendAsync(new(HttpMethod.Post, to)
    {
        Content = new FormUrlEncodedContent([.. fields.Select(f => KeyValuePair.Create(f.Name, f.Value)), .. token == null ? [] : (KeyValuePair<string, string?>[])[new("__RequestVerificationToken", token)]]),
    });

    public Task<AdminAnswer> LoginAsync(string secret) => PostAsync("/Login", "/Login", ("secret", secret));

    public Task<AdminAnswer> FindAsync(string typed) => PostAsync("/Player", "/Player", ("typed", typed));

    /// <summary>Fills in the gift form.</summary>
    /// <param name="to">Null: all.</param>
    public Task<AdminAnswer> GiftAsync(Guid id, string? to, params (string What, string Count)[] lines) => PostAsync("/NewGift", "/NewGift",
        [("id", id.ToString()), ("whom", to == null ? "all" : "one"), ("player", to), ("note", "a test"), .. lines.SelectMany(l => new (string, string?)[] { ("what", l.What), ("count", l.Count) })]);

    /// <param name="what">For example "event:kaeda_farm".</param>
    public Task<AdminAnswer> SwitchOffAsync(string what, string text, string? minutes = null) => PostAsync("/Switches", "/Switches", ("what", what), ("text", text), ("minutes", minutes));

    public Task<AdminAnswer> ConfirmAsync(Guid id) => PostAsync($"/Gift?id={id}", "/Gift", ("id", id.ToString()));

    public async Task<AdminAnswer> SendAsync(HttpRequestMessage request)
    {
        if (Cookies.Count > 0) request.Headers.Add("Cookie", string.Join("; ", Cookies.Select(c => $"{c.Key}={c.Value}")));
        var answer = await http.SendAsync(request);
        foreach (var cookie in answer.Headers.TryGetValues("Set-Cookie", out var set) ? set : [])
        {
            var (name, value) = cookie.Split(';')[0].Split('=', 2) is [var n, var v] ? (n, v) : ("", "");
            if (value.Length == 0) Cookies.Remove(name);
            else Cookies[name] = value;
        }
        return new(answer.StatusCode, answer.Headers.Location?.OriginalString, await answer.Content.ReadAsStringAsync(), answer);
    }

    public static string? Token(string page) => TokenField().Match(page) is { Success: true } found ? found.Groups[1].Value : null;

    public void Dispose() => http.Dispose();

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex TokenField();
}
