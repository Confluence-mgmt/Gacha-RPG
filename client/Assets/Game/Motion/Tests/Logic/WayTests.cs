using System;
using System.Collections.Generic;
using System.Linq;
using Game.BattleView;
using Game.Config;
using Game.Sim;
using Game.Sim.FromConfig;
using NUnit.Framework;
using GameConfig = Game.Config.GameConfig;

namespace Game.Motion.Tests
{
    /// <summary>
    /// The way of a move, held against film 7 (R98): there she waits .28 of the field away from the edge of her enemy, dashes at him and strikes before him. In the sim she stands at arm's
    /// length, deeper in a boss than his edge.
    /// </summary>
    public sealed class WayTests
    {
        private static readonly Lazy<GameConfig> Shipped = new Lazy<GameConfig>(() => ConfigLoader.Load(ConfigFiles.FromFolder(Scene.InRepo("config"))));

#if !UNITY_5_3_OR_NEWER // whole fights, picture by picture
        /// <summary>
        /// The shipped config: heroes in all four rows against every stage's enemies and against another team, on three glasses at both speeds. No line that leads to the enemy leads away
        /// from him, and she has room to run up: before a boss the whole way of the film wherever the glass has it.
        /// </summary>
        [TestCase(false), TestCase(true)]
        public void NoDashGoesBackwards(bool arena)
        {
            var ways = new List<(float Share, int Rows, string Where)>();
            var (rows, back, most, fastest, hops, close, waits) = (new HashSet<int>(), new List<string>(), 0f, "", 0, 0, 0);
            foreach (var (name, fight, glass, speed) in Fights(arena))
            {
                var show = new MotionShow(fight, Shipped.Value, Sheets, text => Assert.Fail(text));
                var bodies = new BodyShow(fight, show, Sheets);
                var (layout, perUnit) = BodyTests.Glass(glass, fight);
                bodies.Fit(layout, perUnit);
                if (speed == 2) fight.Clock.NextSpeed();
                var heroes = Enumerable.Range(0, fight.Figures.Count).Where(i => fight.Figures[i].Id == "u01").ToArray();
                var last = new Move[fight.Figures.Count];
                for (var picture = 0; picture < 60 * 60 && !fight.IsOver; picture++)
                {
                    if (picture % 100 == 10)
                        foreach (var hero in heroes)
                            if (!fight.Figures[hero].IsEnemy) fight.Press(new BattleInput(0, 0, fight.Figures[hero].Unit.Slot, Scene.Tapped[picture / 100 % 4].Tap));
                    fight.Pass(1f / 60);
                    foreach (var i in heroes)
                    {
                        var figure = fight.Figures[i];
                        if (!figure.Unit.Present || !figure.Unit.Alive) continue;
                        var (shot, place, play, move) = (bodies.Of(i)!.Value, fight.Place(layout, figure), show.Of(i), last[i]);
                        var where = $"{name}, glass {glass}, {speed}x, tick {fight.State.Tick}, {i} in {play?.Action.ToString() ?? figure.Pose.ToString()}";
                        if (play is { Target: >= 0 } && play.Sheet.Ability != null)
                        {
                            if (move.Play != play.Action || play.Seconds < move.Seconds)
                            {
                                move = new Move { Play = play.Action, Stands = place.X, Begins = play.Seconds, Line = -1, Enemy = play.Target };
                                rows.Add((int)place.FeetY);
                                Assert.That(place.X, Is.InRange(Math.Min(BodyShow.AtTheEdge, place.X - figure.RunUp) - 1, Math.Max(layout.Width - BodyShow.AtTheEdge, place.X - figure.RunUp) + 1), where + ": on the glass");
                            }
                            move.Seconds = play.Seconds;
                            var at = play.Sheet.BodyAt(play.Seconds);
                            var line = play.Sheet.Body[at];
                            // The line has come to rest, before he goes home. The enemy may walk meanwhile, so it counts as back only when it is so on the glass and from him.
                            if (at != move.Line && play.Seconds >= line.At + line.Go && play.Seconds - move.Begins > BodyShow.Bridge && play.Seconds < play.Sheet.Tail - .03 && play.Target == move.Enemy && !play.IsFinished)
                            {
                                var ahead = shot.LooksRight != line.Mirror ? 1 : -1;
                                if (move.Line >= 0 && line.Way - move.Way > .1f && (shot.X - (fight.Place(layout, fight.Figures[play.Target]).X - fight.Figures[play.Target].RunUp) - move.X) * ahead < -1 && (shot.X - move.At) * ahead < -1) back.Add($"{where}: line {at} from {move.X:0} to {shot.X:0}");
                                if (line.Way is > .85f and < 1.1f && !move.IsMeasured)
                                {
                                    move.IsMeasured = true;
                                    ways.Add(((shot.X - move.Stands) * ahead / (BodyShow.ReachTo(fight.Figures[play.Target].Body) * Math.Min(1, line.Way)), fight.Figures[play.Target].Body.Rows, where));
                                }
                                (move.Line, move.Way, move.At, move.X) = (at, line.Way, shot.X, shot.X - (fight.Place(layout, fight.Figures[play.Target]).X - fight.Figures[play.Target].RunUp));
                            }
                        }
                        else
                        {
                            move.Play = null;
                            if (play == null && move.WasQuiet)
                            {
                                var step = Math.Abs(shot.X - move.Was) / speed;
                                if (step > most) (most, fastest) = (step, where);
                                if (shot.Y < shot.Ground - 5 && !move.InTheAir) hops++;
                                waits++;
                                if (fight.Figures.Any(o => o != figure && o.IsEnemy == figure.IsEnemy && o.Unit.Alive && fight.Place(layout, o) is var his && Math.Abs(his.FeetY - place.FeetY) < 48 && Math.Abs(his.X - shot.X) < 40)) close++;
                            }
                        }
                        (move.WasQuiet, move.Was, move.InTheAir) = (play == null, shot.X, shot.Y < shot.Ground - 5);
                        last[i] = move;
                    }
                }
                bodies.Stop();
                Assert.IsTrue(fight.Figures.All(f => f.RunUp == 0));
            }
            foreach (var size in ways.GroupBy(w => w.Rows).OrderBy(g => g.Key))
            {
                var some = size.OrderBy(w => w.Share).ToArray();
                TestContext.Out.WriteLine($"enemy of {size.Key} rows: {some.Length} blows, ways of the film: least {some[0].Share:0.00}, one in ten {some[some.Length / 10].Share:0.00}, median {some[some.Length / 2].Share:0.00}; {string.Join(" | ", some.Take(3).Select(w => $"{w.Share:0.00} {w.Where}"))}");
                Assert.GreaterOrEqual(some[0].Share, BodyShow.LeastOfRunUp - .01f, "the least way, whatever the glass and the others allow");
                Assert.GreaterOrEqual(some[some.Length / 2].Share, .85f, "most have nearly all of the film's");
            }
            CollectionAssert.AreEquivalent(arena ? new[] { 104, 136 } : new[] { 104, 182 }, ways.Select(w => w.Rows).Distinct(), "every size there is in the config");
            Assert.GreaterOrEqual(rows.Count, 4 * 3, "four rows on three glasses");
            TestContext.Out.WriteLine($"{rows.Count} rows; {back.Count} backwards: {string.Join(" | ", back.Take(8))}");
            TestContext.Out.WriteLine($"waiting: {waits} pictures, {hops} hops, {close} on another hero, fastest {most:0} {fastest}");
            CollectionAssert.IsEmpty(back);
            Assert.AreEqual(0, close, "nobody waits on another hero, and none is hopped through: their rows are 48 apart at least (Figure.RowAt)");
            Assert.LessOrEqual(most, BodyShow.Reach, "at 1x nobody is a whole run-up further in one picture");
        }

