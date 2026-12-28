using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json.Nodes;
using Game.Server.StoreNotices;
using Game.Server.Tests.StoreApple;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.StoreNotices;

/// <summary>Everybody on the internet can knock at this door. Only what Apple signed for our app gets in.</summary>
[Collection(ServerTests.Name)]
public sealed class AppleDoorTests(PostgresFixture postgres)
{
    [Fact]
    public async Task OnlyOneAddress()
    {
        await using var shop = await NoticeShop.StartAsync(postgres);
        var good = shop.Apple.Notice("TEST", null);
        foreach (var path in new[] { "/", "/apple", "/apple/notices/", "/apple/notices/1", "/apple/notices?x=1", "/style.css", "/login", "/IAccountService/Login", "/IPurchasesService/DeliverPurchase" })
            Assert.Equal(HttpStatusCode.NotFound, await shop.KnockAsync(good, path));
        foreach (var method in new[] { HttpMethod.Get, HttpMethod.Put, HttpMethod.Delete, HttpMethod.Options })
            Assert.Equal(HttpStatusCode.MethodNotAllowed, await shop.KnockAsync(good, method: method));
        Assert.Equal(0, await shop.CountAsync());
        Assert.Equal(HttpStatusCode.OK, await shop.KnockAsync(good));
        Assert.Equal(1, await shop.CountAsync());

        // The door of the game does not know it, and has another port. That one speaks only HTTP/2.
        var game = new Uri(shop.Shop.Server.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single());
        Assert.NotEqual(shop.Door.Port, game.Port);
        using var http2 = new HttpClient(new SocketsHttpHandler { UseProxy = false }) { DefaultRequestVersion = HttpVersion.Version20, DefaultVersionPolicy = HttpVersionPolicy.RequestVersionExact };
        using (await http2.PostAsync(new Uri(game, AppleDoor.Path), new StringContent(shop.Apple.Notice("TEST", null))))
            Assert.Equal(1, await shop.CountAsync());

        // Too long, with and without saying so before.
        var padded = new JsonObject { ["signedPayload"] = (string)JsonNode.Parse(good)!["signedPayload"]!, ["more"] = new string('a', 200_000) }.ToJsonString();
        Assert.Equal(HttpStatusCode.BadRequest, await shop.KnockAsync(padded));
        Assert.StartsWith("HTTP/1.1 400", await RawAsync(shop.Door, $"POST {AppleDoor.Path} HTTP/1.1\r\nHost: x\r\nTransfer-Encoding: chunked\r\n\r\n30000\r\n{padded[..0x30000]}\r\n"), StringComparison.Ordinal);
        Assert.Equal(1, await shop.CountAsync());
    }

    [Fact]
    public async Task RefusesForgeries()
    {
        await using var shop = await NoticeShop.StartAsync(postgres);
        using var buyer = await shop.Shop.BuyerAsync();
        var paid = await shop.PayAppleAsync(buyer);
        using var forger = new StandInChain(shop.Now); // the same names and marks, another root
        JsonObject Says(string app = StandInApple.App) => new()
        {
            ["notificationType"] = "ONE_TIME_CHARGE",
            ["notificationUUID"] = Guid.NewGuid().ToString(),
            ["signedDate"] = shop.Now.ToUnixTimeMilliseconds(),
            ["data"] = new JsonObject { ["bundleId"] = app, ["environment"] = "Production", ["signedTransactionInfo"] = shop.Apple.Proof(paid) },
        };
        var real = shop.Apple.Chain.Sign(Says());
        var parts = real.Split('.');
        var before = await shop.Shop.TablesAsync();
        var forgeries = new Dictionary<string, string>
        {
            ["nothing"] = "",
            ["no JSON"] = "{",
            ["a list"] = "[]",
            ["another field"] = """{"signedTransactionInfo":"a.b.c"}""",
            ["a number"] = """{"signedPayload":1}""",
            ["empty"] = StandInApple.Body(""),
            ["twice the field"] = $$"""{"signedPayload":"{{real}}","signedPayload":"{{real}}"}""",
            ["no letters"] = "{\"signedPayload\":\"\\ud800\"}",
            ["half a letter as the algorithm"] = StandInApple.Body(shop.Apple.Chain.SignText("""{"alg":"\ud800"}""", "{}")),
            ["half a letter in a name of the head"] = StandInApple.Body(shop.Apple.Chain.SignText("""{"\ud800":1}""", "{}")),
            ["half a letter in a name"] = StandInApple.Body($"{parts[0]}.{WithOddName(shop.Apple.Chain, parts[0], Says())}"),
            ["another root"] = StandInApple.Body(forger.Sign(Says())),
            ["no signature"] = StandInApple.Body($"{parts[0]}.{parts[1]}."),
            ["no algorithm"] = StandInApple.Body(shop.Apple.Chain.Sign(Says(), head => head["alg"] = "none", _ => [])),
            ["another content under a good signature"] = StandInApple.Body($"{parts[0]}.{shop.Apple.Chain.Sign(Says()).Split('.')[1]}.{parts[2]}"),
            ["for another app"] = StandInApple.Body(shop.Apple.Chain.Sign(Says("com.example.other"))),
            ["a purchase in place of a notice"] = StandInApple.Body(shop.Apple.Proof(paid)),
            ["without a number"] = StandInApple.Body(shop.Apple.Chain.Sign(With(Says(), "notificationUUID", null))),
            ["a number of another form"] = StandInApple.Body(shop.Apple.Chain.Sign(With(Says(), "notificationUUID", "1'; DROP TABLE"))),
            ["without a kind"] = StandInApple.Body(shop.Apple.Chain.Sign(With(Says(), "notificationType", null))),
        };
        foreach (var (what, body) in forgeries) Assert.True(await shop.KnockAsync(body) == HttpStatusCode.BadRequest, what);
        await shop.Notices.RunOnceAsync(default);
        Assert.Equal(before, await shop.Shop.TablesAsync());
        Assert.Empty(shop.Apple.Calls); // and Apple is not asked for any of them
        Assert.DoesNotContain(shop.Shop.Log.Lines, line => line.Contains(StandInApple.IdOf(paid), StringComparison.Ordinal));
        await NoticeShop.HasAsync(buyer, 0, 499);

        // The real one was never the trouble.
        Assert.Equal(HttpStatusCode.OK, await shop.KnockAsync(StandInApple.Body(real)));
        await shop.SettleAsync();
        await NoticeShop.HasAsync(buyer, 26, 499);
    }

