using System;
using System.Collections.Generic;
using System.Linq;
using Game.BattleView;
using Game.Sim;
using Game.UiKit;
using NUnit.Framework;

namespace Game.BattleOverlay.Tests
{
    /// <summary>T-221: what the hits do for the party can be seen. Balls, one number for each hit, green words, and the light of a victory.</summary>
    public sealed class FeedTests
    {
        private static IEnumerable<BattleEvent> Events(Fight fight) => Enumerable.Range(0, fight.Events.Count).Select(i => fight.Events[i]);

        /// <summary>
        /// What one tick drops from one enemy for one hero leaves that enemy as one spark (one for each orb was a swarm over the fighters, T-264), rests for a moment in the air and is at the card of the hero who gets it half a second to a second later. A red one goes to the
        /// portrait of the boss when he has filled an orb. Followed from the event to the card, in a whole fight.
        /// </summary>
        [Test]
        public void EachDropGivesABall([Values(0, 1, 2)] int glass)
        {
            var desk = new Desk(Fights.Start(1), glass);
            var balls = desk.Overlay.Balls;
            int dropped = 0, filled = 0, unseen = 0, most = 0;
            var clock = 0f;
            var born = new Dictionary<int, (float At, int From, int To, bool IsRed)>();
            var slow = new Dictionary<int, float>();
            var last = new Dictionary<int, Ball>();
            var (gold, red) = (0, 0);
            desk.Fight.Ticked += () =>
            {
                // The overlay has read this tick already: the newest balls are those of these events, in their order.
                var fresh = balls.Flying.Where(b => !born.ContainsKey(b.Order)).OrderBy(b => b.Order).ToList();
                var joined = new HashSet<(int, int)>();
                foreach (var e in Events(desk.Fight))
                {
                    var isRed = e.Type == BattleEventType.BossOrbFilled && desk.Overlay.Bosses.Any(b => b.IsShown) && desk.Fight.Figures[e.Target].IsGiant;
                    if (e.Type != BattleEventType.EtherDropped && !isRed) continue;
                    if (!isRed && !joined.Add((e.Source, e.Target))) continue;
                    if (isRed) filled++;
                    else dropped++;
                    if (fresh.Count == 0)
                    {
                        unseen++;
                        continue;
                    }
                    var ball = fresh[0];
                    fresh.RemoveAt(0);
                    Assert.AreEqual((isRed ? e.Target : e.Source, e.Target, isRed), (ball.From, ball.To, ball.IsRed));
                    born.Add(ball.Order, (clock, ball.From, ball.To, ball.IsRed));
                }
                Assert.IsEmpty(fresh, "a ball that nobody dropped");
            };
            for (; !desk.Fight.IsOver; clock += Fights.Picture)
            {
                desk.Picture();
                var now = balls.Flying.ToDictionary(b => b.Order);
                most = Math.Max(most, now.Count);
                foreach (var b in now.Values.Where(b => b.IsSeen))
                {
                    if (!last.TryGetValue(b.Order, out var was))
                    {
                        var place = desk.Fight.PlaceOnGlass(desk.Field, desk.Fight.Figures[b.From]);
                        Assert.IsTrue(Math.Abs(b.X - place.X) < place.Height * .6f + 60 && b.Y > place.HeadY - 60 && b.Y < place.FeetY + 20, $"it leaves the body of the enemy, {b.X} {b.Y}");
                    }
                    else if (Math.Abs(b.X - was.X) + Math.Abs(b.Y - was.Y) < 3) slow[b.Order] = slow.GetValueOrDefault(b.Order) + Fights.Picture;
                    last[b.Order] = b;
                }
                foreach (var order in last.Keys.Where(o => !now.ContainsKey(o)).ToArray())
                {
                    var (it, from) = (last[order], born[order]);
                    last.Remove(order);
                    var took = clock - from.At;
                    Assert.IsTrue(took >= .5f && took <= 1.02f, "it took " + took);
                    Assert.Greater(slow.GetValueOrDefault(order), .06f, "it hangs for a moment");
                    var goal = from.IsRed ? desk.BoxOf("Boss").Width > 0 ? desk.Group("Boss")["/Element"].Box : default : desk.BoxOf("Card " + (from.To + 1));
                    // The last picture of it is one step before the goal: on its way in, right over it.
                    Assert.Less(Math.Abs(it.X - goal.MiddleX), goal.Width * .6f);
                    Assert.Less(Math.Abs(it.Y - goal.Y), 190, "the last picture before it is there");
                    if (from.IsRed) red++;
                    else gold++;
                }
            }
            TestContext.Out.WriteLine($"{Desk.Glasses[glass].Name}: {dropped} drops, {filled} orbs of the boss, {gold} gold and {red} red arrived, without a ball {unseen}, most at once {most}");
            Assert.IsTrue(dropped > 100 && filled > 5, "a fight without them proves nothing");
            Assert.IsTrue(gold > 100 && red > 5);
            Assert.LessOrEqual(most, Balls.Most);
            Assert.LessOrEqual(unseen, dropped / 50, "the cap is for the rarest moments");
        }

