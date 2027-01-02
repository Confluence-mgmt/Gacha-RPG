#if !UNITY_5_3_OR_NEWER // whole fights, which need nothing of Unity: UnityJobTests.WhatUnityLeavesOutRunsHere
using System;
using System.Collections.Generic;
using System.Linq;
using Game.BattleOverlay;
using Game.Sim;
using NUnit.Framework;

namespace Game.Impact.Tests
{
    /// <summary>Four abilities asked for at once: how long the player waits until the last one has struck (T-264).</summary>
    [Parallelizable(ParallelScope.Children)]
    public sealed class ChainLengthTests
    {
        // Before T-264's last part the next one began three tenths of a second after the one before, and two struck at once for .6 to .9 s of the chain. So long it was at 2x: 4.25 s for the first team, 4.57 to 4.60 s for the
        // others. It may not be longer now that one comes after the other. At 1x it was 5.3 to 5.8 s.
        private const double FirstTeam = 4.25, OtherTeams = 4.57, AtOnceSlow = 7.1;

        [Test]
        public void FourAtOnce([Values(1, 2)] int speed, [Values(ArtsStage.Giant, ArtsStage.Story)] string place, [Values("", "u08,u15,u02,u14", "u03,u07,u08,u14")] string party)
        {
            var stage = new ArtsStage(place, 2, party: party.Length == 0 ? null : party.Split(','));
            while (stage.Fight.Clock.Speed != speed) stage.Fight.Clock.NextSpeed();
            for (var k = 0; k < 20; k++) stage.Next();
            for (var i = 0; i < 4; i++) stage.Fill(i, 100_000);
            var (blows, shared, last, gap, by) = (new int[4], 0, 0.0, 0.0, -1);
            stage.Fight.Ticked += () =>
            {
                for (var i = 0; i < stage.Fight.Events.Count; i++)
                    if (stage.Fight.Events[i] is { Type: BattleEventType.Hit, Source: < 4 } e && stage.Fight.Figures[e.Source].Unit.Config.ActionIn(ActionSlot.Arts)!.Id == e.ActionId)
                    {
                        blows[e.Source]++;
                        if (by >= 0 && by != e.Source) gap = Math.Max(gap, stage.Now - last);
                        (last, by) = (stage.Now, e.Source);
                    }
            };
            var (start, step) = (stage.Now, 0f);
            for (var i = 0; i < 4; i++) stage.Flick(i);
            for (var k = 0; k < 60 * 20; k++)
            {
                var pace = stage.Fight.Pace;
                stage.Next();
                step = Math.Max(step, stage.Fight.Pace - pace);
                var strike = stage.Fight.Figures.Take(4).Count(f => f.Unit.Action is { Phase: ActionPhase.Performing, Slot: ActionSlot.Arts } a && a.NextHit > 0 && Climax.LastLeft(stage.Fight, f.Unit) != null);
                if (strike > 1) shared++;
            }
            TestContext.Out.WriteLine($"LENGTH {speed}x {place} {party}: {last - start:0.00} s until the last blow, {shared * ArtsStage.Picture:0.00} s in which two strike at once, {gap:0.00} s the longest between two, blows {string.Join(" ", blows)}");
            for (var i = 0; i < 4; i++) Assert.That(blows[i], Is.EqualTo(stage.Fight.Figures[i].Unit.Config.ActionIn(ActionSlot.Arts)!.Hits.Length), stage.Fight.Figures[i].Id);
            Assert.That(shared, Is.Zero);
            Assert.That(gap, Is.LessThan(.3), "between the last blow of one and the first of the next");
            Assert.That(step, Is.LessThan(.1f), "from one picture to the next the fight gets no faster that one could see");
            Assert.That(last - start, Is.LessThanOrEqualTo(speed == 1 ? AtOnceSlow : party.Length == 0 ? FirstTeam : OtherTeams));
        }
    }
}
#endif
