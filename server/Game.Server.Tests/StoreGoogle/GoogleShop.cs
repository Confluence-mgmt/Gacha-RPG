using System.Text.Json.Nodes;
using Game.Contracts;
using Game.Server.Hosting;
using Game.Server.Purchases;
using Game.Server.StoreGoogle;
using Game.Server.Tests.Purchases;
using Grpc.Core;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Game.Server.Tests.StoreGoogle;

/// <summary>Only a server of the tests has this. A real one takes a stand-in only as Development.</summary>
internal sealed class GoogleKnobsFeature : IFeature
{
    public static readonly (string Name, string Value) StandIn = ("Test:GoogleStandIn", "yes");

    /// <summary>The stores that the server itself brings, not those of StandInStoresFeature, which stands before this one in the alphabet.</summary>
    public static readonly (string Name, string Value) RealStores = ("Test:RealStores", "yes");

    public void AddServices(IServiceCollection services)
    {
        services.AddSingleton(s => new GoogleStandIn(s.GetRequiredService<IConfiguration>()[StandIn.Name] is not null));
        var before = services.Last(one => one.ServiceType == typeof(Stores)).ImplementationFactory!;
        services.AddSingleton(s => s.GetRequiredService<IConfiguration>()[RealStores.Name] is null
            ? (Stores)before(s) : new Stores(s.GetServices<IStore>(), s.GetRequiredService<IOptions<PurchasesSettings>>()));
    }
}

/// <summary>One server whose Google is the real code of ours, with a stand-in behind the wire. Closings go out only when a test wants it, or after a booking.</summary>
public sealed class GoogleShop(PostgresFixture postgres) : IAsyncLifetime, IAsyncDisposable
{
    public PostgresFixture Postgres => postgres;

    internal StandInGoogle Google { get; private set; } = null!;

    internal PurchaseServer Shop { get; private set; } = null!;

    public Task InitializeAsync() => StartAsync();

    async Task IAsyncLifetime.DisposeAsync() => await DisposeAsync();

    public async ValueTask DisposeAsync()
    {
        await ((IAsyncDisposable)Shop).DisposeAsync();
        await Google.DisposeAsync();
    }

    internal static async Task<GoogleShop> OwnAsync(PostgresFixture postgres, params (string, string)[] settings)
    {
        var own = new GoogleShop(postgres);
        await own.StartAsync(settings);
        return own;
    }

    private async Task StartAsync(params (string, string)[] settings)
    {
        Google = await StandInGoogle.StartAsync();
        Shop = await PurchaseServer.OwnAsync(postgres, null, [.. Google.Settings, .. settings]);
    }

    /// <summary>From the start in the app to the end of Google's window.</summary>
    internal async Task<string> PayAsync(Buyer buyer, string offer = "crystals_13", string state = "PURCHASED", int? quantity = 1, bool order = true) =>
        Google.Sell(offer, await buyer.StartAsync(offer), Shop.Now, state, quantity, order: order);

    internal static Task<PurchaseReceipt> DeliverAsync(Buyer buyer, string token) => buyer.DeliverAsync(token, PurchaseStore.Google);

    /// <summary>Nothing was given and nothing is written down, so the app sends it again.</summary>
    internal static Task AwayAsync(Buyer buyer, string token) => Refusal.IsAsync(StatusCode.Unavailable, PurchasesErrorCodes.StoreAway, () => DeliverAsync(buyer, token));

    internal static Task NotGoodAsync(Buyer buyer, string token) => Buyer.NotGoodAsync(() => DeliverAsync(buyer, token));

    internal Task<long> RowsAsync(string table, Buyer buyer) => PostgresFixture.ScalarAsync<long>(Shop.Server.Database, $"SELECT count(*) FROM {table} WHERE player_id = @me", ("me", buyer.Id));

    internal Task ToldAsync(Buyer buyer) => Data.Waits.UntilAsync(async () => await RowsAsync("purchase_closings", buyer) == 0, "Google was not told");

    /// <summary>A minute or an hour later the job looks again.</summary>
    internal async Task LaterAsync()
    {
        Shop.Now += TimeSpan.FromHours(1);
        await Shop.Closings.RunOnceAsync(CancellationToken.None);
    }

    internal static void Set(JsonObject purchase, string name, JsonNode? value)
    {
        if (value is null) purchase.Remove(name);
        else purchase[name] = value;
    }
}