        /// <summary>The cap holds whatever comes, all balls of one tick are there within a second, and nobody waits for ever.</summary>
        [Test]
        public void NeverMoreThanTheCap()
        {
            var desk = new Desk(Fights.Start(1, Fights.WithoutAuto));
            var balls = desk.Overlay.Balls;
            for (var i = 0; i < 100; i++) balls.Drop(4, i % 4, false);
            Assert.AreEqual(Balls.Most, balls.Flying.Count());
            desk.Fight.Clock.Set(Hold.CutIn, true); // the controls never leave, and what flies to them goes on
            for (var t = 0f; t < 1.02f; t += Fights.Picture) desk.Overlay.Draw(Fights.Picture);
            Assert.IsEmpty(balls.Flying);
            balls.Drop(4, 0, false);
            desk.Fight.Clock.Set(Hold.Player, true);
            for (var t = 0f; t < 2; t += Fights.Picture) desk.Overlay.Draw(Fights.Picture);
            Assert.AreEqual(1, balls.Flying.Count(), "what the player stops stands still");
        }

        /// <summary>Out quickly and softly to rest, then faster and faster on a curve, and from above into the card. The way itself, without a fight.</summary>
        [Test]
        public void TheWayIsACurve()
        {
            foreach (var turn in new[] { -60f, 0, 60 })
            {
                var way = new BallWay(300, 800, 945, 1480, turn, 110);
                (float X, float Y) At(float t) => way.At(t);
                float Speed(float t) => (float)Math.Sqrt(Math.Pow(At(t + .01f).X - At(t).X, 2) + Math.Pow(At(t + .01f).Y - At(t).Y, 2)) * 100;
                Assert.AreEqual((300f, 800f), At(0));
                Assert.Less(Math.Abs(At(BallWay.Seconds).X - 945) + Math.Abs(At(BallWay.Seconds).Y - 1480), .5f);
                Assert.Less(At(BallWay.Leaves).Y, 800, "up first");
                Assert.Greater(Speed(.01f), 3 * Speed(BallWay.Leaves - .02f), "it slows down");
                Assert.Less(Speed(BallWay.Leaves + BallWay.Hangs / 2), 90, "and hangs");
                for (var t = BallWay.Leaves + BallWay.Hangs; t < BallWay.Seconds - .03f; t += .02f) Assert.Greater(Speed(t + .01f), Speed(t) * .93f, "then faster and faster, in the bend at most a little slower, " + t);
                // Nowhere a jump, and far from a straight line.
                var far = 0f;
                var (from, to) = (At(BallWay.Leaves + BallWay.Hangs), At(BallWay.Seconds));
                for (var t = 0f; t < BallWay.Seconds; t += 1f / 60)
                {
                    Assert.Less(Speed(t) / 60, 140);
                    if (t < BallWay.Leaves + BallWay.Hangs) continue;
                    var long_ = (float)Math.Sqrt(Math.Pow(to.X - from.X, 2) + Math.Pow(to.Y - from.Y, 2));
                    far = Math.Max(far, Math.Abs((to.X - from.X) * (At(t).Y - from.Y) - (to.Y - from.Y) * (At(t).X - from.X)) / long_);
                }
                Assert.Greater(far, 40, "a curve");
                var end = (At(BallWay.Seconds).X - At(BallWay.Seconds - .01f).X, At(BallWay.Seconds).Y - At(BallWay.Seconds - .01f).Y);
                Assert.Greater(end.Item2, 2 * Math.Abs(end.Item1), "from above");
            }
        }

        /// <summary>
        /// Balls fly under every number, name and word, over the field and over the strip: whatever can be read is painted after them. And all of them are two pictures and the one sheet of small pieces,
        /// one after the other, so they cost at most three goes of the graphics card over the field and three over the strip, however many they are.
        /// </summary>
        [Test]
        public void TheyCoverNothingAndCostLittle()
        {
            var desk = new Desk(Fights.Start(1, Fights.WithALastingBoss));
            desk.Until(() => desk.Overlay.Bosses[0].IsShown && desk.Overlay.Balls.Flying.Count(b => b.IsSeen) > 5);
            var order = desk.Overlay.Sheet.Groups.ToList();
            var mine = order.Where(g => g.Id.StartsWith("Ball", StringComparison.Ordinal)).ToArray();
            var field = mine.Where(g => g.Layer == order.Single(o => o.Id == "Hits/1").Layer).ToArray();
            var strip = mine.Except(field).ToArray();
            Assert.Less(field.Max(g => order.IndexOf(g)), order.FindIndex(g => g.Id.StartsWith("Enemy ", StringComparison.Ordinal) || g.Id.StartsWith("Used ", StringComparison.Ordinal) || g.Id.StartsWith("Hits/", StringComparison.Ordinal)));
            Assert.IsTrue(strip.All(g => g.Layer == order.Single(o => o.Id == "Boss").Layer && order.IndexOf(g) < order.FindIndex(o => o.Id == "Boss") && order.IndexOf(g) > order.FindIndex(o => o.Id == "Strip")));
            foreach (var layer in new[] { field, strip })
            {
                Assert.AreEqual(layer.Length - 1, order.IndexOf(layer[^1]) - order.IndexOf(layer[0]), "nothing stands between them");
                var goes = new List<string>();
                foreach (var picture in layer.SelectMany(g => g.Marks).Select(m => GaugeFrame.Pieces.Contains(m.Picture) ? "sheet" : m.Picture))
                    if (goes.Count == 0 || goes[^1] != picture) goes.Add(picture);
                Assert.LessOrEqual(goes.Count(g => g == "sheet"), 1);
                Assert.LessOrEqual(goes.Distinct().Count(), 3);
            }
            var groups = desk.Overlay.Sheet.Version;
            for (var i = 0; i < 600; i++)
            {
                desk.Picture();
                // Over the strip only what has come down to it, and the other way round.
                var line = desk.BoxOf("Strip").Y;
                foreach (var g in strip.Where(g => g.On && g.Id.StartsWith("Ball strip", StringComparison.Ordinal))) Assert.GreaterOrEqual(g.Y, desk.Overlay.Bosses[0].StripBox.Y - 45);
                foreach (var g in field.Where(g => g.On)) Assert.LessOrEqual(g.Y, desk.Overlay.Bosses[0].StripBox.Y);
            }
            Assert.AreEqual(groups, desk.Overlay.Sheet.Version, "nothing is made while it runs");
        }

