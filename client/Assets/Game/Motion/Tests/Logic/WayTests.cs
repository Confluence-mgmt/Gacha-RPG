using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime;
using Game.BattleView;
using Game.Config;
using Game.Sim;
using Game.Sim.FromConfig;
using NUnit.Framework;
using EffectKind = Game.Sim.EffectKind;
using EffectTarget = Game.Sim.EffectTarget;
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
            var ways = new List<(float Share, int Rows, string Where, bool HasRoom)>();
            var (rows, back, most, fastest, hops, close, waits) = (new HashSet<int>(), new List<string>(), 0f, "", 0, 0, 0);
            var (flickers, atTheEdge) = (new List<string>(), new List<string>());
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
                        // Nobody is mirrored for a moment, and nobody is half out of the glass when he is thrown back.
                        var looks = shot.LooksRight != (play != null && play.Sheet.Body[play.Sheet.BodyAt(play.Seconds)].Mirror);
                        if (looks != move.Looks)
                        {
                            if (move.Turned > 0 && picture - move.Turned <= 6) flickers.Add($"{name}, glass {glass}, {speed}x, picture {picture}, {i}");
                            (move.Looks, move.Turned) = (looks, picture);
                        }
                        float whole = place.X - figure.RunUp, beyond = Math.Max(Math.Min(50, whole) - shot.X, shot.X - Math.Max(layout.Width - 50, whole));
                        if (beyond > 1 && play?.Sheet.Ability == null) atTheEdge.Add($"{name}, glass {glass}, {speed}x, picture {picture}, {i} in {play?.Action.ToString() ?? "-"}: {shot.X:0} of {layout.Width:0}, sim {whole:0}");
                        var where = $"{name}, glass {glass}, {speed}x, tick {fight.State.Tick}, {i} in {play?.Action.ToString() ?? figure.Pose.ToString()}";
                        if (play is { Target: >= 0 } && play.Sheet.Ability != null)
                        {
                            if (move.Play != play.Action || play.Seconds < move.Seconds)
                            {
                                move = new Move { Looks = move.Looks, Turned = move.Turned, Play = play.Action, Stands = place.X, Begins = play.Seconds, Line = -1, Enemy = play.Target };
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
                                    // From where the sim has her to the end of the glass behind her.
                                    var room = (ahead > 0 ? whole : layout.Width - whole) - BodyShow.AtTheEdge;
                                    ways.Add(((shot.X - move.Stands) * ahead / (BodyShow.ReachTo(fight.Figures[play.Target].Body) * Math.Min(1, line.Way)), fight.Figures[play.Target].Body.Rows, where, room >= BodyShow.ReachTo(fight.Figures[play.Target].Body) * Math.Min(1, line.Way)));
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
                // Whoever is pressed to the edge by a boss has less, and the longer such a fight lasts the more there are of them.
                var free = some.Where(w => w.HasRoom).ToArray();
                TestContext.Out.WriteLine($"  {free.Length} of them had the room, median {(free.Length > 0 ? free[free.Length / 2].Share : 0):0.00}");
                Assert.Greater(free.Length, some.Length / 5, "enough of them have the room");
                Assert.GreaterOrEqual(free[free.Length / 2].Share, .85f, "most who have the room have nearly all of the film's");
            }
            CollectionAssert.AreEquivalent(arena ? new[] { 104, 110, 136, 146 } : new[] { 104, 182 }, ways.Select(w => w.Rows).Distinct(), "every size there is in the config");
            Assert.GreaterOrEqual(rows.Count, 4 * 3, "four rows on three glasses");
            TestContext.Out.WriteLine($"{rows.Count} rows; {back.Count} backwards: {string.Join(" | ", back.Take(8))}");
            TestContext.Out.WriteLine($"waiting: {waits} pictures, {hops} hops, {close} on another hero, fastest {most:0} {fastest}");
            TestContext.Out.WriteLine($"mirrored for a moment {flickers.Count}: {string.Join(" | ", flickers.Take(3))}; at the edge {atTheEdge.Count}: {string.Join(" | ", atTheEdge.Take(3))}");
            CollectionAssert.IsEmpty(back);
            CollectionAssert.IsEmpty(flickers.Take(5));
            CollectionAssert.IsEmpty(atTheEdge.Take(5));
            Assert.AreEqual(0, close, "nobody waits on another hero, and none is hopped through: their rows are 48 apart at least (Figure.RowAt)");
            Assert.LessOrEqual(most, BodyShow.Reach, "at 1x nobody is a whole run-up further in one picture");
        }

        private struct Move
        {
            public MotionAction? Play;
            public double Seconds, Begins;
            public float Stands, Way, X, At, Was;
            public int Line, Enemy;
            public bool IsMeasured, WasQuiet, InTheAir, Looks;
            public int Turned;
        }

        /// <summary>u01 in each of the four places, and three others. Different glasses and speeds in turn.</summary>
        private static IEnumerable<(string Name, Fight Fight, int Glass, int Speed)> Fights(bool arena)
        {
            var units = Shipped.Value.Tables.UnitTable.All.ToArray();
            var count = 0;
            foreach (var stage in Shipped.Value.Tables.StageTable.All.Where((s, i) => i % 4 == 1 || s.Id == "h2_3" || s.Id.StartsWith("raid", StringComparison.Ordinal)))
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

        /// <summary>
        /// She and the drawn enemy she strikes stand on one line of the ground (T-241), she by the 6 units nearer by which she stands before the feet of a giant: never on his shield and never at his chest, from whatever row she
        /// comes, and she is drawn before him. So her blade is under his head too.
        /// </summary>
        [TestCase("s1_1")]
        [TestCase("s1_3")]
        [TestCase("s1_5")]
        public void SheSharesTheGroundOfWhomSheStrikes(string stage)
        {
            var u01 = Shipped.Value.Tables.UnitTable.All.Single(u => u.Id == "u01");
            var (struckBodies, far, tips, beside, onHim) = (new HashSet<EnemyBody>(), 0f, 0, 0, 0);
            for (var slot = 0; slot < 4; slot++)
            {
                var she = new PlayerUnit { UnitId = u01.Id, MaxHealth = u01.Stats90.Hp * 3, Attack = u01.Stats90.Atk / 3, Defense = u01.Stats90.Def, UnitSlot = slot };
                var fight = new FightOrder(stage, new[] { she }, 3).Start(Shipped.Value);
                var show = new MotionShow(fight, Shipped.Value, Sheets, text => Assert.Fail(text));
                var bodies = new BodyShow(fight, show, Sheets);
                var (layout, perUnit) = BodyTests.Glass(0, fight);
                bodies.Fit(layout, perUnit);
                var (aimed, since) = (-1, 0);
                for (var picture = 0; picture < 60 * 60 && !fight.IsOver; picture++)
                {
                    if (picture % 100 == 10) fight.Press(new BattleInput(0, 0, fight.Figures[0].Unit.Slot, Scene.Tapped[picture / 100 % 4].Tap));
                    fight.Pass(1f / 60);
                    var shot = bodies.Of(0)!.Value;
                    // What hangs on her, her bar, her name and her numbers, is where she is seen and not in her own row.
                    Assert.AreEqual(shot.Ground, fight.PlaceSeen(layout, fight.Figures[0]).FeetY, 1.5f, $"slot {slot}, picture {picture}: what hangs on her");
                    if ((show.Of(0)?.Target ?? -1) != aimed) (aimed, since) = (show.Of(0)?.Target ?? -1, picture);
                    // Beside him already, and not on his line yet: there she would stand on his shield.
                    if (show.Of(0) is { Target: >= 0, IsFinished: false } comes && comes.Sheet.Ability != null && comes.Seconds < comes.Sheet.Tail - .03 && fight.Figures[comes.Target] is { Kind: not null } before && shot.Y > shot.Ground - 20)
                    {
                        var at = fight.Place(layout, before);
                        var (pose, forward, _) = EnemyMoves.Now(fight, before);
                        var isBeside = Math.Abs(shot.X - at.X) < ((EnemyFigures.EdgesOf(before.Kind.Value, pose).Front + forward) * at.Scale) + 32;
                        if (isBeside) beside++;
                        if (isBeside && shot.Ground < at.FeetY - 12) onHim++;
                    }
                    if (picture - since <= BodyShow.Steps * 60) continue; // the blows that are left go to one of the next wave: she steps over to him
                    if (show.Of(0) is not { Target: >= 0 } play || play.Sheet.Ability == null || play.IsFinished || play.Seconds >= play.Sheet.Tail - .03 || play.Seconds < play.Sheet.Hits[0]) continue; // she comes, or goes home
                    if (!fight.Strikes.Any(s => s.Source == 0 && s.Target == play.Target && fight.Clock.Time - s.Since is >= 0 and < 1) || !fight.Figures[play.Target].Unit.Alive) continue;
                    var enemy = fight.Figures[play.Target];
                    var (his, hers) = (fight.Place(layout, enemy), fight.Place(layout, fight.Figures[0]));
                    var what = $"slot {slot}, picture {picture}, {enemy.Id}: his feet at {his.FeetY:0}, her row at {hers.FeetY:0}";
                    Assert.AreEqual(his.FeetY + BodyShow.BeforeItsFeet, shot.Ground, 1, what);
                    if (!play.Sheet.Body[play.Sheet.BodyAt(play.Seconds)].Behind) Assert.Greater(hers.Order + shot.Order, his.Order, what + ": she is before him");
                    struckBodies.Add(enemy.Kind!.Value);
                    far = Math.Max(far, Math.Abs(his.FeetY - hers.FeetY));
                    if (shot.Picture?.StartsWith("hit", StringComparison.Ordinal) != true || shot.Y < shot.Ground) continue;
                    tips++;
                    Assert.Less(play.Sheet.Body[play.Sheet.BodyAt(play.Seconds)].Drawing!.Tip![1], enemy.Body.Head, what + ": the tip is over his head");
                }
            }
            TestContext.Out.WriteLine($"{stage}: {string.Join(", ", struckBodies)}, their rows up to {far:0} apart, {tips} pictures of the tip; {onHim} of {beside} pictures beside him still above his line");
            Assert.LessOrEqual(onHim, beside / 50, "only in the one picture in which she leaves her row");
            Assert.Greater(far, 80, "it was worth a step");
            Assert.Greater(tips, 3);
            Assert.GreaterOrEqual(struckBodies.Count, 2);
        }

        /// <summary>
        /// Whoever strikes stands on the line of whom she strikes, but BattleStage leaves her holder in her own row (Fight.Place). What hangs on it, body, after-images and shadow, must come out where BodyShow says. Once
        /// the height was counted from the line she stood on: her body struck up to a row away from her own fire, and only a test in Unity saw it.
        /// </summary>
        [TestCase("s1_5")]
        [TestCase("fire_giant_advanced")]
        public void HerBodyHangsWhereSheStands(string stage)
        {
            var u01 = Shipped.Value.Tables.UnitTable.All.Single(u => u.Id == "u01");
            var (onAnotherLine, ghosts) = (0, 0);
            for (var slot = 0; slot < 4; slot++)
            {
                var she = new PlayerUnit { UnitId = u01.Id, MaxHealth = u01.Stats90.Hp * 3, Attack = u01.Stats90.Atk / 3, Defense = u01.Stats90.Def, UnitSlot = slot };
                var fight = new FightOrder(stage, new[] { she }, 3).Start(Shipped.Value);
                var bodies = new BodyShow(fight, new MotionShow(fight, Shipped.Value, Sheets, text => Assert.Fail(text)), Sheets);
                var (layout, perUnit) = BodyTests.Glass(0, fight);
                bodies.Fit(layout, perUnit);
                for (var picture = 0; picture < 40 * 60 && !fight.IsOver; picture++)
                {
                    if (picture % 100 == 10) fight.Press(new BattleInput(0, 0, fight.Figures[0].Unit.Slot, Scene.Tapped[picture / 100 % 4].Tap));
                    fight.Pass(1f / 60);
                    var shot = bodies.Of(0)!.Value;
                    if (shot.Picture == null) continue;
                    var row = fight.Place(layout, fight.Figures[0]);
                    var holder = FieldLayout.OnPixels(row.X, row.FeetY, perUnit); // as BattleStage puts it
                    var what = $"{stage}, slot {slot}, picture {picture}";
                    Hangs(shot.X, shot.Y, what + ": her feet");
                    Hangs(shot.X, shot.Ground, what + ": her shadow");
                    for (var i = 1; i <= shot.Ghosts; i++, ghosts++)
                    {
                        var (x, y, _) = shot.Ghost(i, perUnit);
                        Hangs(x, y, what + ": after-image " + i);
                    }
                    if (Math.Abs(shot.Ground - holder.Y) > 80) onAnotherLine++;

                    void Hangs(float x, float y, string who)
                    {
                        var (right, up) = shot.FromHolder(x, y);
                        Assert.AreEqual(x, holder.X + right, .01f, who + ", across");
                        Assert.AreEqual(y, holder.Y - up, .01f, who + ", in height");
                    }
                }
            }
            TestContext.Out.WriteLine($"{stage}: {onAnotherLine} pictures on another line than her row, {ghosts} after-images");
            Assert.Greater(onAnotherLine, 100, "else this shows nothing");
            Assert.Greater(ghosts, 10);
        }

        /// <summary>
        /// Before a long enemy she stands at the edge of what is drawn of him and not in his middle (T-241): when her blow lands she hides at most .3 of him, and the tip of the blade lies on him. A knight is
        /// 134 pixels long with his sword and 45 reach before his feet: she, who counts as 64 wide and steps 3 further in, hides .26 of him there.
        /// Pressed to the end of the glass, with less room behind his jaws than her least run-up needs, she strikes deeper into him, as into everybody: a bite then reaches over her.
        /// </summary>
        [Test]
        public void SheStandsBeforeALongEnemy()
        {
            const float most = .3f, pressed = .35f;
            var u01 = Shipped.Value.Tables.UnitTable.All.Single(u => u.Id == "u01");
            var (blows, hidden, close, reached, heights) = (0, new List<float>(), new List<float>(), new List<float>(), new List<float>());
            for (var slot = 0; slot < 4; slot++)
            {
                var she = new PlayerUnit { UnitId = u01.Id, MaxHealth = u01.Stats90.Hp * 3, Attack = u01.Stats90.Atk / 20, Defense = u01.Stats90.Def, UnitSlot = slot };
                var fight = new FightOrder("s1_1", new[] { she }, 3).Start(Shipped.Value);
                var show = new MotionShow(fight, Shipped.Value, Sheets, text => Assert.Fail(text));
                var bodies = new BodyShow(fight, show, Sheets);
                var (layout, perUnit) = BodyTests.Glass(0, fight);
                bodies.Fit(layout, perUnit);
                for (var picture = 0; picture < 60 * 30 && !fight.IsOver; picture++)
                {
                    if (picture % 100 == 10) fight.Press(new BattleInput(0, 0, fight.Figures[0].Unit.Slot, Scene.Tapped[picture / 100 % 4].Tap));
                    fight.Pass(1f / 60);
                    var shot = bodies.Of(0)!.Value;
                    if (show.Of(0) is not { Target: >= 0 } play || play.Sheet.Ability == null || play.IsFinished || shot.Picture == null || !shot.Picture.StartsWith("hit", StringComparison.Ordinal) || shot.Y < shot.Ground) continue;
                    var his = fight.Figures[play.Target];
                    if (EnemyFigures.BodyOf(his.Id) != EnemyBody.Hound || !his.Unit.Alive || !fight.Strikes.Any(s => s.Source == 0 && s.Target == play.Target && fight.Clock.Time - s.Since is >= 0 and < 1)) continue;
                    var (pose, forward, _) = EnemyMoves.Of(fight, his, EnemyBody.Hound, his.Pose, (float)Math.Max(0, fight.Clock.Time - his.Late - his.PoseSince));
                    var ((back, front), place) = (EnemyFigures.EdgesOf(EnemyBody.Hound, pose), fight.Place(layout, his));
                    float at = ((shot.X - place.X) / FieldLayout.ArtPixel) - forward, half = fight.Place(layout, fight.Figures[0]).Width / FieldLayout.ArtPixel / 2;
                    var tip = play.Sheet.Body[play.Sheet.BodyAt(play.Seconds)].Drawing!.Tip!;
                    var way = shot.LooksRight ? -1 : 1; // drawings look to the left
                    blows++;
                    var room = layout.Width - BodyShow.AtTheEdge - place.X - ((front + forward) * FieldLayout.ArtPixel);
                    (pose == EnemyPose.Strike && room < BodyShow.LeastOfRunUp * BodyShow.ReachTo(his.Body) ? close : hidden).Add(Math.Max(0, Math.Min(front, at + half) - Math.Max(-back, at - half)) / (back + front));
                    reached.Add(Math.Max(at + (tip[0] * way) - front, -back - (at + (tip[0] * way))));
                    heights.Add(((place.FeetY - shot.Ground) / FieldLayout.ArtPixel) + tip[1]);
                }
            }
            TestContext.Out.WriteLine($"{blows} pictures of a blow: hidden {string.Join(" ", hidden.Select(h => $"{h:.00}"))}, in a bite without room {string.Join(" ", close.Select(h => $"{h:.00}"))}; the tip beside him {string.Join(" ", reached.Select(r => $"{r:0}"))}; above his ground {string.Join(" ", heights.Select(h => $"{h:0}"))}");
            Assert.Greater(hidden.Count, 5);
            Assert.IsTrue(close.All(h => h <= pressed), "of him behind her, in a bite without room");
            Assert.LessOrEqual(hidden.Max(), most, "of him behind her");
            Assert.Less(reached.Max(), 0, "the tip is on him along the ground");
            Assert.Less(heights.Max(), EnemyFigures.RowsOf(EnemyBody.Hound), "and not over his back");
        }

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

        /// <summary>A boss throws her back with his great blow (EffectKind.Push), at the end of a tablet. She waits further back than the sim has her, and that and the push are more than there is glass.</summary>
        [Test]
        public void NobodyIsThrownOffTheGlass()
        {
            var bite = Scene.Make().Setup.Players[0].Unit.ActionIn(Game.Sim.ActionSlot.Basic)!;
            var push = new EffectConfig { Id = 990, Kind = EffectKind.Push, Target = EffectTarget.HitTarget, Amount = 3_000, ChanceBp = 1_000_000, Level = 1 };
            var throws = bite with { ReachMilli = 20_000, CooldownTicks = 90, Hits = bite.Hits.Select(h => h with { Effects = new[] { push } }).ToArray() };
            var (thrown, pushed) = (0, false);
            foreach (var at in new[] { 3_000, 6_000, 9_000 })
                foreach (var glass in new[] { 0, 1, 2 })
                {
                    var scene = new Scene(BodyTests.Placed(Scene.Make(u => Scene.FromAfar(u) with { MaxHealth = 1_000_000_000 }, e => e with { IsBoss = true, Actions = new[] { throws } }), at, at + 2_000));
                    var figure = scene.Fight.Figures[Scene.Hero];
                    var (layout, perUnit) = BodyTests.Glass(glass, scene.Fight);
                    var bodies = new BodyShow(scene.Fight, scene.Show, Sheets);
                    bodies.Fit(layout, perUnit);
                    scene.Fight.Ticked += () => { for (var e = 0; e < scene.Fight.Events.Count; e++) pushed |= scene.Fight.Events[e].Type == BattleEventType.Pushed; };
                    for (var i = 0; i < 900; i++)
                    {
                        scene.Fight.Pass(Scene.Picture);
                        var (shot, sim) = (bodies.Of(Scene.Hero)!.Value, scene.Fight.Place(layout, figure).X - figure.RunUp);
                        if (scene.Now?.Action == MotionAction.Hit) thrown++;
                        Assert.LessOrEqual(shot.X, Math.Max(layout.Width - BodyShow.AtTheEdge, sim) + 1, $"from {at}, glass {glass}, picture {i}, {scene.Now?.Action}");
                    }
                }
            Assert.IsTrue(pushed);
            Assert.Greater(thrown, 300);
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

        /// <summary>Where they wait and how they are drawn is asked in each picture, and makes nothing that has to be cleared away.</summary>
        [Test]
        public void NoGarbage()
        {
            var isMono = Type.GetType("Mono.Runtime") != null; // it counts in large steps: SheetTests.NoGarbage
            var mode = GCSettings.LatencyMode;
            if (!isMono)
            {
                GCSettings.LatencyMode = GCLatencyMode.Batch;
                GC.Collect(); // SheetTests.NoGarbage says why
            }
            try
            {
                var scene = new Scene(Scene.Make(enemies: new[] { 3 }, hasFriend: true));
                var (layout, perUnit) = BodyTests.Glass(0, scene.Fight);
                long made = 0, since = 0;
                scene.Fight.Passed += () => since = GC.GetAllocatedBytesForCurrentThread();
                var bodies = new BodyShow(scene.Fight, scene.Show, Sheets);
                bodies.Fit(layout, perUnit);
                var blows = 0;
                for (var i = 0; i < 3000; i++)
                {
                    if (i == 1000) made = 0; // everything is compiled
                    if (i % 200 == 0) scene.Tap(Scene.Tapped[i / 200 % Scene.Tapped.Length].Tap);
                    scene.Fight.Pass(Scene.Picture);
                    bodies.Of(Scene.Hero);
                    made += GC.GetAllocatedBytesForCurrentThread() - since; // only what comes after our own listener
                    if (scene.Now?.Sheet.Ability != null) blows++;
                }
                Assert.Greater(blows, 1000);
                Assert.AreEqual(0, made, "bytes in 2000 pictures");
            }
            finally { GCSettings.LatencyMode = mode; }
        }

        private static MotionSheets? Sheets(string id) => id == "u01" ? Scene.Sheets : null;
    }
}