        private struct Move
        {
            public MotionAction? Play;
            public double Seconds, Begins;
            public float Stands, Way, X, At, Was;
            public int Line, Enemy;
            public bool IsMeasured, WasQuiet, InTheAir;
        }

        /// <summary>u01 in each of the four places, and three others. Different glasses and speeds in turn.</summary>
        private static IEnumerable<(string Name, Fight Fight, int Glass, int Speed)> Fights(bool arena)
        {
            var units = Shipped.Value.Tables.UnitTable.All.ToArray();
            var count = 0;
            foreach (var stage in Shipped.Value.Tables.StageTable.All.Where((s, i) => i % 4 == 1 || s.Id.StartsWith("raid", StringComparison.Ordinal)))
            {
                PlayerUnit[] Team(int seed)
                {
                    var dice = new Random(seed);
                    var team = units.Where(u => u.Id != "u01").OrderBy(_ => dice.Next()).Take(3).ToList();
                    team.Insert(seed % 4, units.Single(u => u.Id == "u01"));
                    return team.Select((u, i) => new PlayerUnit { UnitId = u.Id, MaxHealth = u.Stats90.Hp, Attack = u.Stats90.Atk, Defense = u.Stats90.Def, UnitSlot = i }).ToArray();
                }
                var (mine, theirs) = (Team(count), Team(count + 2));
                var fight = new FightOrder(stage.Id, mine, (ulong)count + 1).Start(Shipped.Value);
                if (arena)
                {
                    var others = new FightOrder(stage.Id, theirs, (ulong)count + 1).Start(Shipped.Value).Setup.Players.Select(p => p with { StartX = fight.Rules.Movement.FieldWidthMilli - p.StartX }).ToArray();
                    fight = new Fight(fight.Rules, fight.Setup with { Waves = new[] { new WaveSetup { Enemies = others } } }, (ulong)count + 1, mine.Concat(theirs).Select(p => p.UnitId).ToArray(), new[] { 1, 2 });
                }
                yield return ($"{(arena ? "arena " : "")}{stage.Id}, team {count}", fight, count % 3, 1 + (count / 3 % 2));
                count++;
            }
        }
#endif