    /// <summary>Apple brings kinds that nobody here knows. They are kept, and Apple hears "good", or it would send them for days.</summary>
    [Fact]
    public async Task KeepsWhatItDoesNotKnow()
    {
        await using var shop = await NoticeShop.StartAsync(postgres);
        using var buyer = await shop.Shop.BuyerAsync();
        string[] bodies =
        [
            shop.Apple.Notice("SOMETHING_NEW", null, says => says["subtype"] = "OF_NEXT_YEAR"),
            shop.Apple.Notice("SOMETHING_ELSE", null, says => (says["data"], says["newData"]) = (null, new JsonObject { ["bundleId"] = StandInApple.App })),
            shop.Apple.Notice("UNCLAIM_SEATS", null, says => says.Remove("data")),
            shop.Apple.Notice("<b>bold</b>", null),
            shop.Apple.Notice("RESCIND_CONSENT", null, says => (says["data"], says["appData"]) = (null, new JsonObject { ["bundleId"] = StandInApple.App })),
            // It is about a purchase: so Apple is asked, and it arrives, whatever the word means.
            shop.Apple.Notice("PAID_IN_A_NEW_WAY", await shop.PayAppleAsync(buyer)),
            shop.Apple.Notice("REFUND", null, says => says["data"]!["signedTransactionInfo"] = "a.b.c"),
        ];
        foreach (var body in bodies) Assert.Equal(HttpStatusCode.OK, await shop.KnockAsync(body));
        await shop.SettleAsync();
        Assert.Equal((7, 0), (await shop.CountAsync(), await shop.OpenAsync()));
        Assert.Equal("OF_NEXT_YEAR", await ScalarAsync<string>(shop.Shop.Server.Database, "SELECT detail FROM store_notices WHERE kind = 'SOMETHING_NEW'"));
        Assert.Equal(1, await shop.CountAsync("kind = 'strange'"));
        Assert.Contains(shop.Shop.Log.Lines, line => line.StartsWith("Critical", StringComparison.Ordinal) && line.Contains("cannot be read", StringComparison.Ordinal));
        await NoticeShop.HasAsync(buyer, 26, 499);
    }

    /// <summary>A flood is refused, and Apple comes again. The game does not notice.</summary>
    [Fact]
    public async Task AFloodIsRefused()
    {
        await using var shop = await NoticeShop.StartAsync(postgres, ("StoreNotices:AppleNoticesPerSecond", "5"));
        var answers = await Task.WhenAll(Enumerable.Range(0, 200).Select(_ => shop.KnockAsync("{}")));
        Assert.True(answers.Count(one => one == HttpStatusCode.TooManyRequests) > 100);
        Assert.True(answers.Count(one => one == HttpStatusCode.BadRequest) >= 5);
        var body = shop.Apple.Notice("TEST", null);
        await Data.Waits.UntilAsync(async () => await shop.KnockAsync(body) == HttpStatusCode.OK, "Apple's next try");
    }

