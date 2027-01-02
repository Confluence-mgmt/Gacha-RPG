using System;
using System.Collections;
using System.Linq;
using Game.App;
using Game.BattleView;
using Game.UiKit.Tests;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Game.Motion.Tests
{
    /// <summary>Needs Unity: play mode. The real Battle scene with Kaeda's drawings. Where she goes is proven in BodyTests, without Unity. Her picture: BattleSceneTests.FightPicture.</summary>
    public sealed class MotionSceneTests
    {
        [SetUp]
        public void WithArt() => BattleLooks.Art = new MotionLooks();

        [TearDown]
        public void NoArt() => BattleLooks.Art = null;

        [Test]
        public void TheShaderIsThere()
        {
            var shader = Resources.Load<Shader>("MotionBody");
            Assert.IsNotNull(shader, "it lies in Resources, so every build has it");
            Assert.IsTrue(shader.isSupported || !TestGlass.CanDraw, "this device can run it");
        }

        /// <summary>The way of a pixel through the shader is compared with the film in LightTests, for a glass that adds up light.</summary>
        [Test]
        public void TheProjectIsLinear() => Assert.AreEqual(ColorSpace.Linear, QualitySettings.activeColorSpace);

        [UnityTest]
        public IEnumerator SheComesInAndStrikes()
        {
            yield return Open();
            CollectionAssert.IsEmpty(Motion()!.Unfit, "every sheet fits the shipped config");
            var bodies = Motion()!.Bodies!;
            var fight = Battle()!.Fight!;
            var index = Array.FindIndex(fight.Figures.ToArray(), f => f.Id == "u01");
            Assert.GreaterOrEqual(index, 0, "the test fight has her");
            fight.SkipMoment();
            yield return Until(() => Motion()!.Show!.Of(index) != null);
            yield return null;
            var holder = Frame().GetComponentsInChildren<Transform>().First(t => t.name == "u01" && t.Find("Body") != null);
            var body = holder.Find("Body").GetComponent<SpriteRenderer>();
            Assert.IsNull(holder.Find("Plain"));
            Assert.AreEqual("Game/Motion", body.sharedMaterial.shader.name);
            Assert.IsNotNull(body.sprite);
            var shadow = holder.Find("Shadow");
            var (feet, under, seen, aside) = (new Vector3[30], new Vector3[30], new BodyShot[30], new Vector2[30]);
            for (var picture = 0; picture < 30; picture++)
            {
                yield return null;
                // In the field: Impact shakes it and goes nearer, and she goes along.
                feet[picture] = Battle()!.Field!.InverseTransformPoint(body.transform.position) * 100;
                under[picture] = Battle()!.Field!.InverseTransformPoint(shadow.position) * 100;
                seen[picture] = bodies.Of(index)!.Value;
                aside[picture] = new Vector2(fight.Figures[index].AsideX, fight.Figures[index].AsideY); // whom a blow trembles
            }
            for (var picture = 0; picture < 30; picture++)
            {
                var (shot, layout) = (seen[picture], Battle()!.Layout!);
                if (shot.Picture == null) continue;
                var close = aside[picture] == Vector2.zero ? .02f : 1; // that lies between two pixels
                Assert.AreEqual(shot.X + aside[picture].x - (layout.Width / 2), feet[picture].x, close, "across, her feet are where BodyShow says");
                Assert.AreEqual((layout.Height / 2) - shot.Y - aside[picture].y, feet[picture].y, close, "in height, her feet are where BodyShow says, also on the line of whom she strikes");
                Assert.AreEqual(shot.X + aside[picture].x - (layout.Width / 2), under[picture].x, close, "her shadow is under her");
                Assert.AreEqual((layout.Height / 2) - shot.Ground - aside[picture].y, under[picture].y, close, "and on the ground she stands on");
            }
        }

        /// <summary>The art that the app itself brings: no hero of the test fight is a plain shape. Kaeda comes by her score sheets, the others by their frames, which FrameFeature sets when the app starts.</summary>
        [UnityTest]
        public IEnumerator EveryHeroStandsThereInHisOwnArt()
        {
            Assert.IsNotNull(BattleLooks.Second);
            yield return Open();
            var fight = Battle()!.Fight!;
            fight.SkipMoment();
            yield return Until(() => fight.State.Tick > 30);
            CollectionAssert.IsSubsetOf(new[] { "u01", "u02", "u04", "u05" }, fight.Figures.Select(f => f.Id).ToArray());
            foreach (var hero in fight.Figures.Where(f => !f.IsEnemy))
            {
                var holder = Frame().GetComponentsInChildren<Transform>(true).First(x => x.name == hero.Id && x.childCount > 0);
                Assert.IsNull(holder.Find("Plain"), hero.Id);
                Assert.IsTrue(holder.GetComponentsInChildren<SpriteRenderer>().Any(r => r.enabled && r.sprite != null && r.color.a > 0), hero.Id);
            }
        }

        /// <summary>The numbers that Unity sorts by, of what is really drawn: her fire lies before the enemy she strikes.</summary>
        [UnityTest]
        public IEnumerator HerFireIsDrawnBeforeTheEnemy()
        {
            yield return Open();
            var fight = Battle()!.Fight!;
            var index = Array.FindIndex(fight.Figures.ToArray(), f => f.Id == "u01");
            fight.SkipMoment();
            Renderer? fire = null;
            yield return Until(() =>
            {
                fire = Battle()!.Field!.GetComponentsInChildren<MeshRenderer>().FirstOrDefault(r => r.name == "Effects between" && r.enabled);
                return fire != null && fight.Figures[index].Unit.Action.Target >= 0;
            });
            var body = Battle()!.HolderOf(fight.Figures[index].Unit.Action.Target)!.GetComponentsInChildren<SpriteRenderer>().Where(s => s.enabled).ToArray();
            Assert.IsNotEmpty(body);
            Assert.Greater(fire!.sortingOrder, body.Max(s => s.sortingOrder));
        }

        private static IEnumerator Open()
        {
            var before = Battle();
            Assert.IsTrue(BattleScreen.OpenTest());
            yield return Until(() => Battle() != null && Battle() != before && Motion()?.Bodies != null);
        }

        private static BattleScreen? Battle() => UnityEngine.Object.FindObjectsByType<BattleScreen>(FindObjectsSortMode.None).FirstOrDefault();

        private static MotionScreen? Motion() => UnityEngine.Object.FindObjectsByType<MotionScreen>(FindObjectsSortMode.None).FirstOrDefault();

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
    }
}
