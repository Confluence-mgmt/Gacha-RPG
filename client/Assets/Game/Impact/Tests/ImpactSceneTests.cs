using System;
using System.Collections;
using System.Linq;
using Game.App;
using Game.BattleOverlay;
using Game.BattleView;
using Game.UiKit.Tests;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using ActionSlot = Game.Sim.ActionSlot;
using Element = Game.Sim.Element;

namespace Game.Impact.Tests
{
    /// <summary>Needs Unity: play mode, the real Battle scene.</summary>
    public sealed class ImpactSceneTests
    {
        private ImpactScreen _it = null!;

        [UnityTest]
        public IEnumerator ACutInLiesOverTheFieldAndUnderTheControls()
        {
            yield return Ready();
            var fight = _it.GetComponent<BattleScreen>().Fight!;
            fight.SkipMoment();
            _it.Show!.Call(0, ActionSlot.TrueArts);
            Assert.IsTrue(fight.Clock.IsHeld);
            yield return Until(() => _it.Show.CutIn.Time > .35f);
            var over = _it.GetComponent<OverlayScreen>().OverTheField!;
            var drawn = over.GetComponentsInChildren<Image>().Where(i => i.enabled).ToArray();
            Assert.Greater(drawn.Length, 5);
            Assert.IsTrue(drawn.All(i => i.sprite != null && !i.raycastTarget));
            Assert.IsTrue(over.GetComponentsInChildren<TextMeshProUGUI>().Any(t => t.enabled && t.text.Length > 0));

            // Unity paints children in their order: the numbers first, then this, then every control.
            var parent = over.parent;
            Assert.Greater(over.GetSiblingIndex(), 0);
            for (var i = 0; i < parent.childCount; i++)
                if (parent.GetChild(i).name.StartsWith("Layer ", StringComparison.Ordinal))
                    Assert.AreEqual(parent.GetChild(i).name != "Layer 0", i > over.GetSiblingIndex(), parent.GetChild(i).name);
            var corners = new Vector3[4];
            over.GetComponentInChildren<RectMask2D>().rectTransform.GetLocalCorners(corners);
            Assert.AreEqual(_it.GetComponent<BattleScreen>().Layout!.FieldHeight, corners[1].y - corners[0].y, .5f);

            yield return Until(() => !fight.Clock.IsHeld);
            yield return Until(() => !over.GetComponentsInChildren<Image>().Any(i => i.enabled));
        }

        /// <summary>Her painting is found, shown cut to its band, and a finger on the field ends it. How it moves: ShowcaseTests.</summary>
        [UnityTest]
        public IEnumerator APaintingComesAndATapEndsIt()
        {
            yield return Ready();
            var fight = _it.GetComponent<BattleScreen>().Fight!;
            fight.SkipMoment();
            var hero = fight.Figures.First(f => f.Id == "u01").Unit.Index;
            _it.Show!.Call(hero, ActionSlot.Arts);
            yield return Until(() => _it.Show.CutIn.Time > .3f);
            var overlay = _it.GetComponent<OverlayScreen>();
            var painted = overlay.OverTheField!.GetComponentsInChildren<RawImage>().Where(i => i.enabled).ToArray();
            Assert.Greater(painted.Length, 0);
            Assert.IsTrue(painted.All(i => i.texture != null && i.texture.name == "showcase_arts_figure" && !i.raycastTarget));
            Assert.Less(painted.Last().uvRect.height, .7f, "cut at the foot of the band");
            Assert.AreEqual("Ember March", overlay.OverTheField!.GetComponentsInChildren<TextMeshProUGUI>().First(t => t.name == "Impact name").text, "the ability, and not who does it");
            overlay.Overlay!.TapAnywhere(10, 10);
            var tapped = Time.realtimeSinceStartup;
            yield return Until(() => !fight.Clock.IsHeld);
            Assert.Less(Time.realtimeSinceStartup - tapped, .45f, "sooner than without the tap");
        }

