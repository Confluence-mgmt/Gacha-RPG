using System.Net;
using System.Text;
using Game.Contracts;
using Game.Server.Purchases;
using Game.Server.Refunds;
using Game.Server.StoreNotices;
using Game.Server.Tests.Purchases;
using Game.Server.Tests.StoreApple;
using Game.Server.Tests.StoreGoogle;
using Microsoft.Extensions.DependencyInjection;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.StoreNotices;

/// <summary>
/// One server, or two with one database, whose Apple and Google are the real code of ours with stand-ins behind the wire: also the door for
/// Apple and the subscription at Google. The jobs look only when a test wants it, or when something new is kept.
/// </summary>
internal sealed class NoticeShop : IAsyncDisposable
{
    private readonly HttpClient browser = new(new SocketsHttpHandler { UseProxy = false });

    public StandInApple Apple { get; private init; } = null!;

    public StandInGoogle Google { get; private init; } = null!;

    public PurchaseServer Shop { get; private init; } = null!;

    public NoticeJob Notices => Shop.Server.Services.GetRequiredService<NoticeJob>();

    public CatchUpJob CatchUp => Shop.Server.Services.GetRequiredService<CatchUpJob>();

    public GoogleNoticeJob Fetch => Shop.Server.Services.GetRequiredService<GoogleNoticeJob>();

    public Uri Door => Shop.Server.Services.GetRequiredService<AppleDoor>().Address!;

    public DateTimeOffset Now
    {
        get => Shop.Now;
        set => Apple.Now = Shop.Now = value;
    }

    public static async Task<NoticeShop> StartAsync(PostgresFixture postgres, params (string, string)[] settings)
    {
        var apple = await StandInApple.StartAsync(Privacy.PrivacySamples.Now);
        var google = await StandInGoogle.StartAsync();
        var shop = await PurchaseServer.OwnAsync(postgres, null, [.. SettingsOf(apple, google), .. settings]);
        google.Clock = () => shop.Now;
        return new() { Apple = apple, Google = google, Shop = shop };
    }

    public static (string, string)[] SettingsOf(StandInApple apple, StandInGoogle google) =>
    [
        .. google.Settings, .. apple.ServerSettings, ("StoreNotices:ApplePort", "0"), ("StoreNotices:GoogleSubscription", StandInGoogle.Subscription), ("Purchases:LookEverySeconds", "3600"),
    ];

    public async ValueTask DisposeAsync()
    {
        browser.Dispose();
        await ((IAsyncDisposable)Shop).DisposeAsync();
        await Google.DisposeAsync();
        await Apple.DisposeAsync();
    }

    public async Task<HttpStatusCode> KnockAsync(string body, string path = AppleDoor.Path, HttpMethod? method = null, Uri? door = null)
    {
        using var question = new HttpRequestMessage(method ?? HttpMethod.Post, new Uri(door ?? Door, path)) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        using var answer = await browser.SendAsync(question);
        Assert.Equal("", await answer.Content.ReadAsStringAsync()); // nobody ever learns more than the number
        Assert.DoesNotContain(answer.Headers, header => header.Key is not ("Date" or "Connection"));
        return answer.StatusCode;
    }

    /// <summary>From the start in the app to the end of Apple's window. The app never says so.</summary>
    public async Task<System.Text.Json.Nodes.JsonObject> PayAppleAsync(Buyer buyer, string offer = "crystals_13", bool sandbox = false) =>
        Apple.Sell(offer, await buyer.StartAsync(offer, PurchaseStore.Apple), sandbox);

    public async Task<string> PayGoogleAsync(Buyer buyer, string offer = "crystals_13", string state = "PURCHASED", int quantity = 1) =>
        Google.Sell(offer, await buyer.StartAsync(offer), Now, state, quantity);

    /// <summary>Everything that was heard is done, and everything that came of it. Whatever has to be tried again is, minutes later.</summary>
    public async Task SettleAsync()
    {
        for (var i = 0; await OpenAsync() > 0; i++)
        {
            Assert.True(i < 50, "a notice is never done: " + string.Join('\n', Shop.Log.Lines.TakeLast(5)));
            await Notices.RunOnceAsync(default);
            if (await OpenAsync() == 0) break;
            await Task.Delay(20); // the server's own look may be at work
            Now += TimeSpan.FromMinutes(1);
        }
        for (var i = 0; await ScalarAsync<long>(Shop.Server.Database, "SELECT count(*) FROM refunds JOIN purchase_payments p USING (store, sandbox, key) WHERE turn > done_turn AND p.step = 1") > 0; i++)
        {
            Assert.True(i < 50, "a refund was not settled");
            await Shop.Server.Services.GetRequiredService<RefundJob>().RunOnceAsync(default);
            await Task.Delay(20);
            Now += TimeSpan.FromMinutes(1);
        }
    }

    public Task<long> OpenAsync() => CountAsync("done_at IS NULL");

    public Task<long> CountAsync(string which = "true") => ScalarAsync<long>(Shop.Server.Database, $"SELECT count(*) FROM store_notices WHERE {which}");

    public static async Task HasAsync(Buyer buyer, long crystals, long cents, long owed = 0)
    {
        var wallet = await buyer.Player.Phone.Service<IWalletService>().GetWallet();
        Assert.Equal((crystals, owed, cents), (wallet.CrystalsPaid + wallet.CrystalsFree, wallet.CrystalsOwed, await buyer.UsedAsync()));
    }

    /// <summary>The server dies at the moment at which this table is written: its connection is gone.</summary>
    public async Task<Func<Task>> CrashAtAsync(string table, string when = "AFTER INSERT OR UPDATE")
    {
        await ExecuteAsync(Shop.Server.Database,
            $"""
            CREATE OR REPLACE FUNCTION crash() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN PERFORM pg_terminate_backend(pg_backend_pid()); PERFORM pg_sleep(1); RETURN NULL; END $$;
            CREATE TRIGGER crash {when} ON {table} FOR EACH ROW {(table == "store_notices" ? "WHEN (NEW.done_at IS NOT NULL)" : "")} EXECUTE FUNCTION crash()
            """);
        return () => ExecuteAsync(Shop.Server.Database, $"DROP TRIGGER crash ON {table}");
    }
}
