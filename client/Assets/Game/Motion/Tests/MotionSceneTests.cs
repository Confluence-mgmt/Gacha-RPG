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
            var (feet, seen, aside) = (new Vector3[30], new BodyShot[30], new Vector2[30]);
            for (var picture = 0; picture < 30; picture++)
            {
                yield return null;
                // In the field: Impact shakes it and goes nearer, and she goes along.
                feet[picture] = Battle()!.Field!.InverseTransformPoint(body.transform.position) * 100;
                seen[picture] = bodies.Of(index)!.Value;
                aside[picture] = new Vector2(fight.Figures[index].AsideX, fight.Figures[index].AsideY); // whom a blow trembles
            }
            for (var picture = 0; picture < 30; picture++)
            {
                var (shot, layout) = (seen[picture], Battle()!.Layout!);
                if (shot.Picture == null) continue;
                var close = aside[picture] == Vector2.zero ? .02f : 1; // that lies between two pixels
                Assert.AreEqual(shot.X + aside[picture].x - (layout.Width / 2), feet[picture].x, close, "her feet are where BodyShow says");
                Assert.AreEqual((layout.Height / 2) - shot.Y - aside[picture].y, feet[picture].y, close, "her feet are where BodyShow says");
            }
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
