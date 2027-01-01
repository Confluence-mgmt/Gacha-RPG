using System;
using System.Collections.Generic;
using System.Linq;
using Game.BattleView;
using Game.Sim;
using Game.UiKit;
using NUnit.Framework;

namespace Game.BattleOverlay.Tests
{
    /// <summary>T-198: Arts of several players soon after each other are counted loudly (spec 13.2).</summary>
    public sealed class ChainTests
    {
        private const int Window = 90;

        /// <summary>The count stands at the moment of the hit with the bonus of that blow, grows with each link and goes. All see the same, also who never takes part.</summary>
        [Test]
        public void EachLink([Values(0, 1, 2)] int glass, [Values(0, 1, 3)] int player)
        {
            var it = new Chained(Together(), glass, player);
            var heights = new List<float>();
            foreach (var who in new[] { 0, 1, 2, 0, 1 })
            {
                it.Taps(who);
                it.Desk.Until(() => it.Hits.Count > heights.Count);
                var links = heights.Count;
                heights.Add(0);
                if (links == 0)
                {
                    Assert.IsFalse(it.IsOn, "the first Arts is no chain yet");
                    continue;
                }
                Assert.AreEqual(links, it.Begun.Count, "one link for each");
                Assert.IsTrue(it.IsOn, "in the very picture of the hit");
                Assert.AreEqual((links + 1).ToString(), it.Count.Text);
                Assert.AreEqual("+" + Math.Min(30, links * 10) + "% damage", it.Bonus.Text);
                Assert.AreEqual(links >= 3, it.IsMost);
                Assert.AreEqual((Math.Min(3, links), 3), (it.Lit, it.Links), "a link for each step of the bonus, and hollow ones up to the largest");
                Assert.AreEqual("Arts Chain", it.Title.Text);
                it.LiesApart();
                var struck = it.High;
                it.Desk.Rest(.3f);
                Assert.Greater(struck, it.High * 1.15f, "it strikes: larger at first");
                heights[links] = it.High;
                Assert.GreaterOrEqual(heights[links], 80, "big");
            }
            Assert.AreEqual(heights.Count, heights.Distinct().Count(), "each link is larger: " + string.Join(" ", heights));
            CollectionAssert.IsOrdered(heights);
            Assert.IsTrue(it.Desk.Overlay.Sheet.Pieces().Where(p => p.Id == "Chain/Band/Plate").All(plate => it.Words().Where(w => w.Id == "Chain/Words/Bonus" || w.Id == "Chain/Words/Most").All(w => plate.Box.Within(w.Box) is { } both && Math.Abs(both.Height - w.Box.Height) < 1 && Math.Abs(both.Width - w.Box.Width) < 1)), "what it gives stands wholly on its plate");
            it.Desk.Rest(4);
            Assert.IsFalse(it.IsOn, "it goes");
            Assert.IsFalse(it.Desk.Overlay.Sheet.Pieces().Any(p => p.Id.StartsWith("Chain", StringComparison.Ordinal)), "wholly");
        }

        /// <summary>Before the hit nobody sees anything, also when it takes long.</summary>
        [Test]
        public void NotBeforeTheHit()
        {
            var it = new Chained(Together(hitsAt: new[] { 5, 60, 5, 5 }));
            it.Taps(0);
            it.Taps(1);
            it.Desk.Until(() => it.Begun.Count == 1);
            for (var i = 0; i < 240 && it.Hits.Count < 2; i++)
            {
                Assert.IsFalse(it.IsOn);
                it.Desk.Picture();
            }
            Assert.AreEqual(2, it.Hits.Count);
            Assert.IsTrue(it.IsOn);
        }

        /// <summary>A quick Arts strikes before the slow one that began earlier. The count never runs backward.</summary>
        [Test]
        public void ASlowerOneDoesNotCountBack()
        {
            var it = new Chained(Together(hitsAt: new[] { 5, 50, 5, 5 }));
            foreach (var who in new[] { 0, 1, 2 }) it.Taps(who);
            it.Desk.Until(() => it.IsOn);
            Assert.AreEqual("3", it.Count.Text);
            it.Desk.Until(() => it.Hits.Count == 3);
            it.Desk.Picture();
            Assert.AreEqual(("3", "+20% damage"), (it.Count.Text, it.Bonus.Text));
        }

        /// <summary>After the window a new chain begins, and counts from its own beginning.</summary>
        [Test]
        public void ANewChainBeginsSmallAgain()
        {
            var it = new Chained(Together());
            foreach (var who in new[] { 0, 1, 2 }) it.Taps(who);
            it.Desk.Until(() => it.Hits.Count == 3);
            it.Desk.Rest(.3f);
            var high = it.High;
            it.Desk.Rest(Window / 30f + 1);
            it.Taps(0);
            it.Taps(1);
            it.Desk.Until(() => it.Hits.Count == 5);
            Assert.AreEqual(("2", "+10% damage"), (it.Count.Text, it.Bonus.Text));
            it.Desk.Rest(.3f);
            Assert.Less(it.High, high);
        }

        /// <summary>Who only heals is a link too, at the moment when the healing comes and not at the end of his long gesture.</summary>
        [Test]
        public void AnArtsWithoutABlowIsALinkToo()
        {
            var it = new Chained(Together(hitsAt: new[] { 5, -1, 5, 5 }));
            it.Taps(0);
            it.Taps(1);
            it.Desk.Until(() => it.Begun.Count == 1);
            it.Desk.Rest(.5f);
            Assert.IsFalse(it.IsOn, "his hands are still up");
            it.Desk.Rest(.25f);
            Assert.IsTrue(it.IsOn);
            Assert.AreEqual("2", it.Count.Text);
            Assert.AreEqual("+10% damage", it.Bonus.Text);
            it.Taps(2);
            it.Desk.Until(() => it.Count.Text == "3");
            Assert.AreEqual("+20% damage", it.Bonus.Text);
        }

        /// <summary>One that is stopped before it strikes shows nothing. The next one counts it, as the sim does.</summary>
        [Test]
        public void AStoppedOneShowsNothing()
        {
            var it = new Chained(Together(hitsAt: new[] { 5, 60, 5, 5 }));
            it.Taps(0);
            it.Taps(1);
            it.Desk.Until(() => it.Begun.Count == 1);
            it.Desk.Rest(.5f);
            it.Fight.State.Units[1].Status.Set(StatusKind.Freeze, true);
            it.Desk.Rest(2.2f);
            Assert.IsFalse(it.IsOn);
            Assert.AreEqual(1, it.Hits.Count);
            it.Taps(2);
            it.Desk.Until(() => it.Hits.Count == 2);
            Assert.AreEqual("3", it.Count.Text);
        }

        /// <summary>One player, and several without a rule for it: never.</summary>
        [Test]
        public void NobodyIsCountedAlone()
        {
            foreach (var fight in new[] { Together(players: 1), Together(hasChain: false) })
            {
                var it = new Chained(fight);
                foreach (var who in new[] { 0, 1, 2, 3 }) it.Taps(who);
                for (var i = 0; i < 60 * 4; i++)
                {
                    it.Desk.Picture();
                    Assert.IsFalse(it.IsOn);
                }
                Assert.AreEqual(4, it.Hits.Count);
            }
        }

        /// <summary>A step that is no whole percent is said as it is, and a long chain has its room too.</summary>
        [Test]
        public void EveryNumberHasItsRoom()
        {
            for (var glass = 0; glass < 3; glass++)
            {
                var it = new Chained(Together(step: 1250, most: 50_000), glass);
                for (var links = 1; links <= 120; links++)
                {
                    it.Taps(links % 2);
                    it.Desk.Until(() => it.Begun.Count == links - 1);
                    it.Desk.Until(() => it.Hits.Count == links);
                    if (links == 2) Assert.AreEqual("+12.5% damage", it.Bonus.Text);
                    if (links < 2 || (links > 6 && links < 98)) continue;
                    it.Desk.Rest(.2f);
                    Assert.AreEqual(links.ToString(), it.Count.Text);
                    foreach (var word in it.Words())
                    {
                        Assert.LessOrEqual(Desk.Width(word.Text, word.Role) * it.ScaleOf(word), word.Box.Width + 1, "{0} at {1}", word.Text, links);
                        Assert.IsTrue(it.Desk.Glass.Safe.Holds(word.Box.X, word.Box.Y) && it.Desk.Glass.Safe.Holds(word.Box.Right, word.Box.Bottom), "{0} at {1}", word.Text, links);
                    }
                    it.LiesApart();
                }
            }
        }

