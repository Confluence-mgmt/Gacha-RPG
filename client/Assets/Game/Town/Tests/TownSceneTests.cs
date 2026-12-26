using System;
using System.Collections;
using Game.App;
using Game.Boot.Tests;
using Game.ShopScreens.Tests;
using Game.UiKit.Tests;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.Town.Tests
{
    /// <summary>Needs Unity: play mode. The real Home scene with a stand-in for the network. The rules are tested without Unity in Logic.</summary>
    public sealed class TownSceneTests
    {
        private TestPhone _phone = null!;

        [SetUp]
        public void NewPhone()
        {
            _phone = new TestPhone();
            _phone.Player.WithForge();
            _phone.Player.WithShops();
        }

        [TearDown]
        public void RealPhoneAgain()
        {
            _phone.Dispose();
        }

        [UnityTest, Category(Captures.Category)]
        public IEnumerator TownPicture() => Captures.Of("town", () => Open("House/Forge", "Town"));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator ForgePicture() => Captures.Of("forge", () => Open("Recipe/0", "Town", "House/Forge"));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator AlchemistPicture() => Captures.Of("alchemist", () => Open("Line/0", "Town", "House/Alchemist"));

        /// <summary>Signed in and at Home, then through these buttons, and there when the last one is. The menus stand where the glass before left them.</summary>
        private static IEnumerator Open(string there, params string[] taps)
        {
            yield return SceneManager.LoadSceneAsync(SceneNames.Home, LoadSceneMode.Single);
            yield return Until(() => Finger.Part("Tabs/Home") != null && Finger.Part("title") == null, "the menus");
            yield return Go("Tabs/Home", "Figure");
            yield return Until(() => Finger.Part("Top/Gold")?.Text == "184,250", "the player");
            for (var i = 0; i < taps.Length; i++) yield return Go(taps[i], i + 1 < taps.Length ? taps[i + 1] : there);
        }

        /// <summary>
        /// As a player does it: again, if nothing happened, because a page that is drawn anew is deaf for one frame. Not with every
        /// frame: an arrow would turn on and on, and a switch back again.
        /// </summary>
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
