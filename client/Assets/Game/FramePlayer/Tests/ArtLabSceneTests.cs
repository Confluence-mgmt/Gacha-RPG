using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Game.App;
using Game.FramePlayer.ArtLab;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Game.FramePlayer.Tests
{
    /// <summary>Needs Unity: play mode. The real scene and its real buttons, with the drawn units.</summary>
    public sealed class ArtLabSceneTests
    {
        private Watched _source = null!;

        [SetUp]
        public void DrawnUnitsOnly() => UnitLibrary.Use(_source = new Watched());

        [TearDown]
        public void RealUnitsAgain() => UnitLibrary.Use(null);

        [UnityTest]
        public IEnumerator EveryButton()
        {
            yield return SceneManager.LoadSceneAsync(SceneNames.ArtLab, LoadSceneMode.Single);
            yield return null;
            var lab = Lab();
            Assert.AreEqual(DrawnUnits.Boss, lab.State.Unit);
            Assert.AreEqual(2, Shown("Figure").Length, "two parts");

            Press("unit-" + DrawnUnits.Unit);
            var late = Time.realtimeSinceStartup + 20;
            while (lab.State.Unit != DrawnUnits.Unit && Time.realtimeSinceStartup < late) yield return null;
            Assert.AreEqual((DrawnUnits.Unit, 0), (_source.LastLoaded, _source.ViewsAtLastLoad), "loaded only when the figures before are gone, or both units are in memory");
            Press("action-skill");
            yield return null;
            var drawn = Shown("Figure").Single();
            Assert.AreEqual("skill", lab.State.Player!.Action!.Name);
            Assert.AreEqual(3, UnityEngine.Object.FindObjectsByType<FigureView>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length, "a figure and its two ghosts. The boss is gone");

            // It plays by itself, in the time of the screen.
            var end = Time.realtimeSinceStartup + 20;
            while (lab.State.Player.Frame < 5 && Time.realtimeSinceStartup < end) yield return null;
            Assert.GreaterOrEqual(lab.State.Player.Frame, 5);

            Press("pause");
            yield return null;
            var still = lab.State.Player.Frame;
            yield return null;
            yield return null;
            Assert.AreEqual(still, lab.State.Player.Frame);
            for (var i = 0; i < 20 && lab.State.Player.Frame != 9; i++)
            {
                Press("next");
                yield return null;
            }
            Assert.AreSame(UnitLibrary.Load(DrawnUnits.Unit)!.SpriteOf(lab.State.Player.Figure.Parts[0], "skill", 9), drawn.sprite);
            StringAssert.Contains("frame 9 of 20 HIT", Menu().Q<Label>("words").text);

            Assert.IsNull(GameObject.Find("Before"));
            Press("onion");
            yield return null;
            var pictures = UnitLibrary.Load(DrawnUnits.Unit)!;
            Assert.AreSame(pictures.SpriteOf(pictures.Figure.Parts[0], "skill", 8), Shown("Before").Single().sprite);
            Assert.AreSame(pictures.SpriteOf(pictures.Figure.Parts[0], "skill", 10), Shown("After").Single().sprite);
            Assert.Less(Shown("After").Single().color.a, 0.5f);
            Press("back");
            yield return null;
            Assert.AreEqual(8, lab.State.Player.Frame);

            var ground = Frame().Camera.backgroundColor;
            var size = drawn.bounds.size.y;
            Press("ground");
            Press("size");
            Press("speed");
            yield return null;
            Assert.Greater(Frame().Camera.backgroundColor.grayscale, ground.grayscale + 0.4f);
            Assert.Less(drawn.bounds.size.y, size / 4);
            Assert.AreEqual("Speed 0.5x", Menu().Q<Button>("speed").text);
        }

        /// <summary>
        /// A figure outlives its pictures: a battle that ends, or a test that leaves the scene open. The first two runs stood still here: nobody
        /// listened to this view, and ActionPlayer had no end then (NobodyHasToListen). ArtLabStepsTests has its parts one by one.
        /// </summary>
        [UnityTest]
        public IEnumerator ClearWhileFiguresLive()
        {
            yield return SceneManager.LoadSceneAsync(SceneNames.ArtLab, LoadSceneMode.Single);
            yield return null;
            var lab = Lab();
            var pictures = UnitLibrary.Load(DrawnUnits.Boss)!;
            var part = pictures.Figure.Parts[0];
            var view = FigureView.Create(pictures, lab.transform);
            view.Player.Play("basic_1");
            view.Advance(0);
            var shown = view.GetComponentsInChildren<SpriteRenderer>();
            Assert.IsTrue(shown.All(r => r.sprite != null));
            var atlas = pictures.SpriteOf(part, "basic_1", 1)!.texture;
            Assert.IsTrue(atlas != null);

            Debug.Log("clears");
            UnitLibrary.Clear();
            UnitLibrary.Clear();
            Assert.IsTrue(shown.All(r => ReferenceEquals(r.sprite, null)), "nobody holds a sprite that is gone");
            Debug.Log("cleared");
            Assert.IsEmpty(_source.Held);
            var again = UnitLibrary.Load(DrawnUnits.Boss)!;
            Assert.AreNotSame(pictures, again, "in the same frame");
            // Every step is a new frame, in the lab too. An exception in its Update is a red test here.
            for (var i = 0; i < 3; i++)
            {
                view.Advance(1 / 12.0);
                Press("next");
                yield return null;
                Debug.Log("one frame after Clear");
            }
            Assert.AreEqual(4, view.Player.Frame, "the clock goes on");
            Assert.IsTrue(view.GetComponentsInChildren<SpriteRenderer>().All(r => r.sprite == null));
            Assert.IsNull(pictures.SpriteOf(part, "basic_1", 2));
            Assert.IsTrue(atlas == null, "its memory is free");
            Assert.IsTrue(again.SpriteOf(again.Figure.Parts[0], "basic_1", 2)!.texture != null, "and the new one stays");
            Assert.Throws<KeyNotFoundException>(() => pictures.SpriteOf(part, "dance", 1));
            Assert.Catch<Exception>(() => pictures.SpriteOf(part, "basic_1", 7));
        }

        /// <summary>The door that development builds have on Home.</summary>
        [UnityTest]
        public IEnumerator TheDoorLeadsHere()
        {
            yield return SceneManager.LoadSceneAsync(SceneNames.ArtLab, LoadSceneMode.Single);
            yield return null;
            var before = Lab();
            ArtLabFeature.AddDoor(Frame());
            Press(ArtLabFeature.DoorName);
            var end = Time.realtimeSinceStartup + 20;
            while (before != null && Time.realtimeSinceStartup < end) yield return null;
            yield return null;
            Assert.IsTrue(before == null, "the scene did not load again");
            Assert.IsNotNull(Lab());
            Assert.AreEqual(DrawnUnits.Boss, _source.Held.Single().name, "the scene that went has freed its unit, the new one has its own");
        }

        [UnityTest]
        public IEnumerator ABossInTheScene()
        {
            var stage = new GameObject("Stage").transform;
            stage.position = new Vector3(3, 1, 0);
            var view = FigureView.Create(UnitLibrary.Load(DrawnUnits.Boss)!, stage);
            yield return null;
            FrameEvent? effect = null;
            view.Player.Happened += e => effect ??= e.Kind == FrameEventKind.Effect ? e : null;
            view.Player.Play("basic_1");
            view.Advance(0);
            var parts = view.GetComponentsInChildren<SpriteRenderer>();
            var first = parts.Select(p => p.sprite).ToArray();
            CollectionAssert.AllItemsAreNotNull(first);
            Assert.AreEqual(new[] { 1, 0 }, parts.Select(p => p.sortingOrder).ToArray(), "the arm is in front of the body");
            view.Advance(1 / 12.0);
            for (var i = 0; i < parts.Length; i++) Assert.AreNotSame(first[i], parts[i].sprite, "all parts run on one clock");

            // The arm's hand: 176 left of the ground point and 288 up. Turned to the right it is 176 right of it.
            AreClose(new Vector3(3 - 1.76f, 1 + 2.88f, 0), view.PlaceOf(effect!));
            view.FacesRight = true;
            AreClose(new Vector3(3 + 1.76f, 1 + 2.88f, 0), view.PlaceOf(effect!));
            AreClose(new Vector3(3 + 0.6f, 1 + 0.2f, 0), parts[0].transform.position);

            view.SortingOrder = 7;
            Assert.AreEqual(7, view.SortingOrder);
            UnityEngine.Object.Destroy(stage.gameObject);
        }

        [Test]
        public void SpritesStandOnTheGround()
        {
            var pictures = UnitLibrary.Load(DrawnUnits.Unit)!;
            Assert.AreSame(pictures, UnitLibrary.Load(DrawnUnits.Unit), "loaded once");
            Assert.IsNull(UnitLibrary.Load("nobody"));
            var part = pictures.Figure.Parts[0];
            var picture = part.Set.Actions["idle"].Pictures[0];
            var sprite = pictures.SpriteOf(part, "idle", 1)!;
            Assert.AreEqual(new Rect(picture.X, picture.Y, picture.Width, picture.Height), sprite.rect);
            // The puppet's feet are on the ground, its head is about 260 pixels above it.
            Assert.That(sprite.bounds.min.y, Is.EqualTo(0).Within(0.1));
            Assert.That(sprite.bounds.max.y, Is.EqualTo(2.6).Within(0.15));
            // Frame 7 of skill is frame 6 again.
            Assert.AreSame(pictures.SpriteOf(part, "skill", 6), pictures.SpriteOf(part, "skill", 7));
        }

        private sealed class Watched : IUnitSource
        {
            private readonly DrawnSource _drawn = new DrawnSource();

            public string LastLoaded { get; private set; } = "";
            public int ViewsAtLastLoad { get; private set; }
            public IReadOnlyList<string> Names => _drawn.Names;
            /// <summary>Loaded and not freed yet.</summary>
            public List<UnitArt> Held { get; } = new List<UnitArt>();

            public UnitArt? Load(string unit)
            {
                LastLoaded = unit;
                ViewsAtLastLoad = UnityEngine.Object.FindObjectsByType<FigureView>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
                var art = _drawn.Load(unit);
                if (art != null) Held.Add(art);
                return art;
            }

            public void Free(UnitArt art)
            {
                Assert.IsTrue(Held.Remove(art), "freed twice, or not from here");
                _drawn.Free(art);
            }
        }

        private static void AreClose(Vector3 expected, Vector3 actual) => Assert.Less((expected - actual).magnitude, 0.001f, "{0} is not {1}", actual, expected);

        private static SceneFrame Frame() => UnityEngine.Object.FindObjectsByType<SceneFrame>(FindObjectsSortMode.None).Single();

        private static ArtLabScreen Lab() => Frame().GetComponent<ArtLabScreen>();

        private static VisualElement Menu() => Frame().Menu;

        private static SpriteRenderer[] Shown(string figure) => GameObject.Find(figure).GetComponentsInChildren<SpriteRenderer>();

        /// <summary>As the submit key does it: a Button answers it like a tap (Unity's source, Button.OnNavigationSubmit).</summary>
        private static void Press(string name)
        {
            var button = Menu().Q<Button>(name) ?? throw new ArgumentException("there is no button " + name);
            using var press = NavigationSubmitEvent.GetPooled();
            press.target = button;
            button.SendEvent(press);
        }
    }
}
