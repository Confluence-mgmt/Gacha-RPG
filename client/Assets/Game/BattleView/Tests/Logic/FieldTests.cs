using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Game.Config;
using Game.Sim;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Game.BattleView.Tests
{
    /// <summary>Every pixel of a figure has the same size (rulings R66, R75, R77): on every phone, in every row, for every body.</summary>
    public sealed class FieldTests
    {
        private static readonly int[] Rows = { 0, 500, 1_500, 2_000, 2_500, 3_500, 4_000 };

        /// <summary>Pixels of the glass. The canvas on it is 1080 x 1920, and wider or higher where the glass is: SceneFrame.</summary>
        private static readonly (int Width, int Height)[] Glasses =
        {
            (720, 1280), (720, 1600), (750, 1334), (828, 1792), (1080, 1920), (1080, 2340), (1125, 2436), (1170, 2532), (1290, 2796), (1440, 3200), (1640, 2360), (2048, 2732),
        };

        /// <summary>Each of them in units of the canvas.</summary>
        internal static IEnumerable<(float Width, float Height)> EveryGlass() => Glasses.Select(g => (g.Width / PerUnit(g.Width, g.Height), g.Height / PerUnit(g.Width, g.Height)));

        [Test]
        public void OneScaleForAll()
        {
            var layout = Layout(1080, 2340);
            var bodies = new[] { Body.Normal, Body.Of("u07", false), Body.Of("en_anybody", false), Body.Of("en_anybody", true) };
            var all = Rows.SelectMany(row => bodies.Select(body => (body, place: layout.Place(9_000, row, true, body, 0)))).ToArray();
            Assert.AreEqual(1, all.Select(a => a.place.Scale).Distinct().Count(), "one scale for heroes, enemies and bosses in every row");
            foreach (var same in all.GroupBy(a => a.body.Rows)) Assert.AreEqual(1, same.Select(a => a.place.Height).Distinct().Count(), "no depth by size");
            // What says who is nearer now.
            for (var i = 1; i < Rows.Length; i++)
            {
                FigurePlace far = layout.Place(9_000, Rows[i - 1], false, Body.Normal, 3), near = layout.Place(9_000, Rows[i], false, Body.Normal, 0);
                Assert.Greater(near.FeetY, far.FeetY);
                Assert.Greater(near.Order, far.Order);
                Assert.AreEqual(FigurePlace.FirstSorting + far.Order, far.Sorting);
            }
        }

        [Test]
        public void TwoAt1080()
        {
            foreach (var height in new[] { 1920, 2340, 2400 })
            {
                var place = Layout(1080, height).Place(5_000, 2_500, false, Body.Normal, 0);
                Assert.AreEqual(2, place.Scale);
                Assert.AreEqual(208, place.Height);
                Assert.AreEqual(104, Body.Normal.Rows);
            }
            foreach (var width in Widths(2)) Assert.AreEqual(2, width);
            Assert.AreEqual(0, Mixed(2), "not one pixel of the art is mixed with its neighbour");
        }

        [Test]
        public void EveryWidth()
        {
            foreach (var (width, height) in Glasses)
            {
                var perUnit = PerUnit(width, height);
                var place = Layout(width / perUnit, height / perUnit).Place(5_000, 2_500, false, Body.Normal, 0);
                Assert.AreEqual(208f / 1080, place.Height * perUnit / Math.Min(width, height * 1080f / 1920), .0001f, "the same share of the screen");

                var size = place.Scale * perUnit;
                var widths = Widths(size);
                Assert.LessOrEqual(widths.Max() - widths.Min(), 1, "{0}: one pixel of the glass at most", width);
                Assert.AreEqual(size, widths.Average(), .03f);
                Assert.Less(SoftEdge(size), 1, "{0}: the soft edge is thinner than one pixel of the glass", width);
                Assert.LessOrEqual(Mixed(size), widths.Count, "only edges are mixed");
                Assert.AreEqual(Math.Abs(Off(size)) > .001f, Mixed(size) > 0, "{0}: soft where the number is not whole, so that a wider pixel does not show", width);
            }
        }

        [Test]
        public void WholeNumbersStaySharp()
        {
            foreach (var size in new[] { 1, 2, 3, 4 }) Assert.AreEqual(0, Mixed(size), "{0}", size);
            Assert.AreEqual(0, Mixed(2.00001f), "nor when the numbers of the phone are a little off");
            Assert.AreEqual(0, Mixed(1.99999f));
        }

        /// <summary>The shader does what is tested here: the same steps in the same order.</summary>
        [Test]
        public void TheShaderReadsTheSame()
        {
            var ours = Steps("Logic/PixelFilter.cs", @"float Where\(");
            Assert.IsNotEmpty(ours);
            Assert.AreEqual(ours, Steps("Shaders/Resources/Figures.shader", @"float2 Where\("));
        }

        /// <summary>A texture may have any filter: only the middles of its pixels are asked, and there every filter says the same.</summary>
        [Test]
        public void NoFilterOfTheTexture()
        {
            var shader = File.ReadAllText(InFolder("Shaders/Resources/Figures.shader"));
            var reads = Regex.Matches(shader, @"tex2D\w*\([^;]*;").Cast<Match>().Select(m => m.Value).ToArray();
            Assert.AreEqual(1, reads.Length, "one place reads");
            StringAssert.Contains("(at + .5) * _MainTex_TexelSize.xy", reads[0]);
            StringAssert.Contains("float2 at = clamp(pixel, 0, _MainTex_TexelSize.zw - 1);", shader);
            StringAssert.Contains("float2 first = floor(between);", shader);
            Assert.AreEqual(5, Regex.Matches(shader, @"Read\((first|float2 pixel)").Count, "only whole numbers are asked for");
        }

        [Test]
        public void FeetOnPixels()
        {
            foreach (var (width, height) in Glasses)
            {
                var perUnit = PerUnit(width, height);
                var layout = Layout(width / perUnit, height / perUnit);
                var last = float.MaxValue;
                for (var x = 3_000f; x < 9_000; x += 37.3f)
                {
                    var place = layout.Place(x, 500 + (x / 7), false, Body.Normal, 0);
                    var (feetX, feetY) = FieldLayout.OnPixels(place.X + .37f, place.FeetY - .81f, perUnit);
                    Assert.AreEqual(0, Off(feetX * perUnit), .002f, "{0}: across", width);
                    Assert.AreEqual(0, Off(feetY * perUnit), .002f, "{0}: down", width);
                    Assert.LessOrEqual(Math.Abs(feetX - place.X - .37f) * perUnit, .502f, "the nearest one");
                    Assert.LessOrEqual(Math.Abs(feetY - place.FeetY + .81f) * perUnit, .502f);
                    Assert.LessOrEqual(feetX, last, "whoever walks never goes back");
                    last = feetX;
                }
            }
            Assert.AreEqual((3.3f, 4.4f), FieldLayout.OnPixels(3.3f, 4.4f, 0), "no camera yet");
        }

        [Test]
        public void BigHasMoreRows()
        {
            var layout = Layout(1080, 2340);
            FigurePlace Of(string id) => layout.Place(5_000, 2_500, false, Body.Of(id, false), 0);
            FigurePlace hero = Of("u01"), big = Of("u10"), breaker = Of("u04"), tank = Of("u07");
            Assert.AreEqual(146f / 104, tank.Height / hero.Height, .0001f);
            Assert.AreEqual(110f / 104, big.Height / hero.Height, .0001f);
            Assert.That(breaker.Height, Is.InRange(2 * 125, tank.Height));
            foreach (var one in new[] { big, breaker, tank }) Assert.AreEqual(hero.Scale, one.Scale, "never larger pixels");
            Assert.Greater(tank.Width, hero.Width);
            Assert.Greater(layout.Place(5_000, 2_500, true, Body.Of("en_anybody", true), 0).Height, tank.Height, "R77: bosses more");
        }

        [Test]
        public void FrameOfR66()
        {
            var units = Directory.GetFiles(InRepo("art-src/units"), "figure.json", SearchOption.AllDirectories);
            Assert.Greater(units.Length, 8);
            foreach (var file in units)
            {
                var id = Path.GetFileName(Path.GetDirectoryName(file)!);
                var text = File.ReadAllText(file);
                int[] Numbers(string name) => Regex.Matches(Regex.Match(text, "\"" + name + @"""\s*:\s*(\[[^\]]*\]|\d+)").Groups[1].Value, @"\d+").Cast<Match>().Select(m => int.Parse(m.Value)).ToArray();
                var body = Body.Of(id, false);
                Assert.AreEqual((Numbers("rows").Single(), Numbers("frame").Single(), Numbers("feet")[0], Numbers("feet")[1]), (body.Rows, body.Frame, body.FeetX, body.FeetY),
                    "{0}: Body.cs says something else than its figure.json", id);
                Assert.AreEqual(id == "u07" ? 320 : 256, body.Frame, id);
                Assert.LessOrEqual(body.Rows, body.FeetY, "wholly inside its picture");
                CollectionAssert.Contains(Heroes.Value.Select(h => h.Name), id, "Tests/silhouettes.py");
            }
            var unknown = Body.Of("u99", false);
            Assert.AreEqual((104, 256, 128, 232), (unknown.Rows, unknown.Frame, unknown.FeetX, unknown.FeetY));
        }

#if !UNITY_5_3_OR_NEWER // it takes long there and needs nothing of Unity: UnityJobTests.WhatUnityLeavesOutRunsHere
        /// <summary>
        /// Every hero in every place of the team, with whoever stands before him at the start of a real wave: wholly on the glass, at most a third of
        /// him hidden, and never his face. Counted for the worst neighbours together, so it holds for all 10,000 teams, four tanks too.
        /// </summary>
        [Test]
        public void NobodyIsCutOff()
        {
            var waves = Shipped.Value.Tables.StageTable.All.SelectMany(stage => stage.Waves.Select(wave => (stage.Id, wave)))
                .GroupBy(w => string.Join(" ", w.wave.Enemies.Select(e => $"{e.XMilli} {e.DepthMilli} {e.Boss != null} {(e.Boss == null ? EnemyFigures.BodyOf(e.Enemy!) : null)}")) + EnemyFigures.HasCaptain(Shipped.Value, w.Id)).Select(g => g.First()).ToArray();
            Assert.Greater(waves.Length, 2, "a crowd, one enemy, one boss");
            var (worst, drawn) = (0f, 0);
            foreach (var (stage, wave) in waves)
                foreach (var glass in OnTheseGlasses)
                {
                    var layout = Layout(glass.Width, glass.Height, glass.Below);
                    var fight = Party(stage);
                    var all = Team(fight, layout, 0, 4).ToList();
                    foreach (var enemy in wave.Enemies)
                    {
                        var (id, body) = (enemy.Boss == null ? enemy.Enemy! : "en_anybody", Body.Of("en_anybody", enemy.Boss != null));
                        if (enemy.Boss != null || EnemyFigures.BodyOf(id) is not { } kind)
                        {
                            all.Add(new Standing(layout.Place(enemy.XMilli, enemy.DepthMilli, true, body, all.Count), new[] { StandIn(enemy.Boss != null ? PlainShape.Giant : PlainShape.Beast, body) }));
                            continue;
                        }
                        drawn++;
                        if (kind == EnemyBody.Knight && EnemyFigures.HasCaptain(Shipped.Value, stage)) kind = EnemyBody.Captain;
                        var place = layout.Place(enemy.XMilli, enemy.DepthMilli, true, Body.Of(kind), all.Count);
                        all.Add(new Standing(place, new[] { Drawn(kind, EnemyPose.Stand) }));
                        // And whatever he does there, with the whole weapon and the steps he takes.
                        foreach (EnemyPose pose in Enum.GetValues(typeof(EnemyPose)))
                        {
                            var (shape, (back, forth)) = (Drawn(kind, pose), EnemyMoves.StepsIn(pose));
                            var name = $"{stage} on {glass}: {kind} {pose} at {place.X:0} {place.FeetY:0}";
                            // He looks to the left in this list and to the right on the field.
                            Assert.GreaterOrEqual(place.X - ((shape.Right + back) * place.Scale), 0, name + ": left edge");
                            Assert.LessOrEqual(place.X - ((shape.Left - forth) * place.Scale), layout.Width, name + ": right edge");
                            Assert.GreaterOrEqual(place.FeetY + (shape.Top * place.Scale), 0, name + ": top");
                        }
                    }
                    worst = Math.Max(worst, Check(all, layout, 1f / 3, .03f, stage + " on " + glass));
                }
            TestContext.Out.WriteLine($"at most {worst:0.00} of one is hidden; {drawn} drawn enemies in {waves.Length} waves");
            Assert.Greater(drawn, 20);
        }

        /// <summary>
        /// Eight figures in the Arena, four tanks beside four others too. The same limits as everywhere.
        /// </summary>
        [Test]
        public void TwoTeamsFaceEachOther()
        {
            foreach (var glass in OnTheseGlasses)
            {
                var layout = Layout(glass.Width, glass.Height, glass.Below);
                var fight = Party(FightOrder.TestStage, true);
                TestContext.Out.WriteLine($"{glass}: at most {Check(Team(fight, layout, 0, 8).ToList(), layout, 1f / 3, .03f, "arena on " + glass):0.00} of one is hidden");
            }
        }
#endif

        /// <summary>
        /// The Auto button is where the tour has it, over the end of the boss strip and beside the feet of our nearest one. Every hero in every place, alone and in the Arena, before the fight moves: on
        /// a phone at most the end of a cloak or of a tail is behind it. On a tablet the canvas stands in the middle of a wider field, so there it still lies on the feet of the nearest one: open, and only his face is sure.
        /// </summary>
        [Test]
        public void AutoLiesOnNobody([Values] bool isArena)
        {
            var layouts = JObject.Parse(File.ReadAllText(InRepo("client/Assets/Game/BattleOverlay/Resources/BattleOverlay/fight.layout.json")))["elements"]!;
            var rect = layouts.Single(e => (string)e["id"]! == "Auto")["rect"]!.Select(n => (float)n).ToArray();
            foreach (var glass in OnTheseGlasses)
            {
                var layout = Layout(glass.Width, glass.Height, glass.Below);
                // The layout is drawn on 1080 x 2340 with a home bar of 100, and Auto hangs at the bottom.
                float x = rect[0] + ((glass.Width - 1080) / 2), y = rect[1] + (glass.Height - glass.Below) - 2240;
                foreach (var one in Team(Party(FightOrder.TestStage, isArena), layout, 0, 4))
                    foreach (var shape in one.Shapes)
                    {
                        int all = 0, behind = 0, face = 0;
                        for (var up = shape.Top; up < 24; up += 4)
                            for (var side = shape.Left; side < shape.Right; side += 4)
                            {
                                if (!shape.At(side + 2, up + 2)) continue;
                                all++;
                                float atX = one.Place.X + ((side + 2) * one.Place.Scale), atY = one.Place.FeetY + ((up + 2) * one.Place.Scale);
                                if (atX < x || atX > x + rect[2] || atY < y || atY > y + rect[3]) continue;
                                behind++;
                                if (shape.IsFace(side + 2, up + 2)) face++;
                            }
                        if (glass.Width <= 1080) Assert.LessOrEqual(behind / (float)all, .04f, $"{shape.Name} at {one.Place.X:0} on {glass}");
                        Assert.AreEqual(0, face, shape.Name);
                    }
            }
        }

        /// <summary>Whoever fights is where the sim says.</summary>
        [Test]
        public void TheWayFromTheStandLeadsToTheRealPlace()
        {
            var fight = Party(FightOrder.TestStage);
            var layout = Layout(1080, 2340);
            var seen = 0;
            for (var i = 0; i < 600; i++)
            {
                fight.SkipMoment();
                fight.Pass(1f / 30);
                for (var k = 0; k < 4; k++)
                {
                    var figure = fight.Figures[k];
                    float real = figure.XAt(1), drawn = figure.ColumnAt(1);
                    // How fast: SidesTests.NobodyIsDrawnFasterThanHeWalks. 1.7 times his walk was allowed here, and standing still when an enemy comes.
                    if (Math.Abs(real - Shipped.Value.Combat.Battle.PartyPlaces![k].XMilli) < 4_500) continue;
                    // Whoever began to strike on his last steps keeps his ground (SidesTests.WhoeverStrikesKeepsHisGround): he is asked about that, and goes on afterwards.
                    if (figure.Unit.Action.Phase == ActionPhase.Performing && Math.Abs(real - drawn) > 1)
                    {
                        if (fight.State.Tick > figure.Unit.Action.StartTick + 1) Assert.AreEqual(figure.ColumnAt(0), drawn, 1e-3f, "he glides in his blow");
                        continue;
                    }
                    Assert.AreEqual(real, drawn, 1);
                    seen++;
                }
            }
            Assert.Greater(seen, 50);
        }

        private static readonly (float Width, float Height, float Below)[] OnTheseGlasses = { (1080, 1920, 24), (1080, 2340, 100), (1440, 1920, 24) };

        private static readonly Lazy<GameConfig> Shipped = new Lazy<GameConfig>(() => ConfigLoader.Load(ConfigFiles.FromFolder(InRepo("config"))));

        /// <summary>One place, and everybody who may stand there.</summary>
        private sealed class Standing
        {
            public Standing(FigurePlace place, Shape[] shapes) => (Place, Shapes) = (place, shapes);
            public FigurePlace Place { get; }
            public Shape[] Shapes { get; }
        }

        /// <summary>What is solid, in cells of so many pixels of the art, seen from the feet. It looks to the left.</summary>
        private sealed class Shape
        {
            public string Name = "";
            public int Left, Top, Right, Head, Rows;
            public float Cell = 4;
            public bool[][] Solid = Array.Empty<bool[]>();

            public bool At(float x, float y)
            {
                int column = (int)Math.Floor((x - Left) / Cell), row = (int)Math.Floor((y - Top) / Cell);
                return row >= 0 && row < Solid.Length && column >= 0 && column < Solid[row].Length && Solid[row][column];
            }

            /// <summary>The upper quarter of the body, as wide as a head.</summary>
            public bool IsFace(float x, float y) => y >= -Rows && y < -Rows * .75f && Math.Abs(x - Head) < 28;
        }

        private static readonly Lazy<Shape[]> Heroes = new Lazy<Shape[]>(() => JObject.Parse(File.ReadAllText(Path.Combine(Here(), "silhouettes.json"))).Properties().Select(unit => new Shape
        {
            Name = unit.Name,
            Left = (int)unit.Value["x"]!,
            Top = (int)unit.Value["y"]!,
            Right = (int)unit.Value["right"]!,
            Head = (int)unit.Value["head"]!,
            Rows = Body.Of(unit.Name, false).Rows,
            Solid = Cells(unit.Value["cells"]!),
        }).ToArray());

        /// <summary>What art-src/worlds/pack.py saw of the drawn enemies.</summary>
        private static readonly Lazy<JObject> Enemies = new Lazy<JObject>(() => JObject.Parse(File.ReadAllText(Path.Combine(Here(), "enemy_silhouettes.json"))));

        private static Shape Drawn(EnemyBody body, EnemyPose pose)
        {
            var seen = Enemies.Value[body.ToString().ToLowerInvariant()]![pose == EnemyPose.Windup ? "wind_up" : pose.ToString().ToLowerInvariant()]!;
            return new Shape { Name = body + " " + pose, Left = (int)seen["x"]!, Top = (int)seen["y"]!, Right = (int)seen["right"]!, Rows = EnemyFigures.RowsOf(body), Solid = Cells(seen["cells"]!) };
        }

        private static bool[][] Cells(JToken rows) => rows.Select(row => ((string)row!).SelectMany(digit => Enumerable.Range(0, 4).Select(bit => (Convert.ToInt32(digit.ToString(), 16) & (8 >> bit)) != 0)).ToArray()).ToArray();

        private static Shape StandIn(PlainShape shape, Body body)
        {
            const int cells = 64;
            var frame = (body.IsBoss ? FieldLayout.BossFrame : FieldLayout.Frame) * body.PlainScale;
            return new Shape
            {
                Name = shape.ToString(),
                Left = (int)(-frame / 2),
                Top = (int)(-frame * FieldLayout.FeetFromTop / FieldLayout.Frame),
                Right = (int)(frame / 2),
                Rows = body.Rows,
                Cell = frame / cells,
                Solid = Enumerable.Range(0, cells).Select(row => Enumerable.Range(0, cells).Select(column => PlainLooks.Pixel(shape, (column + .5f) / cells, (row + .5f) / cells, 1f / cells).Solid > .5f).ToArray()).ToArray(),
            };
        }

        private static IEnumerable<Standing> Team(Fight fight, FieldLayout layout, int from, int count) =>
            fight.Figures.Skip(from).Take(count).Select(figure => new Standing(fight.Place(layout, figure), Heroes.Value));

        /// <summary>At the start, everybody there. Against a team: the same four on the other side, as ArenaSetup puts them.</summary>
        private static Fight Party(string stage, bool againstATeam = false)
        {
            var test = FightOrder.Test(Shipped.Value, 1);
            var fight = new FightOrder(stage, test.Party, 1).Start(Shipped.Value);
            if (againstATeam)
            {
                var ids = test.Party.Select(p => p.UnitId).ToArray();
                var theirs = fight.Setup.Players.Select(p => p with { StartX = fight.Rules.Movement.FieldWidthMilli - p.StartX }).ToArray();
                fight = new Fight(fight.Rules, fight.Setup with { Waves = new[] { new WaveSetup { Enemies = theirs } } }, 1, ids.Concat(ids).ToArray(), new[] { 1 });
            }
            fight.SkipMoment();
            return fight;
        }

        /// <returns>The largest part of one that others hide.</returns>
        private static float Check(IReadOnlyList<Standing> all, FieldLayout layout, float most, float mostOfTheFace, string where)
        {
            var worst = 0f;
            foreach (var one in all)
                foreach (var shape in one.Shapes)
                {
                    int way = one.Place.Flipped ? -1 : 1;
                    float a = one.Place.X + (way * shape.Left * one.Place.Scale), b = one.Place.X + (way * shape.Right * one.Place.Scale);
                    var name = $"{where}, {shape.Name} at {one.Place.X:0} {one.Place.FeetY:0}";
                    Assert.GreaterOrEqual(Math.Min(a, b), -.5f, name + ": left edge");
                    Assert.LessOrEqual(Math.Max(a, b), layout.Width + .5f, name + ": right edge");
                    Assert.GreaterOrEqual(one.Place.FeetY + (shape.Top * one.Place.Scale), 0, name + ": top");
                    float hidden = 0, face = 0;
                    var by = "";
                    foreach (var other in all.Where(o => o.Place.Order > one.Place.Order))
                    {
                        var worstOther = other.Shapes.Select(front => (Part: Hidden(one.Place, shape, other.Place, front), front.Name)).OrderByDescending(h => h.Part.All).First();
                        hidden += worstOther.Part.All;
                        by += $" {worstOther.Name} {worstOther.Part.All:0.00}";
                        face = Math.Max(face, other.Shapes.Max(front => Hidden(one.Place, shape, other.Place, front).Face));
                    }
                    Assert.LessOrEqual(hidden, most, "{0} is hidden by{1}", name, by);
                    if (one.Shapes.Length > 1) Assert.LessOrEqual(face, mostOfTheFace, "{0}: the face", name);
                    worst = Math.Max(worst, hidden);
                }
            return worst;
        }

        private static (float All, float Face) Hidden(in FigurePlace behind, Shape shape, in FigurePlace before, Shape front)
        {
            // Feet stand on whole pixels of the glass, as BattleStage draws them.
            var (feet, feetBefore) = (FieldLayout.OnPixels(behind.X, behind.FeetY, 1), FieldLayout.OnPixels(before.X, before.FeetY, 1));
            int all = 0, hidden = 0, face = 0, hiddenFace = 0;
            for (var row = 0; row < shape.Solid.Length; row++)
                for (var column = 0; column < shape.Solid[row].Length; column++)
                {
                    if (!shape.Solid[row][column]) continue;
                    // Four points of each cell: with one the smallest step would hide or show a whole row of cells.
                    for (var point = 0; point < 4; point++)
                    {
                        float x = shape.Left + ((column + .25f + (.5f * (point % 2))) * shape.Cell), y = shape.Top + ((row + .25f + (.5f * (point / 2))) * shape.Cell);
                        float overX = feet.X + ((behind.Flipped ? -x : x) * behind.Scale) - feetBefore.X, overY = feet.Y + (y * behind.Scale) - feetBefore.Y;
                        var isHidden = front.At((before.Flipped ? -overX : overX) / before.Scale, overY / before.Scale);
                        var isFace = shape.IsFace(x, y);
                        all++;
                        if (isFace) face++;
                        if (isHidden) hidden++;
                        if (isHidden && isFace) hiddenFace++;
                    }
                }
            return (hidden / (float)all, hiddenFace / (float)Math.Max(1, face));
        }

        /// <summary>
        /// One row of the art, every pixel unlike its neighbours, drawn on the glass: how many pixels of the glass belong to each, by the larger part.
        /// </summary>
        private static List<int> Widths(float size)
        {
            var widths = new int[48];
            foreach (var (left, share) in Drawn(size)) widths[Math.Min(47, Math.Max(0, share < .5f ? left : left + 1))]++;
            return widths.ToList();
        }

        /// <summary>How many pixels of the glass show two pixels of the art.</summary>
        private static int Mixed(float size) => Drawn(size).Count(d => d.Share > .001f && d.Share < .999f);

        /// <summary>How wide the way from one pixel of the art to the next is, in pixels of the glass.</summary>
        private static float SoftEdge(float size)
        {
            const int steps = 20_000;
            return Enumerable.Range(0, steps).Select(i => PixelFilter.Where(10 + ((float)i / steps), size) - 10).Count(w => w < .4999f || w > .5001f) / (float)steps * size;
        }

        private static IEnumerable<(int Left, float Share)> Drawn(float size)
        {
            for (var i = 0; (i + .5f) / size < 48; i++)
            {
                var pixel = PixelFilter.Where((i + .5f) / size, size) - .5f;
                var left = (int)Math.Floor(pixel);
                yield return (left, pixel - left);
            }
        }

        /// <summary>The lines of one function without what the two languages write differently.</summary>
        private static string Steps(string file, string from)
        {
            var body = Regex.Match(File.ReadAllText(InFolder(file)), from + @"[^\n]*\n\s*\{(.*?)\n\s*\}", RegexOptions.Singleline).Groups[1].Value;
            return Regex.Replace(Regex.Replace(body, @"//[^\n]*|\bfloat2?\b|\bvar\b|\(float\)|Math\.|(?<=\d)f\b", ""), @"\s+|(?<=Ceil)ing", "").ToLowerInvariant();
        }

        /// <summary>CanvasScaler, Expand.</summary>
        private static float PerUnit(int width, int height) => Math.Min(width / 1080f, height / 1920f);

        private static float Off(float at) => at - (float)Math.Round(at);

        private static FieldLayout Layout(float width, float height, float below = 0) => new FieldLayout(width, height, below, 20_000, 4_000);

        private static string Here([CallerFilePath] string file = "") => Path.GetDirectoryName(file)!;

        private static string InFolder(string file) => Path.Combine(Here(), "..", "..", file);

        private static string InRepo(string path)
        {
            var folder = Here();
            while (!Directory.Exists(Path.Combine(folder, "art-src"))) folder = Path.GetDirectoryName(folder)!;
            return Path.Combine(folder, path);
        }
    }
}
