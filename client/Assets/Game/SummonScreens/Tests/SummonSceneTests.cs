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
using UnityEngine.Rendering;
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

        /// <summary>
        /// What a player sees: the page shows the picture of the stage's camera, he himself is in it, he moves, and the next move comes. Each wait says all that tells the app from the test:
        /// it was red in the runs 53198181740 and 53212609969 because it asked "style" for the picture, and Unity's answer there knows no picture of a camera (GetStyleBackground in InlineStyleAccess.cs of its
        /// C# reference of 6000.3). What is really shown stands in "resolvedStyle".
        /// </summary>
        private static IEnumerator HePlaysHisOwnMoves()
        {
            Assert.IsTrue(StageFigures.Has("u01"), "SummonFeature says who has sheets, once at the start of the app: an earlier test took it away");
            Assert.IsFalse(StageFigures.Has("u06"));
            yield return OpenBanner();
            var menu = UnityEngine.Object.FindObjectsByType<SceneFrame>(FindObjectsSortMode.None).Single().Menu;
            VisualElement? Picture() => menu.Q("Stage/Ground")?.Q("The fight on the stage");
            RenderTexture? Shown() => Picture()?.resolvedStyle.backgroundImage.renderTexture;
            Camera? Eye() => GameObject.Find("Eye of the stage") is { } holder && holder != null ? holder.GetComponent<Camera>() : null;
            SpriteRenderer? Body() => GameObject.Find("Stage of a banner") is { } root && root != null ? root.GetComponentsInChildren<SpriteRenderer>(true).Single(r => r.name == "Body") : null;
            var (times, his, drawn) = (0, -1, -1);
            var drawings = new HashSet<Sprite>();
            string State()
            {
                var (shown, eye, body) = (Shown(), Eye(), Body());
                return $"He has sheets: {StageFigures.Has("u01")}. His camera: {(eye == null ? "not there" : $"there, drew {times} times into {Of(eye.targetTexture)}")}. " +
                    $"The stage: {menu.Q("Stage/Ground")?.layout}. Its picture: {(Picture() == null ? "not on the page" : $"on the page, {Picture()!.layout}, shows {Of(shown)}")}. " +
                    $"He: {(body == null ? "not there" : $"{(body.enabled ? "on" : "off")}, {(body.sprite == null ? "no drawing" : body.sprite.texture.name + " " + body.sprite.rect)}")}, {drawings.Count} drawings so far, {his} pixels of him, {drawn} that are not the color of the bare ground. " +
                    $"His painting: {Finger.Part("Stage/Figure")?.Art}. The move: {Finger.Part("Stage/Move")?.Text}. The page: ";
                static string Of(RenderTexture? one) => one == null ? "nothing" : $"{one.name} {one.width} x {one.height}{(one.IsCreated() ? "" : ", which is lost")}";
            }
            Func<string> Now(string step) => () => step + ". " + State() + Finger.Everything();
            void Drew(ScriptableRenderContext context, Camera camera)
            {
                if (camera.name == "Eye of the stage") times++;
            }

            RenderPipelineManager.endCameraRendering += Drew;
            yield return Steps.WithEnd(All(), () => RenderPipelineManager.endCameraRendering -= Drew);

            IEnumerator All()
            {
                yield return Go("Next", () => Finger.Part("Stage/Move")?.Text != null);
                yield return Until(() =>
                {
                    // Without a window nobody asks Unity to lay the menus out, and a stage without a size is not drawn. Whoever asks what lies at a point makes it do so: Panel.Pick in the same reference.
                    menu.panel.Pick(Vector2.zero);
                    return Shown() != null && times > 0;
                }, Now("the stage is drawn"));
                var (glass, eye, body) = (Shown()!, Eye()!, Body()!);
                Assert.That(glass.width, Is.GreaterThanOrEqualTo(1080));
                Assert.AreSame(glass, eye.targetTexture, State());
                Assert.AreEqual("clear", Finger.Part("Stage/Figure")!.Art, "no painting lies over him");
                yield return Until(() => body.enabled && ((his, drawn) = PixelsOf(body, eye)).his > 2000, Now("he himself is in the picture"));
                var first = Finger.Part("Stage/Move")!.Text;
                yield return Until(() =>
                {
                    if (body.sprite != null) drawings.Add(body.sprite);
                    return drawings.Count > 5 && Finger.Part("Stage/Move")!.Text != first;
                }, Now("he moves, and the next one comes"));
                yield return Go("Next", () => Finger.Part("Stage/Level")?.Text != null);
                yield return Until(() => Picture() == null, Now("he has left"));
                yield return Go("Back", () => Finger.Part("Banner/ba_lim") != null);
                yield return Until(() => drawings.All(s => s == null) && glass == null && GameObject.Find("Stage of a banner") == null, Now("the pictures are free again"));
            }
        }

        /// <summary>How many pixels of the stage are his: drawn once with him and once without, and nothing else changes between the two. drawn: those that the camera did not leave in its own color, so 0 is an empty stage.</summary>
        private static (int his, int drawn) PixelsOf(SpriteRenderer body, Camera eye)
        {
            var with = Seen();
            body.enabled = false;
            var without = Seen();
            body.enabled = true;
            eye.Render();
            Color32 bare = eye.backgroundColor;
            return (with.Where((one, i) => Differ(one, without[i])).Count(), with.Count(one => Differ(one, bare)));

            static bool Differ(Color32 a, Color32 b) => Math.Abs(a.r - b.r) + Math.Abs(a.g - b.g) + Math.Abs(a.b - b.b) > 12;

            Color32[] Seen()
            {
                eye.Render();
                var (glass, before) = (eye.targetTexture, RenderTexture.active);
                var copy = new Texture2D(glass.width, glass.height, TextureFormat.RGBA32, false);
                RenderTexture.active = glass;
                copy.ReadPixels(new Rect(0, 0, glass.width, glass.height), 0, 0);
                RenderTexture.active = before;
                var pixels = copy.GetPixels32();
                UnityEngine.Object.Destroy(copy);
                return pixels;
            }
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
