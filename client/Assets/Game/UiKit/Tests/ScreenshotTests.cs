using System;
using System.Collections;
using System.Linq;
using Game.App;
using Game.UiKit.ArtLab;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Game.UiKit.Tests
{
    /// <summary>
    /// Needs Unity: play mode. Puts up every page of the gallery and the sample screens on three kinds of glass and writes them down
    /// for tools/ui, into client/Build/captures. The pages wait for the step that draws. The others say how a screen
    /// behaves and need no picture, so they run with all other tests (-nographics). How another screen gets its pictures: Captures.
    /// </summary>
    public sealed class ScreenshotTests
    {
        private static (string Name, int Width, int Height, int Below, int Above)[] Glasses => TestGlass.All;

        [TearDown]
        public void RealPhoneAgain() => SafeArea.Phone = null;

        /// <summary>One test for each glass: Unity gives a test three minutes.</summary>
        [UnityTest, Category(Captures.Category)]
        public IEnumerator Gallery([Values(0, 1, 2)] int which)
        {
            Captures.MustDrawWhereAsked();
            var glass = Glasses[which];
            var lab = new Lab(glass);
            yield return lab.Start();
            foreach (var page in GalleryFeature.Pages())
            {
                yield return lab.Open(page, GalleryFeature.SystemOf(page), Look.Plain);
                var layout = JObject.Parse(lab.Screen.Describe());
                Assert.AreEqual(glass.Width, (float)layout["canvas"]![0]!, 1f, glass.Name);
                Assert.AreEqual(glass.Height, (float)layout["canvas"]![1]!, 1f, glass.Name);
                Assert.AreEqual(glass.Above, (float)layout["safe"]![1]!, 1f, glass.Name);
                foreach (var word in layout["elements"]!.Where(e => (string)e["kind"]! == "text"))
                    Assert.IsNotEmpty(word["lines"]!, page.Name + ": no ink: " + word["id"]);
                yield return lab.Save(page.Name);
            }
            lab.End();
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
                        var places = JObject.Parse(lab.Screen.Describe())["elements"]!.Select(e => e["id"] + " " + e["rect"]).ToArray();
                        if (before != null) CollectionAssert.AreEqual(before, places, page.Name + " " + system + " " + look);
                        before = places;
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

        /// <summary>The same quarter turn to the right in both UI systems, around the middle, built that way and altered to it.</summary>
        [UnityTest]
        public IEnumerator APictureTurnsTheSameWayInBothSystems()
        {
            var lab = new Lab(Glasses[0]);
            yield return lab.Start();
            foreach (var system in new[] { KitSystem.Menu, KitSystem.Battle })
                foreach (var altered in new[] { false, true })
                {
                    var wheel = new Element { Id = "Wheel", Part = "art", Numbers = new float[] { 400, 900, 200, 100 }, Art = "knob", Turn = altered ? 0 : 90 };
                    yield return lab.Open(new ScreenLayout("wheel", new[] { wheel }), system, Look.Plain);
                    if (altered) lab.Screen.Change("Wheel", e => e.Turn = 90);
                    yield return null;
                    yield return null;
                    var (corner, middle) = lab.TopLeft("Wheel", system);
                    // Its upper left corner goes to the upper right: half as high as it is wide.
                    Assert.AreEqual(50, corner.x - middle.x, 1, system + " " + altered);
                    Assert.AreEqual(100, middle.y - corner.y, 1, system + " " + altered);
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

        /// <summary>The lab scene, drawn into a picture of the size of a phone and not into a window.</summary>
        private sealed class Lab
        {
            private readonly (string Name, int Width, int Height, int Below, int Above) _glass;
            private SceneFrame _frame = null!;
            private TestGlass _paper = null!;
            private readonly Beside _files = new Beside();

            public Lab((string, int, int, int, int) glass) => _glass = glass;

            public KitScreen Screen { get; private set; } = null!;

            public IEnumerator Start()
            {
                TestGlass.Phone(_glass);
                yield return SceneManager.LoadSceneAsync(SceneNames.ArtLab, LoadSceneMode.Single);
                yield return null;
                _frame = UnityEngine.Object.FindObjectsByType<SceneFrame>(FindObjectsSortMode.None).Single();
                GalleryFeature.MakeRoom(_frame);
                _paper = new TestGlass(_frame, _glass);
                for (var i = 0; i < 3; i++) yield return null;
            }

            public IEnumerator Open(ScreenLayout page, KitSystem system, string look)
            {
                if (Screen != null) UnityEngine.Object.Destroy(Screen.gameObject);
                yield return null;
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

            /// <summary>Where the upper left corner of a picture is seen, and its middle, in units with y down.</summary>
            public (Vector2 Corner, Vector2 Middle) TopLeft(string id, KitSystem system)
            {
                if (system == KitSystem.Menu)
                {
                    var root = _frame.Menu.Q("UiKit");
                    var drawn = root.Q(id).Q("Pieces").Q(id);
                    return (root.WorldToLocal(drawn.LocalToWorld(Vector2.zero)), root.WorldToLocal(drawn.LocalToWorld(drawn.layout.size / 2)));
                }
                var all = _frame.Safe.Find("UiKit");
                var rect = (RectTransform)all.Find(id).Find("Pieces").Find(id);
                Vector2 At(Vector2 inside) => Vector2.Scale(all.InverseTransformPoint(rect.TransformPoint(inside)), new Vector2(1, -1));
                return (At(new Vector2(rect.rect.xMin, rect.rect.yMax)), At(rect.rect.center));
            }

            public IEnumerator Save(string name) => Captures.Save(_paper, name.StartsWith("parts-", StringComparison.Ordinal) ? name : "sample-" + name, /* "home" is the real one */ _glass.Name, "normal", "[]", _files);

            public void End()
            {
                Captures.Finish(_files);
                _paper.End();
            }
        }
    }
}
