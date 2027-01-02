#if !UNITY_5_3_OR_NEWER // whole fights, which need nothing of Unity: UnityJobTests.WhatUnityLeavesOutRunsHere
using System;
using System.Linq;
using Game.BattleView;
using NUnit.Framework;

namespace Game.Impact.Tests
{
    /// <summary>
    /// What a long play of the real app found (T-254): whole fights on Auto, four heroes, a glass of 1080 x 2400. All stood in one heap at the right edge, the place was gone for a third of the fight, and a grey box
    /// lay over the last blow.
    /// </summary>
    [Parallelizable(ParallelScope.Children)]
    public sealed class TallGlassTests
    {
        private static readonly string[] Party = { "u14", "u15", "u05", "u10" };
        private const float Spare = 12;

        /// <summary>A tall phone, one a little shorter, a small one (900 x 1600 in units of the canvas) a tablet, and the tallest that is sold (22:9).</summary>
        private static readonly (int Wide, int High)[] Glasses = { (1080, 2400), (1080, 2340), (1080, 1920), (1440, 1920), (1080, 2640) };

        [Test]
        public void TheStageIsUsed([Values("s1_1", "s1_4", "s1_5")] string place, [Values(1, 2)] int seed, [Values(1, 2, 3, 4)] int glass)
        {
            int all = 0, whole = 0, near = 0, free = 0, pairs = 0, apart = 0, pictures = 0, gone = 0;
            float darkest = 0, widest = 0;
            var spread = 0.0;
            var counted = 0;
            Play(place, seed, glass, stage =>
            {
                pictures++;
                var covers = 1f;
                for (var i = 0; i < ImpactShow.BehindTheFigures; i++)
                    if (stage.Show.Field[i] is var piece && piece.Alpha > 0 && piece.Width >= stage.Layout.Width && piece.Picture == ImpactPicture.Square) covers *= 1 - piece.Alpha;
                darkest = Math.Max(darkest, 1 - covers);
                if (1 - covers > .85f) gone++;
                if (CastingTests.IsCovered(stage) || stage.Fight.Moment.Kind != MomentKind.None) return;
                var figures = stage.Fight.Figures;
                var heroes = Enumerable.Range(0, 4).Where(i => stage.IsThere(i) && i != stage.Show.Casting.Lead && figures[i].Goes < .01f).ToArray();
                var foes = Enumerable.Range(4, figures.Count - 4).Where(i => stage.IsThere(i) && figures[i].Unit.Alive).ToArray();
                foreach (var i in heroes)
                {
                    all++;
                    var on = stage.Fight.PlaceOnGlass(stage.Layout, figures[i]);
                    if (on.X - (on.Width / 2) > -Spare && on.X + (on.Width / 2) < stage.Layout.Width + Spare) whole++;
                    foreach (var foe in foes)
                    {
                        near++;
                        if (Math.Max(stage.HiddenShare(i, o => o == foe), stage.HiddenShare(foe, o => o == i)) <= .25f) free++;
                    }
                    foreach (var other in heroes.Where(o => o > i))
                    {
                        pairs++;
                        if (Math.Max(stage.HiddenShare(i, o => o == other), stage.HiddenShare(other, o => o == i)) <= .25f) apart++;
                    }
                }
                if (foes.Length == 0 || heroes.Length == 0) return;
                float left = foes.Min(i => stage.Seen(i).Box.Left), right = heroes.Max(i => stage.Seen(i).Box.Right);
                (spread, counted, widest) = (spread + ((right - left) / stage.Layout.Width), counted + 1, Math.Max(widest, (right - left) / stage.Layout.Width));
            });
            TestContext.Out.WriteLine($"{place} {seed} on {Glasses[glass - 1]}: {whole / (float)all:0.000} whole, {free / (float)near:0.000} free of an enemy, {apart / (float)Math.Max(1, pairs):0.000} apart, {spread / counted:0.00} of the width used, the place hidden by {darkest:0.00} at most, gone in {gone / (float)pictures:0.000} of {pictures / 60} s");
            Assert.That(whole / (float)all, Is.GreaterThanOrEqualTo(.99f), "nobody is cut by the edge at rest");
            Assert.That(free / (float)near, Is.GreaterThanOrEqualTo(.95f), "no heap with the enemies");
            Assert.That(apart / (float)Math.Max(1, pairs), Is.GreaterThanOrEqualTo(.95f), "and none of the heroes");
            Assert.That(spread / counted, Is.GreaterThanOrEqualTo(.6), "of the width");
            Assert.That(gone, Is.Zero, "the place is seen whenever no cut-in lies over it");
        }

