using System;
using System.Collections;
using Game.App;
using Game.Boot.Tests;
using Game.UiKit.Tests;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.ShopScreens.Tests
{
    /// <summary>Needs Unity: play mode. The real Home scene with a stand-in for the network. The rules are tested without Unity in Logic.</summary>
    public sealed class ShopSceneTests
    {
        private TestPhone _phone = null!;

        [SetUp]
        public void NewPhone()
        {
            _phone = new TestPhone();
            _phone.Player.WithShops();
        }

        [TearDown]
        public void RealPhoneAgain()
        {
            _phone.Dispose();
        }

        [UnityTest, Category(Captures.Category)]
        public IEnumerator ShopPicture() => Captures.Of("shop", () => Open("Offer/sh_market/market_pack", "Tabs/Shop"));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator ShopBuyPicture() => Captures.Of("shop-buy", () => Open("Buy", "Tabs/Shop", "Offer/sh_market/market_pack"));

        /// <summary>Signed in and at Home, then through these buttons, and there when the last one is.</summary>
        private static IEnumerator Open(string there, params string[] taps)
        {
            yield return SceneManager.LoadSceneAsync(SceneNames.Home, LoadSceneMode.Single);
            yield return Until(() => Finger.Part("Top/Gold")?.Text == "184,250" && Finger.Part("Figure") != null && Finger.Part("title") == null);
            foreach (var tap in taps) yield return Until(() => Finger.Tap(tap));
            yield return Until(() => Finger.Part(there) != null);
        }

        private static IEnumerator Until(Func<bool> done)
        {
            var end = Time.realtimeSinceStartup + 20;
            while (!done())
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail("after 20 seconds: " + Finger.Everything());
                yield return null;
            }
        }
    }
}
