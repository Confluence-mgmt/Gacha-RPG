using Game.Contracts;
using Game.Server.Purchases;
using Microsoft.Extensions.Options;

namespace Game.Server.StoreApple;

/// <summary>
/// Apple behind the book of purchases. What a phone brings only says which purchase it is, and only if Apple signed it. What counts is what
/// Apple says about that one now.
/// </summary>
internal sealed class AppleStore(AppleSignature signature, AppleApi api, IOptions<AppleSettings> settings, ILogger<AppleStore> log) : IStore
{
    public PurchaseStore Store => PurchaseStore.Apple;

    public bool IsOn => settings.Value.IsOn;

    /// <summary>Only Apple can, when the player asks it.</summary>
    public bool GivesMoneyBack => false;

    public async Task<StorePurchase?> CheckAsync(string proof, CancellationToken cancel)
    {
        StoreKey? purchase;
        try
        {
            purchase = AppleTransaction.KeyOf(signature.Read(proof, isFresh: false), settings.Value.BundleId);
        }
        catch (NotFromAppleException e)
        {
            // If honest ones are refused because Apple changed something, this is where it shows.
            log.LogWarning("A purchase was not signed by Apple: {Reason}", e.Message);
            return null;
        }
        if (purchase == null)
        {
            log.LogWarning("Apple signed it, but it is no purchase in our app");
            return null;
        }
        return (await AskAsync(purchase, cancel)).ToPurchase();
    }

    public async Task<StorePurchase?> LookAsync(string key, bool sandbox, CancellationToken cancel) => (await AskAsync(new(PurchaseStore.Apple, sandbox, key), cancel)).ToPurchase();

    /// <summary>Several can stand on one receipt. Which app each is for says Apple's signature, as always.</summary>
    public async Task<IReadOnlyList<StoreKey>> FindOrderAsync(string order, CancellationToken cancel)
    {
        var found = new List<StoreKey>();
        foreach (var text in await api.OrderAsync(order, cancel))
        {
            try
            {
                if (AppleTransaction.KeyOf(signature.Read(text, isFresh: false), settings.Value.BundleId) is { } key && !found.Contains(key)) found.Add(key);
            }
            catch (NotFromAppleException e)
            {
                throw new StrangeAnswerException($"not signed by Apple: {e.Message}");
            }
        }
        return found;
    }

    /// <summary>What Apple says about a purchase now, with what it took back. Also for whoever has only its number.</summary>
    /// <exception cref="Exception">Any: Apple does not answer, does not know it, or not in the way that it describes. Ask again later.</exception>
    public async Task<AppleTransaction> AskAsync(StoreKey purchase, CancellationToken cancel)
    {
        var text = await api.GetAsync(purchase, cancel);
        try
        {
            var says = signature.Read(text, isFresh: true);
            if (AppleTransaction.KeyOf(says, settings.Value.BundleId) != purchase) throw new StrangeAnswerException("it is about another purchase");
            return AppleTransaction.Read(says, purchase);
        }
        catch (NotFromAppleException e)
        {
            throw new StrangeAnswerException($"not signed by Apple: {e.Message}"); // not a forged purchase: the phone's text was good
        }
    }

    public Task CloseAsync(StoreKey purchase, string product, CancellationToken cancel) => api.FinishAsync(purchase, cancel);

    public Task GiveMoneyBackAsync(StoreKey purchase, string product, CancellationToken cancel) =>
        throw new NotSupportedException("Only Apple gives money back, when the player asks it");
}