    /// <summary>Junk at the address of the logins holds up no notice of a purchase and hides none in the log, and the other way round.</summary>
    [Theory]
    [InlineData(AppleDoor.LoginPath, AppleDoor.Path)]
    [InlineData(AppleDoor.Path, AppleDoor.LoginPath)]
    public async Task OneFloodOneDoor(string flooded, string other)
    {
        await using var shop = await NoticeShop.StartAsync(postgres, ("StoreNotices:AppleNoticesPerSecond", "20"), ("Linking:Apple:ClientIds", StandInApple.App));
        for (var i = 1; i <= 3; i++)
        {
            await Data.Waits.UntilAsync(async () => (await Task.WhenAll(Enumerable.Range(0, 60).Select(_ => shop.KnockAsync("{}", flooded)))).Contains(HttpStatusCode.TooManyRequests), "the flood is refused");
            // In the same second, and it is heard: what is real about a purchase, what is not from Apple about a login. The clock of the log stands still.
            if (other == AppleDoor.Path) Assert.Equal(HttpStatusCode.OK, await shop.KnockAsync(shop.Apple.Notice("TEST", null), other));
            Assert.Equal(HttpStatusCode.BadRequest, await shop.KnockAsync("{}", other));
            Assert.Equal(10 + i, shop.Shop.Log.Lines.Count(line => line.Contains("not from Apple", StringComparison.Ordinal)));
        }
        Assert.Equal(other == AppleDoor.Path ? 3 : 0, await shop.CountAsync());
    }

    /// <summary>Whoever sets up the program in front reads only the row of the setting. With one address missing Apple finds no door there.</summary>
    [Fact]
    public void TheReadmeNamesBothAddresses()
    {
        var row = Assert.Single(File.ReadLines(Path.Combine(FeatureTests.ServerSource(), "StoreNotices", "README.md")), line => line.StartsWith("| `AppleAddress` |", StringComparison.Ordinal));
        Assert.Contains($"`{AppleDoor.Path}`", row, StringComparison.Ordinal);
        Assert.Contains($"`{AppleDoor.LoginPath}`", row, StringComparison.Ordinal);
        Assert.Contains("a limit for each caller", row, StringComparison.Ordinal);
    }

    /// <summary>Eight are written down at one moment. The ninth hears "later", and the game keeps its connections.</summary>
    [Fact]
    public async Task OnlySoManyAtOnce()
    {
        await using var shop = await NoticeShop.StartAsync(postgres);
        await using var other = new Npgsql.NpgsqlConnection(shop.Shop.Server.Database + ";Pooling=false");
        await other.OpenAsync();
        await using (var hold = new Npgsql.NpgsqlCommand("BEGIN; LOCK TABLE store_notices IN SHARE MODE", other)) await hold.ExecuteNonQueryAsync();
        var eight = Enumerable.Range(0, 8).Select(_ => shop.KnockAsync(shop.Apple.Notice("TEST", null))).ToArray();
        await Data.Waits.UntilAsync(async () => await ScalarAsync<long>(shop.Shop.Server.Database,
            "SELECT count(*) FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock' AND query LIKE '%INSERT INTO store_notices%'") == 8, "eight wait");
        Assert.Equal(HttpStatusCode.TooManyRequests, await shop.KnockAsync(shop.Apple.Notice("TEST", null)));
        await using (var free = new Npgsql.NpgsqlCommand("ROLLBACK", other)) await free.ExecuteNonQueryAsync();
        Assert.All(await Task.WhenAll(eight), answer => Assert.Equal(HttpStatusCode.OK, answer));
    }

    /// <summary>Whoever sends for ever, and never too slowly for the web server, is cut off after ten seconds.</summary>
    [Fact]
    public async Task ASlowSenderIsCutOff()
    {
        await using var shop = await NoticeShop.StartAsync(postgres);
        using var client = new TcpClient();
        await client.ConnectAsync(shop.Door.Host, shop.Door.Port);
        await using var stream = client.GetStream();
        await stream.WriteAsync(Encoding.ASCII.GetBytes($"POST {AppleDoor.Path} HTTP/1.1\r\nHost: x\r\nContent-Length: 120000\r\n\r\n"));
        var (bytes, clock) = (new byte[100], System.Diagnostics.Stopwatch.StartNew());
        var answer = stream.ReadAsync(bytes).AsTask();
        while (!answer.IsCompleted && clock.Elapsed < TimeSpan.FromSeconds(25))
        {
            try
            {
                await stream.WriteAsync(Encoding.ASCII.GetBytes(new string(' ', 1000)));
            }
            catch (IOException)
            {
                break; // it hung up
            }
            await Task.WhenAny(answer, Task.Delay(500));
        }
        Assert.InRange(clock.Elapsed.TotalSeconds, 8, 20);
        Assert.StartsWith("HTTP/1.1 503", Encoding.ASCII.GetString(bytes, 0, await answer), StringComparison.Ordinal);
    }