        [UnityTest]
        public IEnumerator AHitShakesTheFieldAndTheControlsStandStill()
        {
            yield return Ready();
            var screen = _it.GetComponent<BattleScreen>();
            var fight = screen.Fight!;
            var controls = _it.GetComponent<OverlayScreen>().OverTheField!.parent.position;
            _it.Show!.Strike(StrikeKind.Break, 0, fight.Figures.First(f => f.IsEnemy).Unit.Index, Element.Fire);
            yield return Until(() => screen.Field!.localPosition != Vector3.zero);
            Assert.IsTrue(screen.Field!.GetComponentsInChildren<SpriteRenderer>().Any(s => s.enabled && s.name.StartsWith("Impact", StringComparison.Ordinal)));
            Assert.AreEqual(controls, _it.GetComponent<OverlayScreen>().OverTheField!.parent.position);
            yield return Until(() => _it.Show.ShakeX == 0 && _it.Show.ShakeY == 0);
            Assert.AreEqual(1, UnityEngine.Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Length);

            // Leaving in the middle of a cut-in takes everything along.
            _it.Show.Call(0, ActionSlot.Arts);
            yield return null;
            yield return SceneManager.LoadSceneAsync(SceneNames.Home, LoadSceneMode.Single);
            yield return Until(() => _it == null);
            yield return null;
            LogAssert.NoUnexpectedReceived();
        }

        /// <summary>The dark shape and the rim of whoever is struck: made for the largest wave, under nobody and not to be seen, until somebody with a score sheet strikes. When and how strong: RimTests.</summary>
        [UnityTest]
        public IEnumerator TheShapesOfTheStruckAreReady()
        {
            var shader = Resources.Load<Shader>("Struck");
            Assert.IsNotNull(shader, "it lies in Resources, so every build has it");
            Assert.IsTrue(shader.isSupported || !TestGlass.CanDraw, "this device can run it");
            // On a slow machine somebody has struck before the first look, and then his shapes hang on a body.
            yield return Ready(isHeld: true);
            var screen = _it.GetComponent<BattleScreen>();
            var fight = screen.Fight!;
            Assert.AreEqual(0, fight.State.Tick, "nobody has struck yet");
            var struck = screen.Field!.Find("Struck");
            Assert.IsNotNull(struck);
            Assert.AreEqual(fight.Setup.Waves.Max(w => w.Enemies.Length), struck.GetComponentsInChildren<Transform>(true).Count(t => t.name == "Shapes"));
            Assert.IsFalse(struck.GetComponentsInChildren<SpriteRenderer>(true).Any(s => s.enabled));
            for (var i = 0; i < fight.Figures.Count; i++) Assert.IsNotNull(screen.HolderOf(i), "figure " + i);
        }

        [UnityTest]
        public IEnumerator WhenItCannotStartTheFightGoesOn()
        {
            var isMaking = false;
            ImpactScreen.Making = () =>
            {
                isMaking = true;
                throw new InvalidOperationException("Impact cannot start");
            };
            try
            {
                LogAssert.Expect(LogType.Exception, "InvalidOperationException: Impact cannot start");
                var before = Find();
                Assert.IsTrue(BattleScreen.OpenTest());
                // Its pictures are painted beside the fight, and that can end long after the overlay is there.
                yield return Until(() => isMaking && Find() != null && Find() != before && Find()!.GetComponent<OverlayScreen>().OverTheField != null);
                _it = Find()!;
                Assert.IsNull(_it.Show);
                var fight = _it.GetComponent<BattleScreen>().Fight!;
                fight.SkipMoment();
                var tick = fight.State.Tick;
                yield return Until(() => fight.State.Tick > tick + 10);
                Assert.IsFalse(_it.GetComponentsInChildren<Transform>(true).Any(t => t.name == "Impact sounds" && t.gameObject.activeInHierarchy));
            }
            finally { ImpactScreen.Making = null; }
        }