        /// <summary>
        /// In no picture does any of it lie on a health bar or a name over a head, on the ring that warns of the next great blow, the strip and the rules of the boss, a button, a
        /// card or an item. Whole fights with crowds, and the camera as near as it ever comes, to each side.
        /// </summary>
        [Test]
        public void CoversNothing([Values(0, 1, 2)] int glass, [Values(0f, .35f)] float near)
        {
            var (seen, crowded) = (0, 0);
            foreach (var seed in new ulong[] { 1, 2, 3 })
            {
                var it = new Chained(Together(seed, isWhole: true), glass, 3);
                for (var i = 0; i < 60 * 45 && !it.Fight.IsOver; i++)
                {
                    if (i % 40 == 0) it.Taps(i / 40 % 4);
                    // Round the four corners of the field, so that heads and their bars come everywhere.
                    it.Fight.Gate.View = FieldView.Around(i / 150 % 2 * it.Desk.Glass.Width, i / 300 % 2 * it.Desk.Field.FieldHeight, near);
                    it.Desk.Picture();
                    if (!it.IsOn) continue;
                    seen++;
                    if (it.Desk.Overlay.Tags.Count(t => t.Group.On) > 1) crowded++;
                    it.Covers();
                }
            }
            Assert.Greater(seen, 60 * 15);
            Assert.Greater(crowded, 60 * 2, "with enemies that have a bar over their heads");
        }

        /// <summary>The same in the battle of the boss, where the ring and his strip stand all the time, and numbers fly over the field.</summary>
        [Test]
        public void CoversNothingOfTheBoss([Values(0, 1, 2)] int glass, [Values(0f, .35f)] float near)
        {
            var (ring, strip, numbers) = (0, 0, 0);
            foreach (var seed in new ulong[] { 1, 2 })
            {
                var it = new Chained(Together(seed, isFilm: true), glass, 3);
                for (var i = 0; i < 60 * 30 && !it.Fight.IsOver; i++)
                {
                    if (i % 40 == 0) it.Taps(i / 40 % 4);
                    it.Fight.Gate.View = FieldView.Around(i / 150 % 2 * it.Desk.Glass.Width, i / 300 % 2 * it.Desk.Field.FieldHeight, near);
                    it.Desk.Picture();
                    if (!it.IsOn) continue;
                    if (it.Desk.Group("Next blow").On) ring++;
                    if (it.Desk.Group("Boss").On) strip++;
                    if (it.Desk.Overlay.Numbers.Shown.Any(n => n.Group.Alpha > 0)) numbers++;
                    it.Covers();
                }
            }
            Assert.Greater(ring, 60 * 10, "beside the ring");
            Assert.Greater(strip, 60 * 10);
            Assert.Greater(numbers, 60 * 5);
        }

        /// <summary>The name of an item that a hero uses stands over his head. Where the count is, it stands right under it.</summary>
        [Test]
        public void TheNameOfAnItemStaysOffIt([Values(0, 1, 2)] int glass)
        {
            var it = new Chained(Together(), glass, 3);
            var chain = it.Desk.BoxOf("Chain/Band");
            var seen = 0;
            for (var i = 0; i < 60 * 8; i++)
            {
                if (i % 40 == 0) it.Taps(i / 40 % 3);
                if (i % 10 == 0) it.Fight.Press(new BattleInput(0, 3, 0, InputAction.Equip1 + i / 10 % 3));
                var hero = it.Fight.PlaceSeen(it.Desk.Field, it.Fight.Figures[3]);
                it.Fight.Gate.View = new FieldView(0, hero.X - chain.MiddleX, hero.HeadY - chain.Bottom - 20);
                it.Desk.Picture();
                if (!it.IsOn) continue;
                if (it.Desk.Overlay.Sheet.Groups.Any(g => g.On && g.Id.StartsWith("Used ", StringComparison.Ordinal))) seen++;
                it.Covers();
            }
            Assert.Greater(seen, 20);
        }

        /// <summary>When heads send it elsewhere, the ring has its air there too.</summary>
        [Test]
        public void WhereverItGoesTheRingHasAir([Values(0, 1, 2)] int glass)
        {
            var it = new Chained(Together(isWhole: true), glass);
            var (places, ring) = (new HashSet<Box>(), it.Desk.BoxOf("Next blow").Grown(24));
            for (var i = 0; i < 60 * 40; i++)
            {
                if (i % 40 == 0) it.Taps(i / 40 % 4);
                var place = it.Fight.PlaceSeen(it.Desk.Field, it.Fight.Figures.First(f => f.IsEnemy && !f.IsGiant));
                float x = i * 7 % (it.Desk.Glass.Width + 200) - 100, y = 70 + i / 200 * 80 % 700;
                it.Fight.Gate.View = new FieldView(0, place.X - x, place.HeadY - y);
                it.Desk.Picture();
                if (!it.IsOn) continue;
                places.Add(it.Desk.Overlay.Chain.Taken!.Value);
                foreach (var mine in it.Pieces())
                    if (mine.Box.Within(ring) != null) Assert.Fail($"{mine.Id} {mine.Box} is close to the ring {ring}");
            }
            Assert.Greater(places.Count, 1, "it went elsewhere");
        }

        /// <summary>What goes out of the way of one of the two may not come to lie on the other, whichever of them is lower.</summary>
        [Test]
        public void OutOfTheWayOfBoth([Values] bool isRingLower)
        {
            Box upper = new Box(100, 100, 300, 100), lower = new Box(100, 210, 300, 100);
            var board = new Board();
            board.Clear(new Box(0, 0, 500, 500));
            board.Take(isRingLower ? upper : lower);
            board.Take(isRingLower ? lower : upper);
            var number = new Box(200, 140, 100, 60);
            Assert.IsTrue(board.Find(number, new Box(200, 0, 100, 500), out var x, out var y));
            Assert.IsTrue(number.Moved(x - number.X, y - number.Y).Within(upper) == null && number.Moved(x - number.X, y - number.Y).Within(lower) == null);
            Assert.IsFalse(board.Find(number, new Box(200, 170, 100, 60), out _, out _), "right between the two there is no room, and it says so");
        }

        /// <summary>The same for the ring of the next great blow, also when nobody chains anything.</summary>
        [Test]
        public void TheNameOfAnItemStaysOffTheRing([Values(0, 1, 2)] int glass)
        {
            var it = new Chained(Together(), glass, 3);
            it.Desk.Until(() => it.Desk.Group("Next blow").On);
            var ring = it.Desk.BoxOf("Next blow");
            var seen = 0;
            for (var i = 0; i < 60 * 8; i++)
            {
                if (i % 10 == 0) it.Fight.Press(new BattleInput(0, 3, 0, InputAction.Equip1 + i / 10 % 3));
                var hero = it.Fight.PlaceSeen(it.Desk.Field, it.Fight.Figures[3]);
                it.Fight.Gate.View = new FieldView(0, hero.X - ring.MiddleX, hero.HeadY - ring.Bottom - 10);
                it.Desk.Picture();
                if (!it.Desk.Group("Next blow").On) continue;
                foreach (var name in it.Desk.Overlay.Sheet.Pieces().Where(p => p.Id.StartsWith("Used ", StringComparison.Ordinal)))
                {
                    seen++;
                    foreach (var part in it.Desk.Overlay.Sheet.Pieces().Where(p => p.Id.StartsWith("Next blow", StringComparison.Ordinal))) Assert.IsNull(name.Box.Within(part.Box), "{0} {1} lies on {2} {3}", name.Id, name.Box, part.Id, part.Box);
                }
            }
            Assert.Greater(seen, 20);
        }

        /// <summary>A cut-in hides its place while the Arts strikes. It strikes when that goes, whole.</summary>
        [Test]
        public void ItWaitsForTheCutIn()
        {
            var it = new Chained(Together());
            void Hide(float share)
            {
                it.Fight.Gate.Paint(LightSheet.CutIn).Lay(LightBox.Everywhere, 0, share);
                Assert.IsTrue(it.Fight.Gate.Shows());
            }
            it.Taps(0);
            it.Desk.Until(() => it.Hits.Count == 1);
            Hide(.9f);
            it.Taps(1);
            it.Desk.Until(() => it.Hits.Count == 2);
            for (var i = 0; i < 90; i++)
            {
                it.Desk.Picture();
                Assert.IsFalse(it.IsOn, "nobody would see it");
            }
            Hide(0);
            it.Desk.Picture();
            Assert.IsTrue(it.IsOn);
            var struck = it.High;
            it.Desk.Rest(.3f);
            Assert.Greater(struck, it.High * 1.15f, "it strikes now");
            it.Desk.Rest(1);
            Assert.IsTrue(it.IsOn, "as long as ever");

            // A band that hides only a little of its place is no reason.
            Hide(.1f);
            it.Desk.Picture();
            Assert.IsTrue(it.IsOn);
        }

