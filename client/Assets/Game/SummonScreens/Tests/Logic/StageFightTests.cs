using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.BattleView;
using Game.Effects;
using Game.Menu.Tests;
using Game.Motion;
using NUnit.Framework;
using Element = Game.Sim.Element;

namespace Game.SummonScreens.Tests
{
    /// <summary>The small fight on the stage of a banner, for everybody who has score sheets in the app.</summary>
    public sealed class StageFightTests
    {
        private const float Picture = 1f / 60;
        private static readonly string[] Moves = { "skill", "arts", "true_arts", "super_arts" };

        /// <summary>Whoever gets sheets is in these tests from that day on.</summary>
        public static IEnumerable<string> WithSheets => Directory.GetDirectories(Path.Combine(PaperMenu.Repo, "client/Assets/Art/Units")).Select(f => Path.GetFileName(f)!).Where(u => File.Exists(SheetsOf(u))).OrderBy(u => u, StringComparer.Ordinal);

        private static string SheetsOf(string unit) => Path.Combine(PaperMenu.Repo, "client/Assets/Art/Units", unit, "Resources/Motion", unit, "motion.json");

        internal static StageFight Of(string unit, List<string>? said = null)
        {
            var art = Path.Combine(PaperMenu.Repo, "client/Assets/Art/Effects/Resources");
            return StageFight.Of(PaperMenu.Config, unit, MotionSheets.Read(File.ReadAllText(SheetsOf(unit)), unit), PaintedBook.Read(File.ReadAllText(Path.Combine(art, "PaintedEffects/fire/painted.json"))),
                e => e == Element.Neutral ? null : File.ReadAllText(Path.Combine(art, "StandInEffects", e.ToString().ToLowerInvariant(), "animation.json")), text => said?.Add(text))!;
        }

        [Test]
        public void SomebodyHasSheets() => CollectionAssert.Contains(WithSheets, "u01");

#if !UNITY_5_3_OR_NEWER // it takes long there and needs nothing of Unity: UnityJobTests.WhatUnityLeavesOutRunsHere
        /// <summary>Each of the four is played from its own sheet, with drawings and light, and then the next one can come, round and round.</summary>
        [TestCaseSource(nameof(WithSheets))]
        public void EachMoveIsPlayedAsInTheFight(string unit)
        {
            var said = new List<string>();
            var stage = Of(unit, said);
            foreach (var move in Moves.Append("skill"))
            {
                Assert.IsTrue(stage.Play(move), move);
                var (drawings, actions, lights, seconds) = (new HashSet<string>(), new HashSet<MotionAction>(), 0, 0f);
                while (!stage.Advance(Picture))
                {
                    seconds += Picture;
                    if (stage.Motion.Of(0) is { } play) actions.Add(play.Action);
                    if (stage.Bodies.Of(0)?.Picture is { } drawing) drawings.Add(drawing);
                    lights = Math.Max(lights, stage.Effects.Under.Count + stage.Effects.Over.Count);
                }
                Assert.AreEqual(1, actions.Count, move + " and nothing else: " + string.Join(" ", actions));
                Assert.AreEqual(move.Replace("_", ""), actions.Single().ToString().ToLowerInvariant());
                Assert.Greater(drawings.Count, 3, move);
                Assert.Greater(lights, 0, move);
                Assert.That(seconds, Is.InRange(1.5f, StageFight.Longest - 1), move);
            }
            CollectionAssert.IsEmpty(said);
            Assert.IsTrue(stage.Giant.Unit.Alive);
            Assert.IsFalse(stage.Play("dance"));
            stage.Stop();
        }
#endif

        /// <summary>
        /// A finger asks for one in the middle of another: he stands there anew, and begins as soon as the last light is a second old (R85). When nothing shone he begins at once (T-276).
        /// </summary>
        [TestCaseSource(nameof(WithSheets))]
        public void AFingerNeedNotWait(string unit)
        {
            foreach (var first in Moves)
                foreach (var second in Moves)
                {
                    var stage = Of(unit);
                    Assert.IsTrue(stage.Play(first));
                    for (var t = 0f; t < (first == second ? .6f : 1.2f); t += Picture) stage.Advance(Picture); // before its light, and in it
                    Assert.IsTrue(stage.Play(second, atOnce: true));
                    var (began, seconds) = (-1f, 0f);
                    for (; !stage.Advance(Picture); seconds += Picture)
                        if (began < 0 && stage.Motion.Of(0)?.Action.ToString().ToLowerInvariant() == second.Replace("_", "")) began = seconds;
                    Assert.That(began, Is.InRange(0, first == second ? .25f : StageFight.Dark + .25f), first + ", then " + second);
                    Assert.That(seconds, Is.LessThan(StageFight.Longest - 1), first + ", then " + second);
                    stage.Stop();
                }
        }

