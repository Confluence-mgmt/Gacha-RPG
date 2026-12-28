using System;
using System.Collections;
using Game.App;
using Game.Boot.Tests;
using Game.Contracts;
using Game.UiKit.Tests;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.MoneyPages.Tests
{
    /// <summary>Needs Unity: play mode. The real Home scene with a stand-in for the network and the store. The rules are tested without Unity in Logic.</summary>
    public sealed class MoneySceneTests
    {
        private TestPhone _phone = null!;
        private MoneyCalls _money = null!;

        [SetUp]
        public void NewPhone()
        {
            _phone = new TestPhone();
            _money = new MoneyCalls(_phone.Player.Server);
            _money.Has(MyPurchaseState.Waiting);
            _money.Has(MyPurchaseState.Given, p => (p.Crystals, p.WasDouble) = (26, true));
            _money.Has(MyPurchaseState.Held);
            _money.Has(MyPurchaseState.Given, p => (p.Refund, p.RefundedCrystals) = (MyRefund.All, 13));
        }

        [TearDown]
        public void RealPhoneAgain()
        {
            _money.Dispose();
            _phone.Dispose();
        }

        /// <summary>
        /// Both are in the menu and stand there. MoneyPictureTests measures the pages in every state and makes the pieces for the preview.
        /// </summary>
        [UnityTest]
        public IEnumerator BothPagesOpen()
        {
            yield return Open("Change", "Tabs/Menu", "Column/SpendingLimit");
            Assert.AreEqual("$30.02", Finger.Part("Month/Left")!.Text);
            yield return Open("Purchase/0", "Tabs/Menu", "Column/Purchases");
            Assert.AreEqual("+26", Finger.Part("Purchase/1")!.Text3);
        }

        [UnityTest, Category(Captures.Category)]
        public IEnumerator LimitPicture() => Captures.Of("spending-limit", () => Open("Change", "Tabs/Menu", "Column/SpendingLimit"));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator PurchasesPicture() => Captures.Of("my-purchases", () => Open("Purchase/0", "Tabs/Menu", "Column/Purchases"));

        /// <summary>Signed in and at Home, then through these buttons, and there when the last one is.</summary>
        private static IEnumerator Open(string there, params string[] taps)
        {
            yield return SceneManager.LoadSceneAsync(SceneNames.Home, LoadSceneMode.Single);
            yield return Until(() => Finger.Part("Tabs/Home") != null && Finger.Part("title") == null, "the menus");
            yield return Go("Tabs/Home", "Figure");
            for (var i = 0; i < taps.Length; i++) yield return Go(taps[i], i + 1 < taps.Length ? taps[i + 1] : there);
        }

        /// <summary>Again, if nothing happened: a page that is drawn anew is deaf for one frame.</summary>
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