        /// <summary>While the display hurries after a lost line nobody sees the ticks. What stood there is gone then, and the next link is counted right.</summary>
        [Test]
        public void AfterALostLineNothingOldStands()
        {
            var source = new Far();
            var it = new Chained(Together(source: source, hitsAt: new[] { 5, 5, 60, 5 }));
            source.Tick = 1;
            void Go(Func<bool> isSo)
            {
                for (var i = 0; i < 900 && !isSo(); i++)
                {
                    source.At += .5f; // thirty ticks a second, sixty pictures
                    source.Tick = (int)source.At;
                    it.Desk.Picture();
                }
                Assert.IsTrue(isSo());
            }
            source.Taps(it, 0, 1);
            Go(() => it.IsOn);
            Assert.AreEqual("2", it.Count.Text);
            source.Taps(it, 2);
            source.At += 40; // for more than a second nothing came
            var missed = 0;
            it.Fight.Skipped += () => missed++;
            Go(() => missed > 0);
            Assert.IsFalse(it.IsOn, "the second one is old");
            Go(() => it.IsOn);
            Assert.AreEqual("3", it.Count.Text, "the third one began unseen, and its blow is seen");
            source.Taps(it, 3);
            Go(() => it.IsOn && it.Count.Text == "4");
        }

        /// <summary>A server without a net, which knows all taps.</summary>
        private sealed class Far : IFightSource
        {
            private readonly List<BattleInput> _inputs = new List<BattleInput>();
            public float At = 1;
            public int Tick { get; set; }
            public IReadOnlyList<BattleInput> Inputs => _inputs;
            public ulong? HashAfter(int tick) => null;
            public void Begins(Fight fight) { }
            public void Press(BattleInput input) { }
            public void Pass(float seconds) { }
            public void Differs(int tick) => throw new InvalidOperationException("tick " + tick);

            public void Taps(Chained it, params int[] units)
            {
                foreach (var tick in Enumerable.Range((int)At + 1, 30)) // until he is free
                    foreach (var unit in units)
                    {
                        // enough for one
                        it.Fight.State.Units[unit].Gauge.Milli = it.Fight.State.Units[unit].Config.ActionIn(ActionSlot.Arts)!.GaugeCostMilli;
                        _inputs.Add(new BattleInput(tick, it.Fight.State.Units[unit].Setup.PlayerSlot, 0, InputAction.Arts));
                    }
                _inputs.Sort((a, b) => a.Tick.CompareTo(b.Tick));
            }
        }

        /// <summary>Its blow finds nobody: still a link, at the end of the gesture.</summary>
        [Test]
        public void AnArtsThatStrikesNobodyIsALink()
        {
            var it = new Chained(Together(hitsAt: new[] { 5, 20, 5, 5 }, isMissing: true));
            it.Taps(0);
            it.Taps(1);
            it.Desk.Until(() => it.Begun.Count == 1);
            it.Desk.Until(() => it.IsOn);
            Assert.AreEqual(("2", 1), (it.Count.Text, it.Hits.Count));
        }

        /// <summary>Four at once, and each strikes later than the one before: none is forgotten meanwhile.</summary>
        [Test]
        public void ManyWaitForTheirBlow()
        {
            var it = new Chained(Together(hitsAt: new[] { 5, 30, 40, 50 }));
            foreach (var who in new[] { 0, 1, 2, 3 }) it.Taps(who);
            foreach (var count in new[] { "2", "3", "4" })
            {
                it.Desk.Until(() => it.IsOn && it.Count.Text != (int.Parse(count) - 1).ToString());
                Assert.AreEqual(count, it.Count.Text);
            }
        }

        /// <summary>It stands as long as another Arts still joins, and breaks when none does any more. The pause stops that, and one picture that took long does not end it.</summary>
        [Test]
        public void HowLongItStays([Values(5, 40)] int hitsAt)
        {
            Chained Struck()
            {
                var it = new Chained(Together(hitsAt: new[] { 5, hitsAt, 5, 5 }));
                it.Taps(0);
                it.Taps(1);
                it.Desk.Until(() => it.IsOn);
                return it;
            }
            bool IsOpen(Chained it) => it.Fight.State.Tick - it.Fight.State.ArtsChainTick < Window;
            var one = Struck();
            var (late, gone) = (0, 0);
            for (var pictures = 0; one.IsOn && pictures < 600; pictures++)
            {
                if (one.JointsHold && !IsOpen(one)) late++;
                if (!one.JointsHold)
                {
                    Assert.IsFalse(IsOpen(one), "it never says that the chain is over while it is not");
                    gone++;
                }
                one.Desk.Picture();
            }
            Assert.Less(late * Fights.Picture, .25f, "and says it soon");
            Assert.AreEqual(.7f, gone * Fights.Picture, .1f);

            var held = Struck();
            held.Fight.Clock.Set(Hold.Player, true);
            held.Desk.Rest(5);
            Assert.IsTrue(held.IsOn && held.JointsHold, "the pause");
            held.Fight.Clock.Set(Hold.Player, false);
            held.Desk.Rest(4);
            Assert.IsFalse(held.IsOn);

            var slow = Struck();
            slow.Desk.Overlay.Draw(3);
            slow.Desk.Picture();
            Assert.IsTrue(slow.IsOn, "a long picture");
        }

        /// <summary>The line along its edge says how much of the time is left in which another Arts joins, and is full again with each that does.</summary>
        [Test]
        public void ItsEdgeTellsTheTimeThatIsLeft()
        {
            var it = new Chained(Together());
            var seen = 0;
            for (var arts = 1; arts <= 5; arts++)
            {
                it.Taps((arts - 1) % 4);
                it.Desk.Until(() => it.Hits.Count == arts);
                if (arts == 1) continue;
                for (var i = 0; i < 40 * arts / 2; i++)
                {
                    it.Desk.Picture();
                    var (state, band) = (it.Fight.State, it.Desk.Group("Chain/Band"));
                    var left = 1 - (state.Tick - state.ArtsChainTick) / (float)Window;
                    Assert.AreEqual(left, it.TimeShown, .04f, "at {0}", state.Tick);
                    Assert.GreaterOrEqual(band["/Time"].Box.Height, 12, "as high as a bar, not a hair");
                    seen++;
                }
            }
            Assert.Greater(seen, 100);
            for (var i = 0; i < 600 && it.IsOn; i++)
            {
                var band = it.Desk.Group("Chain/Band");
                if (it.JointsHold) seen = band["/Time"].On ? (int)band["/Time"].Box.Width : 0;
                else Assert.IsFalse(band["/Time"].On || band["/Track"].On);
                it.Desk.Picture();
            }
            Assert.Less(seen, 40, "it has run out when the chain breaks");
        }

        /// <summary>Together the fight runs on under a cut-in. What the counter shows after it is the time of the fight, and when that has ended the chain meanwhile, it says so.</summary>
        [Test]
        public void ItsTimeRunsOnWhenNobodySeesIt([Values(.5f, 1.5f, 4f)] float hidden)
        {
            var it = new Chained(Together());
            void Hide(float share)
            {
                it.Fight.Gate.Paint(LightSheet.CutIn).Lay(LightBox.Everywhere, 0, share);
                Assert.IsTrue(it.Fight.Gate.Shows());
            }
            it.Taps(0);
            it.Taps(1);
            it.Desk.Until(() => it.IsOn);
            it.Desk.Rest(.3f);
            var tick = it.Fight.State.Tick;
            Hide(.9f);
            it.Desk.Rest(hidden);
            Assert.IsFalse(it.IsOn);
            Assert.Greater(it.Fight.State.Tick, tick + hidden * 25, "the fight ran on");
            Hide(0);
            it.Desk.Picture();
            it.Desk.Picture(); // the break begins in its second one
            Assert.IsTrue(it.IsOn);
            var left = 1 - (it.Fight.State.Tick - it.Fight.State.ArtsChainTick) / (float)Window;
            Assert.AreEqual(left > 0, it.JointsHold);
            Assert.AreEqual(Math.Max(0, left), it.TimeShown, .04f);
            it.Desk.Rest(Math.Max(0, left) * Window / 30 + 1);
            Assert.IsFalse(it.IsOn, "and it goes when the chain does");
        }

