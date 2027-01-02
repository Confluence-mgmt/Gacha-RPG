using System;
using System.Collections;
using System.Linq;
using Game.App;
using Game.Boot.Tests;
using Game.Menu;
using Game.TestBuild;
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
            TestBuildFeature.IsOn = false;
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
        public IEnumerator HomePicture()
        {
            _phone.Player.WithADay();
            return Captures.Of("home", OpenHomeOfADay);
        }

        /// <summary>The normal state: banner, card of the event and mail are there, and only then the picture is made.</summary>
        private static IEnumerator OpenHomeOfADay()
        {
            yield return OpenHome();
            yield return Until(() => Finger.Part("Banner") != null && Finger.Part("Event") != null);
        }

        [UnityTest, Category(Captures.Category)]
        public IEnumerator GiftsPicture() => Captures.Of("gifts", () => Open("Gifts", "Claim/9"));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator ItemsPicture() => Captures.Of("items", () => Open("Items", "Use/refill"));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator MissionsPicture() => Captures.Of("missions", () => Open("Missions", "Main"));

        /// <summary>What somebody sees first in a test build. It stands here because a test assembly of its own would cost one more start of Unity.</summary>
        [UnityTest, Category(Captures.Category)]
        public IEnumerator TestBuildPicture() => Captures.Of("test-build-start", OpenTestBuild);

        private IEnumerator OpenTestBuild()
        {
            _phone.Server.Offline = true;
            _phone.CloseTheApp();
            TestBuildFeature.IsOn = true;
            yield return SceneManager.LoadSceneAsync(SceneNames.Boot, LoadSceneMode.Single);
            yield return Until(() => Finger.Part("box")?.Text == "No connection" && Finger.Part(OfferLayout.Fight) != null);
        }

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

        /// <summary>From the start of the app to a page and back. Into the fight and out of it: QuestSceneTests.FromHomeIntoTheFightAndBack.</summary>
        [UnityTest]
        public IEnumerator OnePageAndBack()
        {
            yield return SceneManager.LoadSceneAsync(SceneNames.Boot, LoadSceneMode.Single);
            yield return Until(() => Finger.Part("Top/Gold")?.Text == "184,250" && Finger.Part("title") == null);
            Assert.AreEqual(SceneNames.Home, SceneManager.GetActiveScene().name);
            yield return Go("Items", () => Finger.Part("Use/refill") != null);
            yield return Until(() => Finger.Part("Figure") == null, At("Home leaves")); // for a moment both pages stand there
            yield return Go("Back", () => Finger.Part("Figure") != null);
            // As in a build for the store, where the code of it is not even there: TestBuildTests.
            Assert.IsFalse(TestBuildFeature.IsOn);
            Assert.IsNull(Finger.Part(OfferLayout.Fight), "it would lie over the tabs");
        }

        /// <summary>
        /// Real events of a finger on the real Home, for twelve seconds of its slides: down, one to eight pictures later up, and each of them is one tap. 4 of 35 were lost (T-278), because the page was opened
        /// anew under the finger. A slide does not do that any more; here the figure is tapped in between, whose band comes and goes, and that does. Only Unity shows that the element of the new page
        /// really gets what the finger does.
        /// </summary>
        [UnityTest]
        public IEnumerator NoPressIsLostWhileHomeSlides()
        {
            var taps = 0;
            _places = MenuPlaces.Only(ScreenshotTests.Everything().Where(p => p.Id != "Quests").Append(new MenuPlace("Quests", _ => taps++)).ToArray());
            MenuPlaces.AddBanners("Shop", _ => new[] { new MenuBanner("Items", "One"), new MenuBanner("Items", "Two") });
            yield return OpenHome();
            for (var end = Time.realtimeSinceStartup + .5f; Time.realtimeSinceStartup < end;) yield return null; // what has only just come takes no tap (Haste)
            int presses = 0, changed = 0;
            for (var end = Time.realtimeSinceStartup + 14; Time.realtimeSinceStartup < end; presses++)
            {
                if (Finger.Part("Band") == null) Finger.Tap("Figure"); // it goes after 2.5 seconds, and comes again
                var (menu, before) = (Frame().Menu, taps);
                var place = Button(menu, presses);
                Send<PointerDownEvent>(menu, place.worldBound.center, EventType.MouseDown);
                for (var i = 0; i < 1 + presses % 8; i++)
                {
                    yield return null;
                    Button(menu, presses); // in each picture it is there, whatever the page does
                }
                if (place.panel == null) changed++;
                Send<PointerUpEvent>(menu, Button(menu, presses).worldBound.center, EventType.MouseUp);
                yield return null;
                yield return null;
                Assert.AreEqual(before + 1, taps, $"press {presses}, the page was {(place.panel == null ? "" : "not ")}opened anew");
            }
            Assert.GreaterOrEqual(changed, 3, $"of {presses}: or it proves nothing");
        }

        /// <summary>
        /// Where a finger presses Quests now, on the page that lies in front. The plate of a button is a picture with the very name of the button, and no finger finds that one: whoever takes the last
        /// element called "Quests" has the plate (run 53261739801). A picture without the button would be a lost tap, so there is no waiting for it.
        /// </summary>
        private static VisualElement Button(VisualElement menu, int press)
        {
            menu.panel.Pick(Vector2.zero); // brings the layout up to date, also when the run has no screen that would do it
            var place = menu.Query("Quests").ToList().Select(q => q.Children().FirstOrDefault(c => c.name == "Touch")).LastOrDefault(t => t != null);
            Assert.IsNotNull(place, $"press {press}: a picture in which no finger finds the button");
            Assert.Greater(place!.worldBound.width, 0, $"press {press}: it is not laid out");
            return place;
        }

        private static void Send<T>(VisualElement menu, Vector2 at, EventType what) where T : PointerEventBase<T>, new()
        {
            using var e = PointerEventBase<T>.GetPooled(new UnityEngine.Event { type = what, mousePosition = at, button = 0, clickCount = 1 });
            menu.panel.visualTree.SendEvent(e);
        }

        /// <summary>
        /// As a player does it: again, if nothing happened. When a page is drawn anew, the old picture stands there for one more frame
        /// and Finger.Tap does not find it (run 51933794053). A real finger is heard there too: NoPressIsLostWhileHomeSlides.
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
