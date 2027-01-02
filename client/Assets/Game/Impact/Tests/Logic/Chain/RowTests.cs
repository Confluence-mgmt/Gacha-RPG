#if !UNITY_5_3_OR_NEWER // whole fights, which need nothing of Unity: UnityJobTests.WhatUnityLeavesOutRunsHere
using System.Collections.Generic;
using System.Linq;
using Game.BattleView;
using Game.Sim;
using NUnit.Framework;

namespace Game.Impact.Tests
{
    /// <summary>
    /// Four Arts one right after the other, again and again, as the robot swiped them in the sixth build, by hand and with Auto, and every picture is looked at (T-264). There the name stood alone at the feet of them
    /// all in 10 of 16 cut-ins, and came once more with the painting; and after one that ended by itself the field was empty for a picture.
    /// </summary>
    [Parallelizable(ParallelScope.Children)]
    public sealed class RowTests
    {
        private const int Rows = 7, Seconds = 7;

        [Test]
        public void NameAndPaintingComeTogether([Values("s1_4", ArtsStage.Giant)] string place, [Values(1, 2)] int speed, [Values(30, 60)] int perSecond, [Values] bool isAuto)
        {
            var stage = new ArtsStage(place, 5, isAuto: isAuto, height: 2400);
            foreach (var id in stage.Fight.Figures.Where(f => !f.IsEnemy).Select(f => f.Id).Distinct()) stage.Show.Hang(id, Paintings.Of(id));
            while (stage.Fight.Clock.Speed != speed) stage.Fight.Clock.NextSpeed();
            for (var k = 0; k < perSecond * 3 || stage.Show.CutIn.IsOn; k++) stage.Next(1f / perSecond);
            List<string> alone = new(), nameless = new(), empty = new(), stands = new();
            var (came, was, still) = (0, -1, 0);
            var waits = new bool[4]; // his Arts works, and nobody has seen his painting yet
            var (arts, without) = (0, 0);
            var acts = new bool[4];
            var seenAt = new[] { -9.0, -9.0, -9.0, -9.0 };
            for (var k = 0; k < Rows * Seconds * perSecond; k++)
            {
                var (row, step) = (k / (Seconds * perSecond), k % (Seconds * perSecond));
                for (var i = 0; i < 4 && step == 0; i++) stage.Fill(i, 100_000);
                if (step % (perSecond / 6) == 0 && step / (perSecond / 6) < 4) stage.Flick((step / (perSecond / 6) + row) % 4);
                stage.Next(1f / perSecond);
                var (show, over) = (stage.Show, stage.Show.Over);
                var when = $"{stage.Now:0.00} s ({show.CutIn.Time:0.00})";
                // A band that has closed to a line shows nobody.
                var panel = over[CutInShow.PanelAt];
                bool isSeen = CutInShow.HasFigure(over), isThere = isSeen || (panel.Alpha > 0 && panel.Height > 30);
                if (show.Name.Alpha > 0 && !CutInShow.HasPanel(over) && !isSeen) alone.Add(when);
                var who = isSeen ? show.OnTheGlass.Unit : -1;
                if (who >= 0) (waits[who], seenAt[who]) = (false, stage.Now);
                if (who >= 0 && who != was)
                {
                    came++;
                    if (!(show.Name.Alpha > 0)) nameless.Add(when);
                }
                if (who >= 0 || !show.CutIn.IsOn) was = who;
                var party = stage.Fight.Figures.Where(f => f.Unit.Present && f.Unit.Alive && f.OpacityAt(stage.Fight.Clock.Time) > .5f).ToArray();
                if (party.Length > 0 && party.All(f => f.Veil > .5f) && !isThere) empty.Add(when);
                // Before a painting, and not in the breath after one.
                still = show.CutIn.IsOn && !isThere && was < 0 && (stage.Fight.Clock.Holds & Hold.CutIn) != 0 ? still + 1 : 0;
                if (still > perSecond * .15f) stands.Add(when);
                for (var i = 0; i < 4; i++)
                {
                    var action = stage.Fight.Figures[i].Unit.Action;
                    var works = action.Phase != ActionPhase.None && action.Slot == Game.Sim.ActionSlot.Arts;
                    if (works && !acts[i])
                    {
                        arts++;
                        waits[i] = true;
                        // A flick calls the painting before the sim begins.
                        if (who == i || seenAt[i] > stage.Now - 3) waits[i] = false;
                    }
                    if (!works && acts[i] && waits[i]) without++;
                    acts[i] = works;
                }
            }
            TestContext.Out.WriteLine($"PROBE {place} {speed}x {perSecond} {(isAuto ? "auto" : "by hand")}: {came} paintings, {arts} Arts, {without} without one");
            Assert.That(came, Is.GreaterThan(Rows * 2));
            Assert.That(without, Is.LessThanOrEqualTo(arts / 10), "Arts that nobody saw a painting of");
            Assert.That(alone, Is.Empty, "a name without its painting");
            Assert.That(nameless, Is.Empty, "a painting that comes without its name");
            Assert.That(empty, Is.Empty, "nobody in the field, and nothing before it");
            Assert.That(stands, Is.Empty, "the fight stands still, and nothing says why");
        }
    }
}
#endif