        /// <summary>The way to the next battle has the name of the stage in the same place. The chain goes on there, for no wave ends it, and comes back after it.</summary>
        [Test]
        public void TheWayHasItsPlace()
        {
            var it = new Chained(Together(isWhole: true));
            var (away, both) = (0, 0);
            for (var i = 0; i < 60 * 60 && !it.Fight.IsOver; i++)
            {
                if (i % 40 == 0) it.Taps(i / 40 % 4);
                it.Desk.Picture();
                if (!it.Desk.Group("Way").On) continue;
                away++;
                if (it.IsOn) both++;
            }
            Assert.Greater(away, 60);
            Assert.AreEqual(0, both);
        }

        /// <summary>Each link has the gem of the element of whoever added it. Each element has a shape of its own.</summary>
        [Test]
        public void EachLinkSaysWhoAddedIt()
        {
            var it = new Chained(Together());
            for (var arts = 1; arts <= 6; arts++)
            {
                it.Taps((arts - 1) % 4);
                it.Desk.Until(() => it.Hits.Count == arts);
                it.Desk.Rest(.1f);
                for (var i = 1; i <= Math.Min(3, arts - 1); i++)
                {
                    var element = it.Fight.State.Units[i].Config.Element.ToString().ToLowerInvariant();
                    Assert.AreEqual("element_" + element + "-element_" + element, it.Pieces().Single(p => p.Id == "Chain/Links/Gem " + i).Picture, "{0} of {1}", i, arts);
                }
                Assert.AreEqual(Math.Min(3, arts - 1), arts == 1 ? 0 : it.Pieces().Count(p => p.Id.Contains("/Gem ", StringComparison.Ordinal)));
            }
            Assert.IsTrue(it.Pieces().Where(p => p.Id.Contains("/Gem ", StringComparison.Ordinal)).All(p => Desk.Look.Has(p.Picture)));
            Assert.Greater(it.Pieces().Where(p => p.Id.Contains("/Gem ", StringComparison.Ordinal)).Select(p => p.Picture).Distinct().Count(), 1);
        }

        /// <summary>One that has begun holds the chain already, also when its blow comes long after the time of the one before. And a blow that comes when all is over stands long enough to be read.</summary>
        [Test]
        public void OneThatHasBegunHoldsTheChain()
        {
            var it = new Chained(Together(hitsAt: new[] { 5, 5, 80, 5 }));
            it.Taps(0);
            it.Taps(1);
            it.Desk.Until(() => it.IsOn);
            it.Desk.Rest(2);
            it.Taps(2);
            for (var i = 0; i < 600 && it.Hits.Count < 3; i++)
            {
                it.Desk.Picture();
                Assert.IsTrue(it.IsOn && it.JointsHold);
                var band = it.Desk.Group("Chain/Band");
                if (it.Begun.Count == 2 && it.Fight.State.Tick - it.Fight.State.ArtsChainTick < 5) Assert.Greater(band["/Time"].Box.Width, band["/Track"].Box.Width * .9f, "its time is full again as soon as it begins");
            }
            Assert.AreEqual("3", it.Count.Text);
            var last = new Chained(Together(hitsAt: new[] { 5, 100, 5, 5 }));
            last.Taps(0);
            last.Taps(1);
            last.Desk.Until(() => last.IsOn);
            last.Desk.Rest(1);
            Assert.IsTrue(last.IsOn && last.JointsHold);
            last.Desk.Rest(1.1f);
            Assert.IsFalse(last.IsOn);
        }

        /// <summary>Its words never go thin: their dark rim must hold as long as there is anything to read. And a new chain comes in as the first one did.</summary>
        [Test]
        public void HowItComesAndGoes()
        {
            var it = new Chained(Together());
            for (var chain = 0; chain < 2; chain++)
            {
                it.Taps(0);
                it.Taps(1);
                it.Desk.Until(() => it.IsOn);
                Assert.Less(it.Desk.Group("Chain/Words").Alpha, .1f, "the number is first");
                it.Desk.Rest(.4f);
                var (last, broke) = (0, 0);
                var high = it.Plate.Box.Height;
                Assert.AreEqual(1, it.Desk.Group("Chain/Words").Alpha);
                Assert.IsTrue(it.JointsHold);
                for (; it.IsOn && last < 600; last++)
                {
                    foreach (var id in new[] { "Chain/Count", "Chain/Words" }) Assert.GreaterOrEqual(it.Desk.Group(id).Alpha, .75f, id);
                    if (!it.JointsHold)
                    {
                        // A still of this moment shows one thing that goes, and no loose parts: all is on the plate, and nothing says that it still holds.
                        broke++;
                        if (broke <= 10) Assert.AreEqual(high, it.Plate.Box.Height, 1, "it breaks at its full size, where all can see it");
                        Assert.AreEqual("x..", it.Chain, "the link it had is broken");
                        it.HasNoColor();
                        it.LinksLieOnThePlate();
                        Assert.AreEqual(1, it.Desk.Group("Chain/Band").Alpha, "nothing behind it shows through its words");
                    }
                    it.Desk.Picture();
                }
                Assert.Greater(broke, 15, "the chain breaks");
                it.Desk.Rest(4);
            }
        }

        /// <summary>
        /// The row has as many places as the bonus has steps, so when it is full it says the same as MAX: there is no more. Only the number goes on, and with it the light, and each
        /// blow goes through the frame. The newest link closes while the number strikes, and none lies under a word.
        /// </summary>
        [Test]
        public void LinksEndAtTheCap()
        {
            var it = new Chained(Together());
            var seen = new List<string>();
            var (glow, before) = (0f, 0);
            var frames = new List<(string Picture, float High)>();
            for (var arts = 1; arts <= 10; arts++)
            {
                it.Taps((arts - 1) % 4);
                it.Desk.Until(() => it.Hits.Count == arts);
                if (arts == 1) continue;
                var (widths, struck) = (it.LinkWidths(), it.Plate.Box.Height);
                it.Desk.Rest(.4f);
                var after = it.LinkWidths();
                Assert.AreEqual(it.Lit - before, widths.Zip(after, (a, b) => a > b * 1.2f).Count(isLarger => isLarger), "only a new one closes, at {0}", arts);
                before = it.Lit;
                seen.Add(it.Chain);
                Assert.AreEqual(arts.ToString(), it.Count.Text, "the number goes on");
                Assert.AreEqual(it.Chain.All(c => c == 'o'), it.IsMost, "full is MAX, and MAX is full");
                if (arts > 4) Assert.Greater(struck, it.Plate.Box.Height + 4, "each blow goes through the frame");
                frames.Add((it.Plate.Picture, it.Plate.Box.Height));
                it.LinksLieOnThePlate();
                foreach (var link in it.Pieces().Where(p => p.Id.StartsWith("Chain/Links/", StringComparison.Ordinal)))
                    foreach (var word in it.Words()) Assert.IsTrue(link.Box.Within(word.Box.Grown(-4)) == null, "{0} {1} lies on {2} {3}", link.Id, link.Box, word.Text, word.Box);
                var light = it.Desk.Group("Chain/Band").Marks[0].Alpha;
                Assert.IsTrue(light > glow || arts > 7, "it glows more with each");
                glow = light;
            }
            CollectionAssert.AreEqual(new[] { "o..", "oo.", "ooo", "ooo", "ooo", "ooo", "ooo", "ooo", "ooo" }, seen);
            Assert.AreEqual(frames[0].Picture, frames[1].Picture);
            Assert.AreNotEqual(frames[1].Picture, frames[2].Picture, "a thicker frame at MAX");
            Assert.Greater(frames[2].High, frames[1].High, "and a larger one");
        }

