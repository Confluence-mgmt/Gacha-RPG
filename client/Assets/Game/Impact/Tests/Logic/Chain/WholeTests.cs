#if !UNITY_5_3_OR_NEWER // whole fights, which need nothing of Unity: UnityJobTests.WhatUnityLeavesOutRunsHere
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.BattleView;
using NUnit.Framework;

namespace Game.Impact.Tests
{
    /// <summary>
    /// What one sees of each figure, by the pixels of his drawing with his weapon (T-264): until now bodies were counted without, and four heroes with a ring, a scythe and a glaive in one heap were called apart.
    /// </summary>
    [Parallelizable(ParallelScope.Children)]
    public sealed class WholeTests
    {
        private const float Scale = .1f, AQuarter = .25f, AFace = .1f;
        private static readonly string[] Ten = { "u01", "u02", "u03", "u04", "u05", "u07", "u08", "u10", "u14", "u15" };

        /// <summary>Each team that a new player can have, as it stands.</summary>
        [Test]
        public void EachTeamStandsApart([Values("s1_1", ArtsStage.Giant)] string place, [Values(0, 1, 2, 3, 4, 5, 6)] int part)
        {
            Need();
            var count = new Count();
            var at = 0;
            for (var bits = 0; bits < 1 << Ten.Length; bits++)
            {
                var team = Ten.Where((_, i) => (bits >> i & 1) != 0).ToArray();
                if (team.Length != 4 || at++ % 7 != part) continue;
                // In another order each time: who is the captain decides nothing here.
                team = team.Skip(at % 4).Concat(team.Take(at % 4)).ToArray();
                var stage = new ArtsStage(place, 1, party: team, height: 2400);
                for (var k = 0; k < 12; k++) stage.Next();
                count.Look(stage, new Glass(stage.Fight, stage.Layout, Scale) { Hers = Hers.Value, Painted = new PlayedGlass(stage, place) }, string.Join(" ", team), false);
            }
            count.Say();
            Assert.That(count.Most, Is.LessThanOrEqualTo(AQuarter), count.Who);
            Assert.That(count.Face, Is.LessThanOrEqualTo(AFace), count.WhoseFace);
        }

        /// <summary>Whole fights, to the end and a moment longer: whoever is on his place.</summary>
        [Test]
        public void NobodyIsInAHeap([Values("s1_1", "s1_2", "s1_3", "s1_4", "s1_5", ArtsStage.Giant)] string place, [Values("u14,u15,u05,u10", "u01,u02,u04,u05", "u07,u01,u14,u03", "u08,u15,u02,u14")] string party)
        {
            Need();
            var count = new Count();
            var stage = new ArtsStage(place, 1, true, party: party.Split(','), enemiesFall: true, height: 2400);
            var glass = new Glass(stage.Fight, stage.Layout, Scale) { Hers = Hers.Value, Painted = new PlayedGlass(stage, place) };
            var over = 0;
            for (var k = 0; k < 60 * 30 && over < 90; k++)
            {
                stage.Next();
                if (stage.Fight.IsOver) over++;
                if (k % 10 == 0 && !CastingTests.IsCovered(stage)) count.Look(stage, glass, $"{stage.Now:0.0}", true);
            }
            count.Say();
            Assert.That(count.Good, Is.GreaterThanOrEqualTo(.95f), count.Who);
            Assert.That(count.Faces, Is.GreaterThanOrEqualTo(.97f), count.WhoseFace);
            // In a leap and in the moment in which the camera strikes a weapon may pass the edge, and no longer.
            Assert.That(count.Cut, Is.LessThanOrEqualTo(.1f), count.WhoIsCut);
        }

        private static void Need()
        {
            if (File.ReadAllBytes(ArtsStage.InRepo("client/Assets/Art/Units/u02/atlas_0.png"))[0] != 0x89) Assert.Ignore("the pictures are not fetched: git lfs pull");
        }

        private static readonly Lazy<Drawings> Hers = new Lazy<Drawings>(() => new Drawings(CameraPictures.Read));

        private sealed class Count
        {
            private int _all, _good, _faces, _seen, _cut;
            private readonly Dictionary<string, int> _whoIsCut = new Dictionary<string, int>();