        /// <summary>The edge of a card shines when a ball arrives. With a whole stream it does not flicker: no more than three times in a second (R85), and weaker for a player who wants no flashes.</summary>
        [Test]
        public void ArrivingDoesNotFlicker([Values(1f, .25f)] float calm)
        {
            var desk = new Desk(Fights.Start(1, Fights.WithoutAuto));
            desk.Overlay.Calm = calm;
            var light = new List<float>();
            for (var i = 0; i < 60 * 5; i++)
            {
                if (i % 5 == 0) desk.Overlay.Balls.Drop(4, 0, false);
                desk.Overlay.Draw(Fights.Picture);
                var edge = desk.Group("Fed 1");
                light.Add(edge.On ? edge.Alpha : 0);
            }
            var rises = Enumerable.Range(1, light.Count - 1).Where(i => light[i] > light[i - 1]).ToArray();
            Assert.Greater(rises.Length, 5);
            for (var i = 3; i < rises.Length; i++) Assert.Greater(rises[i] - rises[i - 3], 60);
            Assert.LessOrEqual(light.Max(), calm);
        }

        /// <summary>One number for each hit: as long as there is room among the eight, nothing is joined, and every sum is what one hit did.</summary>
        [Test]
        public void EachHitHasItsNumber()
        {
            int hits = 0, own = 0, tight = 0;
            for (ulong seed = 1; seed <= 3; seed++)
            {
                var desk = new Desk(Fights.Start(seed));
                var before = 0;
                desk.Fight.Ticked += () =>
                {
                    var here = Events(desk.Fight).Where(e => e.Type == BattleEventType.Hit && e.Amount > 0 && desk.Fight.Figures[e.Target].IsEnemy).ToArray();
                    hits += here.Length;
                    if (before + here.Length > Numbers.Most - 2) tight += here.Length;
                    else
                        foreach (var e in here)
                        {
                            own++;
                            Assert.IsTrue(desk.Overlay.Numbers.Shown.Any(n => n.Kind == NumberKind.Dealt && n.Target == e.Target && n.Sum == e.Amount), $"tick {e.Tick}: {e.Amount} has no number of its own");
                        }
                };
                while (!desk.Fight.IsOver)
                {
                    desk.Picture(1f / 30);
                    before = desk.Overlay.Numbers.Shown.Count();
                    Assert.LessOrEqual(before, Numbers.Most);
                }
            }
            TestContext.Out.WriteLine($"{hits} hits, {own} with a number of their own for sure, {tight} when the eight were nearly full");
            Assert.Greater(own, hits / 2);
        }

        /// <summary>When all eight are there, and only then, a hit goes into the newest number at the same target: nothing is lost.</summary>
        [Test]
        public void JoinedOnlyAtTheLimit()
        {
            var numbers = new Desk(Fights.Start(1)).Overlay.Numbers;
            for (var i = 0; i < 8; i++) numbers.Show(NumberKind.Dealt, 4, 100 + i, HitFlags.None, i);
            CollectionAssert.AreEqual(Enumerable.Range(100, 8), numbers.Shown.Select(n => n.Sum));
            numbers.Show(NumberKind.Dealt, 4, 1000, HitFlags.None, 8);
            CollectionAssert.AreEqual(Enumerable.Range(100, 7).Append(1107), numbers.Shown.Select(n => n.Sum));
        }