        [UnityTest]
        public IEnumerator WhenItFailsInTheMiddleThePlainHitsReturn()
        {
            yield return Ready();
            var screen = _it.GetComponent<BattleScreen>();
            screen.Fight!.SkipMoment();
            _it.Show!.Call(0, ActionSlot.Arts);
            _it.Show!.Strike(StrikeKind.Break, 0, screen.Fight.Figures.First(f => f.IsEnemy).Unit.Index, Element.Fire);
            var times = 0;
            LogAssert.Expect(LogType.Exception, "InvalidOperationException: Impact fails");
            _it.Stepping = () =>
            {
                // The field is moved already in this picture.
                times++;
                throw new InvalidOperationException("Impact fails");
            };
            yield return Until(() => _it.Show == null);
            Assert.AreEqual(Vector3.zero, screen.Field!.localPosition);
            Assert.AreEqual(Vector3.one, screen.Field.localScale);
            Assert.IsFalse(screen.Fight.Clock.IsHeld, "the fight goes on");
            yield return null;
            yield return null;
            Assert.AreEqual(1, times, "once, and never again");
            Assert.IsFalse(_it.GetComponentsInChildren<Transform>(true).Any(t => t.name == "Impact sounds" || t.name == "Impact"));
            Assert.IsTrue(screen.HasPlainHits);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator TheLettersOfAllNamesAreThereBeforeTheFirstCutIn()
        {
            yield return Ready();
            var fight = _it.GetComponent<BattleScreen>().Fight!;
            var over = _it.GetComponent<OverlayScreen>().OverTheField!;
            yield return Until(() => over.GetComponentsInChildren<TextMeshProUGUI>(true).Any(t => t.name == "Impact name"));
            var letters = over.GetComponentsInChildren<TextMeshProUGUI>(true).First(t => t.name == "Impact name").font;
            foreach (var figure in fight.Figures.Where(f => !f.IsEnemy))
                foreach (var name in _it.NamesOf(figure.Unit.Index)) Assert.IsTrue(name.Length > 0 && letters.HasCharacters(name), name);
        }

        [UnityTest, Category(Captures.Category)]
        public IEnumerator ArtsPicture() => Captures.Of("impact-arts", () => At(show => show.Call(0, ActionSlot.Arts), .6f), eachAnew: true);

        [UnityTest, Category(Captures.Category)]
        public IEnumerator TrueArtsPicture() => Captures.Of("impact-true-arts", () => At(show => show.Call(1, ActionSlot.TrueArts), .7f), eachAnew: true);

        [UnityTest, Category(Captures.Category)]
        public IEnumerator SuperArtsPicture() => Captures.Of("impact-super-arts", () => At(show => show.Call(2, ActionSlot.SuperArts), .9f), eachAnew: true);

        [UnityTest, Category(Captures.Category)]
        public IEnumerator LastHitPicture() => Captures.Of("impact-arts-hit", () => At(show => show.Strike(StrikeKind.Arts, 0, _it.GetComponent<BattleScreen>().Fight!.Figures.First(f => f.IsEnemy).Unit.Index, Element.Fire), .06f), eachAnew: true);

        /// <summary>The effects of the elements run with the fight and not on the real clock: here the fight goes on for a few ticks.</summary>
        [UnityTest, Category(Captures.Category)]
        public IEnumerator EffectsPicture() => Captures.Of("effects-arts-hit", () => At(show =>
        {
            var fight = _it.GetComponent<BattleScreen>().Fight!;
            var enemies = fight.Figures.Where(f => f.IsEnemy).ToArray();
            for (var i = 0; i < 2; i++)
            {
                show.Strike(StrikeKind.Arts, i, enemies[i].Unit.Index, fight.Figures[i].Unit.Config.Element);
                show.Effects!.Hit(i, enemies[i].Unit.Index, ActionSlot.Arts, 0, true, true, false, fight.Clock.Time);
            }
            var end = fight.Clock.Time + 5;
            for (var i = 0; i < 120 && fight.Clock.Time < end; i++)
            {
                fight.Pass(1f / 60);
                show.Draw(1f / 60);
            }
            Assert.Greater(show.Effects!.Over.Count, 4, "the effects burn");
        }, .02f), eachAnew: true);

        /// <summary>Opens a fight, lets one thing happen and stops it there.</summary>
        private IEnumerator At(Action<ImpactShow> what, float seconds)
        {
            yield return Ready();
            var fight = _it.GetComponent<BattleScreen>().Fight!;
            fight.SkipMoment();
            _it.Frozen = true;
            what(_it.Show!);
            // Not in steps of the real clock, so that every run has the same moment.
            for (var t = 0f; t < seconds; t += 1f / 60) _it.Show!.Draw(1f / 60);
            fight.Clock.Set(Hold.CutIn, true);
            yield return null;
        }

        /// <param name="isHeld">The fight waits at its start: a pause while it loads counts.</param>
        private IEnumerator Ready(bool isHeld = false)
        {
            var before = Find();
            Assert.IsTrue(BattleScreen.OpenTest());
            if (isHeld)
            {
                yield return Until(() => Find() != null && Find() != before);
                Find()!.GetComponent<BattleScreen>().Pause();
            }
            yield return Until(() => Find() != null && Find() != before && Find()!.Show != null && Find()!.Show!.CutInBottom > 0 && Find()!.GetComponent<OverlayScreen>().OverTheField != null);
            yield return null;
            _it = Find()!;
        }

        private static ImpactScreen? Find() => UnityEngine.Object.FindObjectsByType<ImpactScreen>(FindObjectsSortMode.None).FirstOrDefault();

        private static IEnumerator Until(Func<bool> done)
        {
            var end = Time.realtimeSinceStartup + 30;
            while (!done())
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail("waited 30 seconds");
                yield return null;
            }
        }
    }
}