        /// <summary>A boss before her, as in film 7: she waits 485 from his middle, 183 of it is his edge, and she is .28 of the field away from there. The smallest enemy needs .7 of that.</summary>
        [Test]
        public void SheWaitsWhereTheFilmHasHer()
        {
            foreach (var isBoss in new[] { true, false })
            {
                var scene = new Scene(BodyTests.Placed(Scene.Make(Scene.OnlyTaps, e => e with { IsBoss = isBoss }), 13_000, 14_000));
                var (layout, perUnit) = BodyTests.Glass(0, scene.Fight);
                var bodies = new BodyShow(scene.Fight, scene.Show, Sheets);
                bodies.Fit(layout, perUnit);
                for (var i = 0; i < 240; i++) { scene.Fight.Pass(Scene.Picture); bodies.Of(Scene.Hero); }
                FigurePlace she = scene.Fight.Place(layout, scene.Fight.Figures[Scene.Hero]), enemy = scene.Fight.Place(layout, scene.Fight.Figures[Scene.Enemy]);
                Assert.AreEqual((.68f * enemy.Width / 2) + (.28f * 1080 * (isBoss ? 1 : .7f)), she.X - enemy.X, 1);
                Assert.AreEqual(she.X, bodies.Of(Scene.Hero)!.Value.X, .51f);
                StringAssert.StartsWith("idle", bodies.Of(Scene.Hero)!.Value.Picture, "the sim may walk, she stands");
                bodies.Stop();
                Assert.AreEqual(0, scene.Fight.Figures[Scene.Hero].RunUp);
            }
        }

        /// <summary>An enemy comes at her at once. She hops back as she does after a blow: low, in .18 s, always the same way, begun and ended without a jerk.</summary>
        [Test]
        public void SheHopsBackCleanly([Values(30, 60, 120)] int pictures)
        {
            var scene = new Scene(BodyTests.Placed(Scene.Make(Scene.OnlyTaps), 13_000, 14_000));
            var figure = scene.Fight.Figures[Scene.Hero];
            var (layout, perUnit) = BodyTests.Glass(0, scene.Fight);
            var bodies = new BodyShow(scene.Fight, scene.Show, Sheets);
            bodies.Fit(layout, perUnit);
            for (var i = 0; i < 4 * pictures; i++) { scene.Fight.Pass(1f / pictures); bodies.Of(Scene.Hero); }
            var whole = figure.RunUp;
            Assert.Greater(whole, 100);
            figure.RunUp = 0; // as if he had run at her
            var steps = new List<float>();
            var (x, high) = (scene.Fight.Place(layout, figure).X, 0f);
            for (var i = 0; i < pictures / 2; i++)
            {
                scene.Fight.Pass(1f / pictures);
                var shot = bodies.Of(Scene.Hero)!.Value;
                steps.Add(shot.X - x);
                high = Math.Max(high, shot.Ground - shot.Y);
                if (shot.Y < shot.Ground) Assert.AreEqual("rest", shot.Picture);
                x = shot.X;
            }
            var moved = steps.Where(s => Math.Abs(s) > 1.1f).ToArray();
            Assert.IsTrue(moved.All(s => s > 0), "one way");
            Assert.That(moved.Length / (float)pictures, Is.InRange(.09f, .20f));
            Assert.That(high, Is.InRange(40, 66));
            Assert.Less(moved[0], whole * 14 / pictures, "it begins softly");
            Assert.Less(moved.Last(), whole * 14 / pictures, "and so it ends");
            Assert.AreEqual(whole, figure.RunUp, 1);
        }

        private static MotionSheets? Sheets(string id) => id == "u01" ? Scene.Sheets : null;
    }
}
