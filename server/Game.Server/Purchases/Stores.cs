using Game.Contracts;
using Microsoft.Extensions.Options;

namespace Game.Server.Purchases;

/// <summary>The stores that this server works with, and the one way to ask them something. Never inside a change.</summary>
public sealed class Stores
{
    private readonly Dictionary<PurchaseStore, IStore> known;
    private readonly TimeSpan most;

    public Stores(IEnumerable<IStore> stores, IOptions<PurchasesSettings> settings) =>
        (known, most) = (stores.Where(store => store.IsOn).ToDictionary(store => store.Store), TimeSpan.FromSeconds(settings.Value.StoreSeconds));

    /// <returns>Null: this server has no such store.</returns>
    public IStore? Find(PurchaseStore store) => known.GetValueOrDefault(store);

    /// <summary>Whoever does not answer in time is away, also when the code of the store does not heed its token.</summary>
    /// <exception cref="StoreAwayException">It did not answer, or not rightly.</exception>
    /// <param name="cancel">Of whoever waits for it.</param>
    public async Task<T> AskAsync<T>(PurchaseStore name, Func<IStore, CancellationToken, Task<T>> ask, CancellationToken cancel)
    {
        var store = Find(name) ?? throw new StoreAwayException($"This server has no {name}");
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        limit.CancelAfter(most);
        try
        {
            return await ask(store, limit.Token).WaitAsync(limit.Token);
        }
        catch (Exception e) when (!cancel.IsCancellationRequested)
        {
            throw new StoreAwayException(limit.IsCancellationRequested ? $"{name} did not answer in {most.TotalSeconds} seconds" : $"{name} did not answer rightly", e);
        }
    }
}

public sealed class StoreAwayException(string message, Exception? inner = null) : Exception(message, inner);