        /// <summary>
        /// The camera comes near, and on a tall glass it shows less than the field is wide: whoever stood whole in the field was cut by the edge of the glass. Every kind of enemy, each alone on this, on all glasses.
        /// </summary>
        [Test]
        public void NoEnemyIsCut([Values("s1_3", "s2_5", "s3_9", "s1_10", "s2_10", "s3_10", "d_evolve_light_1", "raid_dawn_herald_1")] string place, [Values(1, 2, 3, 4, 5)] int glass, [Values] bool hasArts)
        {
            int all = 0, cut = 0, looks = 0;
            var most = 0f;
            var who = new System.Collections.Generic.SortedDictionary<string, (int All, int Cut, float Most, double At)>();
            Play(place, glass, glass, stage =>
            {
                if (++looks % 6 != 0 || CastingTests.IsCovered(stage) || stage.Fight.Moment.Kind != MomentKind.None) return;
                for (var i = 4; i < stage.Fight.Figures.Count; i++)
                {
                    var figure = stage.Fight.Figures[i];
                    if (!stage.IsThere(i) || !figure.Unit.Alive || figure.RunUp != 0) continue;
                    var box = stage.Seen(i).Box;
                    if (EnemyFigures.BodyOf(figure.Id) is { } body) // what he does now, and how far he goes for it
                    {
                        var (pose, forward, _) = EnemyMoves.Now(stage.Fight, figure);
                        var (back, front, _) = EnemyFigures.WholeOf(body, pose);
                        var x = stage.Fight.PlaceSeen(stage.Layout, figure).X + (forward * FieldLayout.ArtPixel);
                        box = new LightBox(x - (back * FieldLayout.ArtPixel), box.Top, x + (front * FieldLayout.ArtPixel), box.Bottom);
                    }
                    var view = stage.Fight.Gate.View;
                    var past = Math.Max(-view.OnGlass(box.Left, 0).X, view.OnGlass(box.Right, 0).X - stage.Layout.Width);
                    all++;
                    if (past > 1) cut++;
                    most = Math.Max(most, past);
                    var was = who.TryGetValue(figure.Id, out var old) ? old : default;
                    who[figure.Id] = (was.All + 1, was.Cut + (past > 1 ? 1 : 0), Math.Max(was.Most, past), past > was.Most ? stage.Now : was.At);
                }
            }, hasArts);
            TestContext.Out.WriteLine($"CUT {place} on {Glasses[glass - 1]}{(hasArts ? " with Arts" : "")}: {cut} of {all}, by {most:0} at most: " + string.Join(", ", who.Select(w => $"{w.Key} {w.Value.Cut}/{w.Value.All} by {w.Value.Most:0} at {w.Value.At:0.00}")));
            Assert.That(all, Is.GreaterThan(50));
            Assert.That(cut, Is.Zero, "pictures in which the edge cuts an enemy");
        }

