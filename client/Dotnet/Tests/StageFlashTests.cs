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

        /// <param name="seconds">From one tap to the next.</param>
        [Test]
        public void HoweverFastAFingerTaps([ValueSource(typeof(StageFightTests), nameof(StageFightTests.WithSheets))] string unit,
            [Values("skill", "arts", "true_arts", "super_arts", "skill arts", "skill super_arts", "skill arts true_arts super_arts")] string taps, [Values(.1f, .25f, .334f, .5f, .8f, 1.3f, 1.7f, 2.3f)] float seconds, [Values(false, true)] bool calm)
        {
            var stage = StageFightTests.Of(unit);
            var (count, eye, order) = (new FlashCount(stage.Layout), new PaintedEye(PaintedBook.Read(System.IO.File.ReadAllText(System.IO.Path.Combine(Menu.Tests.PaperMenu.Repo, "client/Assets/Art/Effects/Resources/PaintedEffects/fire/painted.json")))), taps.Split(' '));
            var (next, tapped, began) = (0f, 0, 0);
            for (var t = 0f; t < 9; t += Picture)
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
            if (seconds > StageFight.Dark + .2f) Assert.Greater(began, 2, "he plays what is asked of him");
            stage.Stop();
        }
    }
}
