using System;
using System.Collections;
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
        private static IFigureLooks? _ofTheApp;

        [OneTimeSetUp]
        public void KeepTheArt() => _ofTheApp ??= BattleLooks.Art;

        /// <summary>Before as well: when the app starts, Motion brings its own art.</summary>
        [SetUp, TearDown]
        public void NoArt() => BattleLooks.Art = null;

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
            var drawn = Frame().GetComponentsInChildren<SpriteRenderer>().Where(s => s.enabled && s.name == "Plain").ToArray();
            Assert.AreEqual(fight.Figures.Count(f => f.OpacityAt(fight.Clock.Time) > 0), drawn.Length);

            screen.It.Pause();
            Assert.AreEqual(WithoutAScreen(fight), fight.Hash);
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
            Assert.IsEmpty(UnityEngine.Object.FindObjectsByType<Game.UiKit.KitScreen>(FindObjectsSortMode.None), "the card is gone");

            screen.It.Fight!.SkipMoment();
            var boss = screen.It.Fight.Figures.Single(f => f.IsGiant);
            var holder = Frame().GetComponentsInChildren<Transform>(true).Single(t => t.name == boss.Id);
            Assert.IsNotNull(holder.Find("Giant").GetComponent<SpriteRenderer>().sprite);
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

        [UnityTest]
        public IEnumerator ArtTakesThePlaceOfTheShapes()
        {
            var art = new ArtForTheFirst();
            BattleLooks.Art = art;
            var screen = new Found();
            yield return Ready(screen);
            yield return Until(() => art.Shots > 2);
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
            var enemy = screen.It.Fight.Figures.First(f => f.IsEnemy).Id;
            Assert.IsTrue(Frame().GetComponentsInChildren<Transform>(true).Where(t => t.name == enemy).All(t => t.Find("Plain") != null), "no art: a plain shape");
        }

        [UnityTest, Category(Captures.Category)]
        public IEnumerator OpeningPicture() => Captures.Of("battle-opening", () => At(FightPictures.Opening), eachAnew: true);

        [UnityTest, Category(Captures.Category)]
        public IEnumerator FightPicture() => Captures.Of("battle-fight", () => At(FightPictures.Middle), eachAnew: true);

        /// <summary>Opens the test fight and holds it at one moment.</summary>
        private static IEnumerator At(Func<Fight, bool> there)
        {
            BattleLooks.Art = _ofTheApp; // the pictures show what the player sees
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

        private static IEnumerator Until(Func<bool> done)
        {
            var end = Time.realtimeSinceStartup + 30;
            while (!done())
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail("waited 30 seconds");
                yield return null;
            }
        }

        private sealed class Found
        {
            public BattleScreen It = null!;
        }

        private sealed class ArtForTheFirst : IFigureLooks, IFigureLook
        {
            public int Shots { get; private set; }

            public IFigureLook? Make(Figure figure, Transform holder)
            {
                if (figure.Unit.Index != 0) return null;
                new GameObject("Art").AddComponent<SpriteRenderer>().transform.SetParent(holder, false);
                return this;
            }

            public void Show(in FigureShot shot) => Shots++;
        }
    }
}
