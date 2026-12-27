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
    /// <summary>Needs Unity: play mode. The real Battle scene with Kaeda's drawings. Where she goes is proven in BodyTests, without Unity.</summary>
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

        [UnityTest]
        public IEnumerator SheComesInAndStrikes()
        {
            yield return Open();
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
            var eye = Frame().Camera;
            for (var picture = 0; picture < 30; picture++)
            {
                yield return null;
                var shot = bodies.Of(index)!.Value;
                var y = (body.transform.position.y - eye.transform.position.y + eye.orthographicSize) * 100;
                Assert.AreEqual(Battle()!.Layout!.Height - shot.Y, y, .02f, "her feet are where BodyShow says");
            }
        }

        [UnityTest, Category(Captures.Category)]
        public IEnumerator StrikingPicture() => Captures.Of("motion-u01", At);

        private static IEnumerator At()
        {
            yield return Open();
            var fight = Battle()!.Fight!;
            var index = Array.FindIndex(fight.Figures.ToArray(), f => f.Id == "u01");
            fight.SkipMoment();
            for (var i = 0; i < 2000 && !(Motion()!.Show!.Of(index) is { } play && play.Seconds > .5); i++) fight.Pass(1f / 60);
            Assert.IsNotNull(Motion()!.Show!.Of(index));
            fight.Clock.Set(Hold.CutIn, true);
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
