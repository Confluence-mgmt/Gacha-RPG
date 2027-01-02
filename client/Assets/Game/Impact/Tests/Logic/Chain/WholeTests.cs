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

        /// <summary>
        /// The fight is won and all of them rejoice: with swords and staffs raised three of four stood in one heap (T-254, the first fight). Each team that a new player can have, a moment after the last blow.
        /// </summary>
        [Test]
        public void TheWinnersStandApart([Values("s1_1", ArtsStage.Giant)] string place, [Values(0, 1, 2, 3, 4, 5, 6)] int part)
        {
            Need();
            var count = new Count { AsksAll = true };
            int at = 0, won = 0;
            var above = float.NegativeInfinity;
            for (var bits = 0; bits < 1 << Ten.Length; bits++)
            {
                var team = Ten.Where((_, i) => (bits >> i & 1) != 0).ToArray();
                if (team.Length != 4 || at++ % 7 != part) continue;
                team = team.Skip(at % 4).Concat(team.Take(at % 4)).ToArray();
                var stage = new ArtsStage(place, 1, true, party: team, height: 2400);
                for (var k = 0; k < 90; k++) stage.Next();
                foreach (var figure in stage.Fight.Figures.Where(f => f.IsEnemy)) figure.Unit.Health = 1;
                for (var k = 0; k < 60 * 30 && !stage.Fight.IsOver; k++) stage.Next();
                if (!stage.Fight.IsOver) continue;
                won++;
                var glass = new Glass(stage.Fight, stage.Layout, Scale) { Hers = Hers.Value, Painted = new PlayedGlass(stage, place) };
                for (var k = 0; k < 150; k++)
                {
                    stage.Next();
                    if (k >= 60 && k % 15 == 0) count.Look(stage, glass, $"{string.Join(" ", team)} {k / 60f:0.0} s after", false);
                    above = Math.Max(above, stage.Fight.Figures.Where(f => f.Unit.Alive).Max(f => Above(stage, f)));
                }
            }
            count.Say();
            Assert.That(above, Is.LessThanOrEqualTo(-AFootOfGround), "everyone on the ground");
            Assert.That(won, Is.EqualTo(30));
            Assert.That(count.Most, Is.LessThanOrEqualTo(AQuarter), count.Who);
            Assert.That(count.Face, Is.LessThanOrEqualTo(AFace), count.WhoseFace);
        }

        /// <summary>
        /// Four abilities asked for at once, and everybody is asked in every second picture: also who leads, and who is on his way out or home. Three moments of it were the worst of a film: 3050, 5300 and 5550 ms after the
        /// first flick at the giant, all four in one heap (T-264).
        /// </summary>
        [Test]
        public void FourAtOnceAreNoHeap([Values("s1_4", ArtsStage.Giant)] string place, [Values("u01,u02,u04,u05", "u03,u07,u08,u14", "u08,u15,u02,u14")] string party)
        {
            Need();
            var stage = new ArtsStage(place, 2, party: party.Split(','), height: 2400);
            var glass = new Glass(stage.Fight, stage.Layout, Scale) { Hers = Hers.Value, Painted = new PlayedGlass(stage, place) };
            for (var k = 0; k < 274; k++) stage.Next();
            for (var i = 0; i < 4; i++) stage.Fill(i, 100_000);
            var (count, start) = (new Count { AsksAll = true }, stage.Now);
            for (var k = 0; k < 60 * 8; k++)
            {
                if (k % 15 == 0 && k < 60) stage.Flick(new[] { 3, 1, 2, 0 }[k / 15]);
                stage.Next();
                if (CastingTests.IsCovered(stage)) continue;
                var ms = (stage.Now - start) * 1000;
                if (k % 2 == 0) count.Look(stage, glass, $"{ms:0}", true);
            }
            TestContext.Out.WriteLine($"{count.Good:0.000} no more than a quarter, {count.Faces:0.000} faces free, longest {count.Longest * 2 * ArtsStage.Picture:0.00} s: {count.WhoLongest}");
            // On the way to the enemy and home they pass each other, and that may be seen; but nobody stands before another one. Since the run-ups overlap (the chain may not cost the player his life) the three moments
            // of that film fall on other things, so no moment is asked any more, and all of them are asked more strictly: .13 s at most, where .15 s was allowed.
            Assert.That(count.Longest * 2 * ArtsStage.Picture, Is.LessThanOrEqualTo(.134f), $"hidden by more than half: {count.WhoLongest}");
            Assert.That(count.Good, Is.GreaterThanOrEqualTo(.93f), count.Who);
            Assert.That(count.Faces, Is.GreaterThanOrEqualTo(.93f), count.WhoseFace);
        }

        /// <summary>
        /// The three teams above said .134 s, and others had heaps of .4 to .65 s, for all of them walked to other places with each Arts: of these 128 chains, with teams, orders and pauses by the dice, 73 stretches with 16 s
        /// together. Since each hero has one place for the whole fight it is 6 with 1.1 s, and no stretch is longer than .23 s: there somebody strikes who passes before another one.
        /// </summary>
        [Test]
        public void NoTeamIsAHeap([Range(0, 15)] int part, [Values(1, 2)] int speed)
        {
            Need();
            var dice = new Random(264 + part);
            var (sum, longest, text) = (0f, 0f, "");
            for (var n = 0; n < 4; n++)
            {
                var place = n % 2 == 0 ? ArtsStage.Giant : "s1_4";
                var team = part == 0 && n == 0 ? new[] { "u03", "u07", "u15", "u01" } : Ten.OrderBy(x => dice.Next()).Take(4).ToArray();
                var order = Enumerable.Range(0, 4).OrderBy(x => dice.Next()).ToArray();
                var apart = new[] { 15, 1, 40, 8 }[n];
                var stage = new ArtsStage(place, (ulong)(part + n + 1), party: team, height: 2400);
                while (stage.Fight.Clock.Speed != speed) stage.Fight.Clock.NextSpeed();
                var glass = new Glass(stage.Fight, stage.Layout, Scale) { Hers = Hers.Value, Painted = new PlayedGlass(stage, place) };
                for (var k = 0; k < 150 + (part * 9); k++) stage.Next();
                for (var i = 0; i < 4; i++) stage.Fill(i, 100_000);
                var (count, start) = (new Count { AsksAll = true }, stage.Now);
                for (var k = 0; k < 60 * 8; k++)
                {
                    if (k % apart == 0 && k / apart < 4) stage.Flick(order[k / apart]);
                    stage.Next();
                    if (CastingTests.IsCovered(stage)) continue;
                    if (k % 2 == 0) count.Look(stage, glass, $"{(stage.Now - start) * 1000:0}", true);
                }
                foreach (var (looks, who) in count.Stretches.Values)
                {
                    var seconds = looks * 2 * ArtsStage.Picture;
                    (sum, longest, text) = (sum + seconds, Math.Max(longest, seconds), $"{text}HEAP {seconds:0.00} {speed}x {place} {string.Join(",", team)} part {part}-{n}: {who}\n");
                }
            }
            TestContext.Out.WriteLine(text);
            Assert.That(longest, Is.LessThanOrEqualTo(.25f), text);
            Assert.That(sum, Is.LessThanOrEqualTo(.6f), text);
        }

        /// <summary>The rocks and walls behind the field end where the ground begins. Whoever has his feet above that floats before them.</summary>
        [Test]
        public void NobodyStandsInTheAir([Values("s1_1", "s1_4", "s1_10", ArtsStage.Giant, "raid_hollow_mountain_5")] string place, [Values(1560f, 1871f, 1920f, 2340f, 2400f)] float height, [Values(true, false)] bool isHers)
        {
            Need();
            var stage = new ArtsStage(place, 7, party: isHers ? new[] { "u01", "u02", "u07", "u14" } : new[] { "u15", "u14", "u03", "u08" }, height: height);
            var (most, who, looks) = (float.NegativeInfinity, "", 0);
            for (var k = 0; k < 60 * 12; k++)
            {
                if (k == 200) for (var i = 0; i < 4; i++) stage.Fill(i, 100_000);
                if (k > 200 && k % 15 == 0 && k <= 260) stage.Flick((k - 215) / 15);
                stage.Next();
                for (var i = 0; i < stage.Fight.Figures.Count; i++)
                {
                    if (!stage.Fight.Figures[i].Unit.Present) continue;
                    looks++;
                    var above = Above(stage, stage.Fight.Figures[i]);
                    if (above > most) (most, who) = (above, $"{stage.Fight.Figures[i].Id} {i} at {stage.Now:0.0} s");
                }
            }
            TestContext.Out.WriteLine($"AIR {most:0} {place} {height} {(isHers ? "hers" : "")} {who}, {looks} looks");
            Assert.That(most, Is.LessThanOrEqualTo(-AFootOfGround), who);
        }

        private static float Above(ArtsStage stage, Figure figure) => PlaceView.HorizonOf(stage.Layout) - stage.Fight.PlaceSeen(stage.Layout, figure).FeetY;

        /// <summary>So much ground is seen behind the feet of the last one.</summary>
        private const float AFootOfGround = 10;

        /// <summary>
        /// The wings of the herald were cut off by the left edge for 2.3 s in a row, and in six of ten pictures, since the camera stands nearer on a tall glass. When he strikes a wing may pass it for a moment.
        /// </summary>
        [Test]
        public void ABossIsWhole([Values("raid_dawn_herald_1", "raid_dawn_herald_5", "raid_hollow_mountain_5", "s1_10", "s2_10", "s3_10", ArtsStage.Giant)] string place, [Values(1200f, 2400f)] float height, [Values(1, 2)] int seed)
        {
            Need();
            var stage = new ArtsStage(place, (ulong)seed, true, height: height);
            var glass = new Glass(stage.Fight, stage.Layout, .1f) { Hers = Hers.Value, Painted = new PlayedGlass(stage, place) };
            var boss = Enumerable.Range(0, stage.Fight.Figures.Count).Single(i => stage.Fight.Figures[i].IsGiant);
            int seen = 0, cut = 0, now = 0, longest = 0;
            for (var k = 0; k < 60 * 30; k++)
            {
                stage.Next();
                if (k % 4 != 0 || CastingTests.IsCovered(stage) || !stage.IsThere(boss)) continue;
                seen++;
                now = glass.ShapeOf(stage.Fight.Figures[boss], stage.Bodies).Count(at => at % glass.Width == 0) > 2 ? now + 1 : 0;
                if (now > 0) cut++;
                longest = Math.Max(longest, now);
            }
            TestContext.Out.WriteLine($"{place} {height}: cut for {longest * 4 * ArtsStage.Picture:0.00} s in a row, in {cut / (float)seen:0.000} of {seen} pictures");
            Assert.That(seen, Is.GreaterThan(200));
            // With his own great blow a boss of the story swings past the edge for .87 s with the camera far away too, as he always did, and now for .93 s.
            Assert.That(longest * 4 * ArtsStage.Picture, Is.LessThanOrEqualTo(1));
            Assert.That(cut / (float)seen, Is.LessThanOrEqualTo(.12f));
        }

        /// <summary>How far each one reaches behind him while he rests, in pixels of the art: Casting.Behind holds these numbers.</summary>
        [Test]
        public void EachOneStandsWhereHisDrawingHasRoom()
        {
            Need();
            const float fine = .5f;
            foreach (var id in Ten.Where(t => t != "u01")) // her film draws her where it says, and not where the place is
            {
                var stage = new ArtsStage("s1_1", 1, party: new[] { id, id == "u05" ? "u14" : "u05", id == "u02" ? "u15" : "u02", id == "u04" ? "u10" : "u04" }, height: 1920);
                var glass = new Glass(stage.Fight, stage.Layout, fine) { Hers = Hers.Value, Painted = new PlayedGlass(stage, "s1_1") };
                var most = 0f;
                var seen = 0;
                for (var k = 0; k < 240; k++)
                {
                    stage.Next();
                    var figure = stage.Fight.Figures[0];
                    if (figure.Pose != Pose.Idle || Math.Abs(figure.Goes) > .01f || stage.Motion.Of(0) != null) continue;
                    figure.StageX -= 400; // so that the glass cuts nothing off while it is measured
                    var place = stage.Fight.Place(stage.Layout, figure);
                    seen++;
                    foreach (var at in glass.ShapeOf(figure, stage.Bodies)) most = Math.Max(most, ((at % glass.Width) + 1) / fine - stage.Fight.Gate.View.OnGlass(place.X, 0).X);
                }
                TestContext.Out.WriteLine($"{id} reaches {most / FieldLayout.ArtPixel:0.0} behind him, in {seen} pictures");
                Assert.That(seen, Is.GreaterThan(30), id);
                Assert.That(Casting.RoomBehind(stage.Fight.Figures[0]) - most, Is.InRange(0f, 14 * FieldLayout.ArtPixel), id);
            }
        }

        /// <summary>Whoever rests is whole on the glass, in every picture of it: a coat and a sword too, which no body knows of.</summary>
        [Test]
        public void WhoRestsIsWhole([Values("s1_1", "s1_4", ArtsStage.Giant)] string place, [Values("u01,u02,u04,u05", "u03,u07,u08,u14", "u02,u15,u10,u08", "u03,u10,u01,u15")] string party, [Values("1080x2400", "1080x1920", "1440x1920")] string size)
        {
            Need();
            const float fine = .25f;
            var (wide, high) = (float.Parse(size.Split('x')[0]), float.Parse(size.Split('x')[1]));
            var stage = new ArtsStage(place, 1, true, party: party.Split(','), height: high, width: wide);
            var glass = new Glass(stage.Fight, stage.Layout, fine) { Hers = Hers.Value, Painted = new PlayedGlass(stage, place) };
            int seen = 0, cut = 0;
            var who = new Dictionary<string, int>();
            for (var k = 0; k < 60 * 12; k++)
            {
                stage.Next();
                if (CastingTests.IsCovered(stage)) continue;
                for (var i = 0; i < 4; i++)
                {
                    var figure = stage.Fight.Figures[i];
                    if (!stage.IsThere(i) || figure.Pose != Pose.Idle || Math.Abs(figure.Goes) > .01f || stage.Motion.Of(i) != null) continue;
                    seen++;
                    var beyond = glass.ShapeOf(figure, stage.Bodies).Count(at => at % glass.Width == 0 || at % glass.Width == glass.Width - 1);
                    if (beyond == 0) continue;
                    cut++;
                    var name = $"{figure.Id} at {stage.Now:0.00} zoom {stage.Fight.Gate.View.Zoom:0.00} lead {stage.Show.Casting.Lead}";
                    who[name] = who.GetValueOrDefault(name) + 1;
                }
            }
            TestContext.Out.WriteLine($"{place} {party} {size}: {cut} of {seen} who rest are cut: {string.Join(", ", who.Select(w => $"{w.Key} {w.Value}"))}");
            Assert.That(seen, Is.GreaterThan(40));
            Assert.That(cut, Is.Zero);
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

            /// <summary>Also who leads and who is on the way.</summary>
            public bool AsksAll { get; init; }

            /// <summary>Somebody who passes is gone after so many looks.</summary>
            private const int PassesIn = 4;

            /// <summary>Each one that is longer, by whom and since when.</summary>
            public Dictionary<(int, string), (int Looks, string Who)> Stretches { get; } = new();

            private const float Half = .5f;
            private readonly Dictionary<int, int> _since = new Dictionary<int, int>();
            private readonly Dictionary<int, string> _from = new Dictionary<int, string>();

            /// <summary>In how many looks in a row somebody, or his face, is hidden by more than half.</summary>
            public int Longest { get; private set; }
            public string WhoLongest { get; private set; } = "";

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
                var there = Enumerable.Range(0, figures.Count).Where(i => stage.IsThere(i) && (figures[i].IsEnemy ? isPlayed && figures[i].Unit.Alive : AsksAll || !isPlayed || ((i != stage.Show.Casting.Lead || figures[i].Pose == Pose.Victory) && Math.Abs(figures[i].Goes) < .01f && !(stage.Motion.Of(i) is { Action: not Motion.MotionAction.Victory })))).ToArray();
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
                    // In one stretch: somebody who passes is no heap, somebody who stands before another one is.
                    _since[i] = ofFace > Half || share > Half ? _since.GetValueOrDefault(i) + 1 : 0;
                    if (_since[i] == 1) _from[i] = when;
                    if (_since[i] > PassesIn) Stretches[(i, _from[i])] = (_since[i], $"{figures[i].Id}{i} {_from[i]}-{when} {share:0.00}/{ofFace:0.00} by {string.Join(" ", there.Where(o => o != i && shapes[o].Any(mine.Contains)).Select(o => figures[o].Id + o))}, lead {stage.Show.Casting.Lead}; {Places()}");
                    if (_since[i] > Longest) (Longest, WhoLongest) = (_since[i], $"{figures[i].Id} from {_from[i]} to {when}, by {string.Join(" ", there.Where(o => o != i && shapes[o].Any(mine.Contains)).Select(o => figures[o].Id))}, lead {stage.Show.Casting.Lead}; {Places()}");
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
