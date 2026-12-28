using System;
using System.Collections;
using System.Linq;
using Game.App;
using Game.BattleOverlay;
using Game.BattleView;
using Game.Boot.Tests;
using Game.UiKit;
using Game.UiKit.Tests;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.TestBuild.Tests
{
    /// <summary>Needs Unity: play mode. The start screen of a test build on a phone that finds no server, and the way into the fight and out of it.</summary>
    public sealed class TestBuildSceneTests
    {
        private TestPhone _phone = null!;

        [SetUp]
        public void NewPhone()
        {
            _phone = new TestPhone();
            _phone.Server.Offline = true;
            TestBuildFeature.IsOn = true;
        }

        [TearDown]
        public void RealPhoneAgain()
        {
            TestBuildFeature.IsOn = false;
            _phone.Dispose();
        }

        [UnityTest]
        public IEnumerator AFightWithoutAServerAndBack()
        {
            yield return SceneManager.LoadSceneAsync(SceneNames.Boot, LoadSceneMode.Single);
            yield return Until(() => Shown("box") == "No connection" && Shown(OfferLayout.Fight) == "Play a fight", "the start screen");
            Assert.AreEqual("Retry", Shown("retry"));
            StringAssert.StartsWith("v" + Application.version + " · ", Shown(OfferLayout.Build));

            yield return Go(OfferLayout.Fight, () => Overlay() != null, "the fight");
            var screen = Battle()!;
            Assert.AreEqual("u01", screen.Fight!.Figures[0].Id, "Kaeda");
            Assert.IsTrue(screen.Fight.Figures.Any(f => f.IsGiant), "a boss");
            screen.Fight.SkipMoment();
            var tick = screen.Fight.State.Tick;
            yield return Until(() => screen.Fight.State.Tick > tick + 30, "a second of the fight");

            screen.Pause();
            yield return Go(Pages.Leave, () => SceneManager.GetActiveScene().name == SceneNames.Home, "out of it");
            yield return Until(() => Shown("box") == "No connection" && Shown(OfferLayout.Fight) != null, "the start screen again");
            Assert.AreEqual(SceneNames.Home, SceneManager.GetActiveScene().name);
            yield return Go(OfferLayout.Fight, () => Overlay() != null, "a second fight");
            Assert.AreEqual(SceneNames.Battle, SceneManager.GetActiveScene().name, "Home leads to the fight too");
        }

        [UnityTest]
        public IEnumerator WithAServerItGoesHome()
        {
            _phone.Server.Offline = false;
            yield return SceneManager.LoadSceneAsync(SceneNames.Boot, LoadSceneMode.Single);
            yield return Until(() => Shown("Top/Rank") == "Rank 42" && Shown("title") == null && Shown(OfferLayout.Fight) == null, "Home without the offer");
        }

        /// <summary>Choosing one would leave the stand-in for the real network, so this goes back. What a choice does: OfferLayoutTests and HouseServerTests.</summary>
        [UnityTest]
        public IEnumerator TheServerCanBeAskedFor()
        {
            yield return SceneManager.LoadSceneAsync(SceneNames.Boot, LoadSceneMode.Single);
            yield return Until(() => Shown(OfferLayout.Server) == "Server address", "the start screen");
            yield return Go(OfferLayout.Server, () => Shown(ServerPage.Go) == "Connect", "the page for the address");
            Assert.AreEqual("BlueStacks on this computer", Shown(ServerPage.Emulator));
            yield return Go(ServerPage.Back, () => Shown(ServerPage.Go) == null, "back");
            Assert.AreEqual("No connection", Shown("box"));
        }

        [UnityTest]
        public IEnumerator WhereItIsOffNobodySeesIt()
        {
            TestBuildFeature.IsOn = false;
            yield return SceneManager.LoadSceneAsync(SceneNames.Boot, LoadSceneMode.Single);
            yield return Until(() => Shown("box") == "No connection", "the start screen");
            for (var i = 0; i < 10; i++) yield return null;
            Assert.IsNull(Shown(OfferLayout.Fight));
        }

        private static BattleScreen? Battle() => UnityEngine.Object.FindObjectsByType<BattleScreen>(FindObjectsSortMode.None).FirstOrDefault();

        /// <summary>Null until the fight is loaded and has its controls.</summary>
        private static Overlay? Overlay() => UnityEngine.Object.FindObjectsByType<OverlayScreen>(FindObjectsSortMode.None).FirstOrDefault()?.Overlay;

        /// <summary>As a player does it: again only after a second without any effect.</summary>
        private static IEnumerator Go(string button, Func<bool> done, string step)
        {
            var again = 0f;
            return Until(() =>
            {
                if (done()) return true;
                if (Time.realtimeSinceStartup >= again && Finger.Tap(button)) again = Time.realtimeSinceStartup + 1;
                return false;
            }, step + " after " + button);
        }

        private static string? Shown(string id) => Finger.Part(id)?.Text;

        private static IEnumerator Until(Func<bool> done, string step)
        {
            var end = Time.realtimeSinceStartup + 30;
            while (!done())
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail(step + " did not come in 30 seconds: " + Finger.Everything());
                yield return null;
            }
        }
    }
}
