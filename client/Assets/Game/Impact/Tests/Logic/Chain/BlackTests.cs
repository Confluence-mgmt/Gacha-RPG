#if !UNITY_5_3_OR_NEWER // whole fights, which need nothing of Unity: UnityJobTests.WhatUnityLeavesOutRunsHere
using System;
using System.Linq;
using Game.BattleView;
using NUnit.Framework;

namespace Game.Impact.Tests
{
    /// <summary>The field is never black for longer than the moment in which the next enemies come, whenever somebody swipes (T-264).</summary>
    [Parallelizable(ParallelScope.Children)]
    public sealed class BlackTests
    {
        /// <summary>The dark between two waves of its own accord, at the usual speed, with two pictures to spare.</summary>
        private const float OfAWave = .62f;

        private const float Black = .004f;

        [Test]
        public void TheFieldIsNeverBlackForLong([Values("s1_1", "s1_4")] string place, [Values(true, false)] bool isAuto, [Values(1, 2)] int speed)
        {
            foreach (var isWave in new[] { false, true })
                for (var after = 0; after <= 100; after += 20)
                {
                    var stage = new ArtsStage(place, 1, isAuto, enemiesFall: true);
                    while (stage.Fight.Clock.Speed != speed) stage.Fight.Clock.NextSpeed();
                    foreach (var id in stage.Fight.Figures.Where(f => !f.IsEnemy).Select(f => f.Id).Distinct().Where(Paintings.Heroes.Contains)) stage.Show.Hang(id, Paintings.Of(id));
                    var played = new PlayedGlass(stage, place);
                    var glass = new Glass(stage.Fight, stage.Layout, .04f) { HasOrderOfBlows = true, Hers = Hers.Value, Painted = played, ShadowOf = played.ShadowOf };
                    var (black, since) = (0f, isWave ? -1 : 0);
                    for (var k = 0; k < (since < 0 ? 60 * 40 : since + 300) && !stage.Fight.IsOver; k++)
                    {
                        for (var i = 0; i < 4; i++) stage.Fill(i, 100_000);
                        if (since < 0 && stage.Fight.Moment.Kind == MomentKind.Between) since = k;
                        var at = since < 0 ? -1 : k - since;
                        for (var i = 0; i < 2; i++) if (at == after + (i * 6)) stage.Flick(i);
                        stage.Next();
                        if (at < 0 || k % 3 != 0) continue;
                        glass.Draw(stage.Show, stage.Effects, bodies: stage.Bodies);
                        var light = 0f;
                        for (var y = 0; y < glass.Height; y++) for (var x = 0; x < glass.Width; x++) light += glass.Gray(x, y) / glass.Height / glass.Width;
                        var isBlack = light * (1 - stage.Fight.WayDark) < Black && CutInShow.Covering(stage.Show.Over) == 0; // what the painting covers is no field
                        black = isBlack ? black + (3 * ArtsStage.Picture) : 0;
                        var where = $"swiped {after} pictures after {(isWave ? "a wave began to change" : "the start")}, black at {stage.Now:0.0} for {black:0.00} s";
                        Assert.That(black, Is.LessThanOrEqualTo(stage.Fight.Moment.Kind == MomentKind.Between ? OfAWave : .1f), where);
                    }
                }
        }

        /// <summary>At three to fifteen pictures a second it lasts no longer: it goes by real time.</summary>
        [Test]
        public void AStutterDoesNotStretchTheDarkBetweenTwoWaves([Values(3, 6, 15, 60)] int perSecond)
        {
            var stage = new ArtsStage("s1_4", 1, true, enemiesFall: true);
            var (dark, longest, ways, was) = (0f, 0f, 0, false);
            for (var k = 0; k < perSecond * 60 && !stage.Fight.IsOver; k++)
            {
                stage.Next(1f / perSecond);
                var isOn = stage.Fight.Moment.Kind == MomentKind.Between;
                if (isOn && !was) ways++;
                was = isOn;
                dark = stage.Fight.WayDark > .9f ? dark + (1f / perSecond) : 0;
                longest = Math.Max(longest, dark);
            }
            Assert.That(ways, Is.GreaterThan(0));
            Assert.That(longest, Is.LessThanOrEqualTo(OfAWave + (1f / perSecond)));
        }

        /// <summary>
        /// Whole fights with an Arts as often as one can: in every picture outside the way to the next battle about a quarter of the place still shows through its dark. Once nothing of it was left while all fighters stood there, 2.3 s
        /// long. And the name of an ability comes and goes in the middle, also when the next one cuts it short: half of one slid over the field.
        /// </summary>
        [Test]
        public void ThePlaceIsAlwaysThereAndNoNameIsCut([Values("s1_4", "s1_5")] string place, [Values("u08,u15,u05,u07", "u01,u02,u04,u05")] string party, [Values(true, false)] bool isAuto)
        {
            var stage = new ArtsStage(place, 1, isAuto, party: party.Split(','), enemiesFall: true, height: 2400);
            foreach (var id in party.Split(',').Where(Paintings.Heroes.Contains)) stage.Show.Hang(id, Paintings.Of(id));
            var names = 0;
            for (var k = 0; k < 60 * 45 && !stage.Fight.IsOver; k++)
            {
                for (var i = 0; i < 4; i++) stage.Fill(i, 100_000);
                if (k % 20 == 0) stage.Flick(k / 20 % 4);
                stage.Next();
                if (stage.Fight.Moment.Kind == MomentKind.Between) continue;
                // Kaeda's film has a deeper one (R98), and its fire fills the field then.
                var hers = Array.FindIndex(stage.Fight.Figures.Take(4).ToArray(), f => f.Id == "u01");
                Assert.That(stage.Show.Field[0].Alpha, Is.LessThanOrEqualTo(hers >= 0 && stage.Bodies.Of(hers) != null ? ImpactShow.SheetCovers : ImpactShow.FloodIsDrawn + .01f), $"at {stage.Now:0.00}");
                if (!(stage.Show.Name.Alpha > 0)) continue;
                names++;
                Assert.That(stage.Show.CutIn.IsOn, $"a name and no cut-in at {stage.Now:0.00}");
                Assert.That(stage.Show.Name.X, Is.EqualTo(stage.Layout.Width / 2).Within(1f), $"at {stage.Now:0.00}");
            }
            Assert.That(names, Is.GreaterThan(30));
        }

        private static readonly Lazy<Drawings> Hers = new Lazy<Drawings>(() => new Drawings(CameraPictures.Read));
    }
}
#endif
