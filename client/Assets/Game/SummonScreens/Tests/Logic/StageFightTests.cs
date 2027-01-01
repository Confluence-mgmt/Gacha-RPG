using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
    }
}
