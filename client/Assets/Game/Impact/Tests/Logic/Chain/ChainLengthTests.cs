#if !UNITY_5_3_OR_NEWER // whole fights, which need nothing of Unity: UnityJobTests.WhatUnityLeavesOutRunsHere
using System;
using System.Collections.Generic;
using System.Linq;
using Game.BattleOverlay;
using Game.Sim;
using NUnit.Framework;

namespace Game.Impact.Tests
{
    /// <summary>
    /// Four abilities asked for at once, by 48 teams out of all ten heroes: how long the player waits until the last one has struck, and how long the enemy may strike meanwhile (T-264). Three teams were asked before,
    /// and the longest chain was a second longer than any of theirs.
    /// </summary>
    [Parallelizable(ParallelScope.Children)]
    public sealed class ChainLengthTests
    {
        private static readonly string[] Ten = { "u01", "u02", "u03", "u04", "u05", "u07", "u08", "u10", "u14", "u15" };
        private const int Teams = 48, InOne = 12;

        /// <summary>Two heaviest blows are two for the eye. Two in one tick are one.</summary>
        private const double Apart = .31;

        /// <summary>In seconds, and the ticks of the mean: decided for the plain and the third level, and of the second one as long as it was before T-264.</summary>
        private static (double Seconds, int Ticks) Most(ActionSlot level, int speed) => (level, speed) switch
        {
            (ActionSlot.Arts, 1) => (6.3, 105),
            (ActionSlot.Arts, _) => (4.7, 120),
            (ActionSlot.TrueArts, 1) => (6.5, 112),
            (ActionSlot.TrueArts, _) => (5.65, 130),
            (_, 1) => (8.2, 178),
            _ => (6, 195),
        };

        [Test]
        public void FourAtOnce([Values(ActionSlot.Arts, ActionSlot.TrueArts, ActionSlot.SuperArts)] ActionSlot level, [Values(1, 2)] int speed, [Values(0, 1, 2, 3)] int part)
        {
            var dice = new Random(264);
            var teams = Enumerable.Range(0, Teams).Select(_ => Ten.OrderBy(x => dice.Next()).Take(4).ToArray()).ToArray();
            var (most, longest, who, ticks, nameless, near, gaps) = (Most(level, speed), 0.0, "", 0, 0, 0, 0);
            for (var n = part * InOne; n < (part + 1) * InOne; n++)
            {
                var chain = Play(level, speed, n, teams[n]);
                var what = $"{string.Join(",", teams[n])}, team {n}";
                if (chain.Seconds > longest) (longest, who) = (chain.Seconds, what);
                ticks += chain.Ticks;
                (near, gaps) = (near + chain.Gaps.Count(g => g < (speed == 1 ? 12 : 16)), gaps + chain.Gaps.Count);
                nameless += chain.Shown.Count(s => s == 0);
                for (var i = 0; i < 4; i++) Assert.That(chain.Blows[i], Is.EqualTo(chain.HitsOf[i]), $"{what}: blows of {teams[n][i]}");
                Assert.That(chain.Shown.Max(), Is.LessThanOrEqualTo(1), $"{what}: how often a cut-in comes");
                Assert.That(chain.Heaviest, Is.GreaterThanOrEqualTo(Apart), $"{what}: between two heaviest blows");
                Assert.That(chain.Faster, Is.LessThan(.1f), $"{what}: from one picture to the next the fight gets no faster that one could see");
                Assert.That(chain.OfAnother, Is.Empty, $"{what}: whose heaviest blow falls has the stage");
                Assert.That(chain.Plain, Is.Zero, $"{what}: pictures in which somebody runs through with a plain attack while others wait for their turn");
            }
            TestContext.Out.WriteLine($"LENGTH {level} {speed}x: {longest:0.00} s at most, {who}; {ticks / (float)InOne:0} ticks; {nameless} of {InOne * 4} without a cut-in");
            Assert.That(Math.Round(longest, 3), Is.LessThanOrEqualTo(most.Seconds), who); // 360 sixtieths add up to 6.0000003
            // The sim alone, without what a hit holds: a third of a second at 1x and half of it more at 2x. Now and then one is nearer, for how long somebody walks is only reckoned in advance.
            Assert.That(near, Is.LessThanOrEqualTo(gaps / 8), $"of {gaps} heaviest blows that fall nearer to the one before");
            Assert.That(ticks / (float)InOne, Is.LessThanOrEqualTo(most.Ticks), "ticks, and in each of them the enemy strikes");
            // In the light of the seconds before there is now and then no room for one: then he has his name alone.
            Assert.That(nameless, Is.LessThanOrEqualTo(1));
        }