        /// <summary>From the first link to the last all stands in the same place, so that no eye has to look for it again. Only the number grows, in a seat of its own, and rests inside the frame.</summary>
        [Test]
        public void NothingSlidesWhileItGrows([Values(0, 1, 2)] int glass)
        {
            var it = new Chained(Together(), glass);
            var seen = new List<float[]>();
            for (var arts = 1; arts <= 8; arts++)
            {
                it.Taps((arts - 1) % 4);
                it.Desk.Until(() => it.Hits.Count == arts);
                if (arts == 1) continue;
                it.Desk.Rest(.4f);
                Box Of(string id) => it.Pieces().Single(p => p.Id == "Chain/" + id).Box;
                var number = Of("Count/Number");
                seen.Add(new[] { number.MiddleX, Of("Words/Title").X, Of("Words/Bonus").X, Of("Links/Link 1").X, Of("Links/Link 3").X, Of("Band/Plate").MiddleX });
                for (var i = 0; i < seen[0].Length; i++) Assert.AreEqual(seen[0][i], seen[^1][i], 1, "{0} at {1}", i, arts);
                // The letters of this role are 0.68 as high as it is large, and their dark rim is 7 wide.
                float half = it.High * .34f + 7, middle = number.MiddleY;
                Assert.IsTrue(middle - half > it.Plate.Box.Y + 4 && middle + half < it.Plate.Box.Bottom - 4, "{0} rests in its frame", arts);
            }
        }

        /// <summary>A bonus with more steps than there is room for: the row fills in proportion, and is full at the largest bonus and not before.</summary>
        [Test]
        public void ManyStepsShareThePlaces([Values(500, 700, 1250)] int step)
        {
            var it = new Chained(Together(step: step, most: 10_000));
            var (steps, last) = ((10_000 + step - 1) / step, 0);
            for (var links = 0; links <= steps + 1; links++)
            {
                it.Taps(links % 2);
                it.Desk.Until(() => it.Hits.Count == links + 1);
                if (links == 0) continue;
                Assert.AreEqual(5, it.Links);
                Assert.GreaterOrEqual(it.Lit, Math.Max(1, last));
                Assert.AreEqual(links >= steps, it.Lit == 5, "at {0} of {1}", links, steps);
                Assert.AreEqual(links >= steps, it.IsMost);
                last = it.Lit;
            }
        }

        /// <summary>MAX is good news: in the letters of the counter, on gold, and nowhere the red of a warning.</summary>
        [Test]
        public void MaxIsNoWarning()
        {
            var it = new Chained(Together());
            for (var arts = 1; arts <= 4; arts++)
            {
                it.Taps(arts - 1);
                it.Desk.Until(() => it.Hits.Count == arts);
            }
            Assert.IsTrue(it.IsMost);
            it.Desk.Rest(.4f); // the newest link has closed
            var look = Desk.Look;
            var most = it.Desk.Group("Chain/Words")["/Most"];
            Assert.AreEqual(look.Role(it.Count.Role).FontFile, look.Role(most.Role).FontFile);
            var stamp = it.Pieces().Single(p => p.Id == "Chain/Words/Stamp");
            Assert.AreEqual(("pill-chosen", "sign"), (stamp.Picture, stamp.Tint), "on gold");
            foreach (var other in it.Pieces().Where(p => !p.Id.StartsWith("Chain/Band/", StringComparison.Ordinal) && !p.Id.EndsWith("/Most", StringComparison.Ordinal) && p.Id != stamp.Id)) Assert.IsNull(stamp.Box.Grown(other.Id.StartsWith("Chain/Links/", StringComparison.Ordinal) ? 14 : other.Id.EndsWith("/Bonus", StringComparison.Ordinal) ? 0 : 3).Within(other.Box), "air between MAX and {0}", other.Id);
            // It stands behind the name now, over the bonus that it belongs to (T-219). Under the links it had no air, neither to them nor to the line of the time.
            Assert.Greater(it.Pieces().Single(p => p.Id == "Chain/Band/Track").Box.Y - stamp.Box.Bottom, 30, "far from the line of the time");
            Assert.IsTrue(it.Plate.Box.Y + 12 < stamp.Box.Y, "and it is off the frame");
            Box Of(string id) => it.Pieces().Single(p => p.Id == "Chain/" + id).Box;
            Assert.GreaterOrEqual(Of("Links/Link 1").X - Of("Words/Bonus").Right, 14, "air between the bonus and the links too");
            Assert.IsNull(stamp.Box.Within(Of("Band/Track")), "and beside the line of the time");
            Assert.GreaterOrEqual(Of("Links/Gem 1").Height, 64, "gems that can be told apart");
            Assert.AreEqual("icon_clock", it.Pieces().Single(p => p.Id == "Chain/Band/Clock").Picture, "the line says that it is time");
            foreach (var piece in it.Pieces())
                foreach (var red in new[] { "danger", "alarm", "low", "physical" })
                {
                    Assert.AreNotEqual(red, piece.Tint, piece.Id);
                    Assert.AreNotEqual(red, piece.WordColor, piece.Id);
                    StringAssert.DoesNotEndWith("-" + red, piece.Picture, piece.Id);
                }
        }

        /// <summary>When a full chain breaks, the bonus and its MAX go with it: the links are in halves at once and fall, and words, frame and number are gray in the same picture.</summary>
        [Test]
        public void ABrokenChainHasNothingGold()
        {
            var it = new Chained(Together());
            for (var arts = 1; arts <= 4; arts++)
            {
                it.Taps(arts - 1);
                it.Desk.Until(() => it.Hits.Count == arts);
            }
            var (broke, first, lowest, high) = (0, 0f, 0f, 0f);
            for (var i = 0; i < 600 && it.IsOn; i++)
            {
                it.LinksLieOnThePlate();
                Assert.AreEqual(it.JointsHold ? "ooo" : "-x-", it.Chain);
                if (!it.JointsHold)
                {
                    it.HasNoColor();
                    var halves = it.Pieces().Where(p => p.Id.StartsWith("Chain/Links/Half", StringComparison.Ordinal)).ToArray();
                    Assert.AreEqual(2, halves.Length);
                    Assert.Greater(halves[1].Box.X - halves[0].Box.Right, 8, "a gap that is seen from its first picture on");
                    if (broke++ == 0) (first, high) = (halves.Max(h => h.Box.MiddleY), it.Plate.Box.Height);
                    if (it.Plate.Box.Height > high - 1) lowest = halves.Max(h => h.Box.MiddleY); // while it has its full size
                }
                it.Desk.Picture();
            }
            Assert.Greater(broke, 15);
            Assert.Greater(lowest, first + 8, "they fall");
        }

        /// <summary>The frame is of the family of the Menu button beside it: all four corners of the kit's metal, and it stands on the same line.</summary>
        [Test]
        public void ItsFrameIsThatOfTheKit([Values(0, 1, 2)] int glass)
        {
            var it = new Chained(Together(), glass);
            var high = 0f;
            for (var arts = 1; arts <= 5; arts++)
            {
                it.Taps((arts - 1) % 4);
                it.Desk.Until(() => it.Hits.Count == arts);
                if (arts == 1) continue;
                it.Desk.Rest(.4f);
                Assert.IsTrue(it.Plate.Picture == (arts < 4 ? "panel-panel" : "popup-raised") && Desk.Look.Has(it.Plate.Picture), it.Plate.Picture);
                Assert.AreEqual("sign", it.Plate.Tint, "in its own colors");
                Assert.AreEqual(it.Desk.BoxOf("Menu").MiddleY, it.Plate.Box.MiddleY, 2, "on one line with Menu");
                Assert.GreaterOrEqual(it.Desk.BoxOf("Menu").X - it.Pieces().Max(p => p.Box.Right), 14, "and apart from it, with all that grows on it");
                var crystals = it.Pieces().Where(p => p.Id.StartsWith("Chain/Band/Crystal", StringComparison.Ordinal)).ToArray();
                Assert.IsTrue(crystals.Length == 2 && crystals[0].Box.X < it.Plate.Box.X && crystals[1].Box.Right > it.Plate.Box.Right, "what no button has breaks its outline at both ends");
                foreach (var crystal in crystals) foreach (var link in it.Pieces().Where(p => p.Id.StartsWith("Chain/Links/", StringComparison.Ordinal))) Assert.IsNull(crystal.Box.Within(link.Box), "{0} lies on {1}", crystal.Id, link.Id);
                Assert.Greater(crystals[0].Box.Height, high - .1f, "they grow with the bonus");
                Assert.IsTrue(arts > 4 || crystals[0].Box.Height > high + 4);
                high = crystals[0].Box.Height;
            }
        }

