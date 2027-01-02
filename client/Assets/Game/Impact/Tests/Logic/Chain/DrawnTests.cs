#if !UNITY_5_3_OR_NEWER // whole fights, which need nothing of Unity: UnityJobTests.WhatUnityLeavesOutRunsHere
using System;
using System.Linq;
using Game.BattleView;
using NUnit.Framework;

namespace Game.Impact.Tests
{
    /// <summary>
    /// The stage lays a figure, then Impact moves those who stand there, and when a panel comes or goes the stage lays them once more in the same picture (BattleStage.DrawAgain). Her drawing hangs on what BodyShow said: when it
    /// did not know of the second time she lay beside herself for a picture. MotionSceneTests.SheComesInAndStrikes sees it in the real scene.
    /// </summary>
    public sealed class DrawnTests
    {
        [Test]
        public void SheIsWhereHerShotSays([Values(ArtsStage.Giant, ArtsStage.Story)] string place, [Values(1, 2, 3)] int seed, [Values(1, 2, 4)] int slow)
        {
            var stage = new ArtsStage(place, (ulong)seed, height: 2400, party: new[] { "u02", "u01", "u04", "u05" });
            var (her, holder, again, off, offFromThis, most) = (1, default(FigurePlace), false, 0, 0, 0f);
            void Lay(Figure figure)
            {
                if (figure.Unit.Index != her) return;
                holder = stage.Fight.Place(stage.Layout, figure);
                stage.Bodies.Of(her);
                again = true;
            }
            foreach (var figure in stage.Fight.Figures) figure.Veiled += Lay;
            var text = "";
            for (var picture = 0; picture < 60 * 30 / slow && !stage.Fight.IsOver; picture++)
            {
                if (picture % (240 / slow) == 200 / slow) for (var i = 0; i < 4; i++) { stage.Fill(i, 100_000); stage.Flick(i); }
                stage.Laid = () => { Lay(stage.Fight.Figures[her]); again = false; };
                stage.Next(slow / 60f);
                if (stage.Bodies.Of(her) is not { Picture: { } } shot) continue;
                var (right, _) = shot.FromHolder(shot.X, shot.Y);
                var past = Math.Abs(holder.X + right - shot.X);
                if (past <= .6f) continue; // OnPixels
                if (again) offFromThis++; else off++;
                (most, text) = (Math.Max(most, past), $"{text}{stage.Now:0.00} {past:0} {(again ? "again" : "")}; ");
            }
            TestContext.Out.WriteLine($"DRAWN {place} {seed} {slow}: {offFromThis} laid again, {off} others, by {most:0}: {text}");
            Assert.That(offFromThis + off, Is.Zero, text);
        }
    }
}
#endif
