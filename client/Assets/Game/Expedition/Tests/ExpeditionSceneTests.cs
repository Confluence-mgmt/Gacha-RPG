using System;
using System.Collections;
using Game.App;
using Game.Boot.Tests;
using Game.UiKit.Tests;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.Expedition.Tests
{
    /// <summary>Needs Unity: play mode. The real Home scene with a stand-in for the network. The rules are tested without Unity in Logic.</summary>
    public sealed class ExpeditionSceneTests
    {
        private TestPhone _phone = null!;

        [SetUp]
        public void NewPhone()
        {
            _phone = new TestPhone();
            var server = new FakeExpedition(_phone.Player);
            server.Away("gate", 2.5, 101);
            server.Away("harbor", 2.3, 102, 104);
            server["tree"].Open = false;
        }

        [TearDown]
        public void RealPhoneAgain()
        {
            _phone.Dispose();
        }

        /// <summary>By its round button on Home, which comes as soon as the server has said that a way is open.</summary>
        [UnityTest, Category(Captures.Category)]
        public IEnumerator ExpeditionPicture() => Captures.Of("expedition", () => Open("Open/0", "Expedition"));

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