        /// <summary>
        /// The ring warns of the giant's great blow. The counter stands clearly apart from it, and no number and no name of an item ever lies on it, with a chain or without one.
        /// </summary>
        [Test]
        public void NothingOnTheRing([Values(0, 1, 2)] int glass, [Values(0f, .35f)] float near)
        {
            var (both, numbers, alone) = (0, 0, 0);
            foreach (var seed in new ulong[] { 1, 2 })
            {
                var it = new Chained(Together(seed, isFilm: true), glass, 3);
                for (var i = 0; i < 60 * 30 && !it.Fight.IsOver; i++)
                {
                    if (i < 60 * 20 && i % 40 == 0) it.Taps(i / 40 % 4);
                    if (i % 10 == 0) it.Fight.Press(new BattleInput(0, 3, 0, InputAction.Equip1 + i / 10 % 3));
                    it.Fight.Gate.View = FieldView.Around(i / 150 % 2 * it.Desk.Glass.Width, i / 300 % 2 * it.Desk.Field.FieldHeight, near);
                    it.Desk.Picture();
                    if (!it.Desk.Group("Next blow").On) continue;
                    var pieces = it.Desk.Overlay.Sheet.Pieces().ToArray();
                    var ring = pieces.Where(p => p.Id.StartsWith("Next blow", StringComparison.Ordinal)).ToArray();
                    foreach (var word in pieces.Where(p => p.Id.StartsWith("Hits/", StringComparison.Ordinal) || p.Id.StartsWith("Used ", StringComparison.Ordinal)))
                    {
                        numbers++;
                        if (!it.IsOn) alone++;
                        it.Apart(word, ring);
                    }
                    if (!it.IsOn) continue;
                    both++;
                    foreach (var mine in pieces.Where(p => p.Id.StartsWith("Chain/", StringComparison.Ordinal) && p.Id != "Chain/Band/Glow")) it.Apart(mine, ring, 24);
                }
            }
            Assert.Greater(both, 60 * 10);
            Assert.Greater(numbers, 60 * 10);
            Assert.Greater(alone, 60, "also after the chain has gone");
        }

        /// <summary>The guard of all light knows that it stays longer with each link. A player who wants less flashes has less light behind it.</summary>
        [Test]
        public void TheGuardKnowsAll()
        {
            var it = new Chained(Together());
            it.Taps(0);
            it.Taps(1);
            it.Desk.Until(() => it.IsOn);
            it.Desk.Picture();
            var bright = it.Desk.Group("Chain/Band").Marks[0].Alpha;
            var box = it.Desk.BoxOf("Chain/Band");
            var place = new LightBox(box.X, box.Y, box.Right, box.Bottom);
            int Room() => Enumerable.Range(0, 7).Last(n => it.Fight.Flashes.HasRoom(place, n));
            it.Desk.Rest(1.1f); // its coming is over, its going is still to come
            var one = Room();
            it.Taps(2);
            it.Desk.Until(() => it.Count.Text == "3");
            it.Desk.Picture();
            Assert.AreEqual(one - 1, Room(), "and it goes later now");

            it.Desk.Rest(4);
            it.Desk.Overlay.Calm = .25f;
            it.Taps(3);
            it.Taps(0);
            it.Desk.Until(() => it.IsOn);
            it.Desk.Picture();
            Assert.Less(it.Desk.Group("Chain/Band").Marks[0].Alpha, bright / 2);
        }

        /// <summary>A head walks to where the count stands: the count makes room, wherever on the glass that is.</summary>
        [Test]
        public void ItMakesRoomForAHead([Values(0, 1, 2)] int glass)
        {
            var it = new Chained(Together(isWhole: true), glass);
            var places = new HashSet<float>();
            var size = it.Desk.Glass;
            for (var i = 0; i < 60 * 30; i++)
            {
                if (i % 40 == 0) it.Taps(i / 40 % 4);
                // The camera goes so that the first enemy's head is led in rows over the whole field.
                var place = it.Fight.PlaceSeen(it.Desk.Field, it.Fight.Figures.First(f => f.IsEnemy && !f.IsGiant));
                float x = i * 7 % (size.Width + 200) - 100, y = 70 + i / 200 * 80 % 700;
                it.Fight.Gate.View = new FieldView(0, place.X - x, place.HeadY - y);
                it.Desk.Picture();
                if (!it.IsOn) continue;
                places.Add(it.Desk.Group("Chain/Band").Marks[0].Box.MiddleY);
                it.Covers();
            }
            Assert.Greater(places.Count, 1, "it went elsewhere");
        }

        /// <summary>One head stands in its own place while it strikes. With the next link after he has gone it is there again.</summary>
        [Test]
        public void WithTheNextLinkItIsBackInItsPlace([Values(0, 1, 2)] int glass)
        {
            var it = new Chained(Together(isWhole: true, hitsAt: new[] { 5, 5, 60, 5 }), glass);
            var own = it.Desk.BoxOf("Chain/Band");
            float Away() => Math.Abs(it.Desk.Group("Chain/Band").Marks[0].Box.MiddleY - own.MiddleY);
            it.Taps(0);
            it.Taps(1);
            for (var i = 0; i < 240 && !it.IsOn; i++)
            {
                var place = it.Fight.PlaceSeen(it.Desk.Field, it.Fight.Figures.First(f => f.IsEnemy && !f.IsGiant));
                it.Fight.Gate.View = new FieldView(0, place.X - own.MiddleX, place.HeadY - own.MiddleY);
                it.Desk.Picture();
            }
            Assert.Greater(Away(), 40, "he stands there");
            it.Fight.Gate.View = new FieldView(0, 0, -5000); // all heads are far away
            it.Taps(2);
            it.Desk.Until(() => it.Count.Text == "3" || !it.IsOn);
            it.Desk.Picture();
            Assert.IsTrue(it.IsOn);
            Assert.Less(Away(), 10, "in its own place again");
        }

        /// <summary>In the moment when the number strikes it is larger upward. A bar that hangs right over its place is not covered by that either.</summary>
        [Test]
        public void TheStrikeCoversNoBarAboveIt([Values(5, 15, 25)] int over)
        {
            var it = new Chained(Together(isWhole: true, hitsAt: new[] { 5, 5, 5, 5 }));
            var strikes = 0;
            for (var i = 0; i < 60 * 12; i++)
            {
                if (i % 40 == 0) it.Taps(i / 40 % 4);
                var figure = it.Fight.Figures.First(f => f.IsEnemy && !f.IsGiant);
                foreach (var other in it.Fight.Figures)
                    if (other.IsEnemy && other != figure) (other.Unit.Health, other.Unit.Alive) = (0, false); // so that nobody else sends it away
                var (place, tag, chain) = (it.Fight.PlaceSeen(it.Desk.Field, figure), it.Desk.Overlay.Tags.First(t => t.Figure == figure).Group, it.Desk.BoxOf("Chain/Band"));
                // Its bar and name lie over the whole left half of the place, so many units above it.
                it.Fight.Gate.View = new FieldView(0, place.X - chain.X - 200, place.HeadY - (chain.Y - over + 10));
                it.Desk.Picture();
                if (!it.IsOn || !tag.On) continue;
                // He walks a little until the picture is drawn.
                if (it.Desk.Group("Chain/Count").Scale > 1.15f && Math.Abs(chain.Y - over - tag.Box.Bottom - tag.Y) < 12) strikes++;
                it.Covers();
            }
            Assert.Greater(strikes, 3);
        }

        /// <summary>The glass is turned while it stands there: it stands on the new one, with the same count.</summary>
        [Test]
        public void ATurnedGlassForgetsItNot()
        {
            var it = new Chained(Together());
            it.Taps(0);
            it.Taps(1);
            it.Desk.Until(() => it.IsOn);
            it.Desk.Rest(.2f);
            it.Desk.Fit();
            Assert.IsTrue(it.IsOn);
            Assert.IsTrue(it.Desk.Group("Chain/Band").On, "with its plate");
            Assert.AreEqual(("2", "+10% damage"), (it.Count.Text, it.Bonus.Text));
            it.Desk.Rest(4);
            Assert.IsFalse(it.IsOn);
        }

        /// <summary>On a turned glass the light stands in a new place, where other light may have been: it is asked for again. When the guard says no there, only the words stand.</summary>
        [Test]
        public void ATurnedGlassAsksForItsLightAgain([Values] bool isFree)
        {
            var it = new Chained(Together());
            it.Taps(0);
            it.Taps(1);
            it.Desk.Until(() => it.IsOn);
            it.Desk.Rest(1.1f);
            Assert.IsTrue(it.Desk.Group("Chain/Band").On);
            if (!isFree) for (var i = 0; i < 6; i++) it.Fight.Flashes.Change();
            it.Desk.Fit();
            it.Desk.Picture();
            Assert.IsTrue(it.IsOn);
            Assert.AreEqual(isFree, it.Desk.Group("Chain/Band").On);
        }