        /// <summary>The digits come one after another, all in about .3 s, each on the place where it stays. Each lands a little larger, and the last one the most.</summary>
        [Test]
        public void DigitsComeOneAfterAnother()
        {
            var desk = new Desk(Fights.Start(1, Fights.WithoutAuto));
            var numbers = desk.Overlay.Numbers;
            numbers.Show(NumberKind.Dealt, 4, 12_345, HitFlags.None, 0);
            var seen = new List<(double At, string Text, float X, float Scale)>();
            for (var now = 0d; now < 40; now += .25)
            {
                numbers.Draw(desk.Field, now);
                var n = numbers.Shown.SingleOrDefault();
                if (n.Group == null) break;
                var piece = desk.Overlay.Sheet.Painted().Single(p => p.Piece.Id.EndsWith("/Small", StringComparison.Ordinal)).Piece;
                // The first digit, in the group: written in the middle of a box that is as wide as what is there.
                var first = n.Group["/Small"].Box.MiddleX - Desk.Width(piece.Text, piece.Role) / 2;
                seen.Add((now, piece.Text, first, n.Group.Scale));
                Assert.AreEqual(seen[0].X, first, .01f, "what is there does not move when the next one comes");
            }
            CollectionAssert.AreEqual(new[] { "1", "12", "12,3", "12,34", "12,345" }, seen.Select(s => s.Text).Distinct());
            var all = seen.First(s => s.Text == "12,345").At / SimInfo.TicksPerSecond;
            Assert.AreEqual(.3, all, .07);
            Assert.AreEqual(1, seen[^1].At / SimInfo.TicksPerSecond, .1, "and about a second in all");
            Assert.Greater(seen.First(s => s.Text == "12,345").Scale, 1.2f, "the last one lands with weight");
            Assert.AreEqual(1, seen.Single(s => s.At == 20).Scale, .001f);
        }

        /// <summary>
        /// Each strengthening and barrier of one of us is said in green, with the words of the game: over his own head, and once for the whole party when everybody gets the same. Never more than two lines, never
        /// over a face, and never nearer to another head than to his own.
        /// </summary>
        [Test]
        public void GreenWordsStandAtTheirHero([Values(0, 1, 2)] int glass)
        {
            int given = 0, said = 0, seen = 0, pictures = 0, own = 0, party = 0;
            var words = new HashSet<string>();
            foreach (var kind in new[] { LabelTests.Kind.Arena, LabelTests.Kind.Crowd })
            {
                var desk = new Desk(LabelTests.Of(kind, 1), glass);
                desk.Fight.Ticked += () =>
                {
                    if (desk.Fight.State.Tick <= 1) return;
                    foreach (var e in Events(desk.Fight).Where(e => e.Amount > 0 && (e.Type == BattleEventType.BarrierStarted || e.Type == BattleEventType.BuffStarted && Signs.Helps((StatKind)e.Kind))))
                    {
                        if (desk.Fight.Figures[e.Target].IsEnemy) continue;
                        var word = e.Type == BattleEventType.BarrierStarted ? "Barrier" : desk.Words[TextIds.StatOf + (StatKind)e.Kind];
                        given++;
                        if (desk.Overlay.Gifts.Shown.Any(g => g.Figure == null ? g.First == "All allies: " + word || g.Second == "All allies: " + word : g.Figure.Unit.Index == e.Target && (g.First == word || g.Second == word))) said++;
                    }
                };
                for (var i = 0; i < 60 * 60 && !desk.Fight.IsOver; i++)
                {
                    desk.Picture();
                    var heads = desk.Fight.Figures.Where(f => f.Unit.Present && f.Unit.Alive).Select(f => (Figure: f, At: desk.Fight.PlaceOnGlass(desk.Field, f))).ToArray();
                    var painted = desk.Overlay.Sheet.Painted().Where(p => p.Piece.Id.StartsWith("Gift", StringComparison.Ordinal)).ToArray();
                    foreach (var gift in desk.Overlay.Gifts.Shown)
                    {
                        pictures++;
                        if (!gift.Group.On) continue;
                        seen++;
                        var lines = gift.Group.Marks.Where(m => m.On).ToArray();
                        Assert.LessOrEqual(lines.Length, Gifts.Lines);
                        Assert.IsTrue(lines.All(m => m.WordColor == "gain"));
                        foreach (var line in lines) words.Add(line.Text);
                        Assert.IsFalse(lines.Any(m => Desk.Width(m.Text, m.Role) > m.Box.Width), "cut off");
                        var ink = painted.Where(p => p.Piece.Id.StartsWith(gift.Group.Id + "/", StringComparison.Ordinal)).Select(p => LabelTests.Ink(p.Piece, p.Scale)).ToArray();
                        float x = (ink.Min(b => b.X) + ink.Max(b => b.Right)) / 2, y = (ink.Min(b => b.Y) + ink.Max(b => b.Bottom)) / 2;
                        foreach (var (figure, at) in heads.Where(h => !h.Figure.IsGiant))
                            foreach (var box in ink)
                                if (new Box(at.X - at.Height * Overlay.HeadWide / 2, at.HeadY, at.Height * Overlay.HeadWide, at.Height * Overlay.HeadHigh).Within(box) != null) Assert.Fail($"{gift.Group.Id} over the face of {figure.Id}");
                        Assert.GreaterOrEqual(ink.Min(b => b.Y), desk.Glass.Above, "under the notch");
                        if (gift.Figure == null)
                        {
                            party++;
                            continue;
                        }
                        own++;
                        double Far(FigurePlace at) => Math.Sqrt(Math.Pow(at.X - x, 2) + Math.Pow(at.HeadY - y, 2));
                        var (nearest, _) = heads.OrderBy(h => Far(h.At)).First();
                        if (nearest != gift.Figure && Far(heads.First(h => h.Figure == gift.Figure).At) > Far(heads.First(h => h.Figure == nearest).At) + 2) Assert.Fail($"the word of {gift.Figure.Id} stands at {nearest.Id}");
                        Assert.Less(Far(heads.First(h => h.Figure == gift.Figure).At), 190, "on a short leash");
                    }
                }
            }
            TestContext.Out.WriteLine($"{Desk.Glasses[glass].Name}: {given} given, {said} said; in {seen} of {pictures} pictures there was room, {own} at a hero and {party} for all: {string.Join(", ", words)}");
            Assert.IsTrue(given > 50 && party > 100);
            Assert.GreaterOrEqual(said, given * 9 / 10, "only a third kind in the same second sends the oldest away");
            foreach (StatKind stat in Enum.GetValues(typeof(StatKind)))
                if (stat.ToString().EndsWith("Down", StringComparison.Ordinal) && stat != StatKind.DamageTakenDown || stat == StatKind.DamageTakenUp || stat == StatKind.BreakDamageTakenUp) Assert.IsFalse(Signs.Helps(stat), stat.ToString());
                else Assert.IsTrue(Signs.Helps(stat), stat.ToString());
        }

