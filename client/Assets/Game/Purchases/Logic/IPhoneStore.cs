using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Game.Contracts;

namespace Game.Purchases
{
    /// <summary>
    /// The store of this phone, as the flow needs it. T-121 puts Unity's package behind it, the tests a stand-in. All of it is called and
    /// answers on the main thread. Whatever fails may throw: the flow takes that as "nobody knows".
    /// </summary>
    public interface IPhoneStore
    {
        PurchaseStore Name { get; }

        /// <summary>
        /// The store tells of a purchase, whenever it likes and as often as it likes: one that was paid, or at Google also one that waits. It says so
        /// even when the app was closed in between. Whoever listens late misses nothing for good: UnfinishedAsync has it too.
        /// </summary>
        event Action<StorePurchase>? Came;

        /// <summary>The country of the store account, as the store writes it. Null: it does not say. Google forbids to keep it.</summary>
        Task<string?> CountryAsync();

        /// <summary>
        /// What each of these products costs here, by its id and as the store writes it, in the money of the player. One that the store does not
        /// sell is missing. For the eye only: what counts is what its window says.
        /// </summary>
        Task<IReadOnlyDictionary<string, StorePrice>> PricesAsync(IReadOnlyCollection<string> products);

        /// <summary>Everything that is paid or waits and was not finished.</summary>
        Task<IReadOnlyList<StorePurchase>> UnfinishedAsync();

        /// <summary>Opens the window of the store and ends when that is closed.</summary>
        /// <param name="purchaseId">Of our server. It travels inside the purchase: Apple's appAccountToken, Google's obfuscated account id.</param>
        Task<WindowResult> BuyAsync(string product, Guid purchaseId);

        /// <summary>Only after our server has booked it. One that is finished already, here or by the server, is no error.</summary>
        Task FinishAsync(StorePurchase purchase);
    }

    /// <summary>What the store asks for one product. Both makers give both: the words that a player reads, and the number in them.</summary>
    public sealed class StorePrice
    {
        public StorePrice(string text, decimal amount) => (Text, Amount) = (text, amount);

        /// <summary>As the store writes it, such as "5,99 \u20ac". Nothing else is ever shown as the price.</summary>
        public string Text { get; }

        /// <summary>The same as a number, 5.99. For what a part of it, or several of them, come to. 0: the store does not say it.</summary>
        public decimal Amount { get; }
    }

    public enum WindowEnd
    {
        /// <summary>Nobody knows whether it was paid, also when the store says that there is one of these already.</summary>
        Unknown = 0,
        /// <summary>Always with the purchase.</summary>
        Paid = 1,
        /// <summary>For cash or for a parent. Apple gives no purchase then, Google does.</summary>
        Waits = 2,
        /// <summary>By the player. Surely nothing was paid.</summary>
        Cancelled = 3,
        /// <summary>The store did not take the money. Surely nothing was paid.</summary>
        Declined = 4,
        /// <summary>There is no store here, nobody is signed in to it, or it does not sell this. Surely nothing was paid.</summary>
        NoStore = 5,
    }

    public sealed class WindowResult
    {
        public WindowResult(WindowEnd end, StorePurchase? purchase = null) => (End, Purchase) = (end, purchase);

        public WindowEnd End { get; }
        public StorePurchase? Purchase { get; }
    }

    /// <summary>A purchase that the store has not finished. It lives in memory only: Key and Proof are secrets.</summary>
    public sealed class StorePurchase
    {
        public StorePurchase(string key, string product, string proof, Guid? purchaseId, bool waits = false) =>
            (Key, Product, Proof, PurchaseId, Waits) = (key, product, proof, purchaseId, waits);

        /// <summary>The same for the same purchase for ever: Apple's transaction id, Google's token.</summary>
        public string Key { get; }

        public string Product { get; }

        /// <summary>For our server. Apple: the signed transaction. Google: the token.</summary>
        public string Proof { get; }

        /// <summary>Ours. Null: bought outside the app, or with a code.</summary>
        public Guid? PurchaseId { get; }

        /// <summary>Not paid yet.</summary>
        public bool Waits { get; }
    }
}
