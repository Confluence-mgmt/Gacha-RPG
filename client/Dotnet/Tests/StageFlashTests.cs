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

        private const int Cycle = 12;

        /// <summary>
        /// Why a few seconds of taps are enough below. Each tap sets up the same new stage, which knows nothing but how long the last light is ago. What he shows depends on that, and what the next one finds depends on what
        /// he showed: with quick taps some are still waiting when the next one comes, so it takes up to twelve taps until all is as it was, and not one round of the abilities. 60 taps in each order, quick and slow: from
        /// the 24th on each is the one twelve taps before, picture for picture. Light that adds up, or a pause that is gone or shorter after a while, in one mode or for one order only, is seen here.
        /// </summary>
        [Test]
        public void TwelveTapsLaterAllIsTheSame([ValueSource(typeof(StageFightTests), nameof(StageFightTests.WithSheets))] string unit,
            [Values("skill", "arts", "true_arts", "super_arts", "skill arts", "skill super_arts", "skill arts true_arts super_arts")] string taps, [Values(15, 48)] int apart, [Values(false, true)] bool calm)
        {
            var (stage, eye, order) = (StageFightTests.Of(unit), new PaintedEye(Book), taps.Split(' '));
            var films = new (float Light, float Cover, float Dark)[60][];
            for (var tap = 0; tap < films.Length; tap++)
            {
                films[tap] = new (float, float, float)[apart];
                Assert.IsTrue(stage.Play(order[tap % order.Length], atOnce: true));
                for (var i = 0; i < apart; i++)
                {
                    (stage.Show.ReducedFlashes, stage.Show.ReducedShake, stage.Bodies.ReducedFlashes) = (calm, calm, calm);
                    stage.Advance(Picture);
                    eye.Look(stage.Effects.Under, stage.Effects.Over, stage.Layout, stage.Fight.Gate.View);
                    films[tap][i] = (eye.Light.Sum(), eye.Cover.Sum(), stage.Show.Field.Sum(p => p.Alpha));
                }
            }
            stage.Stop();
            // "Skill" four times a second shows nothing: the next tap comes before the first light.
            if (apart > 15 || taps != "skill") Assert.That(films.Skip(Cycle).Take(Cycle).Max(film => film.Max(f => f.Light + f.Cover + f.Dark)), Is.GreaterThan(.2f), "there was something to look at");
            for (var tap = 2 * Cycle; tap < films.Length; tap++)
                for (var i = 0; i < apart; i++) Assert.AreEqual(films[tap - Cycle][i], films[tap][i], $"tap {tap + 1}, picture {i}");
        }

        /// <param name="seconds">From one tap to the next.</param>
        [Test]
        public void HoweverFastAFingerTaps([ValueSource(typeof(StageFightTests), nameof(StageFightTests.WithSheets))] string unit,
            [Values("skill", "arts", "true_arts", "super_arts", "skill arts", "skill super_arts", "skill arts true_arts super_arts")] string taps, [Values(.1f, .25f, .334f, .5f, .8f, 1.3f, 1.7f, 2.3f)] float seconds, [Values(false, true)] bool calm)
        {
            var stage = StageFightTests.Of(unit);
            var (count, eye, order) = (new FlashCount(stage.Layout), new PaintedEye(Book), taps.Split(' '));
            var (next, tapped, began) = (0f, 0, 0);
            // After the dark of a first light (StageFight.Dark) and one second more in which flashes are counted comes a whole cycle of twelve taps (TwelveTapsLaterAllIsTheSame), or the nine seconds that
            // every case had before where that is less. And each ability comes at least once, in four rounds where they are short. Without the dark the same eight cases are red as with nine seconds for each.
            float round = order.Length * seconds, start = 1.05f + 1 + seconds;
            var all = Math.Max(start + Math.Max(round, Math.Min(4 * round, 6)), Math.Min(start + (Cycle * seconds), 9));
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
