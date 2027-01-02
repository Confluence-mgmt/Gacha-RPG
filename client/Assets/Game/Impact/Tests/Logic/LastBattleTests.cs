using System;
using System.Collections.Generic;
using System.Linq;
using Game.BattleView;
using Game.Sim;
using NUnit.Framework;

namespace Game.Impact.Tests
{
    /// <summary>
    /// The robot saw "Last battle" for 1.8 s as a pale band over the faces of two cut-ins: the cut-in stops the time, and the band stood still in the middle of its flash. Here the real cut-ins come at every
    /// moment of the word, one or two of them (R120, T-274).
    /// </summary>
    public sealed class LastBattleTests
    {
        /// <param name="second">So many seconds after the first cut-in the second one is called. Below 0: there is none.</param>
        [Test]
        public void ItNeverLiesOverACutIn([Values(-1f, 0f, .4f, 1.2f, 2f, 2.6f)] float second)
        {
            var (faults, held) = (new List<string>(), 0);
            for (var comes = -.3f; comes < 1.7f; comes += .15f)
            {
                var fight = RealFights.Start("u01 u02 u03 u04", "s1_5", 3, false, false);
                var screen = new WholeScreen(fight, false, (float?)null, new SeenCutIns(null, _ => { }) { Mode = CutInMode.Full });
                for (var i = 0; i < 60 * 240 && !fight.Moment.LeadsToTheLast; i++) screen.Next();
                Assert.IsTrue(fight.Moment.LeadsToTheLast);
                var due = fight.Moment.Since + 78 + comes * SimInfo.TicksPerSecond;
                for (var i = 0; i < 600 && fight.Clock.Time < due; i++) screen.Next();
                var (from, runs, run, called) = (screen.Now, new List<float>(), 0f, new bool[2]);
                var what = $"it comes {comes:0.00} s after the word, the next one {second:0.0} s later: ";
                while (screen.Now < from + 9)
                {
                    for (var k = 0; k < 2; k++)
                        if ((k == 0 || second >= 0) && !called[k] && screen.Now - from >= k * second)
                        {
                            called[k] = true;
                            screen.Show.Call(k, ActionSlot.Arts);
                        }
                    screen.Next();
                    var on = screen.Desk.Overlay.Sheet.Groups.Where(g => g.On && g.Alpha > 0 && g.Id.StartsWith("Last/", StringComparison.Ordinal)).Select(g => g.Id).ToArray();
                    // The limit of light may keep the thin rays for a tenth of a second, so that they do not go out as one flash too many. By then the cut-in covers nothing yet.
                    var isWord = on.Any(id => !id.StartsWith("Last/Ray", StringComparison.Ordinal));
                    var isCutIn = (fight.Clock.Holds & Hold.CutIn) != 0;
                    if (isCutIn) held++;
                    if (isCutIn && isWord) faults.Add(what + "the word stands over it");
                    if (on.Length > 0 && fight.Gate.Hides(LightSheet.CutIn, LightBox.Everywhere) > .05f) faults.Add(what + on[0] + " lies over what it has painted");
                    if (isWord) run += Stage.Picture;
                    else if (run > 0)
                    {
                        runs.Add(run);
                        run = 0;
                    }
                }
                var seen = string.Join(", ", runs.Select(r => r.ToString("0.00")));
                TestContext.Out.WriteLine(what + "seen for " + seen);
                // Either it was there before and could be read, or it comes back whole. And it does not strike between two that follow each other at once.
                if (comes < .8f && runs.LastOrDefault() < .85f) faults.Add(what + "nobody can read it: " + seen);
                if (comes >= 0 && second <= 1.2f && runs.Count(r => r < .85f) > 0) faults.Add(what + "it flickers: " + seen);
            }
            Assert.Greater(held, 500, "there are cut-ins at all");
            CollectionAssert.IsEmpty(faults.Distinct());
        }
    }
}
