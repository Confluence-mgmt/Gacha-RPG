using Game.Contracts;
using Game.Server.Privacy;
using Game.Server.Purchases;
using Game.Server.Tests.Daily;
using Game.Server.Tests.Data;
using Game.Server.Tests.Privacy;
using Grpc.Core;
using MagicOnion.Client;
using MessagePack;
using Microsoft.Extensions.DependencyInjection;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Purchases;

/// <summary>
/// One server with stand-ins for both stores. Buying is open there from 19 years on, paid random items from 23 (PrivacyServer.Odd): in
/// /config both are closed. Its time stands still until a test moves it.
/// </summary>
public sealed class PurchaseServer(PostgresFixture postgres) : IAsyncLifetime, IAsyncDisposable
{
    public TestServer Server { get; private set; } = null!;

    internal LogCatcher Log { get; } = new();

    internal StandInStore Apple => Store(PurchaseStore.Apple);

    internal StandInStore Google => Store(PurchaseStore.Google);

    public DateTimeOffset Now
    {
        get => Server.Services.GetRequiredService<DailyKnobs>().Now!.Value;
        set => Server.Services.GetRequiredService<DailyKnobs>().Now = value;
    }

    internal StandInStore Store(PurchaseStore store) => StandInStoresFeature.Of(Server.Services, store);

    public async Task InitializeAsync() => Server = await StartAsync(await postgres.NewDatabaseAsync(), Log);

    public async Task DisposeAsync() => await Server.DisposeAsync();

    async ValueTask IAsyncDisposable.DisposeAsync() => await Server.DisposeAsync();

    /// <summary>For a test that breaks something, or needs other settings.</summary>
    internal static async Task<PurchaseServer> OwnAsync(PostgresFixture postgres, string? database = null, params (string, string)[] settings)
    {
        var own = new PurchaseServer(postgres);
        own.Server = await StartAsync(database ?? await postgres.NewDatabaseAsync(), own.Log, settings);
        return own;
    }

    private static async Task<TestServer> StartAsync(string database, LogCatcher log, params (string, string)[] settings)
    {
        var server = await TestServer.StartAsync(database, log, [.. PrivacyServer.Settings, StandInStoresFeature.On, ("Purchases:DeliveriesPerMinutePerPlayer", "100000"), .. settings]);
        server.Services.GetRequiredService<PrivacyKnobs>().Terms = PrivacyServer.Odd;
        server.Services.GetRequiredService<DailyKnobs>().Now = PrivacySamples.Now;
        return server;
    }

    internal async Task<Buyer> BuyerAsync(AgeBand band = AgeBand.Adult, string country = "DE")
    {
        var player = new PrivacyPlayer(Server, await Server.NewPlayerAsync());
        await player.AnswerAsync(PrivacyServer.YearOf(band), 6);
        await player.LandAsync(country, country);
        return new(this, player);
    }

    /// <summary>What every table holds, but for the log of who was here.</summary>
    public async Task<Dictionary<string, string>> TablesAsync()
    {
        var names = (await ScalarAsync<string>(Server.Database, "SELECT string_agg(tablename, ' ' ORDER BY tablename) FROM pg_tables WHERE schemaname = 'public'")).Split(' ');
        // All in one statement: one for each table took a second each time. An array, because a function takes 100 arguments at most.
        var rows = await ScalarAsync<string>(Server.Database, $"SELECT array_to_string(ARRAY[{string.Join(", ", names.Select(name => $"(SELECT md5(coalesce(string_agg(t::text, ' ' ORDER BY t::text), '')) FROM {name} t)"))}], ' ')");
        return names.Zip(rows.Split(' ')).ToDictionary(table => table.First, table => table.Second);
    }

    /// <summary>Nothing was written since, in no table. When something was, it says where: the whole list is too long for any log.</summary>
    public async Task NothingMovedAsync(Dictionary<string, string> before)
    {
        var now = await TablesAsync();
        var moved = before.Keys.Union(now.Keys).Where(table => before.GetValueOrDefault(table) != now.GetValueOrDefault(table)).Order(StringComparer.Ordinal);
        Assert.Equal("", string.Join(", ", moved));
    }

    public Task<long> CountAsync(string table) => ScalarAsync<long>(Server.Database, $"SELECT count(*) FROM {table}");

    internal ClosingJob Closings => Server.Services.GetRequiredService<ClosingJob>();

    internal StartsJob Starts => Server.Services.GetRequiredService<StartsJob>();

