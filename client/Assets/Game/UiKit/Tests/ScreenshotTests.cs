using System;
using System.Collections;
using System.IO;
using System.Linq;
using Game.App;
using Game.UiKit.ArtLab;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Game.UiKit.Tests
{
    /// <summary>
    /// Needs Unity: play mode. Puts up every page of the gallery and the sample screens on three kinds of glass and writes them down
    /// for tools/ui, into client/Build/captures. A machine that cannot draw (-nographics) still proves that they are built and
    /// where everything is, and writes layout.json alone.
    /// </summary>
    public sealed class ScreenshotTests
    {
        private static readonly (string Name, int Width, int Height, int Below, int Above)[] Glasses =
        {
            ("tall", 1080, 2340, 100, 140),
            ("small", 1080, 1920, 24, 48),
            ("tablet", 1440, 1920, 24, 48),
        };

        private static bool CanDraw => SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null;

        [TearDown]
        public void RealPhoneAgain() => SafeArea.Phone = null;

        [UnityTest]
        public IEnumerator Gallery()
        {
            foreach (var glass in Glasses)
            {
                var lab = new Lab(glass);
                yield return lab.Start();
                foreach (var page in GalleryFeature.Pages())
                {
                    yield return lab.Open(page, GalleryFeature.SystemOf(page), Look.Plain);
                    var layout = JObject.Parse(lab.Screen.Describe(null, null));
                    Assert.AreEqual(glass.Width, (float)layout["canvas"]![0]!, 1f, glass.Name);
                    Assert.AreEqual(glass.Height, (float)layout["canvas"]![1]!, 1f, glass.Name);
                    Assert.AreEqual(glass.Above, (float)layout["safe"]![1]!, 1f, glass.Name);
                    foreach (var word in layout["elements"]!.Where(e => (string)e["kind"]! == "text"))
                        Assert.IsNotEmpty(word["lines"]!, page.Name + ": no ink: " + word["id"]);
                    yield return Write(lab, Path.Combine("Build", "captures", page.Name, glass.Name + "-normal"));
                }
                lab.End();
            }
        }

        /// <summary>The same page in both UI systems and in another look: the same parts in the same places.</summary>
        [UnityTest]
        public IEnumerator BothSystemsAndAnotherLook()
        {
            var lab = new Lab(Glasses[0]);
            yield return lab.Start();
            foreach (var page in new[] { GalleryFeature.Pages()[0], GalleryFeature.Pages().Single(p => p.Name == "stages") })
            {
                string[]? before = null;
                foreach (var system in new[] { KitSystem.Menu, KitSystem.Battle })
                    foreach (var look in new[] { Look.Plain, "Tiny" })
                    {
                        yield return lab.Open(page, system, look);
                        var places = JObject.Parse(lab.Screen.Describe(null, null))["elements"]!.Select(e => e["id"] + " " + e["rect"]).ToArray();
                        if (before != null) CollectionAssert.AreEqual(before, places, page.Name + " " + system + " " + look);
                        before = places;
                        if (look == "Tiny" && CanDraw) yield return Write(lab, Path.Combine("Build", "captures-tiny", page.Name + "-" + system, "tall-normal"));
                    }
            }
            lab.End();
        }

        [UnityTest]
        public IEnumerator APartAnswersAndChanges()
        {
            var lab = new Lab(Glasses[0]);
            yield return lab.Start();
            foreach (var system in new[] { KitSystem.Menu, KitSystem.Battle })
            {
                yield return lab.Open(GalleryFeature.Pages().Single(p => p.Name == "home"), system, Look.Plain);
                var screen = lab.Screen;
                var tapped = "";
                screen.Tapped += id => tapped = id;
                Assert.IsTrue(screen.Press("Quests"));
                screen.Now += 100;
                screen.Release("Quests");
                Assert.AreEqual("Quests", tapped);
                screen.Change("Quests", e => e.State = State.Loading);
                Assert.IsFalse(screen.Press("Quests"), "it is not there yet");
                screen.Roll("Top/Gold", 100, 2500);
                screen.Now += 1000;
                Assert.AreEqual("2,500", screen.Part("Top/Gold").Text);
                var closed = false;
                screen.Closed += () => closed = true;
                screen.Close();
                screen.Now += 200;
                yield return null;
                yield return null;
                Assert.IsTrue(closed);
            }
            lab.End();
        }

        /// <summary>What Unity draws first lies at the back. A list that came before the picture of the place could not be seen at all.</summary>
        [UnityTest]
        public IEnumerator AListLiesOverThePlace()
        {
            var lab = new Lab(Glasses[0]);
            yield return lab.Start();
            foreach (var system in new[] { KitSystem.Menu, KitSystem.Battle })
            {
                yield return lab.Open(GalleryFeature.Pages().Single(p => p.Name == "stages"), system, Look.Plain);
                var order = lab.Children(system);
                Assert.AreEqual("Place", order[0], system.ToString());
                Assert.That(Array.IndexOf(order, "List"), Is.GreaterThan(Array.IndexOf(order, "Exchange")), string.Join(", ", order));
                Assert.That(Array.IndexOf(order, "List"), Is.LessThan(Array.IndexOf(order, "Back")), string.Join(", ", order));
            }
            lab.End();
        }

        /// <summary>One look for all screens, and a screen that gets another one while it leaves still says that it left.</summary>
        [UnityTest]
        public IEnumerator AScreenThatChangesOnItsWayOutStillLeaves()
        {
            var lab = new Lab(Glasses[0]);
            yield return lab.Start();
            yield return lab.Open(GalleryFeature.Pages().Single(p => p.Name == "home"), KitSystem.Menu, Look.Plain);
            var art = KitArt.All.Rent(Look.Plain);
            Assert.AreSame(art, KitArt.All.Rent(Look.Plain));
            KitArt.All.Return(Look.Plain);
            KitArt.All.Return(Look.Plain);
            var screen = lab.Screen;
            var closed = 0;
            screen.Closed += () => closed++;
            screen.Close();
            screen.Now += 100;
            screen.Wear("Tiny");
            yield return null;
            Assert.AreEqual(0, closed);
            screen.Now += 100;
            yield return null;
            yield return null;
            Assert.AreEqual(1, closed);
            lab.End();
        }

        /// <summary>The gallery and the lab for figures share a scene: a button leads from one to the other, and Back leads back.</summary>
        [UnityTest]
        public IEnumerator TheDoorLeadsHereAndBack()
        {
            yield return SceneManager.LoadSceneAsync(SceneNames.ArtLab, LoadSceneMode.Single);
            yield return null;
            var menu = UnityEngine.Object.FindObjectsByType<SceneFrame>(FindObjectsSortMode.None).Single().Menu;
            var door = menu.Q<Button>(GalleryFeature.DoorName);
            Assert.IsNotNull(menu.Q("art-lab"), "the lab is here too");
            Assert.IsEmpty(UnityEngine.Object.FindObjectsByType<KitScreen>(FindObjectsSortMode.None), "it opened by itself");
            using (var press = NavigationSubmitEvent.GetPooled())
            {
                press.target = door;
                door.SendEvent(press);
            }
            for (var i = 0; i < 3; i++) yield return null;
            var screen = UnityEngine.Object.FindObjectsByType<KitScreen>(FindObjectsSortMode.None).Single();
            Assert.AreEqual(DisplayStyle.None, menu.Q("art-lab").resolvedStyle.display);
            Assert.IsTrue(screen.Press(Game.UiKit.Gallery.Back));
            screen.Release(Game.UiKit.Gallery.Back);
            screen.Now += 1000;
            for (var i = 0; i < 4; i++) yield return null;
            Assert.IsTrue(screen == null, "it did not leave");
            Assert.AreEqual(DisplayStyle.Flex, menu.Q("art-lab").resolvedStyle.display);
            Assert.AreEqual(DisplayStyle.Flex, door.resolvedStyle.display);
        }

        private static IEnumerator Write(Lab lab, string folder)
        {
            Directory.CreateDirectory(folder);
            byte[]? picture = null, bare = null;
            if (CanDraw)
            {
                yield return lab.Picture(p => picture = p);
                lab.Screen.ShowWords(false);
                yield return lab.Picture(p => bare = p);
                lab.Screen.ShowWords(true);
                CollectionAssert.AreNotEqual(picture, bare, "the words did not go");
                File.WriteAllBytes(Path.Combine(folder, "picture.png"), picture!);
                File.WriteAllBytes(Path.Combine(folder, "bare.png"), bare!);
            }
            File.WriteAllText(Path.Combine(folder, "layout.json"), lab.Screen.Describe(picture, bare));
        }

        /// <summary>The lab scene, drawn into a picture of the size of a phone and not into a window.</summary>
        private sealed class Lab
        {
            private readonly (string Name, int Width, int Height, int Below, int Above) _glass;
            private SceneFrame _frame = null!;
            private RenderTexture _target = null!;
            private RenderTexture _menu = null!;
            private KitSystem _system;

            public Lab((string, int, int, int, int) glass) => _glass = glass;

            public KitScreen Screen { get; private set; } = null!;

            public IEnumerator Start()
            {
                SafeArea.Phone = () => (new Rect(0, _glass.Below, _glass.Width, _glass.Height - _glass.Below - _glass.Above), new Vector2Int(_glass.Width, _glass.Height));
                yield return SceneManager.LoadSceneAsync(SceneNames.ArtLab, LoadSceneMode.Single);
                yield return null;
                _frame = UnityEngine.Object.FindObjectsByType<SceneFrame>(FindObjectsSortMode.None).Single();
                GalleryFeature.MakeRoom(_frame);
                _target = new RenderTexture(_glass.Width, _glass.Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                _target.Create();
                // An overlay canvas draws only to the window. In front of the camera it draws where the camera draws.
                _frame.Camera.targetTexture = _target;
                var canvas = _frame.Safe.GetComponentInParent<Canvas>().rootCanvas;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = _frame.Camera;
                canvas.planeDistance = 5;
                _ = _frame.Menu;
                var panel = UnityEngine.Object.FindObjectsByType<UIDocument>(FindObjectsSortMode.None).Single().panelSettings;
                // Its own picture: Unity draws such a panel before the camera, which would wipe it away again.
                _menu = new RenderTexture(_target.descriptor);
                _menu.Create();
                panel.clearColor = true;
                panel.colorClearValue = Color.black;
                panel.targetTexture = _menu;
                for (var i = 0; i < 3; i++) yield return null;
            }

            public IEnumerator Open(ScreenLayout page, KitSystem system, string look)
            {
                if (Screen != null) UnityEngine.Object.Destroy(Screen.gameObject);
                yield return null;
                _system = system;
                Screen = KitScreen.Open(_frame, page, system, look: look);
                for (var i = 0; i < 20 && !Screen.Ready; i++) yield return null;
                Assert.IsTrue(Screen.Ready, page.Name + " was not built");
                Screen.Frozen = true;
                Screen.Now += 5000; // everything has arrived
                yield return null;
            }

            /// <summary>The names of what lies on the screen, from the back to the front.</summary>
            public string[] Children(KitSystem system) => system == KitSystem.Menu
                ? _frame.Menu.Q("UiKit").Children().Select(c => c.name).ToArray()
                : _frame.Safe.Find("UiKit").Cast<Transform>().Select(c => c.name).ToArray();

            public IEnumerator Picture(Action<byte[]> done)
            {
                // One frame that lays out, one that draws what was laid out. Not WaitForEndOfFrame: it never comes with -batchmode.
                for (var i = 0; i < 3; i++) yield return null;
                if (_system == KitSystem.Battle) _frame.Camera.Render();
                var before = RenderTexture.active;
                RenderTexture.active = _system == KitSystem.Menu ? _menu : _target;
                var copy = new Texture2D(_glass.Width, _glass.Height, TextureFormat.RGB24, false);
                copy.ReadPixels(new Rect(0, 0, _glass.Width, _glass.Height), 0, 0);
                copy.Apply();
                RenderTexture.active = before;
                done(copy.EncodeToPNG());
                UnityEngine.Object.Destroy(copy);
            }

            public void End()
            {
                _frame.Camera.targetTexture = null;
                foreach (var document in UnityEngine.Object.FindObjectsByType<UIDocument>(FindObjectsSortMode.None)) document.panelSettings.targetTexture = null;
                UnityEngine.Object.Destroy(_menu);
                _target.Release();
                UnityEngine.Object.Destroy(_target);
            }
        }
    }
}
