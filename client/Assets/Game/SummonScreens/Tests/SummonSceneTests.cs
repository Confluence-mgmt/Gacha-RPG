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

        /// <summary>A hero with score sheets plays his own moves on the stage, drawn by a camera of its own, and leaves nothing behind.</summary>
        [UnityTest]
        public IEnumerator AHeroWithSheetsPlaysHisOwnMoves() => WhereNothingDraws(HePlaysHisOwnMoves());

        /// <summary>
        /// Without a graphics device the camera of the stage has no glass to draw on, and Unity says so as an error with each picture, which would fail the test. That one sentence may come there, and no other error.
        /// </summary>
        private static IEnumerator WhereNothingDraws(IEnumerator all)
        {
            if (TestGlass.CanDraw)
            {
                yield return all;
                yield break;
            }
            var others = new List<string>();
            void Hear(string text, string stack, LogType type)
            {
                if (type is LogType.Error or LogType.Exception or LogType.Assert && !text.StartsWith("RenderTexture.Create failed", StringComparison.Ordinal)) others.Add(text);
            }
            Application.logMessageReceived += Hear;
            LogAssert.ignoreFailingMessages = true;
            yield return Steps.WithEnd(all, () =>
            {
                LogAssert.ignoreFailingMessages = false;
                Application.logMessageReceived -= Hear;
                CollectionAssert.IsEmpty(others, "errors that have nothing to do with the missing device");
            });
        }

        private static IEnumerator HePlaysHisOwnMoves()
        {
            Assert.IsTrue(StageFigures.Has("u01"), "SummonFeature says who has sheets, once at the start of the app: an earlier test took it away");
            Assert.IsFalse(StageFigures.Has("u06"));
            yield return OpenBanner();
            var menu = UnityEngine.Object.FindObjectsByType<SceneFrame>(FindObjectsSortMode.None).Single().Menu;
            VisualElement? Picture() => menu.Q("Stage/Ground")?.Q("The fight on the stage");
            yield return Go("Next", () => Finger.Part("Stage/Move")?.Text != null);
            yield return Until(() => Picture()?.style.backgroundImage.value.renderTexture != null, At("the stage is drawn"));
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
