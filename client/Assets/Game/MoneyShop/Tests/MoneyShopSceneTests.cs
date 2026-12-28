using System;
using System.Collections;
using Game.App;
using Game.Boot.Tests;
using Game.MoneyPages.Tests;
using Game.UiKit.Tests;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.MoneyShop.Tests
{
    /// <summary>Needs Unity: play mode. The real Home scene with a stand-in for the network and the store. The rules are tested without Unity in Logic.</summary>
    public sealed class MoneyShopSceneTests
    {
        private TestPhone _phone = null!;
        private MoneyCalls _money = null!;

        [SetUp]
        public void NewPhone()
        {
            _phone = new TestPhone();
            _money = new MoneyCalls(_phone.Player.Server);
            _ = new FakePacks(_phone.Player);
            MoneyKeeper.Forget();
        }

        [TearDown]
        public void RealPhoneAgain()
        {
            MoneyKeeper.Forget();
            _money.Dispose();
            _phone.Dispose();
        }

        [UnityTest, Category(Captures.Category)]
        public IEnumerator MoneyShopPicture() => Captures.Of("money-shop", () => Open("Pack/crystals_13", "Top/More"));

        /// <summary>The window before the store, with the price of the store on its button. No picture of its own: their time is short, and MoneyShopTests.TextsFit measures it.</summary>
        [UnityTest]
        public IEnumerator TheWindowHasThePriceOfTheStore()
        {
            yield return Open("Buy", "Top/More", "Pack/crystals_13");
            Assert.AreEqual("5,99 \u20ac", Finger.Part("Buy")!.Text2);
        }

        /// <summary>Signed in and at Home, then through these buttons, and there when the last one is.</summary>
        private static IEnumerator Open(string there, params string[] taps)
        {
            yield return SceneManager.LoadSceneAsync(SceneNames.Home, LoadSceneMode.Single);
            yield return Until(() => Finger.Part("Tabs/Home") != null && Finger.Part("title") == null, "the menus");
            yield return Go("Tabs/Home", "Figure");
            for (var i = 0; i < taps.Length; i++) yield return Go(taps[i], i + 1 < taps.Length ? taps[i + 1] : there);
        }

        /// <summary>Again, if nothing happened: a page that is drawn anew is deaf for one frame, and the way to the shop comes only with the offers.</summary>
        private static IEnumerator Go(string button, string there)
        {
            var again = 0f;
            return Until(() =>
            {
                if (Finger.Part(there) != null) return true;
                if (Time.realtimeSinceStartup >= again && Finger.Tap(button)) again = Time.realtimeSinceStartup + 1;
                return false;
            }, there + " after " + button);
        }

        private static IEnumerator Until(Func<bool> done, string step)
        {
            var end = Time.realtimeSinceStartup + 20;
            while (!done())
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail(step + " did not come in 20 seconds: " + Finger.Everything());
                yield return null;
            }
        }
    }
}