    /// <summary>
    /// For a test that compares all tables: the job that tells the stores counts its tries in purchase_closings, a moment after each booking and beside the test.
    /// A store that says no does not stop it, and to wait for the first try is not enough: what is due again is tried again.
    /// </summary>
    public Task TellNobodyAsync() => Closings.StopAsync(CancellationToken.None);

    /// <summary>The server does it by itself, a moment after the booking.</summary>
    public Task AllToldAsync() => Waits.UntilAsync(async () => await CountAsync("purchase_closings") == 0, "the stores were not told");
}

/// <summary>A player who buys.</summary>
internal sealed class Buyer(PurchaseServer world, PrivacyPlayer player) : IDisposable
{
    public PrivacyPlayer Player => player;

    public Guid Id => player.Id;

    public string Database => world.Server.Database;

    public IPurchasesService Purchases => On(player.Phone);

    public IPurchasesService On(TestClient phone) => phone.Service<IPurchasesService>().WithHeaders(player.Headers());

    /// <summary>One more phone with the same account.</summary>
    public TestClient SecondPhone() => world.Server.Connect(player.Account.Token);

    public async Task<Guid> StartAsync(string offer = "crystals_13", PurchaseStore store = PurchaseStore.Google) =>
        (await Purchases.StartPurchase(await RequestAsync(offer, store))).PurchaseId;

    /// <summary>As the app does it: a direct pull with what the page of the banner said.</summary>
    public async Task<StartPurchaseRequest> RequestAsync(string offer, PurchaseStore store = PurchaseStore.Google, string banner = "ba_equipment_01")
    {
        var request = new StartPurchaseRequest { RequestId = Guid.NewGuid(), Store = store, Offer = offer };
        if (!offer.StartsWith("pull_", StringComparison.Ordinal)) return request;
        var page = (await player.Phone.Service<ISummonService>().GetBanner(new() { BannerId = banner })).Info;
        (request.Banner, request.BannerVersion, request.SeenPulls) = (page.Id, page.Version, page.Counters.Pulls);
        return request;
    }

    /// <summary>From the start to the payment at the store. The server does not know of it yet.</summary>
    public async Task<string> PayAsync(string offer = "crystals_13", PurchaseStore store = PurchaseStore.Google, StoreState state = StoreState.Paid) =>
        world.Store(store).Sell(offer, await StartAsync(offer, store), world.Now, state);

    public async Task<PurchaseReceipt> DeliverAsync(string proof, PurchaseStore? store = null, TestClient? phone = null) => await On(phone ?? player.Phone).DeliverPurchase(
        new() { RequestId = Guid.NewGuid(), Proof = proof, Store = store ?? (proof.Contains("Apple", StringComparison.Ordinal) ? PurchaseStore.Apple : PurchaseStore.Google) });

    public async Task<PurchaseOfferInfo> OfferAsync(string offer = "crystals_13", PurchaseStore store = PurchaseStore.Google) =>
        (await Purchases.GetPurchases(new() { Store = store })).Offers.Single(one => one.Id == offer);

    /// <summary>
    /// Support says that no refund so far counts (RefundLoopTests has that rule). For a test about how refunds are settled, in which one player has more of
    /// them than anybody may ask for.
    /// </summary>
    public Task SparedAsync() => ExecuteAsync(Database, "UPDATE refunds SET spared_at = now() WHERE player_id = @me AND spared_at IS NULL", ("me", Id));

    public async Task<long> UsedAsync() => (await player.LookAsync()).Spending.UsedCents;

    /// <summary>Bought and free ones.</summary>
    public async Task<(long Paid, long Free)> CrystalsAsync()
    {
        var wallet = await player.Phone.Service<IWalletService>().GetWallet();
        return (wallet.CrystalsPaid, wallet.CrystalsFree);
    }

    public async Task<PurchasesInfo> RefusedAsync(string code, Func<Task> call)
    {
        var refusal = await Assert.ThrowsAsync<RpcException>(call);
        Assert.Equal((StatusCode.FailedPrecondition, code), (refusal.StatusCode, refusal.Status.Detail));
        return MessagePackSerializer.Deserialize<PurchasesRefused>(refusal.Trailers.GetValueBytes(PurchasesRefused.Trailer)!, Game.Server.Hosting.Wire.Options).Now;
    }

    public static Task NotGoodAsync(Func<Task> call) => Refusal.IsAsync(StatusCode.FailedPrecondition, PurchasesErrorCodes.NotGood, call);

    public void Dispose() => player.Dispose();
}
