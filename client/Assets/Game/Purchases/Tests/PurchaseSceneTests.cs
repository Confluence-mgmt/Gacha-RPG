using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Game.App;
using Game.Boot.Tests;
using Game.Contracts;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.Purchases.Tests
{
    /// <summary>Needs Unity: play mode. That the feature is plugged in, with the real config and the time of the scene. The rules are tested without Unity in Logic.</summary>
    public sealed class PurchaseSceneTests
    {
        private TestPhone _phone = null!;

        [SetUp]
        public void NewPhone()
        {
            _phone = new TestPhone();
            _phone.Server
                .Change<SayCountryRequest, PrivacyInfo>("IPrivacyService/SayCountry", _ => new PrivacyInfo())
                .Change<StartPurchaseRequest, PurchaseStarted>("IPurchasesService/StartPurchase", _ => new PurchaseStarted { PurchaseId = Guid.NewGuid() })
                .Change<DeliverPurchaseRequest, PurchaseReceipt>("IPurchasesService/DeliverPurchase", _ => new PurchaseReceipt { Outcome = PurchaseOutcome.Given, Offer = "crystals_5", Crystals = 5, Finish = true });
        }

        [TearDown]
        public void RealPhoneAgain()
        {
            PurchasesFeature.UseStore(null);
            _phone.Dispose();
        }

        /// <summary>What was left unfinished arrives with the sign-in, without a tap, and then one that is bought.</summary>
        [UnityTest]
        public IEnumerator FromTheSignInToTheEnd()
        {
            var store = new OneStore();
            PurchasesFeature.UseStore(() => store);
            yield return SceneManager.LoadSceneAsync(SceneNames.Home, LoadSceneMode.Single);
            yield return Until(() => store.Finished.Count == 1, "the unfinished one");
            var flow = PurchasesFeature.Flow!;
            Assert.AreEqual(PurchaseEnd.Arrived, flow.News[0].End);
            var buying = flow.BuyAsync("crystals_5");
            yield return Until(() => buying.IsCompleted && store.Finished.Count == 2, "the bought one");
            Assert.AreEqual(PurchaseEnd.Arrived, buying.Result.End);
            CollectionAssert.Contains(AccountPlaces.All(), Path.Combine(PhoneFolder.Path, "purchases"), "Boot takes it away with the account");
        }

        private static IEnumerator Until(Func<bool> done, string step)
        {
            var end = Time.realtimeSinceStartup + 20;
            while (!done())
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail(step + " did not come in 20 seconds");
                yield return null;
            }
        }

        private sealed class OneStore : IPhoneStore
        {
            public List<string> Finished { get; } = new List<string>();
            public PurchaseStore Name => PurchaseStore.Google;
            public event Action<StorePurchase>? Came;
            public Task<string?> CountryAsync() => Task.FromResult<string?>("US");
            public Task<IReadOnlyDictionary<string, StorePrice>> PricesAsync(IReadOnlyCollection<string> products) => Task.FromResult<IReadOnlyDictionary<string, StorePrice>>(new Dictionary<string, StorePrice>());

            public Task<IReadOnlyList<StorePurchase>> UnfinishedAsync() => Task.FromResult<IReadOnlyList<StorePurchase>>(new[] { new StorePurchase("one", "crystals_5", "proof-one", null) });

            public Task<WindowResult> BuyAsync(string product, Guid purchaseId)
            {
                var purchase = new StorePurchase("two", product, "proof-two", purchaseId);
                Came?.Invoke(purchase);
                return Task.FromResult(new WindowResult(WindowEnd.Paid, purchase));
            }

            public Task FinishAsync(StorePurchase purchase)
            {
                Finished.Add(purchase.Key);
                return Task.CompletedTask;
            }
        }
    }
}
