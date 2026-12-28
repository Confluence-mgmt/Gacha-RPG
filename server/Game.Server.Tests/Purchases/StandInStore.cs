using System.Collections.Concurrent;
using Game.Config;
using Game.Contracts;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Purchases;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PaidPulls = Game.Server.DirectPulls.DirectPulls;

namespace Game.Server.Tests.Purchases;

/// <summary>
/// Plays Apple or Google behind <see cref="IStore"/>. What a player has is the proof, a word that only leads to what this knows. It cannot
/// show whether the real ones are read rightly: that is for T-106 and T-107.
/// </summary>
internal sealed class StandInStore(PurchaseStore store) : IStore
{
    private readonly ConcurrentDictionary<string, StorePurchase> sold = new();
    private readonly ConcurrentDictionary<string, StoreKey[]> orders = new();
    private int last;

    public PurchaseStore Store => store;

    /// <summary>Apple leaves that to its own support.</summary>
    public bool GivesMoneyBack => store == PurchaseStore.Google;

    /// <summary>"check", "close" or "back", and which purchase, in the order in which they came.</summary>
    public ConcurrentQueue<string> Calls { get; } = new();

    /// <summary>Runs before each answer. What it throws is what a store does that is down.</summary>
    public Func<string, CancellationToken, Task>? Before { get; set; }

    /// <summary>Runs when the answer of a look is on its way: what happens now is not in it any more.</summary>
    public Func<Task>? OnTheWay { get; set; }

    /// <summary>What support is told instead of what this knows.</summary>
    public Func<StorePurchase, StorePurchase>? Mistakes { get; set; }

    /// <summary>Of which it never answers when it is asked by the number.</summary>
    public Func<string, bool>? Fails { get; set; }

    public StorePurchase Of(string proof) => sold[proof];

    /// <summary>That of another server: two servers have one store.</summary>
    public StandInStore? Instead { get; set; }

    /// <summary>Somebody pays, or not. The proof is what the phone gets.</summary>
    public string Sell(string product, Guid? id, DateTimeOffset paidAt, StoreState state = StoreState.Paid, int pieces = 1, bool sandbox = false)
    {
        Assert.False(store == PurchaseStore.Apple && state == StoreState.Waits, "Apple's .pending brings no transaction, so there is nothing to deliver");
        var key = $"{store}.{Interlocked.Increment(ref last)}.{Guid.NewGuid():N}";
        sold[$"proof-{key}"] = new(new(store, sandbox, key), state, product, pieces, id, paidAt);
        return $"proof-{key}";
    }

    /// <summary>Another server asks the same store.</summary>
    public void Knows(string proof, StorePurchase purchase) => sold[proof] = purchase;

    /// <summary>It answers that there is no such purchase, until it <see cref="Knows"/> it again.</summary>
    public StorePurchase Forget(string proof) => sold.TryRemove(proof, out var gone) ? gone : throw new InvalidOperationException("It never knew it");

    public void Now(string proof, Func<StorePurchase, StorePurchase> change) => sold[proof] = change(sold[proof]);

    public async Task<StorePurchase?> CheckAsync(string proof, CancellationToken cancel)
    {
        if (Instead is { } other) return await other.CheckAsync(proof, cancel);
        await CallAsync("check", proof, cancel);
        return sold.GetValueOrDefault(proof);
    }

    public async Task<StorePurchase?> LookAsync(string key, bool sandbox, CancellationToken cancel)
    {
        if (Instead is { } other)
        {
            var said = await other.LookAsync(key, sandbox, cancel);
            if (OnTheWay is { } slow) await slow();
            return said;
        }
        await CallAsync("look", key, cancel);
        if (Fails?.Invoke(key) == true) throw new HttpRequestException("503");
        return sold.Values.SingleOrDefault(one => one.Key.Key == key);
    }

    public async Task<StorePurchase?> CheckKnownAsync(StoreKey purchase, CancellationToken cancel)
    {
        await CallAsync("check", purchase.Key, cancel);
        var known = sold.Values.SingleOrDefault(one => one.Key == purchase);
        return known != null && Mistakes is { } wrong ? wrong(known) : known;
    }

    /// <summary>The number on the receipt, which nothing else knows: several purchases can have the same one at Apple.</summary>
    public string Receipt(params string[] proofs)
    {
        var number = store == PurchaseStore.Google ? $"GPA.{Interlocked.Increment(ref last):0000}-5678-9012-34567" : $"MK5T{Interlocked.Increment(ref last):0000}WJH";
        orders[number] = [.. proofs.Select(proof => sold[proof].Key)];
        return number;
    }

