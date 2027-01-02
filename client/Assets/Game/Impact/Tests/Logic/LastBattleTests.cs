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
        public void ItNeverLiesOverACutIn([Values(-1f, 0f, .4f, 1.2f, 2f, 2.6f)] float second) => Play(second, false);

        /// <summary>In a fight together no cut-in holds the time: there only what the last gate of light lets through says that one is there.</summary>
        [Test]
        public void NorInARoom([Values(-1f, .4f, 1.2f, 2f)] float second) => Play(second, true);

        /// <summary>As the robot played it: three Arts one right after the other, as fast as a finger flicks, at 1x and at 2x.</summary>
        [Test]
        public void NorOverThreeInARow([Values(1, 2)] int speed, [Values(.15f, .6f)] float apart) => Play(apart, false, 3, speed);

        private static bool IsWord(WholeScreen screen) => screen.Desk.Overlay.Sheet.Groups.Any(g => g.On && g.Alpha > 0 && g.Id.StartsWith("Last/", StringComparison.Ordinal) && !g.Id.StartsWith("Last/Ray", StringComparison.Ordinal));

        private static void Play(float second, bool isTogether, int many = 2, int speed = 1)
        {
            var (faults, held, inTime, plays) = (new List<string>(), 0, 0, 0);
            var whole = .85f / speed; // it goes by the time of the fight, as everything in it
            for (var comes = -.3f; comes < 1.7f; comes += .22f)
            {
                var fight = RealFights.Start("u01 u02 u03 u04", "s1_5", 3, false, isTogether);
                var screen = new WholeScreen(fight, false, (float?)null, new SeenCutIns(null, _ => { }) { Mode = CutInMode.Full });
                while (fight.Clock.Speed != speed) fight.Clock.NextSpeed();
                for (var i = 0; i < 60 * 240 && !fight.Moment.LeadsToTheLast; i++) screen.Next();
                Assert.IsTrue(fight.Moment.LeadsToTheLast);
                var begins = fight.Moment.Since + 90;
                plays++;
                var due = begins - 12 + comes * SimInfo.TicksPerSecond;
                for (var i = 0; i < 600 && fight.Clock.Time < due; i++) screen.Next();
                var (from, runs, run, called) = (screen.Now, new List<float>(), 0f, new bool[many]);
                // What is there already when the cut-in is called is no new beginning.
                var wasThere = IsWord(screen);
                var what = $"it comes {comes:0.00} s after the word, the next one {second:0.0} s later: ";
                // By the time of the fight: when the last cut-in was there, and when the word.
                var (quiet, word) = (due, due);
                while (screen.Now < from + (many > 2 ? 12 : 9))
                {
                    for (var k = 0; k < many; k++)
                        if ((k == 0 || second >= 0) && !called[k] && screen.Now - from >= k * second)
                        {
                            called[k] = true;
                            screen.Show.Call(k, ActionSlot.Arts);
                        }
                    screen.Next();
                    var on = screen.Desk.Overlay.Sheet.Groups.Where(g => g.On && g.Alpha > 0 && g.Id.StartsWith("Last/", StringComparison.Ordinal)).Select(g => g.Id).ToArray();
                    // The limit of light may keep the thin rays for a tenth of a second, so that they do not go out as one flash too many. By then the cut-in covers nothing yet.
                    var isWord = IsWord(screen);
                    var isCutIn = (fight.Clock.Holds & Hold.CutIn) != 0;
                    var isPainted = fight.Gate.Hides(LightSheet.CutIn, LightBox.Everywhere) > .06f;
                    if (isTogether ? isPainted : isCutIn) held++;
                    if (isPainted || isCutIn) quiet = fight.Clock.Time;
                    if (isWord) word = fight.Clock.Time;
                    if (isCutIn && isWord) faults.Add(what + "the word stands over it");
                    if (on.Length > 0 && isPainted) faults.Add(what + on[0] + " lies over what it has painted");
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
                // Only where that would be too late it is dropped: 3 s after the start it has stood whole, or it is not said any more.
                var isLate = quiet + 18 + 1.55f * SimInfo.TicksPerSecond > begins + 90 - 3;
                if (comes < .8f && !isLate && runs.LastOrDefault() < whole) faults.Add(what + "nobody can read it: " + seen);
                if (word > begins + 90 + 1) faults.Add(what + $"it is said {(word - begins) / SimInfo.TicksPerSecond:0.0} s after the start");
                inTime += isLate ? 0 : 1;
                // One that is called when the word has just begun by itself cuts it short: nobody can know that.
                if (comes >= 0 && second <= 1.2f && runs.Skip(wasThere ? 1 : 0).Any(r => r < whole)) faults.Add(what + "it flickers: " + seen);
            }
            // The shortest is that of a friend in a room, alone: about half a second, 34 pictures.
            Assert.Greater(held / plays, 25, "there are cut-ins at all, in pictures of each play");
            TestContext.Out.WriteLine($"in time {inTime}");
            if (second <= 0) Assert.GreaterOrEqual(inTime, plays / 4, "and it is not dropped where there was time"); // in a room the time of the fight goes on under the cut-in, and fewer are left
            CollectionAssert.IsEmpty(faults.Distinct());
        }
    }
}