        /// <summary>
        /// The field is not buried in words (the person's own complaint). How many stand over it in a picture, and how much of our heroes lies under them, no more than before this ticket: measured the same
        /// way at a5891a12 it was 3.1 to 5.1 words, and 7.2, 8.5 and 6.1 percent of the heroes on the three glasses.
        /// </summary>
        [Test]
        public void NoMoreClutterThanBefore([Values(0, 1, 2)] int glass)
        {
            double words = 0, pictures = 0, covered = 0, heroes = 0;
            foreach (var fight in new[] { Fights.Start(1), Fights.Start(2, Fights.Saving), LabelTests.Arena(1), LabelTests.Of(LabelTests.Kind.Crowd, 1) })
            {
                var desk = new Desk(fight, glass);
                for (var i = 0; i < 60 * 70 && !fight.IsOver; i++)
                {
                    desk.Picture();
                    if (i % 6 != 0 || fight.Moment.Kind != MomentKind.None) continue;
                    pictures++;
                    var all = new List<Box>();
                    foreach (var (p, alpha, _, scale) in desk.Overlay.Sheet.Painted())
                    {
                        if (alpha < .1f || !new[] { "Hits/", "Used ", "Gift ", "Enemy ", "Chain/", "Last/" }.Any(n => p.Id.StartsWith(n, StringComparison.Ordinal))) continue;
                        if (p.Kind == PieceKind.Word && !p.Id.StartsWith("Enemy ", StringComparison.Ordinal) && !p.Id.StartsWith("Chain/", StringComparison.Ordinal) && !p.Id.StartsWith("Last/", StringComparison.Ordinal)) words++;
                        all.Add(p.Kind == PieceKind.Word ? LabelTests.Ink(p, scale) : p.Box);
                    }
                    foreach (var at in fight.Figures.Where(f => !f.IsEnemy && f.Unit.Present && f.Unit.Alive).Select(f => fight.PlaceOnGlass(desk.Field, f)))
                    {
                        int hit = 0, places = 0;
                        for (var x = at.X - at.Width / 2 + 4; x < at.X + at.Width / 2; x += 8)
                            for (var y = at.HeadY + 4; y < at.FeetY; y += 8, places++)
                                if (all.Any(b => b.Holds(x, y))) hit++;
                        covered += (double)hit / places;
                        heroes++;
                    }
                }
            }
            TestContext.Out.WriteLine($"{Desk.Glasses[glass].Name}: {words / pictures:0.00} words in a picture, {100 * covered / heroes:0.0}% of our heroes under them");
            Assert.LessOrEqual(words / pictures, 5);
            Assert.LessOrEqual(100 * covered / heroes, new[] { 7.2, 8.5, 6.1 }[glass]);
        }

        /// <summary>While a painting stands the glass is his: no name, no bar and no number lies beside it. They come again when it goes. The narrow band of a friend moves nobody.</summary>
        [Test]
        public void NamesAndNumbersStepBackForAPainting()
        {
            var desk = new Desk(Fights.Start(1, Fights.WithoutAuto));
            var enemy = desk.Overlay.Tags[0].Figure.Unit.Index;
            void Cover(float share)
            {
                desk.Fight.Gate.Paint(LightSheet.CutIn).Lay(LightBox.Everywhere, 0, share);
                Assert.IsTrue(desk.Fight.Gate.Shows());
                desk.Overlay.Numbers.Show(NumberKind.Dealt, enemy, 1000, HitFlags.None, desk.Fight.Clock.Time);
                desk.Rest(.2f);
            }
            float Number() => desk.Overlay.Numbers.Shown.First(n => n.Target == enemy).Group.Alpha;
            desk.Until(() => desk.Overlay.Tags[0].Group.On);
            Cover(.1f);
            Assert.IsTrue(desk.Overlay.Tags[0].Group.On);
            Assert.Greater(Number(), .7f);
            var (group, box) = (desk.Group("Menu"), desk.BoxOf("Menu"));
            Assert.AreEqual(1, group.Alpha);
            Cover(.9f);
            Assert.AreEqual((0f, 0f, 0f), (group.Alpha, desk.Group("Speed").Alpha, desk.Group("Auto").Alpha), "no button lies on it");
            Assert.AreEqual(new TouchPlace(PlaceKind.Button, 0, (int)FightButton.Menu), desk.Overlay.Under(box.MiddleX, box.MiddleY), "and the pause is where it was");
            Assert.IsFalse(desk.Overlay.Tags.Any(t => t.Group.On), "a name beside the painting");
            Assert.AreEqual(0, Number());
            Cover(0);
            Assert.AreEqual(1, desk.Overlay.Tags[0].Group.Alpha);
            Assert.Greater(Number(), .7f);
        }