    public async Task<IReadOnlyList<StoreKey>> FindOrderAsync(string order, CancellationToken cancel)
    {
        await CallAsync("order", order, cancel);
        return orders.GetValueOrDefault(order, []);
    }

    public Task CloseAsync(StoreKey purchase, string product, CancellationToken cancel) => TellAsync("close", purchase, product, cancel);

    public Task GiveMoneyBackAsync(StoreKey purchase, string product, CancellationToken cancel) => TellAsync("back", purchase, product, cancel);

    private async Task TellAsync(string what, StoreKey purchase, string product, CancellationToken cancel)
    {
        if (Instead is { } other)
        {
            await other.TellAsync(what, purchase, product, cancel);
            return;
        }
        var known = sold.Values.Single(one => one.Key == purchase);
        Assert.Equal(known.Product, product);
        await CallAsync(what, purchase.Key, cancel);
    }

    private async Task CallAsync(string what, string which, CancellationToken cancel)
    {
        if (Before is { } before) await before(what, cancel);
        Calls.Enqueue($"{what} {which}");
    }
}

/// <summary>In the place of the direct pulls, on a server that a test starts with <see cref="Off"/>: nothing gives that kind there.</summary>
internal sealed class NoPulls : IOfferGoods
{
    public static readonly (string Name, string Value) Off = ("Test:Pulls", "no");

    public OfferKind Kind => (OfferKind)(-1);

    public long CrystalsOf(MoneyOffer offer, int pieces, bool isDouble) => throw new InvalidOperationException("Nobody asks for it");

    public Task GiveAsync(Change change, IChangeRequest request, StoreKey payment, Guid? start, MoneyOffer offer, int pieces, bool isDouble) => throw new InvalidOperationException("Nobody asks for it");

    public Task<RefundTakes> RefundAsync(Change change, RefundedPurchase purchase) => throw new InvalidOperationException("Nobody asks for it");
}

/// <summary>The same place, on a server that a test starts with <see cref="On"/>: it can be begun and paid, and then this says no.</summary>
internal sealed class RefusingPulls : IOfferGoods
{
    public static readonly (string Name, string Value) On = (NoPulls.Off.Name, "refuses");

    public OfferKind Kind => OfferKind.DirectPull;

    public long CrystalsOf(MoneyOffer offer, int pieces, bool isDouble) => 0;

    public Task GiveAsync(Change change, IChangeRequest request, StoreKey payment, Guid? start, MoneyOffer offer, int pieces, bool isDouble) => throw new RefusedException(Grpc.Core.StatusCode.FailedPrecondition, "test_not_now");

    public Task<RefundTakes> RefundAsync(Change change, RefundedPurchase purchase) => throw new InvalidOperationException("Nobody asks for it");
}

/// <summary>Only a server that a test starts with this setting works with a store.</summary>
internal sealed class StandInStoresFeature : IFeature
{
    public static readonly (string Name, string Value) On = ("Test:Stores", "yes");

    public void AddServices(IServiceCollection services)
    {
        foreach (var store in new[] { PurchaseStore.Apple, PurchaseStore.Google })
            services.AddKeyedSingleton(store, (_, _) => new StandInStore(store));
        services.AddSingleton(s => s.GetRequiredService<IConfiguration>()[On.Name] is null
            ? new Stores(s.GetServices<IStore>(), s.GetRequiredService<Microsoft.Extensions.Options.IOptions<PurchasesSettings>>())
            : new Stores([Of(s, PurchaseStore.Apple), Of(s, PurchaseStore.Google)], s.GetRequiredService<Microsoft.Extensions.Options.IOptions<PurchasesSettings>>()));
        // This feature comes after those of the server: they are taken in the order of their names.
        services.Remove(services.Single(one => one.ServiceType == typeof(IOfferGoods) && one.ImplementationType == typeof(Game.Server.DirectPulls.DirectPulls)));
        services.AddScoped<IOfferGoods>(s => s.GetRequiredService<IConfiguration>()[NoPulls.Off.Name] switch
        {
            null => ActivatorUtilities.CreateInstance<Game.Server.DirectPulls.DirectPulls>(s),
            "refuses" => new RefusingPulls(),
            _ => new NoPulls(),
        });
    }

    public static StandInStore Of(IServiceProvider services, PurchaseStore store) => services.GetRequiredKeyedService<StandInStore>(store);
}