    /// <summary>On the port of the game the door would open the game to the internet, or shut it.</summary>
    [Fact]
    public async Task ItNeedsAPortOfItsOwn()
    {
        await using var shop = await NoticeShop.StartAsync(postgres);
        var services = shop.Shop.Server.Services;
        var game = new Uri(services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single()).Port;
        var door = ActivatorUtilities.CreateInstance<AppleDoor>(services, Options.Create(new NoticeSettings { ApplePort = game }));
        Assert.Contains("the port of the game", (await Assert.ThrowsAsync<InvalidOperationException>(() => door.StartedAsync(default))).Message, StringComparison.Ordinal);
    }

    /// <summary>A flood fills no log either. The next minute says how many there were.</summary>
    [Fact]
    public async Task AFloodDoesNotFillTheLog()
    {
        await using var shop = await NoticeShop.StartAsync(postgres, ("StoreNotices:AppleNoticesPerSecond", "10000"));
        for (var i = 0; i < 50; i++) Assert.Equal(HttpStatusCode.BadRequest, await shop.KnockAsync("{}"));
        Assert.Equal(10, Lines("not from Apple"));
        shop.Now += TimeSpan.FromMinutes(1);
        await shop.KnockAsync("{}");
        Assert.Equal((11, 1), (Lines("not from Apple"), Lines("40 more")));

        int Lines(string text) => shop.Shop.Log.Lines.Count(line => line.Contains(text, StringComparison.Ordinal));
    }

    /// <summary>The door waits for the old server to leave the port, and players do not wait for the door.</summary>
    [Fact]
    public async Task APortThatIsTakenDoesNotStopTheGame()
    {
        await using var apple = await StandInApple.StartAsync(Privacy.PrivacySamples.Now);
        using var other = new TcpListener(IPAddress.Loopback, 0);
        other.Start();
        await using var shop = await Purchases.PurchaseServer.OwnAsync(postgres, null, [.. apple.ServerSettings, ("StoreNotices:ApplePort", $"{((IPEndPoint)other.LocalEndpoint).Port}")]);
        using var buyer = await shop.BuyerAsync();
        var door = shop.Server.Services.GetRequiredService<AppleDoor>();
        Assert.Null(door.Address);
        Assert.Contains(shop.Log.Lines, line => line.StartsWith("Critical", StringComparison.Ordinal) && line.Contains("no door for Apple", StringComparison.Ordinal));
        other.Stop();
        await Data.Waits.UntilAsync(() => Task.FromResult(door.Address != null), "the door");
    }

    [Theory]
    [InlineData("ApplePort", "70000", "ApplePort")]
    [InlineData("ApplePort", "8443", "StoreApple")]
    [InlineData("AppleAddress", "everywhere", "AppleAddress")]
    [InlineData("GoogleSubscription", "game-server", "projects/NAME/subscriptions/NAME")]
    [InlineData("GoogleSubscription", "projects/a/subscriptions/b", "StoreGoogle")]
    [InlineData("CatchUpHours", "0", "CatchUpHours")]
    public async Task ABadSettingStopsTheStart(string name, string value, string word)
    {
        var database = await postgres.NewDatabaseAsync();
        var refusal = await Assert.ThrowsAsync<OptionsValidationException>(() => TestServer.StartAsync(database, ($"StoreNotices:{name}", value)));
        Assert.Contains(refusal.Failures, line => line.Contains(word, StringComparison.Ordinal));
    }

    private static JsonObject With(JsonObject says, string name, JsonNode? value)
    {
        if (value == null) says.Remove(name);
        else says[name] = value;
        return says;
    }

    /// <summary>Signed by Apple, with a name in it that is no text.</summary>
    /// <returns>The second and the third part.</returns>
    private static string WithOddName(StandInChain chain, string head, JsonObject says)
    {
        var text = says.ToJsonString().Replace("\"data\":", "\"odd\":{\"\\ud800\":1},\"data\":", StringComparison.Ordinal);
        var signed = chain.SignText(Encoding.UTF8.GetString(System.Buffers.Text.Base64Url.DecodeFromChars(head)), text);
        return signed[(signed.IndexOf('.', StringComparison.Ordinal) + 1)..];
    }

    private static async Task<string> RawAsync(Uri door, string text)
    {
        using var client = new TcpClient();
        await client.ConnectAsync(door.Host, door.Port);
        await using var stream = client.GetStream();
        try
        {
            await stream.WriteAsync(Encoding.ASCII.GetBytes(text));
        }
        catch (IOException)
        {
            // Refused before it was all there.
        }
        var bytes = new byte[100];
        return Encoding.ASCII.GetString(bytes, 0, await stream.ReadAsync(bytes));
    }
}