        /// <summary>A hit whose number finds no place at all goes into one that can be read at the same target: no damage gets lost.</summary>
        [Test]
        public void WhatFindsNoPlaceIsNotLost()
        {
            var desk = new Desk(Fights.Start(1, Fights.WithoutAuto));
            var numbers = desk.Overlay.Numbers;
            var board = new Board();
            void Draw(double now, bool isFull)
            {
                board.Clear(new Box(0, 0, desk.Field.Width, desk.Field.BandBottom));
                numbers.Pass(desk.Field, now);
                if (isFull) // everything is taken but where the first one stands
                {
                    var box = numbers.Shown.First().Group is var g ? LabelTests.Seen(desk).Where(p => p.Id.StartsWith(g.Id + "/", StringComparison.Ordinal)).Select(p => p.Box).Single() : default;
                    board.Take(new Box(0, 0, desk.Field.Width, box.Y - 12));
                    board.Take(new Box(0, box.Bottom + 12, desk.Field.Width, 3000));
                    board.Take(new Box(0, 0, box.X - 12, 3000));
                    board.Take(new Box(box.Right + 12, 0, 3000, 3000));
                }
                numbers.Put(board, now, true);
                numbers.Put(board, now, false);
            }
            numbers.Show(NumberKind.Dealt, 4, 1000, HitFlags.None, 0);
            for (var now = 0; now < 12; now++) Draw(now, false);
            numbers.Show(NumberKind.Dealt, 4, 234, HitFlags.None, 12);
            Draw(12, true);
            Draw(13, false);
            CollectionAssert.AreEqual(new[] { 1234L }, numbers.Shown.Select(n => n.Sum));
        }

        /// <summary>Three who get something else each: each word stands at its own hero or is not there, in a fight in which they move and strike.</summary>
        [Test]
        public void AWordOfOneStandsAtHim([Values(0, 1, 2)] int glass)
        {
            var desk = new Desk(Fights.Start(1, Fights.WithALastingBoss), glass);
            int seen = 0, asked = 0;
            for (var i = 0; i < 60 * 50; i++)
            {
                if (i % 60 == 0) desk.Overlay.Gifts.Say(i / 60 % 4, (int)new[] { StatKind.AttackUp, StatKind.ItemSpeedUp, StatKind.MagicResistUp }[i / 60 % 3]);
                desk.Picture();
                foreach (var gift in desk.Overlay.Gifts.Shown.Where(g => g.Figure != null))
                {
                    asked++;
                    if (!gift.Group.On) continue;
                    seen++;
                    var ink = desk.Overlay.Sheet.Painted().Where(p => p.Piece.Id.StartsWith(gift.Group.Id + "/", StringComparison.Ordinal)).Select(p => LabelTests.Ink(p.Piece, p.Scale)).ToArray();
                    float x = ink[0].MiddleX, y = (ink.Min(b => b.Y) + ink.Max(b => b.Bottom)) / 2;
                    double Far(Figure f) => desk.Fight.PlaceOnGlass(desk.Field, f) is var at ? Math.Sqrt(Math.Pow(at.X - x, 2) + Math.Pow(at.HeadY - y, 2)) : 0;
                    Assert.Less(Far(gift.Figure!), 150);
                    foreach (var other in desk.Fight.Figures.Where(f => f.Unit.Present && f.Unit.Alive)) Assert.LessOrEqual(Far(gift.Figure!), Far(other) + 2, $"the word of {gift.Figure!.Id} stands at {other.Id}");
                }
            }
            TestContext.Out.WriteLine($"{Desk.Glasses[glass].Name}: one of them has a place in {seen} of {asked} pictures");
            Assert.Greater(seen, asked / 4);
        }