        private sealed class Chain
        {
            public double Seconds, Heaviest = double.PositiveInfinity;
            public readonly List<int> Gaps = new();
            public int Ticks, Plain;
            public float Faster;
            public string OfAnother = "";
            public readonly int[] Blows = new int[4], HitsOf = new int[4], Shown = new int[4];
        }

        private static Chain Play(ActionSlot level, int speed, int n, string[] team)
        {
            var chain = new Chain();
            var stage = new ArtsStage(n % 2 == 0 ? ArtsStage.Giant : ArtsStage.Story, (ulong)(n + 1), party: team, height: 2400);
            foreach (var id in team.Where(Paintings.Heroes.Contains)) stage.Show.Hang(id, Paintings.Of(id));
            while (stage.Fight.Clock.Speed != speed) stage.Fight.Clock.NextSpeed();
            for (var k = 0; k < 20 + (n * 7); k++) stage.Next(); // at another moment of the fight each time
            var bars = level - ActionSlot.Arts + 1;
            for (var i = 0; i < 4; i++) stage.Fill(i, bars * 100_000);
            for (var i = 0; i < 4; i++) chain.HitsOf[i] = stage.Fight.Figures[i].Unit.Config.ActionIn(level)!.Hits.Length;
            var (start, tick, heavy, heavyTick) = (stage.Now, stage.Fight.State.Tick, -1.0, -1L);
            var struck = new List<int>();
            stage.Fight.Ticked += () =>
            {
                for (var i = 0; i < stage.Fight.Events.Count; i++)
                {
                    if (stage.Fight.Events[i] is not { Type: BattleEventType.Hit, Source: >= 0 and < 4 } e || stage.Fight.Figures[e.Source].Unit.Config.ActionIn(level) is not { } action || action.Id != e.ActionId) continue;
                    chain.Blows[e.Source]++;
                    (chain.Seconds, chain.Ticks) = (stage.Now - start, (int)(stage.Fight.State.Tick - tick));
                    if (Climax.HitOf(action) != e.HitIndex) continue;
                    if (heavy >= 0) chain.Gaps.Add((int)(stage.Fight.State.Tick - heavyTick));
                    if (heavy >= 0 && heavyTick != stage.Fight.State.Tick) chain.Heaviest = Math.Min(chain.Heaviest, stage.Now - heavy);
                    (heavy, heavyTick) = (stage.Now, stage.Fight.State.Tick);
                    struck.Add(e.Source);
                }
            };
            for (var i = 0; i < 4; i++) for (var l = 0; l < bars; l++) stage.Flick(i);
            var was = -1;
            // Until two seconds after the last blow, when all of them are long back: what the chain is asked for has been by then.
            for (int k = 0, after = 0; k < 60 * 20 && after < 120; k++)
            {
                if (chain.Blows.Sum() >= chain.HitsOf.Sum()) after++;
                struck.Clear();
                var pace = stage.Fight.Pace;
                stage.Next();
                chain.Faster = Math.Max(chain.Faster, stage.Fight.Pace - pace);
                var casting = stage.Show.Casting;
                if (struck.Count == 1 && casting.Lead != struck[0]) chain.OfAnother += $"{team[struck[0]]} at {stage.Now:0.00} ";
                if (chain.Blows.Sum() > 0 && chain.Blows.Sum() < chain.HitsOf.Sum() && casting.Lead >= 0 && !casting.Casts(casting.Lead)) chain.Plain++;
                var on = stage.Show.CutIn.IsOn && CutInShow.HasPanel(stage.Show.Over) ? stage.Show.OnTheGlass.Unit : -1;
                if (on is >= 0 and < 4 && on != was) chain.Shown[on]++;
                was = on;
            }
            return chain;
        }
    }
}
#endif
