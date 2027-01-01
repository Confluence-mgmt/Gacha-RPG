using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.App;
using Game.Boot.Tests;
using Game.Comfort;
using Game.Contracts;
using Game.Menu;
using Game.UiKit.Tests;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Game.SummonScreens.Tests
{
    /// <summary>Needs Unity: play mode. The summon tab in the real Home scene, with a stand-in for the network.</summary>
    public sealed class SummonSceneTests
    {
        /// <summary>For tools/ui: it is one element for the banner and one for the words, and they are meant to touch.</summary>
        private const string EndsOnTheEdge = "[{\"check\": \"overlap\", \"id\": \"Banner/*\", \"with\": \"Ends/*\", \"reason\": \"the end stands on the edge of the smaller banners, as measured in the recording\"}]";

        private TestPhone _phone = null!;
        private FakeSummon _summon = null!;
        private string _folder = "";
        private IDisposable? _places;

        [SetUp]
        public void NewPhone()
        {
            _phone = new TestPhone();
            _summon = new FakeSummon(_phone.Player);
            _folder = Path.Combine(Application.temporaryCachePath, "pulls-" + Guid.NewGuid().ToString("N"));
            // As new, effects at their loudest: whatever is stored on this machine does not count.
            GameComfort.Use(new ComfortSettings(_folder + "-comfort.json", Assert.Fail));
            _places = MenuPlaces.Only(SummonPlaces.All(new PullMemory(_folder, Assert.Fail)).Prepend(MenuPlaces.Find(MenuFrame.Home)!).ToArray());
        }

        [TearDown]
        public void RealPhoneAgain()
        {
            _places?.Dispose();
            _places = null;
            GameComfort.Use(null);
            _phone.Dispose();
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        [UnityTest, Category(Captures.Category)]
        public IEnumerator SummonPicture() => Captures.Of("summon", OpenList, exceptions: EndsOnTheEdge);

        [UnityTest, Category(Captures.Category)]
        public IEnumerator BannerPicture() => Captures.Of("banner", () => OpenBanner());

        [UnityTest, Category(Captures.Category)]
        public IEnumerator ChancesPicture() => Captures.Of("chances", () => After("Details", "Line/0"));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator PricePicture() => Captures.Of("summon-price", () => After("Multi", "Yes"));

        [UnityTest, Category(Captures.Category)]
        public IEnumerator PortalPicture() => Captures.Of("portal", OpenPortal);

        /// <summary>The portal opens by a real finger's tap, is heard, and shows what came, in the real scene.</summary>
        [UnityTest]
        public IEnumerator FromTheTabToTheResult()
        {
            Assert.IsNotNull(RevealPopUp.Opened, "SummonFeature gives the portal its sound once, at the start of the app: an earlier test took it away");
            _summon.Next.Enqueue(FakeSummon.One("u02", SummonTier.Star4));
            yield return OpenBanner();
            yield return Go("Single", () => Finger.Part("Yes") != null);
            yield return Go("Yes", () => Finger.Part("Open") != null);
            yield return Go("Open", () => GameObject.Find("Portal sound") != null);
            yield return Until(() => Finger.Part("Card/1") != null, At("what came"));
            Assert.AreEqual(1, _summon.Done.Count);
            yield return Go("Close", () => Finger.Part("Card/1") == null && Finger.Part("Single") != null);
            yield return Until(() => Directory.GetFiles(_folder).Length == 0, At("the pull was seen"));
        }

        /// <summary>
        /// A hero with score sheets plays his own moves on the stage, drawn by a camera of its own, and leaves nothing behind. It needs a graphics device, so it runs in the step that makes
        /// the pictures: without one Unity itself breaks off as soon as that camera draws (runs 53144817603 and 53160447976).
        /// </summary>
        [UnityTest, Category(Captures.Category)]
        public IEnumerator AHeroWithSheetsPlaysHisOwnMoves()
        {
            Captures.MustDrawWhereAsked();
            if (TestGlass.CanDraw) yield return HePlaysHisOwnMoves();
        }

        /// <summary>Where nothing can draw he stands there as his painting, and no camera is asked.</summary>
        [UnityTest]
        public IEnumerator WhereNothingCanDrawHeIsHisPainting()
        {
            if (TestGlass.CanDraw) yield break; // AHeroWithSheetsPlaysHisOwnMoves
            Assert.IsNotNull(Resources.Load<TextAsset>("Motion/u01/motion"), "he has sheets");
            Assert.IsFalse(StageFigures.Has("u01"));
            yield return OpenBanner();
            yield return Go("Next", () => Finger.Part("Stage/Move")?.Text != null);
            for (var i = 0; i < 30; i++) yield return null;
            Assert.IsNull(GameObject.Find("Eye of the stage"));
            StringAssert.Contains("u01", Finger.Part("Stage/Figure")!.Art);
        }

        private static IEnumerator HePlaysHisOwnMoves()
        {
            Assert.IsTrue(StageFigures.Has("u01"), "SummonFeature says who has sheets, once at the start of the app: an earlier test took it away");
            Assert.IsFalse(StageFigures.Has("u06"));
            yield return OpenBanner();
            var menu = UnityEngine.Object.FindObjectsByType<SceneFrame>(FindObjectsSortMode.None).Single().Menu;
            VisualElement? Picture() => menu.Q("Stage/Ground")?.Q("The fight on the stage");
            yield return Go("Next", () => Finger.Part("Stage/Move")?.Text != null);
            // Where Unity draws and has no window it never lays the menus out by itself, and a stage without a size is not drawn (run 53198181740). Whoever asks what lies at a point makes it do so:
            // Panel.Pick calls ValidateLayout, in Unity's C# reference of 6000.3.
            yield return Until(() =>
            {
                menu.panel.Pick(Vector2.zero);
                return Picture()?.style.backgroundImage.value.renderTexture != null;
            }, () => At("the stage is drawn")() + $"; the stage is {menu.Q("Stage/Ground")?.layout}, his camera is {(GameObject.Find("Eye of the stage") == null ? "not there" : "there")}");
            var glass = Picture()!.style.backgroundImage.value.renderTexture;
            Assert.That(glass.width, Is.GreaterThanOrEqualTo(1080));
            var eye = GameObject.Find("Eye of the stage").GetComponent<Camera>();
            Assert.AreSame(glass, eye.targetTexture);
            var drawings = new HashSet<Sprite>();
            var body = GameObject.Find("Stage of a banner").GetComponentsInChildren<SpriteRenderer>(true).Single(r => r.name == "Body");
            var first = Finger.Part("Stage/Move")!.Text;
            yield return Until(() =>
            {
                if (body.sprite != null) drawings.Add(body.sprite);
                return drawings.Count > 5 && Finger.Part("Stage/Move")!.Text != first;
            }, At("he moves, and the next one comes"));
            yield return Go("Next", () => Finger.Part("Stage/Level")?.Text != null);
            yield return Until(() => Picture() == null, At("he has left"));
            yield return Go("Back", () => Finger.Part("Banner/ba_lim") != null);
            yield return Until(() => drawings.All(s => s == null) && glass == null && GameObject.Find("Stage of a banner") == null, At("the pictures are free again"));
        }

        /// <summary>The menus stand where the player left them, also after a new start of the scene: so Home first, then the tab.</summary>
        private static IEnumerator OpenList()
        {
            yield return SceneManager.LoadSceneAsync(SceneNames.Home, LoadSceneMode.Single);
            yield return Until(() => Finger.Part("Top/Gold")?.Text == "184,250" && Finger.Part("title") == null, At("the start"));
            yield return Until(() =>
            {
                if (Finger.Part("Figure") != null) return true;
                if (!Finger.Tap("Close")) Finger.Tap("Tabs/Home");
                return false;
            }, At("home"));
            yield return Go("Tabs/Summon", () => Finger.Part("Banner/ba_lim") != null);
        }

        private static IEnumerator OpenBanner()
        {
            yield return OpenList();
            yield return Go("Banner/ba_lim", () => Finger.Part("Dots") != null);
        }

        private static IEnumerator After(string tap, string part)
        {
            yield return OpenBanner();
            yield return Go(tap, () => Finger.Part(part) != null);
        }

        private static IEnumerator OpenPortal()
        {
            yield return After("Single", "Yes");
            yield return Go("Yes", () => Finger.Part("Open") != null);
        }

        /// <summary>
        /// As a player does it: again, if nothing happened. When a page is drawn anew, the old picture stands there for one more frame
        /// and is deaf already (Menu/Logic/Layer.cs). Not with every frame: an arrow would turn on and on, and nothing would ever stand.
        /// </summary>
        private static IEnumerator Go(string button, Func<bool> there)
        {
            var again = 0f;
            return Until(() =>
            {
                if (there()) return true;
                if (Time.realtimeSinceStartup >= again && Finger.Tap(button)) again = Time.realtimeSinceStartup + 1;
                return false;
            }, At("after " + button));
        }

        private static Func<string> At(string step) => () => step + ": " + Finger.Everything();

        private static IEnumerator Until(Func<bool> done, Func<string> what)
        {
            var end = Time.realtimeSinceStartup + 20;
            while (!done())
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail("20 seconds: " + what());
                yield return null;
            }
        }
    }
}