        /// <summary>Alone over the head it stands a second and is gone. The same again keeps it, and a third kind sends the oldest away.</summary>
        [Test]
        public void TwoLinesForASecond()
        {
            var desk = new Desk(Fights.Start(1, Fights.WithoutAuto));
            var unit = desk.Fight.State.Units[0];
            float Lasts()
            {
                var t = 0f;
                for (; desk.Overlay.Gifts.Shown.Any() && t < 5; t += Fights.Picture) desk.Overlay.Draw(Fights.Picture);
                return t;
            }
            desk.Overlay.Gifts.Say(unit.Index, (int)StatKind.AttackUp);
            Assert.AreEqual(1, Lasts(), .05f);
            foreach (var stat in new[] { StatKind.AttackUp, StatKind.DefenseUp, StatKind.DefenseUp, StatKind.CriticalRate }) desk.Overlay.Gifts.Say(unit.Index, (int)stat);
            var (_, _, first, second) = desk.Overlay.Gifts.Shown.Single();
            Assert.AreEqual(("Defense up", "Critical chance up"), (first, second));
        }

        /// <summary>Something for everybody: all four cards shine together, and no star and no edge comes near a number on a card. When the fight has flashed enough it comes, but too weak to be a flash.</summary>
        [Test]
        public void AllFourCardsBurst([Values(true, false)] bool isFree)
        {
            var desk = new Desk(Fights.Start(1));
            float strongest = 0, longest = 0, shines = 0;
            var most = 0;
            if (!isFree) desk.Fight.Flashes.Allow(0, 0); // every question is answered with no
            for (var i = 0; i < 60 * 40 && !desk.Fight.IsOver; i++)
            {
                desk.Picture();
                var glow = desk.Group("Glow");
                shines = glow.On ? shines + Fights.Picture : 0;
                longest = Math.Max(longest, shines);
                if (!glow.On) continue;
                strongest = Math.Max(strongest, glow.Alpha);
                Assert.AreEqual(4, glow.Marks.Count(m => m.Id.Contains("/Edge ")));
                var stars = glow.Marks.Where(m => m.On && m.Id.Contains("/Star ")).ToArray();
                most = Math.Max(most, stars.Length);
                foreach (var card in desk.Overlay.Cards)
                    foreach (var star in stars) Assert.IsNull(star.Box.Within(card.Group["/Health"].Box.Grown(-28)), "on the health");
            }
            Assert.Greater(longest, .5f);
            Assert.Greater(most, 12);
            if (isFree) Assert.AreEqual(1, strongest);
            else Assert.LessOrEqual(strongest, .25f);
        }

        /// <summary>A victory: eight slow gold rays and two rings for 1.2 seconds, behind the letters and before the band. Nothing white, the field is seen through it, and the gate of light lets it pass.</summary>
        [Test]
        public void GoldRaysAndNoWhite([Values(0, 1, 2)] int glass)
        {
            var desk = new Desk(Fights.Start(1), glass);
            desk.Until(() => desk.Overlay.End.Phase == EndPhase.Word);
            var groups = desk.Overlay.Sheet.Groups.ToList();
            var rays = groups.Where(g => g.Id.StartsWith("Victory/Ray ", StringComparison.Ordinal)).ToArray();
            var rings = groups.Where(g => g.Id.StartsWith("Victory/Ring ", StringComparison.Ordinal)).ToArray();
            Assert.AreEqual((8, 2), (rays.Length, rings.Length));
            Assert.IsTrue(rays.Concat(rings).All(g => groups.IndexOf(g) > groups.FindIndex(o => o.Id == "Victory/Band") && groups.IndexOf(g) < groups.FindIndex(o => o.Id == "Victory/1")));
            float shone = 0, ringed = 0, strongest = 0;
            var turns = new List<float>();
            var held = desk.Fight.Gate.Held;
            var told = 0f;
            for (; desk.Overlay.End.Phase == EndPhase.Word;)
            {
                desk.Picture();
                Assert.IsFalse(desk.Group("Victory/Light").On, "no white");
                if (rings.Any(r => r.On)) ringed += Fights.Picture;
                if (!rays[0].On) continue;
                shone += Fights.Picture;
                strongest = Math.Max(strongest, rays.Max(r => r.Alpha));
                turns.Add(rays[0].Turn);
                // The last gate of light knows where each ray lies, turned as it is: in its middle, and over the band of the word.
                foreach (var ray in rays.Where(r => r.Alpha > .5f))
                {
                    float far = ray.Marks[0].Box.Height * ray.Scale / 2, x = ray.Box.MiddleX - (float)Math.Sin(ray.Turn * Math.PI / 180) * far, y = ray.Box.MiddleY + ray.Y - (float)Math.Cos(ray.Turn * Math.PI / 180) * far;
                    if (x < 60 || x > desk.Glass.Width - 60 || y < 60 || y > desk.Field.FieldHeight - 60 || Math.Abs(y - ray.Box.MiddleY - ray.Y) < 200) continue; // the band of the word is told for itself
                    var hides = desk.Fight.Gate.Hides(LightSheet.Words, new LightBox(x - 45, y - 45, x + 45, y + 45));
                    Assert.Greater(hides, .1f, ray.Id + " is not told to the gate");
                    told = Math.Max(told, hides);
                }
                foreach (var g in rays.Concat(rings).Where(g => g.On))
                {
                    var color = Desk.Look.Color(g.Marks[0].Tint);
                    Assert.Less(color.B, .7f, "gold");
                    Assert.LessOrEqual(g.Alpha, .9f);
                }
            }
            Assert.AreEqual(1.2f, shone, .1f);
            Assert.Greater(ringed, .6f);
            Assert.Greater(told, .3f);
            Assert.Greater(strongest, .6f);
            Assert.AreEqual(0, desk.Fight.Gate.Held - held, "alone it is never held back");
            for (var i = 1; i < turns.Count; i++) Assert.Less(Math.Abs(turns[i] - turns[i - 1]) / Fights.Picture, 25, "slowly");
        }

