using System;
using System.Linq;
using Game.BattleView;
using Game.Effects;
using Game.Effects.Tests;
using Game.Impact;
using Game.SummonScreens;
using Game.SummonScreens.Tests;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>
    /// Ruling R85 on the page of a banner, where a finger can end a move at any moment (T-276, review of pull request 422): "Skill" four times a second gave a fourth flash on 1.3 million square units. Judged by the eye
    /// of the painted fire, corner for corner, with the dark that lies under it, and not by what the gate itself counts.
    /// </summary>
    [Parallelizable(ParallelScope.Children)]
    public sealed class StageFlashTests
    {
        private static readonly string[] Moves = { "skill", "arts", "true_arts", "super_arts" };
        private const float Picture = 1f / 60;
        private static readonly PaintedBook Book = PaintedStage.Book;

        /// <summary>
        /// Why a few rounds of taps are enough below: each tap sets up the same new stage, which knows nothing but how long the last light is ago. So twenty rounds are played, more than a minute, and each of them is the
        /// second one again, picture for picture. Light that adds up, or a pause that gets shorter with each tap, is seen here.
        /// </summary>
        [Test]
        public void EachRoundOfTapsIsTheSame([ValueSource(typeof(StageFightTests), nameof(StageFightTests.WithSheets))] string unit)
        {
            const int apart = 48; // pictures from one tap to the next, .8 s: some taps find it still dark, and some begin
            var (stage, eye) = (StageFightTests.Of(unit), new PaintedEye(Book));
            var films = new System.Collections.Generic.List<(float Light, float Cover, float Dark)[]>();
            for (var round = 0; round < 20; round++)
            {
                var film = new System.Collections.Generic.List<(float, float, float)>();
                foreach (var move in Moves)
                {
                    Assert.IsTrue(stage.Play(move, atOnce: true));
                    for (var i = 0; i < apart; i++)
                    {
                        stage.Advance(Picture);
                        eye.Look(stage.Effects.Under, stage.Effects.Over, stage.Layout, stage.Fight.Gate.View);
                        film.Add((eye.Light.Sum(), eye.Cover.Sum(), stage.Show.Field.Sum(p => p.Alpha)));
                    }
                }
                films.Add(film.ToArray());
            }
            stage.Stop();
            Assert.That(films[1].Max(f => f.Light), Is.GreaterThan(1), "there was light to look at");
            for (var round = 2; round < films.Count; round++)
                for (var i = 0; i < films[1].Length; i++) Assert.AreEqual(films[1][i], films[round][i], $"round {round + 1}, picture {i}");
        }

        /// <param name="seconds">From one tap to the next.</param>
        [Test]
        public void HoweverFastAFingerTaps([ValueSource(typeof(StageFightTests), nameof(StageFightTests.WithSheets))] string unit,
            [Values("skill", "arts", "true_arts", "super_arts", "skill arts", "skill super_arts", "skill arts true_arts super_arts")] string taps, [Values(.1f, .25f, .334f, .5f, .8f, 1.3f, 1.7f, 2.3f)] float seconds, [Values(false, true)] bool calm)
        {
            var stage = StageFightTests.Of(unit);
            var (count, eye, order) = (new FlashCount(stage.Layout), new PaintedEye(Book), taps.Split(' '));
            var (next, tapped, began) = (0f, 0, 0);
            // Each tap sets up the same new stage, and of what was before it knows only the light of the last second (StageFight.Dark). So after that second and one more in which flashes are counted everything comes round
            // again: four rounds of the abilities where they are short, and one at least. Without the dark the same eight cases are red as with nine seconds for each.
            float round = order.Length * seconds, all = 1.05f + 1 + seconds + Math.Max(round, Math.Min(4 * round, 6));
            for (var t = 0f; t < all; t += Picture)
            {
                if (t >= next)
                {
                    Assert.IsTrue(stage.Play(order[tapped++ % order.Length], atOnce: true));
                    next += seconds;
                }
                (stage.Show.ReducedFlashes, stage.Show.ReducedShake, stage.Bodies.ReducedFlashes) = (calm, calm, calm);
                var (before, over) = (stage.Motion.Of(0) != null, stage.Advance(Picture));
                if (over) stage.Play(Moves[tapped % 4]);
                if (!before && stage.Motion.Of(0) != null) began++;
                eye.Look(stage.Effects.Under, stage.Effects.Over, stage.Layout, stage.Fight.Gate.View);
                var dark = 1f;
                foreach (var piece in stage.Show.Field)
                    if (piece.Alpha > 0 && piece.Picture == ImpactPicture.Square && piece.Width >= stage.Layout.Width) dark *= 1 - piece.Alpha;
                count.Take(i => (eye.Light[i], (1 - eye.Cover[i]) * dark));
            }
            TestContext.Out.WriteLine($"{unit}, {taps} every {seconds} s: {tapped} taps, {began} begun, a fourth flash on {count.Most:0} of {FlashGuard.Area:0}");
            Assert.LessOrEqual(count.Most, FlashGuard.Area, "a fourth flash within a second");
            if (seconds > StageFight.Dark + .2f) Assert.Greater(began, 1, "he plays what is asked of him");
            stage.Stop();
        }
    }
}
