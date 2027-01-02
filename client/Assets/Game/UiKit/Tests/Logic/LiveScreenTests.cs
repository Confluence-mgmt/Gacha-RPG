using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Game.UiKit.Tests
{
    /// <summary>A whole screen on a surface that only writes down what it is told: order, fingers, redrawing, leaving.</summary>
    public sealed class LiveScreenTests
    {
        private static readonly Glass Tall = KitFiles.Glasses[0].Glass, Small = KitFiles.Glasses[1].Glass;

        [Test]
        public void AListLiesOverWhatIsBehindItAndUnderWhatComesAfter()
        {
            var layout = KitFiles.Layout("stages");
            var paper = new Paper();
            Open(layout, paper);
            Assert.AreEqual("Place", paper.Order[0]);
            CollectionAssert.AreEqual(Composer.Order(layout.Elements).Select(e => e.Id), paper.Order.Where(o => o != "(list)"));
            Assert.AreEqual(1, paper.Order.Count(o => o == "(list)"));
            Assert.AreEqual(paper.Order.IndexOf("Event") - 1, paper.Order.IndexOf("(list)"), "the list comes right before its first row");

            // Also when somebody draws the rows with something else between them: Unity has one list, and so has the preview.
            var mixed = new ScreenLayout("x", new[] { E("Back", "art", "fill"), E("Row 1", "list-row", "list"), E("Foot", "bottom-bar", "bottom"), E("Row 2", "list-row", "list") });
            paper = new Paper();
            var live = Open(mixed, paper);
            CollectionAssert.AreEqual(new[] { "Back", "(list)", "Row 1", "Row 2", "Foot" }, paper.Order);
            CollectionAssert.AreEqual(new[] { "Back", "Row 1", "Row 2", "Foot" }, live.Pieces.Select(p => p.Id.Split('/')[0]).Distinct());
            CollectionAssert.AreEqual(live.Pieces.Select(p => p.Id), Composer.Pieces(mixed, new Placing(Tall, mixed), KitFiles.Plain()).Select(p => p.Id), "what the preview draws");
        }

        /// <summary>Back is the way to a list one had scrolled. On another glass, or a longer way than there is now, it ends inside.</summary>
        [Test]
        public void AListOpensWhereItWasLeft()
        {
            var layout = KitFiles.Layout("stages");
            var way = new Placing(Small, layout).ListWay;
            Assert.That(way, Is.GreaterThan(400));
            var live = new LiveScreen(layout, Way.Page) { ListAt = 300 };
            var paper = new Paper();
            live.Build(paper, KitFiles.Plain(), Small);
            Assert.AreEqual(300, paper.ListAt);
            paper.ListAt = 350; // a finger
            Assert.AreEqual(350, live.ListAt);
            var next = new Paper();
            live.Build(next, KitFiles.Tiny(), Small);
            Assert.AreEqual(350, next.ListAt);
            live.ListAt = 9000;
            Assert.AreEqual(way, next.ListAt, .01f);
        }

        /// <summary>What the robot of tools/robot is told: where a finger would land now, in a list that is pushed up too, and nothing that gives no answer.</summary>
        [Test]
        public void WhereAFingerFindsEachButton()
        {
            var layout = KitFiles.Layout("stages");
            var paper = new Paper();
            var live = Open(layout, paper);
            var before = live.Ways().ToDictionary(w => w.Id, w => w.At);
            CollectionAssert.AreEquivalent(live.Elements.Where(e => e.At != Placing.List && Parts.Answers(e)).Select(e => e.Id), before.Keys.Except(live.Elements.Where(e => e.At == Placing.List).Select(e => e.Id)));
            var rows = live.Elements.Where(e => e.At == Placing.List && Parts.Answers(e)).Select(e => e.Id).ToArray();
            Assert.IsNotEmpty(rows);
            var window = new Placing(Tall, layout).Window;
            paper.ListAt = 100;
            var after = live.Ways().ToDictionary(w => w.Id, w => w.At);
            foreach (var row in rows.Where(r => after.ContainsKey(r)))
            {
                Assert.GreaterOrEqual(after[row].Y, window.Y);
                Assert.LessOrEqual(after[row].Bottom, window.Bottom);
            }
            var whole = rows.First(r => before.ContainsKey(r) && after.ContainsKey(r) && before[r].Height == after[r].Height);
            Assert.AreEqual(before[whole].Y - 100, after[whole].Y, .01f);
            paper.ListAt = 100_000;
            Assert.IsEmpty(live.Ways().Select(w => w.Id).Intersect(rows), "all pushed out of the window");

            var some = new ScreenLayout("x", new[] { E("Go", "main-button", "bottom"), E("Dull", "second-button", "bottom", e => e.Tint = "off"), E("Gone", "main-button", "bottom", e => e.State = State.Disabled), E("Word", "text", "top") });
            live = Open(some, new Paper());
            CollectionAssert.AreEqual(new[] { ("Go", false), ("Dull", true) }, live.Ways().Select(w => (w.Id, w.IsDull)));
            live.Close();
            Assert.IsEmpty(live.Ways(), "it leaves and answers nobody");
        }

        [Test]
        public void TallReachesDownAndOverDoesNotEndTheList()
        {
            var layout = new ScreenLayout("x", new[] { E("Head", "title-plate", "top"), E("Frame", "panel", "tall"), E("Back", "second-button", "over"), E("Row", "list-row", "list"), E("Foot", "bottom-bar", "bottom") });
            layout.Elements[0].Numbers = new float[] { 0, 400, 640, 80 };
            layout.Elements[1].Numbers = new float[] { 40, 500, 1000, 1400 };
            layout.Elements[2].Numbers = new float[] { 16, 1909, 212, 112 };
            layout.Elements[4].Numbers = new float[] { 0, 2044, 1080, 296 };
            var placing = new Placing(Small, layout);
            // 92 higher at the top, 344 at the bottom.
            Assert.AreEqual(new Box(40, 408, 1000, 1148).ToString(), placing.Rect(layout.Elements[1]).ToString());
            Assert.AreEqual(new Box(16, 1565, 212, 112).ToString(), placing.Rect(layout.Elements[2]).ToString());
            Assert.AreEqual(1690, placing.Window.Bottom, "it goes on under Back, down to the foot");
        }

        [Test]
        public void ANumberThatCountsAndAKnobBuildNothing()
        {
            var layout = new ScreenLayout("x", new[] { E("Gold", "currency-chip", "top", e => (e.Text, e.Icon) = ("100", "gold")), E("Loud", "slider", "bottom", e => e.Value = .5f) });
            var paper = new Paper();
            var live = Open(layout, paper);
            var built = paper.Order.Count;
            live.Now = 1000;
            live.Roll("Gold", 100, 2500);
            for (var i = 0; i < 60; i++) live.Now += 16;
            Assert.AreEqual("2,500", live.Part("Gold").Text);
            Assert.AreEqual("2,500", paper.Now["Gold/Number"].Text);
            Assert.That(paper.Altered, Is.InRange(10, 60));
            var hand = paper.Hands["Loud"];
            hand.Down(300, 5);
            for (var x = 300; x < 700; x += 10) hand.Move(x, 5);
            hand.Up(true);
            Assert.That(paper.Now["Loud/Knob"].Box.MiddleX, Is.EqualTo(690).Within(.1f));
            Assert.AreEqual(built, paper.Order.Count, "a part was built again: " + paper.Order.Last());
            paper.Altered = 0;
            live.Now += 16;
            Assert.AreEqual(0, paper.Altered, "nothing changed");
            live.Change("Gold", e => e.State = State.Disabled);
            Assert.AreEqual(built + 1, paper.Order.Count, "another state has other pieces");
        }

        /// <summary>A platform lies behind the plate of a hero, and the tap area is that of the plate.</summary>
        [Test]
        public void TheTapAreaIsThatOfThePieceWithTheName()
        {
            var hero = new Element { Id = "Hero", Part = "unit-card", Form = "stand", Numbers = new float[] { 300, 900, 257, 440 }, HitNumbers = new float[] { 300, 1000, 257, 200 }, Art = "face", Icon = "fire", Text = "Lv 1" };
            var paper = new Paper();
            var live = Open(new ScreenLayout("x", new[] { hero }), paper);
            Assert.AreEqual("Hero/Platform", live.Pieces.First().Id);
            Assert.AreEqual(live.Pieces.Single(p => p.Id == "Hero").Hit, paper.Taps["Hero"]);
            Assert.AreEqual(200f, paper.Taps["Hero"].Height);
        }

        /// <summary>A list of a thousand has a few rows: the one that left at the top becomes the next one at the bottom.</summary>
        [Test]
        public void ARowWalksAndBecomesAnotherOneWithoutBeingBuilt()
        {
            Element Card(string id, float y) => new Element { Id = id, Part = "unit-card", Form = "list", At = "list", Numbers = new[] { 36, y, 168, 168 }, Art = "face", Icon = "fire", Text = "Lv 1", Max = 2 };
            var layout = new ScreenLayout("x", new[] { Card("A", 552), Card("B", 736), new Element { Id = "End", Part = "text", At = "list", Numbers = new float[] { 0, 9000, 1080, 10 } } });
            var paper = new Paper();
            var live = Open(layout, paper);
            var built = paper.Order.Count;
            live.Now = 1000;
            live.Change("A", e => (e.Numbers, e.Art, e.Icon, e.Text, e.Count) = (new float[] { 240, 920, 168, 168 }, "face2", "water", "Lv 70", 1));
            Assert.AreEqual(built, paper.Order.Count, "it was built again");
            Assert.AreEqual(new Box(240, 920, 168, 168), paper.Moved["A"]);
            Assert.AreEqual("face2", paper.Now["A/Face"].Picture);
            Assert.AreEqual(("card-element_water", ""), (paper.Now["A"].Picture, paper.Now["A"].Tint));
            Assert.AreEqual("orb_on", paper.Now["A/Orb 1"].Picture);
            Assert.AreEqual("orb", paper.Now["A/Orb 2"].Picture);
            Assert.AreEqual(new Box(290, 1042, 104, 40), live.Pieces.Single(p => p.Id == "A/Level").Box);

            // The light comes up where the row is now, and only what is new is touched when it walks on as it is.
            paper.Hands["A"].Down(300, 1000);
            Assert.AreEqual(300f, paper.Lights["A"].MiddleX);
            paper.Hands["A"].Cancel();
            paper.Altered = 0;
            live.Change("A", e => e.Numbers = new float[] { 36, 1104, 168, 168 });
            Assert.AreEqual(0, paper.Altered, "its pieces go with it");
            Assert.AreEqual(1104f, paper.Moved["A"].Y);
            live.Change("A", e => (e.Flag, e.On, e.Max) = ("Team 1", true, 1));
            Assert.AreEqual(built, paper.Order.Count, "it had room for all of them");
            Assert.AreEqual("Team 1", live.Pieces.Single(p => p.Id == "A/Flag/Word").Text);
            Assert.AreEqual(0f, live.Pieces.Single(p => p.Id == "A/Orb 2").Box.Width);
            live.Change("A", e => e.State = State.Selected);
            Assert.AreEqual(built + 1, paper.Order.Count, "chosen is another build");
            Assert.AreEqual(1, paper.Order.Count(o => o == "B"), "the others are left alone");
        }

        [Test]
        public void ItSaysClosedAlsoWhenItIsBuiltAgainOnItsWayOut()
        {
            foreach (var way in new[] { Way.Page, Way.Fade, Way.PopUp })
            {
                var live = Open(KitFiles.Layout("home"), new Paper(), way);
                var closed = 0;
                live.Closed += () => closed++;
                live.Now = 1000;
                Assert.IsFalse(live.Over());
                live.Close();
                live.Now = 1100;
                var paper = new Paper();
                live.Build(paper, KitFiles.Tiny(), Small); // another look, a turned tablet
                Assert.IsFalse(live.Press("Quests"), way + ": it takes taps again");
                Assert.IsFalse(live.Over());
                Assert.AreEqual(0, closed);
                live.Now = 1200;
                Assert.IsFalse(live.Over(), "it stands for one more picture, so that the next screen can be built");
                Assert.AreEqual(1, closed, way.ToString());
                Assert.IsTrue(live.Over());
                Assert.AreEqual(1, closed);
            }

            // Closed before there ever was a picture of it.
            var early = new LiveScreen(KitFiles.Layout("home"), Way.Page);
            var said = false;
            early.Closed += () => said = true;
            early.Close();
            early.Over();
            Assert.IsTrue(said);
        }

        /// <summary>What lies behind it is played already: a finger that comes while it fades goes there. Also when it is built anew on its way out, on a turned tablet. Any other screen swallows a second tap.</summary>
        [Test]
        public void ItLetsFingersThroughOnItsWayOutWhereItIsTold([Values(false, true)] bool letsThrough)
        {
            var paper = new Paper();
            var live = Open(KitFiles.Layout("home"), paper, Way.Fade);
            live.Now = 1000;
            Assert.IsNotEmpty(paper.Taps);
            live.Close(letsThrough);
            Assert.AreEqual(letsThrough, paper.Taps.Count == 0);
            live.Now = 1050;
            var anew = new Paper();
            live.Build(anew, KitFiles.Tiny(), Small);
            Assert.AreEqual(letsThrough, anew.Taps.Count == 0);
            Assert.IsNotEmpty(anew.Order, "it is still seen");

            // Before there was a picture of it.
            var early = new LiveScreen(KitFiles.Layout("home"), Way.Fade);
            early.Close(letsThrough);
            var late = new Paper();
            early.Build(late, KitFiles.Plain(), Tall);
            Assert.AreEqual(letsThrough, late.Taps.Count == 0);
        }

        /// <summary>
        /// Once it has faded nothing of it is drawn, in no picture until it is taken away: in three of three filmed fights the dark card came back for one single picture, in the very one in which it was
        /// destroyed (T-275). Also when something on it changes, or the glass is turned, in between. What goes aside instead stays as it is.
        /// </summary>
        [TestCase(Way.Fade, 1000 / 30f)]
        [TestCase(Way.Fade, 1000 / 60f)]
        [TestCase(Way.Fade, 400)]
        [TestCase(Way.PopUp, 1000 / 60f)]
        public void NothingOfItComesBackAfterTheFade(Way way, float picture)
        {
            var paper = new Paper();
            var live = new LiveScreen(new ScreenLayout("card", new[] { E("Name", "text", "middle", e => (e.Text, e.Role) = ("The Siege Camp", "title")), E("Loud", "text", "middle", e => (e.Text, e.Role) = ("Tap", "label")) }), way);
            live.Build(paper, KitFiles.Plain(), Tall);
            live.Now = 1000;
            live.Close(letsThrough: true);
            Assert.IsFalse(paper.HasVanished, "it still fades");
            var after = 0;
            for (var i = 0; i < 100; i++)
            {
                if (live.Over()) break; // KitScreen destroys it in this picture
                live.Now += picture;
                var isSeen = paper.Poses.Values.Any(p => p.Alpha > 0);
                Assert.AreEqual(!isSeen, paper.HasVanished, $"picture {i}");
                if (isSeen) continue;
                if (after++ == 0) live.Change("Name", e => e.Text = "Another"); // the next picture says it anew
            }
            Assert.GreaterOrEqual(after, 1);
            Assert.IsTrue(live.Over());
            live.Now += picture;
            Assert.IsTrue(paper.HasVanished, "in the picture in which it is destroyed");

            var turned = new Paper();
            live.Build(turned, KitFiles.Plain(), Small);
            Assert.IsTrue(turned.HasVanished);
        }

        /// <summary>A finger goes along to the same page that is opened anew, once, with the time it presses already. To another page, or one that leaves, it does not go: it has pressed nothing (T-278).</summary>
        [TestCase("same", true)]
        [TestCase("another", false)]
        [TestCase("leaves", false)]
        public void AFingerGoesAlong(string what, bool counts)
        {
            LiveScreen Page(string name, Paper paper, List<string> heard)
            {
                var live = new LiveScreen(new ScreenLayout(name, new[] { E("Yes", "main-button", "middle", e => e.Text = "Yes") }), Way.Fade);
                live.Tapped += id => heard.Add(name + "/" + id);
                live.Build(paper, KitFiles.Plain(), Tall);
                live.Now = 1000;
                return live;
            }
            var heard = new List<string>();
            var (a, b) = (new Paper(), new Paper());
            var (old, next) = (Page("Buy", a, heard), Page(what == "another" ? "Sell" : "Buy", b, heard));
            a.Hands["Yes"].Down(500, 1200);
            old.Now += 100;
            if (what == "leaves") next.Close();
            old.HandTo(next);
            next.Now += 1;
            Assert.AreEqual(counts, b.Poses["Yes"].Scale < 1, "it is pressed there, as far down as here");
            if (counts) Assert.AreEqual(.96f, b.Poses["Yes"].Scale, .001f);
            Assert.AreEqual((false, counts), (a.Hands["Yes"].IsDown, b.Hands["Yes"].IsDown), "one of them has it, or a swipe would count twice");
            foreach (var hand in new[] { a.Hands["Yes"], b.Hands["Yes"] }) hand.Up(true);
            CollectionAssert.AreEqual(counts ? new[] { "Buy/Yes" } : Array.Empty<string>(), heard);
        }

        [Test]
        public void TheFigureOfHomeTakesATapAndASwipe()
        {
            var paper = new Paper();
            var live = Open(KitFiles.Layout("home"), paper);
            var heard = Listen(live);
            live.Now = 1000;
            var hand = paper.Hands["Figure"];
            hand.Down(500, 900);
            hand.Move(512, 890);
            hand.Up(true);
            Assert.AreEqual(new Box(370, 770, 260, 260), paper.Lights["Figure"], "the light is at the finger");
            hand.Down(700, 900);
            hand.Move(600, 905);
            hand.Up(true);
            hand.Down(500, 900);
            hand.Move(640, 905);
            hand.Up(false);
            hand.Down(500, 900);
            hand.Move(550, 900);
            hand.Up(true);
            CollectionAssert.AreEqual(new[] { "tap Figure", "swipe Figure 1", "swipe Figure -1" }, heard, "and too short a swipe is nothing");
            hand.Down(700, 900);
            live.Close();
            hand.Move(500, 900);
            hand.Up(true);
            Assert.AreEqual(3, heard.Count, "it is on its way out");
        }

        /// <summary>A rope: it follows the finger down, never above its place, and says 0 before the tap when the finger lets go.</summary>
        [Test]
        public void ARopeFollowsTheFinger()
        {
            var paper = new Paper();
            var live = Open(new ScreenLayout("bell", new[] { E("Rope", "art", "top", e => (e.Art, e.Pull, e.HitNumbers) = ("knob", true, new float[] { 0, 0, 200, 200 })) }), paper);
            var heard = new List<string>();
            live.Tapped += id => heard.Add("tap " + id);
            live.Slid += (id, down) => heard.Add(id + " " + down);
            live.Now = 1000;
            var hand = paper.Hands["Rope"];
            hand.Down(500, 500);
            hand.Move(510, 560);
            hand.Move(510, 450);
            hand.Move(510, 700);
            hand.Up(true);
            CollectionAssert.AreEqual(new[] { "Rope 60", "Rope 0", "Rope 200", "Rope 0", "tap Rope" }, heard);
            hand.Down(500, 500);
            hand.Move(500, 600);
            hand.Cancel();
            CollectionAssert.AreEqual(new[] { "Rope 100", "Rope 0" }, heard.Skip(5));
        }

        /// <summary>A picture can turn around its middle. Its place, what a finger can press and what tools/ui reads stay as they are, and it is only altered.</summary>
        [Test]
        public void APictureTurnsAndNothingElseMoves()
        {
            var paper = new Paper();
            Element Wheel(float turn) => E("Wheel", "art", "top", e => (e.Art, e.Turn, e.HitNumbers) = ("knob", turn, new float[] { 0, 0, 200, 200 }));
            var live = Open(new ScreenLayout("wheel", new[] { Wheel(0) }), paper);
            var before = paper.Now["Wheel"];
            string Told() => CaptureFile.Write(live.Pieces, KitFiles.Plain(), KitFiles.Glasses[0].Glass, _ => Array.Empty<Box>(), null, null);
            var (told, built) = (Told(), paper.Order.Count);
            live.Change("Wheel", e => e.Turn = 30);
            Assert.AreEqual((30f, before.Box, before.Hit), (paper.Now["Wheel"].Turn, paper.Now["Wheel"].Box, paper.Now["Wheel"].Hit));
            Assert.AreEqual((1, built), (paper.Altered, paper.Order.Count), "altered once and not built anew");
            Assert.AreEqual(told, Told());
            live.Change("Wheel", e => e.Turn = 30);
            Assert.AreEqual(1, paper.Altered, "nothing changed");
        }

        /// <summary>No page that was there before turns anything: 0 is what a part has that says nothing.</summary>
        [Test]
        public void NothingTurnsUnlessItSaysSo()
        {
            Assert.AreEqual(0, new Element().Turn);
            foreach (var layout in KitFiles.Screens.Select(KitFiles.Layout).Concat(KitFiles.GalleryPages()))
                foreach (var (_, glass) in KitFiles.Glasses)
                    Assert.IsTrue(Composer.Pieces(layout, new Placing(glass, layout), KitFiles.Plain()).All(p => p.Turn == 0), layout.Name);
        }

        /// <summary>Teams, groups of the shop, pages of a banner: over parts that take taps themselves.</summary>
        [Test]
        public void AStripOfPagesTurnsAndItsCardsStillTakeATap()
        {
            var paper = new Paper();
            var live = Open(KitFiles.Layout("prepare"), paper);
            var heard = Listen(live);
            live.Now = 1000;
            var card = paper.Hands["Member 3"];
            card.Down(700, 700);
            Assert.That(live.Part("Member 3").Swipe, Is.EqualTo("Team"));
            card.Move(300, 720);
            card.Up(false);
            live.Now = 2000;
            Assert.AreEqual(Pose.Still, paper.Poses["Member 3"], "the finger went over it, it is not pressed any more");
            card.Down(700, 700);
            card.Up(true);
            CollectionAssert.AreEqual(new[] { "swipe Team 1", "tap Member 3" }, heard);
        }

        [Test]
        public void InAListUpAndDownMovesTheListAndSidewaysTurnsThePage()
        {
            var layout = new ScreenLayout("x", new[]
            {
                E("Offer", "banner-card", "list", e => (e.Text, e.Swipe) = ("A", "Group")), E("Loud", "slider", "list", e => e.Value = .5f), E("Row", "list-row", "list", e => e.Text = "A"),
            });
            var paper = new Paper();
            var live = Open(layout, paper);
            var heard = Listen(live);
            live.Now = 1000;
            foreach (var id in new[] { "Offer", "Loud", "Row" })
            {
                paper.Hands[id].Down(500, 500);
                Assert.IsTrue(paper.Hands[id].Move(505, 485), "that may still be a tap");
                Assert.IsFalse(paper.Hands[id].Move(510, 440), id + " keeps the finger from the list");
                Assert.IsFalse(paper.Hands[id].Move(300, 440), id + " wants it back");
                paper.Hands[id].Up(true);
            }
            CollectionAssert.IsEmpty(heard);
            Assert.IsTrue(paper.Hands["Offer"].Move(0, 0) == false, "no finger, no answer");
            paper.Hands["Offer"].Down(500, 500);
            Assert.IsTrue(paper.Hands["Offer"].Move(400, 510));
            Assert.IsTrue(paper.Hands["Offer"].Sideways);
            Assert.IsTrue(paper.Hands["Offer"].Move(380, 700), "once to the side it stays ours");
            paper.Hands["Offer"].Up(true);
            paper.Hands["Loud"].Down(500, 500);
            Assert.IsTrue(paper.Hands["Loud"].Move(600, 510));
            paper.Hands["Row"].Down(500, 500);
            paper.Hands["Row"].Cancel();
            paper.Hands["Row"].Up(true);
            CollectionAssert.AreEqual(new[] { "swipe Group 1", "slide Loud" }, heard);
        }

        [Test]
        public void OneLookIsMadeOnceForAllScreensThatWearIt()
        {
            var made = new List<Thing>();
            var all = new Shared<Thing>(name =>
            {
                made.Add(new Thing(name));
                return made.Last();
            });
            var first = all.Rent("Plain");
            Assert.AreSame(first, all.Rent("Plain"));
            all.Rent("Tiny");
            all.Return("Plain");
            Assert.IsFalse(first.Gone, "somebody still wears it");
            all.Return("Plain");
            Assert.IsTrue(first.Gone);
            Assert.AreNotSame(first, all.Rent("Plain"));
            CollectionAssert.AreEqual(new[] { "Plain", "Tiny", "Plain" }, made.Select(m => m.Name));
        }

        private static List<string> Listen(LiveScreen live)
        {
            var heard = new List<string>();
            live.Tapped += id => heard.Add("tap " + id);
            live.Swiped += (name, way) => heard.Add("swipe " + name + " " + way);
            live.Slid += (id, _) => heard.Add("slide " + id);
            return heard;
        }

        private static LiveScreen Open(ScreenLayout layout, Paper paper, Way way = Way.Page)
        {
            var live = new LiveScreen(layout, way);
            live.Build(paper, KitFiles.Plain(), Tall);
            return live;
        }

        private static Element E(string id, string part, string at, Action<Element>? more = null)
        {
            var e = new Element { Id = id, Part = part, At = at, Numbers = new float[] { 100, id == "Loud" ? 900 : 400, 800, 140 } };
            more?.Invoke(e);
            return e;
        }

        private sealed class Thing : IDisposable
        {
            public Thing(string name) => Name = name;
            public string Name { get; }
            public bool Gone { get; private set; }
            public void Dispose() => Gone = true;
        }

        private sealed class Paper : IKitSurface
        {
            public List<string> Order { get; } = new List<string>();
            public Dictionary<string, Piece> Now { get; } = new Dictionary<string, Piece>();
            public Dictionary<string, Hand> Hands { get; } = new Dictionary<string, Hand>();
            public Dictionary<string, Box> Lights { get; } = new Dictionary<string, Box>();
            public Dictionary<string, Pose> Poses { get; } = new Dictionary<string, Pose>();
            public Dictionary<string, Box> Moved { get; } = new Dictionary<string, Box>();
            public int Altered { get; set; }
            public float ListAt { get; set; }

            public void List(Box window, float height) => Order.Add("(list)");

            public void Put(string part, Box box, IReadOnlyList<Piece> pieces, bool inList)
            {
                Assert.AreEqual(inList, Order.Contains("(list)") && inList, "no list for " + part);
                Order.Add(part);
                HasVanished = false;
                foreach (var p in pieces) Now[p.Id] = p;
            }

            public void Move(string part, Box box) => Moved[part] = box;

            public void Alter(string part, Piece piece)
            {
                Altered++;
                var from = Now[piece.Id];
                Assert.IsTrue(piece.SameBuild(from, piece.Box.X - from.Box.X, piece.Box.Y - from.Box.Y));
                Now[piece.Id] = piece;
            }

            public Dictionary<string, Box> Taps { get; } = new Dictionary<string, Box>();

            public void Touch(string part, Box place, Hand hand)
            {
                Hands.Add(part, hand);
                Taps.Add(part, place);
            }
            public void Pose(string part, Pose pose) => (Poses[part], HasVanished) = (pose, false);

            /// <summary>As uGUI has it: whatever is posed or put up after it is seen again.</summary>
            public bool HasVanished { get; private set; }
            public void Vanish() => HasVanished = true;
            public void Hold(string part, IKitSurface before, string was) { }
            public void LetThrough()
            {
                Hands.Clear();
                Taps.Clear();
            }
            public void Light(string part, Box place) => Lights[part] = place;
            public IReadOnlyList<Box> InkOf(Piece piece) => Array.Empty<Box>();
            public void ShowWords(bool on) { }
            public void Dispose() { }
        }
    }
}
