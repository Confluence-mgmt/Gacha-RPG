using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Game.App;
using Game.Boot;
using Game.Sim;
using Game.UiKit.Tests;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Game.BattleView.Tests
{
    /// <summary>Needs Unity: play mode. The real Battle scene with the shipped config.</summary>
    public sealed class BattleSceneTests
    {
        private static (IFigureLooks? Art, IFigureLooks? Second) _ofTheApp;

        [OneTimeSetUp]
        public void KeepTheArt() => _ofTheApp = (BattleLooks.Art, BattleLooks.Second);

        [OneTimeTearDown]
        public void GiveTheArtBack() => (BattleLooks.Art, BattleLooks.Second) = _ofTheApp;

        /// <summary>Before as well: when the app starts, Motion brings its own art, and FramePlayer that of the heroes who move by code.</summary>
        [SetUp, TearDown]
        public void NoArt() => (BattleLooks.Art, BattleLooks.Second) = (null, null);

        [UnityTest]
        public IEnumerator SameFightOnTheScreen()
        {
            var screen = new Found();
            yield return Ready(screen);
            var fight = screen.It.Fight!;
            var layout = screen.It.Layout!;
            var canvas = Frame().Background.rect;
            Assert.AreEqual(canvas.height, layout.Height, 0.01f);
            Assert.AreEqual(canvas.height / 200, Frame().Camera.orthographicSize, 0.001f, "a pixel of the canvas is a hundredth of a unit");

            fight.SkipMoment();
            yield return Until(() => fight.State.Tick > 30);
            var drawn = Frame().GetComponentsInChildren<SpriteRenderer>().Where(s => s.enabled && s.name is "Plain" or "Enemy").ToArray();
            var there = fight.Figures.Where(f => f.OpacityAt(fight.Clock.Time) > 0).ToArray();
            Assert.AreEqual(there.Count(f => f.Kind == null), drawn.Count(s => s.name == "Plain"), "heroes without their art");
            Assert.AreEqual(there.Count(f => f.Kind != null), drawn.Count(s => s.name == "Enemy"));
            Assert.Greater(drawn.Count(s => s.name == "Enemy"), 0);
            foreach (var figure in fight.Figures.Where(f => f.IsEnemy && !f.IsGiant)) AssertIsDrawn(figure);

            screen.It.Pause();
            Assert.AreEqual(WithoutAScreen(fight), fight.Hash);
        }

        /// <summary>A body that we know has his own drawing: the right picture in its true size, the right cell of it, and he looks to the right, at the heroes. Everybody else is a plain shape.</summary>
        private static void AssertIsDrawn(Figure figure)
        {
            foreach (var holder in Frame().GetComponentsInChildren<Transform>(true).Where(t => t.name == figure.Id))
            {
                if (figure.Kind is not { } kind)
                {
                    Assert.IsNotNull(holder.Find("Plain"), figure.Id + ": no art: a plain shape");
                    Assert.IsNull(holder.Find("Enemy"), figure.Id);
                    continue;
                }
                Assert.IsNull(holder.Find("Plain"), figure.Id);
                var body = holder.Find("Enemy").GetComponent<SpriteRenderer>();
                var (sprite, texture) = (body.sprite, body.sprite.texture);
                Assert.AreEqual(EnemyFigures.PictureOf(kind, figure.Unit.Config.Element), "Enemies/" + texture.name);
                Assert.AreEqual((EnemyFigures.CellWide * EnemyFigures.Across, EnemyFigures.CellHigh * EnemyFigures.Rows), (texture.width, texture.height), "not scaled to a power of two");
                Assert.AreEqual(FilterMode.Point, texture.filterMode, "the rim of whoever is struck stays sharp");
                var cells = ((EnemyPose[])Enum.GetValues(typeof(EnemyPose))).Select(EnemyFigures.FromBelow).ToArray();
                CollectionAssert.Contains(cells, ((int)sprite.rect.x, (int)sprite.rect.y), figure.Id);
                Assert.AreEqual((EnemyFigures.CellWide, EnemyFigures.CellHigh), ((int)sprite.rect.width, (int)sprite.rect.height));
                Assert.AreEqual(new Vector2(EnemyFigures.FeetX, EnemyFigures.CellHigh - EnemyFigures.FeetY), sprite.pivot, "on his feet");
                Assert.AreEqual("Game/Figures", body.sharedMaterial.shader.name, "its pixels stay equally large");
                // One that has not come yet was never shown.
                if (holder.gameObject.activeInHierarchy) Assert.Greater(body.transform.lossyScale.x, 0, figure.Id + " looks to the right, as he is drawn");
            }
        }

        [UnityTest]
        public IEnumerator APaintedPlaceLiesBehindThem()
        {
            var screen = new Found();
            yield return Ready(screen);
            yield return null;
            var place = Frame().GetComponentsInChildren<MeshRenderer>().Where(r => r.transform.parent.name == "Place").OrderBy(r => r.sortingOrder).ToArray();
            Assert.AreEqual(new[] { "dusk_far", "dusk_middle", "dusk_ground" }, place.Select(r => r.name).ToArray());
            foreach (var layer in place)
            {
                Assert.AreEqual(TextureWrapMode.Mirror, layer.sharedMaterial.mainTexture.wrapMode, "nobody sees an end beside the field");
                Assert.Less(layer.sortingOrder, -5, "under the dark of an Arts");
                Assert.Less(layer.bounds.min.x, -screen.It.Layout!.Width / 200);
                Assert.Greater(layer.bounds.max.x, screen.It.Layout!.Width / 200);
            }
            // It goes softly, over the field that stands behind it already.
            yield return Until(() => UnityEngine.Object.FindObjectsByType<Game.UiKit.KitScreen>(FindObjectsSortMode.None).Length == 0, 3, "the card is gone");

            screen.It.Fight!.SkipMoment();
            var boss = screen.It.Fight.Figures.Single(f => f.IsGiant);
            var holder = Frame().GetComponentsInChildren<Transform>(true).Single(t => t.name == boss.Id);
            Assert.IsNotNull(holder.Find("Giant").GetComponent<SpriteRenderer>().sprite);
        }

        /// <summary>
        /// In three of three filmed fights the dark card stood there again for one picture, in which it was destroyed (T-275). Looked at right before each picture is drawn: once it has faded, whatever is left
        /// of it is clear by itself, and not only because the group around it says so.
        /// </summary>
        [UnityTest]
        public IEnumerator NothingOfTheCardComesBackAfterItsFade()
        {
            var screen = new Found();
            yield return Ready(screen);
            var card = Frame().Safe.GetComponentsInChildren<Transform>().Where(t => t.name == "UiKit").SelectMany(t => t.GetComponentsInChildren<CanvasRenderer>()).ToArray();
            Assert.IsNotEmpty(card, "it still fades, or this proves nothing");
            var (pictures, hasGone, back) = (0, false, new List<string>());
            void Look()
            {
                pictures++;
                var left = card.Where(r => r != null && r.gameObject.activeInHierarchy).ToArray();
                if (hasGone) back.AddRange(left.Where(r => r.GetAlpha() > 0).Select(r => $"{r.name} in picture {pictures}"));
                else hasGone = left.All(r => r.GetInheritedAlpha() * r.GetAlpha() <= 0);
            }
            Canvas.willRenderCanvases += Look;
            try
            {
                yield return Until(() => hasGone && card.All(r => r == null), 5, "the card is gone");
                yield return null;
            }
            finally
            {
                Canvas.willRenderCanvases -= Look;
            }
            CollectionAssert.IsEmpty(back);
        }

        /// <summary>
        /// Every fight began with one pale grey picture (T-264): a white sheet over the whole field lay behind the card that began to go. Looked at is each of the first five pictures of the field, without
        /// the card, at the end of the picture in which it is made, as the camera would draw it then. Without a graphics device only the sheet itself is asked.
        /// </summary>
        [UnityTest]
        public IEnumerator NoPictureIsPaleWhenTheFightBegins()
        {
            var eye = new GameObject("Eye of the test").AddComponent<FirstPictures>();
            UnityEngine.Object.DontDestroyOnLoad(eye.gameObject);
            try
            {
                var screen = new Found();
                yield return Ready(screen);
                yield return Until(() => eye.Pale.Count == FirstPictures.Most, 5, "five pictures of the fight");
                CollectionAssert.IsEmpty(eye.Sheets, "a sheet that covers the field and is not dark");
                if (TestGlass.CanDraw)
                    for (var i = 0; i < eye.Pale.Count; i++) Assert.Less(eye.Pale[i], .05f, $"so much of picture {i + 1} is pale");
            }
            finally
            {
                UnityEngine.Object.Destroy(eye.gameObject);
            }
        }

        [UnityTest]
        public IEnumerator PausesWithThePhone()
        {
            var screen = new Found();
            yield return Ready(screen);
            var fight = screen.It.Fight!;
            fight.SkipMoment();
            screen.It.SendMessage("OnApplicationPause", true);
            var tick = fight.State.Tick;
            yield return null;
            yield return null;
            Assert.AreEqual(tick, fight.State.Tick);
            Assert.AreEqual(DisplayStyle.Flex, Frame().Menu.Q("box").style.display.value, "says that it is paused");

            screen.It.SendMessage("OnApplicationPause", false);
            yield return null;
            Assert.IsTrue(fight.Clock.IsHeld, "only the player goes on");
            screen.It.GoOn();
            yield return Until(() => fight.State.Tick > tick);

            screen.It.HidePlainControls();
            Assert.AreEqual(DisplayStyle.None, Frame().Menu.Q("battle").style.display.value);
        }

        /// <summary>Art comes first, Second is asked for whoever has none there, and who has none at all stays a plain shape.</summary>
        [UnityTest]
        public IEnumerator ArtTakesThePlaceOfTheShapes()
        {
            var (art, code) = (new ArtForOne(0), new ArtForOne(1));
            (BattleLooks.Art, BattleLooks.Second) = (art, code);
            var screen = new Found();
            yield return Ready(screen);
            yield return Until(() => art.Shots > 2 && code.Shots > 2);
            var first = screen.It.Fight!.Figures[0];
            var holder = Frame().GetComponentsInChildren<Transform>().Single(t => t.name == first.Id);
            Assert.IsNull(holder.Find("Plain"));
            Assert.AreEqual("Game/Figures", holder.GetComponentInChildren<SpriteRenderer>().sharedMaterial.shader.name, "its pixels stay equally large");
            Assert.AreEqual(FieldLayout.ArtPixel, holder.localScale.x);
            var eye = Frame().Camera;
            foreach (var figure in Frame().GetComponentsInChildren<Transform>().Where(t => screen.It.Fight!.Figures.Any(f => f.Id == t.name)))
            {
                var y = figure.localPosition.y / eye.orthographicSize * eye.pixelHeight / 2;
                Assert.AreEqual(Mathf.Round(y + (eye.pixelHeight / 2f)), y + (eye.pixelHeight / 2f), .01f, "feet stand on whole pixels of the glass");
            }
            Assert.Greater(holder.localScale.x, 0, "the art looks to the left, as our party does");
            foreach (var enemy in screen.It.Fight.Figures.Where(f => f.IsEnemy && !f.IsGiant)) AssertIsDrawn(enemy);
            foreach (var hero in screen.It.Fight.Figures.Where(f => !f.IsEnemy && f.Unit.Index > 1)) AssertIsDrawn(hero);

            var second = screen.It.Fight.Figures[1];
            Assert.IsFalse(second.IsEnemy);
            var drawn = Frame().GetComponentsInChildren<Transform>().Single(t => t.name == second.Id);
            Assert.IsNull(drawn.Find("Plain"), "his pictures come from the second place");
            Assert.AreEqual("Game/Figures", drawn.Find("Art").GetComponent<SpriteRenderer>().sharedMaterial.shader.name);
            CollectionAssert.DoesNotContain(code.AskedFor, 0, "whom Art draws nobody else is asked for");
            CollectionAssert.Contains(code.AskedFor, 2);
        }

        [UnityTest, Category(Captures.Category)]
        public IEnumerator OpeningPicture() => Captures.Of("battle-opening", () => At(FightPictures.Opening), eachAnew: true);

        [UnityTest, Category(Captures.Category)]
        public IEnumerator FightPicture() => Captures.Of("battle-fight", () => At(FightPictures.Middle), eachAnew: true);

        /// <summary>Opens the test fight and holds it at one moment.</summary>
        private static IEnumerator At(Func<Fight, bool> there)
        {
            (BattleLooks.Art, BattleLooks.Second) = _ofTheApp; // the pictures show what the player sees
            var config = GameConfigText.LoadAsync();
            yield return Until(() => config.IsCompleted);
            var before = InBattle();
            Assert.IsTrue(BattleScreen.Open(FightOrder.Test(config.Result, FightPictures.Seed)));
            yield return Until(() => InBattle() != null && InBattle() != before && InBattle()!.Fight != null);
            FightPictures.Stop(InBattle()!.Fight!, there);
        }

        private static ulong WithoutAScreen(Fight fight)
        {
            var battle = Battle.Create(fight.Rules, fight.Setup, fight.Seed);
            while (battle.State.Tick < fight.State.Tick) battle.Step(ReadOnlySpan<BattleInput>.Empty);
            return battle.StateHash();
        }

        /// <summary>Another feature waits for the fight in the same way.</summary>
        private static IEnumerator Ready(Found found)
        {
            var before = InBattle();
            Assert.IsTrue(BattleScreen.OpenTest());
            Assert.IsFalse(BattleScreen.OpenTest(), "one is loading already");
            // Features get their turn in the Start of the frame: a moment after the scene is there.
            yield return Until(() => InBattle() != null && InBattle() != before);
            found.It = InBattle()!;
            var ready = false;
            found.It.WhenReady(() => ready = true);
            yield return Until(() => ready);
        }

        [UnityTest]
        public IEnumerator NobodyChoseAFight()
        {
            yield return SceneManager.LoadSceneAsync(SceneNames.Battle, LoadSceneMode.Single);
            // Not "until the text changes": the texts are there since the first scene, so the words for loading are gone before anybody looks.
            var words = GameTexts.LoadAsync();
            yield return Until(() => words.IsCompleted && Frame().Menu.Q<Label>("title")?.text == words.Result.Text(TextIds.CannotStart));
            Assert.AreEqual(DisplayStyle.Flex, Frame().Menu.Q("box").style.display.value);
            Assert.AreEqual(DisplayStyle.None, Frame().Menu.Q("main").style.display.value, "there is nothing to go on with");
            Assert.AreNotEqual(DisplayStyle.None, Frame().Menu.Q("leave").style.display.value, "the way back");
            Assert.IsNull(InBattle()!.Fight);
        }

        /// <summary>Null as long as the old scene, or none, is there.</summary>
        private static BattleScreen? InBattle() => UnityEngine.Object.FindObjectsByType<BattleScreen>(FindObjectsSortMode.None).FirstOrDefault();

        private static SceneFrame Frame() => UnityEngine.Object.FindObjectsByType<SceneFrame>(FindObjectsSortMode.None).Single();

        private static IEnumerator Until(Func<bool> done, float most = 30, string what = "")
        {
            var end = Time.realtimeSinceStartup + most;
            while (!done())
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail($"waited {most} seconds: {what}");
                yield return null;
            }
        }

        /// <summary>What the camera of the fight sees in its first pictures. After everybody who still moves something in LateUpdate (PlacePainter is at 1,000).</summary>
        [DefaultExecutionOrder(2_000)]
        private sealed class FirstPictures : MonoBehaviour
        {
            public const int Most = 5;
            private const int Wide = 90, High = 195;

            /// <summary>The share of each picture that is nearly white.</summary>
            public List<float> Pale { get; } = new List<float>();
            public List<string> Sheets { get; } = new List<string>();

            private BattleScreen? _before;
            private RenderTexture? _glass;
            private Texture2D? _copy;

            private void Awake() => _before = InBattle();

            private void LateUpdate()
            {
                if (Pale.Count == Most || InBattle() is not { } screen || screen == _before || screen.Field == null) return;
                foreach (var drawn in screen.Field.GetComponentsInChildren<SpriteRenderer>())
                    if (drawn.enabled && drawn.sortingOrder > 0 && drawn.bounds.size.x * 100 > screen.Layout!.Width && drawn.color.a > 0 && drawn.color.maxColorComponent > .1f) Sheets.Add($"{drawn.name} in picture {Pale.Count + 1}");
                Pale.Add(TestGlass.CanDraw ? Look(Frame().Camera) : 0);
            }

            private float Look(Camera camera)
            {
                if (_glass == null) _glass = new RenderTexture(Wide, High, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 1 };
                if (_copy == null) _copy = new Texture2D(Wide, High, TextureFormat.RGBA32, false);
                var (target, active) = (camera.targetTexture, RenderTexture.active);
                camera.targetTexture = _glass;
                camera.Render();
                RenderTexture.active = _glass;
                _copy.ReadPixels(new Rect(0, 0, Wide, High), 0, 0);
                (camera.targetTexture, RenderTexture.active) = (target, active);
                return _copy.GetPixels32().Count(p => p.r > 200 && p.g > 200 && p.b > 200) / (float)(Wide * High);
            }

            private void OnDestroy()
            {
                if (_glass != null) Destroy(_glass);
                if (_copy != null) Destroy(_copy);
            }
        }

        private sealed class Found
        {
            public BattleScreen It = null!;
        }

        private sealed class ArtForOne : IFigureLooks, IFigureLook
        {
            private readonly int _index;

            public ArtForOne(int index) => _index = index;

            public List<int> AskedFor { get; } = new List<int>();
            public int Shots { get; private set; }

            public IFigureLook? Make(Figure figure, Transform holder)
            {
                AskedFor.Add(figure.Unit.Index);
                if (figure.Unit.Index != _index) return null;
                new GameObject("Art").AddComponent<SpriteRenderer>().transform.SetParent(holder, false);
                return this;
            }

            public void Show(in FigureShot shot) => Shots++;
        }
    }
}