        /// <summary>The next stage is set up beside the main thread: with it ready a tap asks for nothing and computes nothing, and the one after is not there before somebody prepares it.</summary>
        [Test]
        public void APreparedStageIsThereAtOnce()
        {
            var (here, asked, elsewhere) = (System.Threading.Thread.CurrentThread.ManagedThreadId, 0, 0);
            var art = Path.Combine(PaperMenu.Repo, "client/Assets/Art/Effects/Resources");
            var stage = StageFight.Of(PaperMenu.Config, "u01", MotionSheets.Read(File.ReadAllText(SheetsOf("u01")), "u01"), null, e =>
            {
                if (System.Threading.Thread.CurrentThread.ManagedThreadId == here) asked++;
                else System.Threading.Interlocked.Increment(ref elsewhere);
                return e == Element.Neutral ? null : File.ReadAllText(Path.Combine(art, "StandInEffects", e.ToString().ToLowerInvariant(), "animation.json"));
            }, _ => { })!;
            Assert.Greater(asked, 0, "the first one is made here");
            asked = 0;
            stage.Prepare();
            stage.Prepare();
            Assert.IsTrue(System.Threading.SpinWait.SpinUntil(() => stage.IsPrepared, 20_000));
            var once = elsewhere;
            var before = stage.Fight;
            Assert.IsTrue(stage.Play("skill", atOnce: true));
            Assert.AreNotSame(before, stage.Fight, "a new one");
            Assert.AreEqual((0, once), (asked, elsewhere), "and nothing was made for it");
            Assert.IsFalse(stage.IsPrepared);
            Assert.IsTrue(stage.Play("skill", atOnce: true));
            Assert.Greater(asked, 0, "without that a tap makes it itself");
            stage.Stop();
        }

        /// <summary>Both stand on the stage whole, he at the right and the giant at the left.</summary>
        [TestCaseSource(nameof(WithSheets))]
        public void BothStandOnTheStage(string unit)
        {
            var stage = Of(unit);
            Assert.AreEqual(StageFight.High, stage.Layout.FieldHeight, .01f);
            var (hero, giant) = (stage.Bodies.Of(0)!.Value, stage.Fight.PlaceSeen(stage.Layout, stage.Giant));
            Assert.That(hero.X, Is.InRange(StageFight.Wide / 2, StageFight.Wide - 60));
            Assert.That(hero.Y, Is.InRange(300, StageFight.High - 60));
            Assert.That(giant.X, Is.InRange(200, StageFight.Wide / 2));
            stage.Stop();
        }

        /// <summary>
        /// The stages of two tall phones, a usual one, a tablet and a small phone. Painted fire is cut off where the field ends, so the field is as large as the glass and reaches to its edges: until T-276 it was 983 high on all of them,
        /// and on a tall phone a large fire ended 300 below the top in a straight line (ruling R120).
        /// </summary>
        [TestCase(1080, 1282)]
        [TestCase(1080, 1222)]
        [TestCase(1080, 983)]
        [TestCase(1440, 983)]
        [TestCase(1080, 731)]
        public void TheFieldIsAsLargeAsTheGlass(int wide, int high)
        {
            var stage = Of("u01");
            stage.Fit(wide, high);
            Assert.IsFalse(stage.Fit(wide, high), "once for each glass");
            Assert.AreEqual((float)wide, stage.Layout.Width);
            // On a small phone the giant needs more than there is, and the upper edge lies beyond the glass.
            Assert.AreEqual(Math.Max(775, high - StageFight.BehindTheButtons), stage.Layout.FieldHeight);
            high = (int)stage.Layout.FieldHeight;
            var (hero, giant) = (stage.Bodies.Of(0)!.Value, stage.Fight.PlaceSeen(stage.Layout, stage.Giant));
            Assert.That(hero.X, Is.InRange(wide / 2, wide - 60));
            Assert.That(giant.X, Is.InRange(200, wide / 2));
            Assert.That(high - hero.Y, Is.InRange(135, 620), "he stands as high above the foot as on any other glass");
            Assert.That(StageFight.BehindTheButtons, Is.LessThan(FieldLayout.GoesOnBelow), "and below the foot the place goes on");
            Assert.IsTrue(stage.Play("super_arts"));
            float top = high, left = wide, lowest = 0;
            while (!stage.Advance(Picture))
            {
                if (stage.Bodies.Of(0) is { } body) lowest = Math.Max(lowest, stage.Show.Corner.Y + (body.Ground * stage.Show.Zoom));
                foreach (var sheet in new[] { stage.Effects.Under, stage.Effects.Over })
                    foreach (var quad in sheet.Quads.Take(sheet.Count).Where(q => q.Painted.Page > 0))
                        foreach (var corner in new[] { quad.Painted.A, quad.Painted.B, quad.Painted.C, quad.Painted.D })
                            (top, left) = (Math.Min(top, corner.Y), Math.Min(left, corner.X));
            }
            Assert.That(top, Is.LessThanOrEqualTo(0), "the fire goes on to the upper edge");
            Assert.That(left, Is.LessThanOrEqualTo(0), "and to the side to which he strikes");
            // The camera goes along: his feet stay over the buttons, which begin 150 above the lower edge.
            Assert.That(lowest, Is.LessThanOrEqualTo(high + StageFight.BehindTheButtons - 146));
            stage.Stop();
        }
    }
}