        /// <summary>Round 2, find 2: the glass gets another size while the fight stands still, as when a tablet is turned in the pause. The strip of the boss and his ring are there at once.</summary>
        [Test]
        public void TheStripOutlivesATurnedGlass([Values(Hold.Player, Hold.CutIn)] Hold why)
        {
            var desk = new Desk(Fights.Start(1, Fights.WithALastingBoss));
            desk.Until(() => desk.Overlay.Bosses[0].IsShown);
            desk.Rest(2);
            desk.Until(() => desk.Group("Next blow").On); // it comes when the large word has gone: both hang in the sky (T-274)
            desk.Rest(.1f);
            Assert.AreEqual(1, desk.Group("Boss").Alpha, "it stands there");
            var (lines, filled) = (desk.Overlay.Bosses[0].AreRulesShown, desk.Group("Boss").Marks.Count(m => m.Picture == "orb_on"));
            desk.Fight.Clock.Set(why, true);
            desk.Fit();
            for (var i = 0; i < 3; i++) desk.Picture();
            Assert.IsTrue(desk.Group("Boss").On && desk.Group("Boss").Alpha == 1, "the strip");
            Assert.IsTrue(desk.Group("Next blow").On && desk.Group("Next blow").Alpha == 1, "the ring");
            Assert.AreEqual((lines, filled), (desk.Overlay.Bosses[0].AreRulesShown, desk.Group("Boss").Marks.Count(m => m.Picture == "orb_on")));
        }

        /// <summary>Find 22: the box of an item is as high as its words, and no higher.</summary>
        [Test]
        public void TheTextOfAnItemHasNoEmptyBox([Values(0, 1, 2)] int glass)
        {
            var desk = new Desk(Fights.Start(1, Fights.WithoutAuto), glass);
            OverlayPictures.Read(desk.Overlay);
            var page = desk.Group("Reading");
            var words = page["/Words"];
            var lines = words.Text.Split('\n').Sum(l => Math.Max(1, Wrap.Lines(l, words.Box.Width, t => Desk.Width(t, words.Role)).Count));
            var high = lines * Desk.Look.Role(words.Role).Size * Wrap.Lead;
            Assert.LessOrEqual(high, words.Box.Height + .5f);
            Assert.LessOrEqual(page.Box.Height, Math.Max(360, high + 181), lines + " lines");
        }

        /// <summary>Find 24: before the first battle the name of the stage and the count of the battles stand over nobody.</summary>
        [Test]
        public void TheNameOfTheStageCoversNobody([Values(0, 1, 2)] int glass)
        {
            var desk = new Desk(FightOrder.Test(Fights.Config, 1).Start(Fights.Config), glass);
            var seen = 0;
            for (; desk.Fight.Moment.Kind == MomentKind.Opening; desk.Picture())
            {
                var opening = desk.Group("Opening");
                if (!opening.On) continue;
                foreach (var figure in desk.Fight.Figures.Where(f => f.Unit.Present))
                {
                    var at = desk.Fight.PlaceOnGlass(desk.Field, figure);
                    foreach (var word in opening.Marks)
                    {
                        var wide = Desk.Width(word.Text, word.Role);
                        seen++;
                        Assert.IsNull(new Box(word.Box.MiddleX - wide / 2, word.Box.Y, wide, word.Box.Height).Within(new Box(at.X - at.Width / 2, at.HeadY, at.Width, at.Height)), $"{word.Id} over {figure.Id}");
                    }
                }
                foreach (var button in new[] { "Menu", "Speed" }) Assert.Greater(opening["/Stage"].Box.Y, desk.BoxOf(button).Bottom);
            }
            Assert.Greater(seen, 100);
        }

        /// <summary>No number is ever cut off at the side of the glass, large or small, resting or landing: all of its ink is on it. The meter of places cannot say that of a number that grows and shrinks.</summary>
        [Test]
        public void NoNumberIsCutOffAtTheEdge([Values(0, 1, 2)] int glass)
        {
            var seen = 0;
            foreach (var kind in new[] { LabelTests.Kind.Arena, LabelTests.Kind.LongWords })
            {
                var desk = new Desk(LabelTests.Of(kind, 1), glass);
                for (var i = 0; i < 60 * 40 && !desk.Fight.IsOver; i++)
                {
                    desk.Picture();
                    foreach (var (_, id, box) in LabelTests.Seen(desk).Where(p => p.Id.StartsWith("Hits/", StringComparison.Ordinal)))
                    {
                        seen++;
                        if (box.X < 0 || box.Right > desk.Glass.Width || box.Y < 0) Assert.Fail($"{kind}, tick {desk.Fight.State.Tick}: {id} {box}");
                    }
                }
            }
            Assert.Greater(seen, 1000);
        }
    }
}
