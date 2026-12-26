using System;
using System.Collections;
using System.Linq;
using Game.App;
using Game.Boot.Tests;
using Game.Menu;
using Game.UiKit;
using Game.UiKit.Tests;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Game.Home.Tests
{
    /// <summary>Needs Unity: play mode. The real scenes, from the start of the app, with a stand-in for the network and the secure storage.</summary>
    public sealed class HomeSceneTests
    {
        private TestPhone _phone = null!;
        private IDisposable? _places;

        [SetUp]
        public void NewPhone() => _phone = new TestPhone();

        [TearDown]
        public void RealPhoneAgain()
        {
            _places?.Dispose();
            _places = null;
            _phone.Dispose();
        }

        /// <summary>The same table as without Unity (ScreenshotTests).</summary>
        [UnityTest]
        public IEnumerator HomeStandsAsInTheTable()
        {
            _places = MenuPlaces.Only(ScreenshotTests.Everything());
            MenuPlaces.AddBanners("Shop", _ => new[] { new MenuBanner("Items", "The Reed Market") });
            foreach (var glass in TestGlass.All)
            {
                TestGlass.Phone(glass);
                yield return SceneManager.LoadSceneAsync(SceneNames.Home, LoadSceneMode.Single);
                yield return null;
                var frame = Frame();
                var paper = new TestGlass(frame, glass);
                var fault = "nothing was looked at";
                yield return Until(() => (fault = Wrong(frame.Menu, glass)) == "", () => glass.Name + ": " + fault);
                paper.End();
            }
        }

        [UnityTest, Category(Captures.Category)]
        public IEnumerator HomePicture() => Captures.Of("home", OpenHome);

        [UnityTest, Category(Captures.Category)]
        public IEnumerator GiftsPicture() => Captures.Of("gifts", () => Open("Gifts", "Claim/9"));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator ItemsPicture() => Captures.Of("items", () => Open("Items", "Use/refill"));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator MissionsPicture() => Captures.Of("missions", () => Open("Missions", "Main"));

        /// <summary>Signed in, and what the server says has arrived.</summary>
        private static IEnumerator OpenHome()
        {
            yield return SceneManager.LoadSceneAsync(SceneNames.Home, LoadSceneMode.Single);
            yield return Until(() => Finger.Part("Top/Gold")?.Text == "184,250" && Finger.Part("title") == null);
            // The menus stand where the player left them, also after a new start of the scene: one glass after the other.
            yield return Go("Back", () => Finger.Part("Figure") != null);
            yield return Until(() => Finger.Part("Missions") != null);
        }

        /// <summary>part: something that is only there when the page has its answer.</summary>
        private static IEnumerator Open(string place, string part)
        {
            yield return OpenHome();
            yield return Go(place, () => Finger.Part(part) != null);
        }

        /// <summary>From the start of the app to a page, back, into the fight, and out of it again.</summary>
        [UnityTest]
        public IEnumerator OnePageAndTheFightAndBack()
        {
            yield return SceneManager.LoadSceneAsync(SceneNames.Boot, LoadSceneMode.Single);
            yield return Until(() => Finger.Part("Top/Gold")?.Text == "184,250" && Finger.Part("title") == null);
            Assert.AreEqual(SceneNames.Home, SceneManager.GetActiveScene().name);
            yield return Go("Items", () => Finger.Part("Use/refill") != null);
            yield return Until(() => Finger.Part("Figure") == null, At("Home leaves")); // for a moment both pages stand there
            yield return Go("Back", () => Finger.Part("Figure") != null);
            Assert.AreEqual(DisplayStyle.None, Frame().Menu.Q("test-fight")?.style.display.value ?? DisplayStyle.None, "it would lie over the tabs");

            yield return Go("Quests", () => SceneManager.GetActiveScene().name == SceneNames.Battle);
            yield return SceneManager.LoadSceneAsync(SceneNames.Home, LoadSceneMode.Single);
            yield return Until(() => Finger.Part("Figure") != null && Finger.Part("Top/Gold")?.Text == "184,250", At("home from the fight"));
        }

        /// <summary>
        /// As a player does it: again, if nothing happened. When a page is drawn anew, the old picture stands there for one more frame
        /// and is deaf already (Menu/Logic/Layer.cs). Run 51933794053 hit that frame.
        /// </summary>
        private static IEnumerator Go(string button, Func<bool> there) => Until(() =>
        {
            if (there()) return true;
            Finger.Tap(button);
            return false;
        }, At("after " + button));

        /// <summary>Which step waited in vain, in which scene, and what stood there.</summary>
        private static Func<string> At(string step) => () => step + ", in " + SceneManager.GetActiveScene().name + ": " + Finger.Everything();

        private static SceneFrame Frame() => UnityEngine.Object.FindObjectsByType<SceneFrame>(FindObjectsSortMode.None).Single();

        /// <summary>The first thing that does not stand where the table has it, or "".</summary>
        private static string Wrong(VisualElement menu, (string Name, int Width, int Height, int Below, int Above) glass)
        {
            if (menu.panel == null) return "no panel";
            menu.panel.Pick(Vector2.zero); // brings the layout up to date, also when the run has no screen that would do it
            foreach (var (id, left, right, top, bottom, foot) in ScreenshotTests.Table)
            {
                var part = menu.Q(id);
                if (part == null) return id + " is not there";
                var all = part.parent.worldBound;
                if (!(all.width > 0)) return "not laid out";
                var one = glass.Width / all.width;
                var at = part.worldBound;
                var side = (glass.Width - 1080) / 2f;
                var down = foot ? glass.Height - glass.Below - 1871 : glass.Above;
                var off = new[] { (at.xMin - all.xMin) * one - left - side, (at.xMax - all.xMin) * one - right - side, (at.yMin - all.yMin) * one - top - down, (at.yMax - all.yMin) * one - bottom - down };
                // 8 as without Unity, and up to 4 because Unity puts every part on whole pixels of the small window a test has.
                if (off.Any(o => Math.Abs(o) > 12)) return id + " is off by " + string.Join(", ", off);
            }
            return "";
        }

        private static IEnumerator Until(Func<bool> done, Func<string>? why = null)
        {
            var end = Time.realtimeSinceStartup + 20;
            while (!done())
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail("after 20 seconds: " + (why?.Invoke() ?? Finger.Everything()));
                yield return null;
            }
        }
    }
}