            public float Most { get; private set; }
            public float Face { get; private set; }
            public string Who { get; private set; } = "";
            public float Cut => _cut / (float)Math.Max(1, _seen);
            public string WhoIsCut => $"{_cut} of {_seen} cut by the glass: {string.Join(", ", _whoIsCut.OrderByDescending(w => w.Value).Take(8).Select(w => $"{w.Key} {w.Value}"))}";
            public string WhoseFace { get; private set; } = "";
            public float Good => _good / (float)Math.Max(1, _all);
            public float Faces => _faces / (float)Math.Max(1, _all);

            /// <summary>How much of each one on his place others hide who are on theirs.</summary>
            public void Look(ArtsStage stage, Glass glass, string when, bool isPlayed)
            {
                var figures = stage.Fight.Figures;
                var there = Enumerable.Range(0, figures.Count).Where(i => stage.IsThere(i) && (figures[i].IsEnemy ? isPlayed && figures[i].Unit.Alive : !isPlayed || ((i != stage.Show.Casting.Lead || figures[i].Pose == Pose.Victory) && Math.Abs(figures[i].Goes) < .01f && !(stage.Motion.Of(i) is { Action: not Motion.MotionAction.Victory })))).ToArray();
                var shapes = there.ToDictionary(i => i, i => glass.ShapeOf(figures[i], stage.Bodies));
                // Whoever is there, also who leads: a weapon that the edge of the glass cuts off.
                for (var i = 0; i < figures.Count; i++)
                {
                    if (!stage.IsThere(i) || (figures[i].IsEnemy && !(isPlayed && figures[i].Unit.Alive))) continue;
                    _seen++;
                    var beyond = (shapes.TryGetValue(i, out var his) ? his : glass.ShapeOf(figures[i], stage.Bodies)).Count(k => k % glass.Width == 0 || k % glass.Width == glass.Width - 1);
                    if (beyond <= 2) continue;
                    _cut++;
                    var what = $"{figures[i].Id} {figures[i].Pose} zoom {stage.Fight.Gate.View.Zoom:0.0}";
                    _whoIsCut[what] = _whoIsCut.GetValueOrDefault(what) + 1;
                }
                foreach (var i in there)
                {
                    var mine = new HashSet<int>(shapes[i]);
                    if (mine.Count == 0) continue;
                    var hidden = new HashSet<int>();
                    foreach (var other in there)
                        if (other != i && figures[other].IsEnemy == figures[i].IsEnemy && stage.Seen(other).Order > stage.Seen(i).Order) hidden.UnionWith(shapes[other].Where(mine.Contains));
                    var (box, view) = (stage.Seen(i).Box, stage.Fight.Gate.View);
                    var (x, top) = view.OnGlass((box.Left + box.Right) / 2, box.Top);
                    var high = (box.Bottom - box.Top) * view.Zoom;
                    bool IsFace(int k) => Math.Abs(((k % glass.Width + .5f) / Scale) - x) < high * .22f && ((k / glass.Width + .5f) / Scale) is var y && y > top && y < top + (high * .34f);
                    var face = mine.Where(IsFace).ToArray();
                    float share = hidden.Count / (float)mine.Count, ofFace = face.Length == 0 ? 0 : face.Count(hidden.Contains) / (float)face.Length;
                    _all++;
                    if (share <= AQuarter) _good++;
                    if (ofFace <= AFace) _faces++;
                    if (share > Most) (Most, Who) = (share, $"{share:0.00} of {figures[i].Id} {i} in {when}, by {string.Join(" ", there.Where(o => o != i && shapes[o].Any(mine.Contains)).Select(o => figures[o].Id))}, lead {stage.Show.Casting.Lead}, {Places()}");
                    if (ofFace > Face) (Face, WhoseFace) = (ofFace, $"{ofFace:0.00} of the face of {figures[i].Id} {i} in {when}, by {string.Join(" ", there.Where(o => o != i && shapes[o].Any(face.Contains)).Select(o => figures[o].Id))}, lead {stage.Show.Casting.Lead}, {Places()}");
                }

                string Places() => string.Join(" ", there.Select(o => $"{figures[o].Id} {stage.Seen(o).Box.Left:0}-{stage.Seen(o).Box.Right:0},{stage.Seen(o).Box.Bottom:0} {figures[o].Goes:0.0}"));
            }

            public void Say() => TestContext.Out.WriteLine($"{_all} looked at, {Good:0.000} no more than a quarter, {Faces:0.000} faces free; most: {Who}; {WhoseFace}\n {WhoIsCut}");
        }
    }
}
#endif