        /// <summary>The light round the rim at the last blow: round and soft, in the color of the blow, and past the glass on every side however the camera shakes.</summary>
        [Test]
        public void TheLastBlowLeavesNoBox([Values("s1_1", "s1_4", "s1_5")] string place, [Values] bool isByAnArts)
        {
            int seen = 0, wide = 0;
            float view = 0, brightest = 0;
            for (var seed = 1; seed <= 3; seed++) Play(place, seed, 1, stage => // the gate may have no room for this light in one of them
            {
                wide += CoversAllOrNothing(stage);
                var rim = stage.Show.Field[HitShow.LastFlash];
                if (!(rim.Alpha > 0)) return;
                seen++;
                Assert.That(rim.Alpha, Is.LessThanOrEqualTo(.45f), "at .7 it was a colored frame round the whole glass, which the judges took for a box");
                brightest = Math.Max(brightest, rim.Alpha);
                StringAssert.StartsWith("element_", rim.Tint == "gold" ? "element_" : rim.Tint);
                var camera = stage.Fight.Gate.View;
                var (left, top) = camera.OnGlass(rim.X - (rim.Width / 2), rim.Y - (rim.Height / 2));
                var (right, low) = camera.OnGlass(rim.X + (rim.Width / 2), rim.Y + (rim.Height / 2));
                view = Math.Max(view, Math.Max(Math.Max(left, top), Math.Max(stage.Layout.Width - right, stage.Layout.FieldHeight - low)));
                Assert.That(Math.Abs(stage.Show.ShakeX) + Math.Abs(stage.Show.ShakeY), Is.LessThan(stage.Layout.Width * (HitShow.EdgeLarge - 1) / 2), "no strip is free while it shakes");
            }, isByAnArts);
            // Where an Arts strikes the last blow the gate has often no room for the light round the rim: then there is none, and whatever else is wide is asked.
            Assert.That(isByAnArts ? wide : seen, Is.GreaterThan(5));
            Assert.That(view, Is.LessThanOrEqualTo(0), "over the whole glass");
            if (!isByAnArts) Assert.That(brightest, Is.GreaterThan(.2f), "and it is there");

            var (across, high) = Painter.SizeOf(ImpactPicture.Edge);
            var pixels = Painter.Paint(ImpactPicture.Edge);
            float At(int x, int y) => pixels[(((y * across) + x) * 4) + 3] / 255f;
            // Along a line of equal distance from the rim a box is the same all the way. This is round: it is stronger toward the corners.
            Assert.That(At(across / 8, high / 8), Is.GreaterThan(At(across / 8, high / 2) + .1f), "round");
            for (var x = 1; x < across; x++) Assert.That(Math.Abs(At(x, high / 2) - At(x - 1, high / 2)), Is.LessThan(.05f), "soft");
        }

        /// <summary>Whatever is as wide as the place and has a straight edge reaches past the glass on both sides, wherever the camera is: else the edge is seen.</summary>
        private static int CoversAllOrNothing(ArtsStage stage)
        {
            var wide = 0;
            var (camera, shake) = (stage.Fight.Gate.View, Math.Abs(stage.Show.ShakeX));
            for (var i = 0; i < stage.Show.Field.Length; i++)
            {
                var piece = stage.Show.Field[i];
                if (!(piece.Alpha > .01f) || piece.Picture is not (ImpactPicture.Square or ImpactPicture.Edge or ImpactPicture.Rush) || piece.Width < stage.Layout.Width * .7f || piece.Height < stage.Layout.FieldHeight * .3f) continue;
                float left = camera.OnGlass(piece.X - (piece.Width / 2), 0).X, right = camera.OnGlass(piece.X + (piece.Width / 2), 0).X;
                Assert.That(left + shake, Is.LessThanOrEqualTo(0), $"{stage.Now:0.00}: {piece.Picture} {i} leaves a strip at the left");
                Assert.That(right - shake, Is.GreaterThanOrEqualTo(stage.Layout.Width), $"{stage.Now:0.00}: {piece.Picture} {i} leaves a strip at the right");
                wide++;
            }
            return wide;
        }

        /// <param name="isByAnArts">All have their Arts at every moment, so one of them strikes the last blow too.</param>
        private static void Play(string place, int seed, int glass, Action<ArtsStage> look, bool isByAnArts = false)
        {
            var stage = new ArtsStage(place, (ulong)seed, true, party: Party, enemiesFall: true, height: Glasses[glass - 1].High, width: Glasses[glass - 1].Wide);
            for (var k = 0; k < 60 * 70 && !stage.Fight.IsOver; k++)
            {
                for (var i = 0; i < 4 && isByAnArts; i++) stage.Fill(i, 100_000);
                stage.Next();
                look(stage);
            }
            for (var k = 0; k < 60; k++)
            {
                stage.Next();
                if (stage.Show.Field[HitShow.LastFlash].Alpha > 0) look(stage);
            }
        }
    }
}

#endif