        /// <summary>Its place belongs to it only while it stands there. After that numbers fly there again, also when a cut-in hides it.</summary>
        [Test]
        public void ItsPlaceIsFreeWhenItHasGone()
        {
            var it = new Chained(Together());
            Assert.IsNull(it.Desk.Overlay.Chain.Taken);
            it.Taps(0);
            it.Taps(1);
            it.Desk.Until(() => it.IsOn);
            Assert.IsNotNull(it.Desk.Overlay.Chain.Taken);
            it.Fight.Gate.Paint(LightSheet.CutIn).Lay(LightBox.Everywhere, 0, .9f);
            Assert.IsTrue(it.Fight.Gate.Shows());
            it.Desk.Picture();
            Assert.IsNull(it.Desk.Overlay.Chain.Taken, "nobody sees it");
            it.Fight.Gate.Paint(LightSheet.CutIn).Lay(LightBox.Everywhere, 0, 0);
            Assert.IsTrue(it.Fight.Gate.Shows());
            it.Desk.Picture();
            Assert.IsNotNull(it.Desk.Overlay.Chain.Taken);
            it.Desk.Rest(4);
            Assert.IsNull(it.Desk.Overlay.Chain.Taken);
        }

        /// <summary>An overlay that was stopped hears nothing more, neither ticks that are seen nor those that are skipped.</summary>
        [Test]
        public void AStoppedOverlayHearsNothing()
        {
            var fight = Together();
            object?[] Heard() => new[] { "Ticked", "Skipped" }.Select(name => typeof(Fight).GetField(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(fight)).Select(d => (object?)(d as Delegate)?.GetInvocationList().Length).ToArray();
            var before = Heard();
            var desk = new Desk(fight);
            Assert.AreNotEqual(before[1], Heard()[1], "it listens");
            desk.Overlay.Stop();
            CollectionAssert.AreEqual(before, Heard());
        }

        /// <summary>It can be counted before the first picture of a fight that the server runs.</summary>
        [Test]
        public void ItCountsBeforeTheGlassIsThere()
        {
            var it = new Chained(Together(), isFitted: false);
            it.Taps(0);
            it.Taps(1);
            for (var i = 0; i < 600 && it.Hits.Count < 2; i++) it.Fight.Pass(Fights.Picture);
            it.Desk.Fit();
            Assert.IsTrue(it.IsOn);
            Assert.AreEqual("2", it.Count.Text);
        }

        /// <summary>The last blow of a chain can end the fight. Then the time of the fight stands still, and the count goes all the same.</summary>
        [Test]
        public void ItGoesAlsoWhenTheFightIsOver()
        {
            var it = new Chained(Together());
            it.Taps(0);
            it.Taps(1);
            it.Desk.Until(() => it.IsOn);
            it.Fight.State.Units.Single(u => u.Config.IsBoss).Health = 1;
            it.Desk.Until(() => it.Fight.IsOver);
            Assert.IsTrue(it.IsOn, "it stands there at the last blow");
            it.Desk.Rest(4);
            Assert.IsFalse(it.IsOn);
        }

        /// <summary>The colored light behind the words asks the guard of all light. When that says no, the words come without it.</summary>
        [Test]
        public void ItsLightAsksFirst([Values] bool isFree)
        {
            var it = new Chained(Together(hitsAt: new[] { 5, 40, 5, 5 }));
            it.Taps(0);
            it.Taps(1);
            it.Desk.Until(() => it.Hits.Count == 1);
            for (var i = 0; i < 120 && !it.IsOn; i++)
            {
                if (!isFree) for (var k = 0; k < 2; k++) it.Fight.Flashes.Change();
                it.Desk.Picture();
            }
            it.Desk.Rest(.2f);
            Assert.IsTrue(it.IsOn);
            Assert.AreEqual(isFree, it.Desk.Group("Chain/Band").On);
            it.Desk.Rest(1.1f);
            it.Taps(2);
            it.Desk.Until(() => it.Count.Text == "3");
            it.Desk.Picture();
            Assert.IsTrue(it.Desk.Group("Chain/Band").On, "with the next link it asks again");
            foreach (var mark in it.Desk.Group("Chain/Band").Marks) Assert.Less(mark.Box.Width * mark.Box.Height, FlashGuard.Area, "never a large place for itself");
        }

        /// <summary>The glow of the plate at MAX is light as well: with "Less flashes" there is much less of it.</summary>
        [Test]
        public void TheGlowOfMaxObeysLessFlashes()
        {
            float Glow(float calm)
            {
                var it = new Chained(Together());
                it.Desk.Overlay.Calm = calm;
                for (var arts = 1; arts <= 4; arts++)
                {
                    it.Taps(arts - 1);
                    it.Desk.Until(() => it.Hits.Count == arts);
                }
                it.Desk.Rest(.4f);
                Assert.IsTrue(it.IsMost);
                return it.Desk.Group("Chain/Band")["/Embers"].Alpha;
            }
            Assert.Greater(Glow(1), .5f);
            Assert.Less(Glow(.25f), Glow(1) / 2);
        }

        [Test]
        public void ItLeavesNoGarbage()
        {
            var it = new Chained(Together());
            it.Taps(0);
            it.Taps(1);
            it.Desk.Until(() => it.IsOn);
            it.Desk.Picture();
            long made = 0;
            var pictures = 0;
            for (; it.IsOn && pictures < 600; pictures++) // no longer: one that never goes shall be red, not run for ever
            {
                it.Fight.Pass(Fights.Picture);
                var before = GC.GetAllocatedBytesForCurrentThread();
                it.Desk.Overlay.Draw(Fights.Picture);
                made += GC.GetAllocatedBytesForCurrentThread() - before;
            }
            Assert.Greater(pictures, 60);
            Assert.Less(made / pictures, 8, "bytes for each picture");
        }

        /// <param name="hitsAt">When the Arts of each one strike, in ticks after they begin. Below 0: they only heal.</param>
        /// <param name="isFilm">With the Arts of the config, as they are.</param>
        /// <param name="isMissing">The Arts of the second one find nobody.</param>
        /// <param name="isWhole">All battles of the stage, else only that of the boss.</param>
        internal static Fight Together(ulong seed = 1, int[]? hitsAt = null, int players = 4, bool hasChain = true, bool isWhole = false, int step = 1000, int most = 3000, long health = 1_000_000_000, bool isFilm = false, bool isMissing = false, IFightSource? source = null)
        {
            var order = Fights.Start(seed);
            var setup = Fights.WithoutAuto(order.Setup);
            setup = Fights.WithALastingBoss(setup) with
            {
                Players = setup.Players.Select((p, i) => p with
                {
                    PlayerSlot = i % players,
                    UnitSlot = i / players,
                    Unit = p.Unit with
                    {
                        MaxHealth = health,
                        Attack = isWhole ? 300 : p.Unit.Attack,
                        Actions = p.Unit.Actions.Select(a => a.Slot != ActionSlot.Arts || (hitsAt == null && (isWhole || isFilm)) ? a : isMissing && i == 1 ? Striking(a, 20) with { Area = new AreaSpec { Shape = AreaShape.Box, DepthMilli = -1 } } : Striking(a, hitsAt?[i] ?? 5)).ToArray(),
                    },
                }).ToArray(),
            };
            var last = setup.Waves[^1];
            if (!isWhole) setup = setup with { Waves = new[] { last } };
            var ids = isWhole ? order.Figures.Select(f => f.Id).ToArray() : order.Figures.Take(setup.Players.Length).Concat(order.Figures.Skip(order.Figures.Count - last.Enemies.Length)).Select(f => f.Id).ToArray();
            var rules = order.Rules with { Flow = order.Rules.Flow with { ArtsChainTicks = hasChain ? Window : 0, ArtsChainStepBp = hasChain ? step : 0, ArtsChainMaxBp = hasChain ? most : 0 } };
            var fight = new Fight(rules, setup, seed, ids, Fights.Config.Combat.Auto.CoopSpeeds, source);
            fight.SkipMoment();
            return fight;
        }

        private static ActionConfig Striking(ActionConfig arts, int at) => arts with
        {
            ReachMilli = 100_000,
            DurationTicks = at < 0 ? 80 : Math.Max(10, at + 5),
            EffectsAtTick = at < 0 ? 19 : 0,
            Hits = at < 0 ? Array.Empty<HitConfig>() : new[] { new HitConfig { AtTick = at, RateBp = 10_000 } },
            Effects = at < 0 ? new[] { new EffectConfig { Id = 903, Kind = EffectKind.Heal, Target = EffectTarget.AllAllies, Amount = 10 } } : Array.Empty<EffectConfig>(),
        };

        /// <summary>A desk that knows what the sim said of the chain.</summary>
        internal sealed class Chained
        {
            private readonly HashSet<int> _serials = new HashSet<int>(), _struck = new HashSet<int>();
            private readonly SortedSet<int> _wants = new SortedSet<int>();

            public Chained(Fight fight, int glass = 0, int player = 0, bool isFitted = true) : this(new Desk(fight, glass, player, isFitted)) { }

            public Chained(Desk desk)
            {
                Desk = desk;
                var fight = desk.Fight;
                fight.Ticked += () =>
                {
                    for (var i = 0; i < fight.Events.Count; i++)
                    {
                        var e = fight.Events[i];
                        if (e.Type == BattleEventType.ArtsChained) Begun.Add((e.Amount, e.Extra));
                        if (e.Type == BattleEventType.ActionStarted && e.Kind == (int)ActionSlot.Arts && e.Source < 4)
                        {
                            _serials.Add(e.ActionSerial);
                            _wants.Remove(e.Source);
                        }
                        if (e.Type == BattleEventType.Hit && _serials.Contains(e.ActionSerial) && _struck.Add(e.ActionSerial)) Hits.Add(e.Source);
                    }
                    foreach (var unit in _wants) Tap(unit);
                };
            }

            public Desk Desk { get; }
            public Fight Fight => Desk.Fight;
            public List<(long Links, long Bonus)> Begun { get; } = new List<(long, long)>();

            /// <summary>Whose Arts have struck.</summary>
            public List<int> Hits { get; } = new List<int>();
            public bool IsOn => Desk.Group("Chain/Count").On;
            public Mark Count => Desk.Group("Chain/Count")["/Number"];
            public Mark Title => Desk.Group("Chain/Words")["/Title"];
            public Mark Bonus => Desk.Group("Chain/Words")["/Bonus"];

            /// <summary>From the left: a hollow link, a gold one.</summary>
            public string Chain => string.Concat(Enumerable.Range(1, 5).Select(i => Mark("Link", i).On ? Mark("Link", i).Picture == "chain_link" ? "o" : Mark("Link", i).Picture == "chain_link_off" ? "." : "-" : Snapped == i ? "x" : ""));

            /// <summary>The place whose link is in two halves now. 0: none.</summary>
            private int Snapped => !Mark("Half", 1).On || !Mark("Half", 2).On ? 0 : Enumerable.Range(1, 5).First(i => !Mark("Link", i).On);
            public int Links => Chain.Length;
            public int Lit => Chain.Count(c => c != '.');
            public bool JointsHold => Mark("Joint", 1).On;
            public float[] LinkWidths() => Enumerable.Range(1, 5).Select(i => Mark("Link", i).On ? Mark("Link", i).Box.Width : 0).ToArray();
            private Mark Mark(string kind, int i) => Desk.Group("Chain/Links")["/" + kind + " " + i];

            /// <summary>It says that the bonus grows no more, by a word and by a thicker frame.</summary>
            public bool IsMost => Desk.Group("Chain/Words")["/Most"].On && Plate.Picture == "popup-raised";
            public Mark Plate => Desk.Group("Chain/Band")["/Plate"];

            /// <summary>How high the letters of the count are on the glass.</summary>
            public float High => Desk.Look.Role(Count.Role).Size * Desk.Group("Chain/Count").Scale;

            /// <summary>And again until he is free to do it.</summary>
            public void Taps(int unit)
            {
                _wants.Add(unit);
                Tap(unit);
            }

            private void Tap(int unit)
            {
                var it = Fight.State.Units[unit];
                it.Gauge.Milli = it.Gauge.MaxMilli;
                Fight.Press(new BattleInput(0, it.Setup.PlayerSlot, it.Setup.UnitSlot, InputAction.Arts));
            }

            public IEnumerable<Piece> Pieces() => Desk.Overlay.Sheet.Pieces().Where(p => p.Id.StartsWith("Chain/", StringComparison.Ordinal));
            public IEnumerable<Piece> Words() => Pieces().Where(p => p.Kind == PieceKind.Word);
            public float ScaleOf(Piece piece) => Desk.Group(piece.Id.Substring(0, piece.Id.LastIndexOf('/'))).Scale;

            /// <summary>In one blink: what it was loses its color all at once, and nothing gold stays behind.</summary>
            public void HasNoColor()
            {
                Assert.IsFalse(Pieces().Any(p => p.Id == "Chain/Band/Glow"), "no light");
                foreach (var piece in Pieces().Where(p => !p.Id.StartsWith("Chain/Links/", StringComparison.Ordinal))) Assert.AreEqual(piece.Kind == PieceKind.Word ? "offText" : "off", piece.Kind == PieceKind.Word ? piece.WordColor : piece.Tint, piece.Id);
                Assert.IsFalse(Pieces().Any(p => p.Picture is "chain_link" or "chain_joint" || p.Id.Contains("Gem", StringComparison.Ordinal)), "no gold link");
                CollectionAssert.AreEquivalent(new[] { "Chain broken", Count.Text }, Words().Select(w => w.Text), "it says that it is over, and no bonus that is not given any more");
            }

            /// <summary>How full the line of the time is, of 1.</summary>
            public float TimeShown => Desk.Group("Chain/Band")["/Time"] is { On: true } time ? time.Box.Width / (Desk.Group("Chain/Band")["/Track"].Box.Width - 8) : 0;

            public void LinksLieOnThePlate()
            {
                foreach (var link in Pieces().Where(p => p.Id.StartsWith("Chain/Links/", StringComparison.Ordinal)))
                    Assert.IsTrue(Plate.Box.Holds(link.Box.X, link.Box.Y) && Plate.Box.Holds(link.Box.Right, link.Box.Bottom), "{0} {1} is beside {2}", link.Id, link.Box, Plate.Box);
            }

            /// <summary>Its words do not lie on each other.</summary>
            public void LiesApart()
            {
                var words = Words().ToArray();
                foreach (var a in words)
                    foreach (var b in words)
                        Assert.IsTrue(a.Id == b.Id || a.Box.Within(b.Box.Grown(-1)) == null, "{0} {1} lies on {2} {3}", a.Text, a.Box, b.Text, b.Box);
            }

            public void Covers()
            {
                var (free, mine) = (new List<Piece>(), new List<Piece>());
                var (hasMenu, hasCard) = (false, false);
                foreach (var piece in Desk.Overlay.Sheet.Pieces())
                {
                    if (!_kinds.TryGetValue(piece.Id, out var kind)) _kinds.Add(piece.Id, kind = piece.Id.StartsWith("Chain/", StringComparison.Ordinal) ? "Chain/" : Free.FirstOrDefault(name => piece.Id.StartsWith(name, StringComparison.Ordinal)));
                    if (kind == null) continue;
                    (kind == "Chain/" ? mine : free).Add(piece);
                    hasMenu |= kind == "Menu";
                    hasCard |= kind == "Card ";
                }
                Assert.IsTrue(hasMenu && hasCard);
                foreach (var piece in mine) Apart(piece, free);
            }

            /// <summary>
            /// A hundred thousand pictures are looked at here, each with a thousand pairs. So words are only made for a pair that is wrong: an Assert with its words for each of them
            /// took nine tenths of the time of these tests.
            /// </summary>
            public void Apart(Piece mine, IReadOnlyList<Piece> others, float air = 0)
            {
                for (var i = 0; i < others.Count; i++)
                    if (mine.Box.Within(air == 0 ? others[i].Box : others[i].Box.Grown(air)) != null) Assert.Fail($"tick {Fight.State.Tick}: {mine.Id} {mine.Box} lies on {others[i].Id} {others[i].Box}, or closer than {air}");
            }

            private static readonly string[] Free = { "Enemy ", "Boss", "Rules", "Next blow", "Menu", "Speed", "Auto", "Card ", "Item ", "Hits/", "Used " };

            /// <summary>Of each id that was there: which of these it is, or null.</summary>
            private readonly Dictionary<string, string?> _kinds = new Dictionary<string, string?>();
        }
    }
}
