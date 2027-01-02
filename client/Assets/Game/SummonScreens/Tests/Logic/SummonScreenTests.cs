using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.Menu.Tests;
using Game.Net.Tests;
using Game.UiKit;
using MessagePack;
using NUnit.Framework;

namespace Game.SummonScreens.Tests
{
    /// <summary>The summon tab without Unity: the real pages, frame and net code, a stand-in server that decides everything.</summary>
    public sealed class SummonScreenTests
    {
        private string _folder = "";

        [SetUp]
        public void NewPhone() => _folder = Path.Combine(Path.GetTempPath(), "pulls-" + Guid.NewGuid().ToString("N"));

        [TearDown]
        public void ThrowAway()
        {
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        internal static (PaperMenu Menu, FakeSummon Summon) Open(string folder, Glass? glass = null, params MenuPlace[] more)
        {
            var places = SummonPlaces.All(new PullMemory(folder, p => throw new AssertionException(p))).Concat(more).ToArray();
            var menu = new PaperMenu(glass ?? PaperMenu.Glasses[0].Glass, places);
            var summon = new FakeSummon(menu.Player);
            summon.Clock = () => menu.Desk.Now.ToUnixTimeMilliseconds();
            return (menu, summon);
        }

        internal static void ToBanner(PaperMenu menu, string banner)
        {
            Assert.IsTrue(menu.Tap("Tabs/Summon"), "the tab");
            menu.Pass(700);
            Assert.IsTrue(menu.Tap("Banner/" + banner), banner);
            menu.Pass(700);
        }

        [Test]
        public void ItHasItsOwnMusic()
        {
            var (before, heard) = (Game.App.Cues.MusicListener, new System.Collections.Generic.List<Game.App.Track>());
            Game.App.Cues.MusicListener = (track, _) => heard.Add(track);
            try
            {
                using var menu = Open(_folder).Menu;
                menu.Start();
                Assert.AreEqual(Game.App.Track.Home, heard.Last());
                menu.Tap("Tabs/Summon");
                menu.Pass(700);
                Assert.AreEqual(Game.App.Track.Summon, heard.Last());
            }
            finally { Game.App.Cues.MusicListener = before; }
        }

        [Test]
        public void List()
        {
            var (menu, summon) = Open(_folder);
            using var _1 = menu;
            menu.Start();
            menu.Hold = true;
            menu.Tap("Tabs/Summon");
            menu.Pass(700);
            Assert.AreEqual(State.Loading, menu.Part("Coming 0").State);
            menu.Hold = false;
            menu.Pass(700);
            Assert.AreEqual("Summon", menu.Part("Title").Text);
            CollectionAssert.AreEqual(new[] { "Banner/ba_lim", "Banner/ba_std", "Banner/ba_gear" }, menu.Ids.Where(i => i.StartsWith("Banner/", StringComparison.Ordinal)), "in the order of the server");
            Assert.AreEqual("Kaeda Voss", menu.Part("Banner/ba_lim").Text);
            Assert.AreEqual("Limited", menu.Part("Banner/ba_lim").Tag);
            Assert.AreEqual("Ends in 9 d", menu.Part("Ends/ba_lim").Text);
            Assert.AreEqual("No end", menu.Part("Ends/ba_std").Text);
            Assert.AreEqual(menu.Place("Banner/ba_std").Height * 1.7f, menu.Place("Banner/ba_lim").Height, 20, "the first one is the large one");
            Assert.That(menu.Place("Ends/ba_std").Y, Is.GreaterThan(menu.Place("Banner/ba_lim").Bottom), "its end stands over it");

            // One ends while the player looks: the server is asked once, and it goes.
            summon.Banners[0].Info.EndsAtMs = menu.Desk.Now.ToUnixTimeMilliseconds() + 3000;
            menu.Tap("Tabs/Home");
            menu.Pass(700);
            menu.Tap("Tabs/Summon");
            menu.Pass(700);
            var asked = menu.Server.Calls.Count(c => c == "GetBanners");
            menu.Pass(6000);
            Assert.AreEqual(asked + 1, menu.Server.Calls.Count(c => c == "GetBanners"));
            Assert.IsFalse(menu.Has("Banner/ba_lim"));

            summon.Banners.Clear();
            menu.Desk.Load(menu.Desk.Page!);
            menu.Pass(100);
            Assert.AreEqual("No summons now", menu.Part("None").Text);
        }

        /// <summary>The stage shows by itself what is new: the poster, then the moves live, then the values, and round again.</summary>
        [Test]
        public void Banner()
        {
            var (menu, summon) = Open(_folder);
            using var _1 = menu;
            menu.Start();
            ToBanner(menu, "ba_lim");
            Assert.AreEqual(3, menu.Part("Dots").Max, "poster, moves and values of the one it is about");
            StringAssert.StartsWith("Kaeda Voss", menu.Part("Stage/Title").Text);
            Assert.AreEqual("Your next summon: Ascended 1.63 %", menu.Part("Stage/Line/0").Text);
            Assert.AreEqual("Ascended for sure at least every 73 summons", menu.Part("Stage/Line/1").Text);
            Assert.AreEqual("Kaeda Voss for sure within 146 summons", menu.Part("Stage/Line/2").Text, "the worst case, on the banner itself");
            Assert.AreEqual("Limited", menu.Part("Title").Text, "the kind of summon");
            Assert.AreEqual("Units 4/1,000", menu.Part("Room").Text);
            Assert.AreEqual("Crystals 1,460", menu.Part("Held").Text);
            Assert.AreEqual("12/73", menu.Part("Counter").Text);
            Assert.AreEqual("Ends in 9 d", menu.Part("End/Words").Text);

            // The poster goes by itself, the moves stay until the player turns.
            menu.Pass(BannerView.PosterStays + 500);
            // The kind, and the name that this one has (names, "skill." and its id).
            static string Called(string kind, string id) => kind + "  " + PaperMenu.Words.Name("skill." + id);
            Assert.AreEqual(Called("Skill", "u01_skill"), menu.Part("Stage/Move").Text);
            Assert.AreEqual("Kaeda Voss", menu.Part("Stage/Name").Text);
            var places = new HashSet<string>();
            for (var i = 0; i < 25; i++)
            {
                menu.Pass(40);
                places.Add(menu.Place("Stage/Figure").Y + " " + menu.Place("Stage/Light").Width);
            }
            Assert.That(places.Count, Is.GreaterThan(8), "the painting breathes");
            var kinds = new List<string>();
            for (var i = 0; i < 113; i++)
            {
                menu.Pass(100);
                if (kinds.LastOrDefault() != menu.Part("Stage/Move").Text) kinds.Add(menu.Part("Stage/Move").Text!);
            }
            CollectionAssert.AreEqual(new[] { Called("Skill", "u01_skill"), Called(PaperMenu.Words.Name("arts"), "u01_arts"), Called(PaperMenu.Words.Name("true_arts"), "u01_true"), Called(PaperMenu.Words.Name("super_arts"), "u01_super"), Called("Skill", "u01_skill") }, kinds);

            Assert.IsTrue(menu.Tap("Next"));
            menu.Pass(100);
            Assert.That(menu.Place("Stage/Ground").X, Is.GreaterThan(-100), "it slides in from the right");
            Assert.That(menu.Place("Before/Ground").X, Is.LessThan(-200), "and the old one goes to the left");
            menu.Pass(300);
            Assert.AreEqual("At level 90", menu.Part("Stage/Level").Text);
            Assert.AreEqual("6,000", menu.Part("Stage/Value/0/Number").Text);
            menu.Pass(8000);
            Assert.AreEqual("At level 90", menu.Part("Stage/Level").Text, "the values stay too");
            menu.Swipe("Stage/Ground", -1);
            menu.Pass(400);
            Assert.AreEqual("Kaeda Voss", menu.Part("Stage/Name").Text);
            Assert.IsNotNull(menu.Part("Stage/Move").Text);
            menu.Tap("Previous");
            menu.Pass(400);
            Assert.IsNotNull(menu.Part("Stage/Title").Text);
            menu.Tap("Previous");
            menu.Pass(400);
            Assert.AreEqual("At level 90", menu.Part("Stage/Level").Text, "round again");
        }

        /// <summary>
        /// The pages of a banner: the hero painted as high as the stage, then his four moves played one after the other with their names, each after its cut-in when somebody
        /// brings one (T-217). Who plays has no painting in front of it, and the note that it is one is not there either.
        /// </summary>
        [Test]
        public void TheBannerPlaysTheHero()
        {
            var (menu, summon) = Open(_folder);
            using var _1 = menu;
            var cutIn = new Before();
            var he = new Player(cutIn);
            using var _2 = new Lent(he, cutIn);
            menu.Start();
            ToBanner(menu, "ba_lim");
            Assert.AreEqual("figure_u01", menu.Part("Stage/Whole").Art);
            Assert.That(menu.Place("Stage/Whole").Height, Is.GreaterThan(menu.Place("Stage/Ground").Height * .98f));
            Assert.AreEqual("stage_poster", menu.Part("Stage/Ground").Art);
            menu.Tap("Next");
            menu.Pass(500);
            var ids = new[] { "u01_skill", "u01_arts", "u01_true", "u01_super" };
            string Called(int i) => (i == 0 ? "Skill" : PaperMenu.Words.Name(new[] { "", "arts", "true_arts", "super_arts" }[i])) + "  " + PaperMenu.Words.Name("skill." + ids[i]);
            for (var i = 0; i < 4; i++) Assert.AreEqual(Called(i), menu.Part("Stage/All/" + i).Text + "  " + menu.Part("Stage/All/" + i).Text2!.Replace('\n', ' '), "all four are named from the beginning");
            Assert.IsEmpty(he.Played, "his pictures are still on their way");
            Assert.AreEqual("figure_u01", menu.Part("Stage/Figure").Art, "so his painting stands there, and no bare ground (T-276)");
            Assert.IsNull(menu.Part("Stage/Note").Text);

            he.IsReady = true;
            var said = new List<string>();
            while (he.Played.Count < 5)
            {
                menu.Pass(50);
                if (said.LastOrDefault() != menu.Part("Stage/Move").Text) said.Add(menu.Part("Stage/Move").Text!);
                Assert.AreEqual(said.Count, he.Played.Count, "the name changes with the move");
                Assert.AreEqual("clear", menu.Part("Stage/Figure").Art, "the stage has him");
                for (var i = 0; i < 4; i++) Assert.AreEqual(i == (said.Count - 1) % 4 ? "physical" : "button", menu.Part("Stage/All/" + i).Tint, "and lights up below");
            }
            CollectionAssert.AreEqual(new[] { "skill", "arts", "true_arts", "super_arts", "skill" }, he.Played);
            CollectionAssert.AreEqual(Enumerable.Range(0, 5).Select(i => Called(i % 4)), said);
            CollectionAssert.AreEqual(new[] { "arts", "true_arts", "super_arts" }, cutIn.Shown, "a Skill has none");
            menu.Tap("Next");
            menu.Pass(400);
            Assert.IsTrue(he.IsHidden);

            // His files turn out to be broken: the painting stands there, and says that it is one.
            he.IsReady = false;
            menu.Tap("Previous");
            menu.Pass(400);
            StageFigures.Has = _ => false;
            menu.Pass(100);
            Assert.AreEqual("figure_u01", menu.Part("Stage/Figure").Art);
            CollectionAssert.IsEmpty(menu.Faults);
        }

        /// <summary>
        /// What a player saw in the fourth build: 1.5 s of bare ground, and then a jump to the fight (T-276). At each picture from the tap on he is there: as his painting, or on the stage that has drawn him. And he gets
        /// ready while the poster stands.
        /// </summary>
        [Test]
        public void HeIsThereInEachPicture([Values(0, 3, 40)] int seenAfter, [Values(true, false)] bool isReady)
        {
            var (menu, _) = Open(_folder);
            using var _1 = menu;
            var he = new Player(null) { IsReady = isReady, SeenAfter = seenAfter };
            using var _2 = new Lent(he, null);
            var asked = 0;
            StageFigures.Of = _ => { asked++; return he; };
            menu.Start();
            ToBanner(menu, "ba_lim");
            menu.Pass(100);
            Assert.AreEqual(1, asked, "while the poster stands");
            Assert.IsEmpty(he.Played);
            menu.Tap("Next");
            var (jumps, before) = (0, "figure_u01");
            for (var t = 0f; t < 3000; t += PaperMenu.Picture)
            {
                if (t > 1500) he.IsReady = true;
                menu.Pass(PaperMenu.Picture);
                var painting = menu.Part("Stage/Figure").Art!;
                Assert.AreEqual(he.IsSeen ? "clear" : "figure_u01", painting, "at " + t);
                if (painting != before) jumps++;
                before = painting;
            }
            Assert.AreEqual(1, jumps);
            Assert.AreEqual("skill", he.Played[0], "nothing was missed while he came");
            Assert.AreEqual(1, asked, "and he was asked for once");

            // He slides away as he is, and is put away when nobody sees him.
            menu.Tap("Next");
            for (var t = 0f; he.On == "Stage/Ground" && t < 100; t += PaperMenu.Picture) menu.Pass(PaperMenu.Picture);
            Assert.AreEqual("Before/Ground", he.On);
            Assert.IsFalse(he.IsHidden);
            Assert.AreEqual("clear", menu.Part("Before/Figure").Art, "not two of him");
            menu.Pass(500);
            Assert.IsTrue(he.IsHidden);
            CollectionAssert.IsEmpty(menu.Faults);
        }

        /// <summary>The four names looked like buttons and were none (T-276). A tap plays that one at once, in the middle of another one and of its cut-in too, and then the others go on.</summary>
        [Test]
        public void ATapOnAnAbilityPlaysIt()
        {
            var (menu, _) = Open(_folder);
            using var _1 = menu;
            var cutIn = new Before();
            var he = new Player(cutIn) { IsReady = true };
            using var _2 = new Lent(he, cutIn);
            menu.Start();
            ToBanner(menu, "ba_lim");
            menu.Tap("Next");
            menu.Pass(600);
            CollectionAssert.AreEqual(new[] { "skill" }, he.Played);
            Assert.IsTrue(menu.Tap("Stage/All/3"));
            Assert.AreEqual("physical", menu.Part("Stage/All/3").Tint, "in the same picture");
            menu.Pass(50);
            CollectionAssert.AreEqual(new[] { "skill", "super_arts" }, he.Played);
            CollectionAssert.AreEqual(new[] { "super_arts" }, cutIn.Shown);
            Assert.IsTrue(menu.Tap("Stage/All/1"), "in the middle of the cut-in");
            menu.Pass(50);
            CollectionAssert.AreEqual(new[] { "super_arts", "arts" }, he.AtOnce);
            while (he.Played.Count < 4) menu.Pass(50);
            Assert.AreEqual("true_arts", he.Played[3], "and the next one comes after it");
            Assert.AreEqual(2, he.AtOnce.Count, "nobody asked for that one");
            CollectionAssert.IsEmpty(menu.Faults);
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                var (one, _) = Open(Path.Combine(_folder, name), glass);
                using var _3 = one;
                using var _4 = new Lent(new Player(null) { IsReady = true }, null);
                one.Start();
                ToBanner(one, "ba_lim");
                one.Tap("Next");
                one.Pass(1000);
                var at = Enumerable.Range(0, 4).Select(i => one.Place("Stage/All/" + i)).ToArray();
                foreach (var box in at) Assert.That(Math.Min(box.Width, box.Height), Is.GreaterThanOrEqualTo(124), name + ": a finger");
                for (var i = 1; i < 4; i++) Assert.That(at[i].X, Is.GreaterThanOrEqualTo(at[i - 1].Right), name);
                StageFigures.Has = _ => false;
                one.Pass(100);
                var painting = one.Place("Stage/Figure");
                Assert.AreEqual("figure_u01", one.Part("Stage/Figure").Art, name);
                Assert.That(painting.Y + painting.Height * HeroArt.FootLine, Is.LessThanOrEqualTo(at[0].Y), name + ": the boots of the painting stand over the buttons");
                var ground = one.Finger("Stage/Ground");
                foreach (var i in new[] { 0, 1, 2, 3 }) Assert.That(ground.Bottom, Is.LessThanOrEqualTo(one.Finger("Stage/All/" + i).Y), name + ": a finger on a button is not one on the ground");
                for (var i = 0; i < 4; i++)
                {
                    var (seen, felt) = (at[i], one.Finger("Stage/All/" + i));
                    Assert.IsTrue(felt.X <= seen.X + 1 && felt.Right >= seen.Right - 1 && felt.Y <= seen.Y + 1 && felt.Bottom >= seen.Bottom - 1, $"{name}: seen at {seen}, and a finger is felt at {felt}");
                    Assert.IsTrue(one.Tap("Stage/All/" + i), name);
                    Assert.AreEqual(("physical", State.Selected), (one.Part("Stage/All/" + i).Tint!, one.Part("Stage/All/" + i).State), name);
                }
                one.Swipe("Stage/All/2", -1);
                one.Pass(1000);
                Assert.AreEqual("stage_poster", one.Part("Stage/Ground").Art, name + ": a finger that goes aside on a button turns the page, as beside it");
                for (var i = 0; i < 4; i++) Assert.AreEqual("clear", one.Part("Stage/All/" + i).Art, "on the poster there are none");
                Assert.That(at[3].Bottom, Is.LessThanOrEqualTo(one.Place("Stage/Ground").Bottom), name);
            }
        }

        /// <summary>The stage is lost in the very picture in which his page goes, or was before: his painting goes along, and no empty ground.</summary>
        [Test]
        public void WhoBreaksWhileHisPageGoesLeavesAsHisPainting([Values(true, false)] bool before)
        {
            var (menu, _) = Open(_folder);
            using var _1 = menu;
            var he = new Player(null) { IsReady = true };
            using var _2 = new Lent(he, null);
            menu.Start();
            ToBanner(menu, "ba_lim");
            menu.Tap("Next");
            menu.Pass(800);
            Assert.AreEqual("clear", menu.Part("Stage/Figure").Art);
            var drawn = he.Drawn;
            if (before) StageFigures.Has = _ => false;
            else he.BreaksAt = drawn + 1;
            menu.Tap("Next");
            Assert.AreEqual(before ? drawn : drawn + 1, he.Drawn, "who is lost is not drawn");
            Assert.AreEqual("figure_u01", menu.Part("Before/Figure").Art);
            Assert.IsTrue(he.IsHidden);
            menu.Pass(600);
            CollectionAssert.IsEmpty(menu.Faults);
        }

        /// <summary>
        /// The poster stopped in a hard line above and below, for the fade at its foot was painted for a page that was purple then, and the words had a dark box with straight sides in the middle of the picture (ruling
        /// R120). Now it goes out into the dark of the page, over its whole width, and the words stand in that.
        /// </summary>
        [Test]
        public void ThePosterHasNoStraightEnds([Values("ba_lim", "ba_std", "ba_gear")] string banner)
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                var (menu, _) = Open(Path.Combine(_folder, name), glass);
                using var _1 = menu;
                menu.Start();
                ToBanner(menu, banner);
                menu.Pass(500);
                var below = BothEnds(menu, name);
                // The words begin where it is dark enough for them: TheFadeIsSoft.
                Assert.That(menu.Place("Stage/Title").Y, Is.GreaterThanOrEqualTo(below.Y + below.Height * .4f), name);
                CollectionAssert.IsEmpty(menu.Pieces.Where(p => p.Picture == "band" && p.Id.StartsWith("Stage/", StringComparison.Ordinal)).Select(p => p.Id), "no box");
                // The same picture stands behind the values of each hero or thing.
                var values = 0;
                for (var page = 0; page < 8; page++)
                {
                    menu.Tap("Next");
                    menu.Pass(600);
                    if (menu.Part("Stage/Level").Text == null) continue;
                    Assert.AreEqual("stage_poster", menu.Part("Stage/Ground").Art, name);
                    Assert.Greater(BothEnds(menu, name + ", values").Height, 60, name + ": soft, and no line");
                    values++;
                }
                Assert.Greater(values, 0, name + " " + banner);
            }
        }

        /// <summary>A fade in the color of the page lies over the upper end of the picture and over the lower one, as wide as it. Where the lower one is.</summary>
        private static Box BothEnds(PaperMenu menu, string where)
        {
            var (ground, above, below) = (menu.Place("Stage/Ground"), menu.Place("Stage/Edge"), menu.Place("Stage/Band"));
            foreach (var fade in new[] { above, below })
            {
                Assert.AreEqual(ground.X, fade.X, 1, where);
                Assert.AreEqual(ground.Right, fade.Right, 1, where + ": as wide as the picture");
            }
            Assert.AreEqual(ground.Y, above.Y, 1, where);
            Assert.AreEqual(ground.Bottom, below.Bottom, 1, where);
            foreach (var (id, turn) in new[] { ("Stage/Edge", 180f), ("Stage/Band", 0f) })
                Assert.AreEqual(("stage_fade", "night", turn), (menu.Part(id).Art!, menu.Part(id).Tint!, menu.Part(id).Turn), where);
            return below;
        }

        /// <summary>The names of the abilities of every hero stand inside their buttons, and not only those of Kaeda: six of them ran over the edge. On each glass, also with the largest letters.</summary>
        [Test]
        public void TheNamesOfEveryHeroFit()
        {
            var (looked, two) = (0, 0);
            foreach (var (name, glass) in PaperMenu.Glasses)
                foreach (var unit in HeroArt.Painted.Append("u06"))
                {
                    var (menu, summon) = Open(Path.Combine(_folder, name + unit), glass);
                    using var _1 = menu;
                    About(summon, unit);
                    menu.Start();
                    ToBanner(menu, "ba_lim");
                    menu.Tap("Next");
                    menu.Pass(1000);
                    foreach (var piece in menu.Pieces.Where(p => p.Kind == PieceKind.Word && p.Id.StartsWith("Stage/All/", StringComparison.Ordinal)))
                    {
                        var role = menu.Look.Role(piece.Role);
                        var lines = piece.Lines ? Wrap.Lines(piece.Text, piece.Box.Width, s => UiKit.Tests.Letters.Width(s, role)) : new[] { piece.Text };
                        foreach (var line in lines) Assert.That(UiKit.Tests.Letters.Width(line, role), Is.LessThanOrEqualTo(piece.Box.Width), $"{name} {unit}: {line}");
                        Assert.That(lines.Count, Is.LessThanOrEqualTo(2), piece.Text);
                        Assert.That(lines.Count * role.Size * Wrap.Lead, Is.LessThanOrEqualTo(piece.Box.Height + 1), $"{name} {unit}: {piece.Text}");
                        looked++;
                        if (lines.Count == 2) two++;
                    }
                }
            Assert.AreEqual(PaperMenu.Glasses.Count() * (HeroArt.Painted.Count * 8 + 4), looked, "the kind and the name of each. Those of Tamsin have no names yet");
            Assert.Greater(two, 5, "the long ones were there");
        }

        /// <summary>The first banner, about another hero.</summary>
        internal static void About(FakeSummon summon, string unit)
        {
            var info = summon.Banners[0].Info;
            info.Featured = unit;
            foreach (var item in info.Next.Tiers.Concat(info.Next.LastOfMulti).SelectMany(t => t.Items).Where(i => i.Featured)) item.Id = unit;
        }

        /// <summary>A phone without room for the picture of the stage: he is dropped in the middle of a move, at its last picture too, and his painting stands there.</summary>
        [Test]
        public void WhoBreaksWhileHeIsDrawnIsHisPainting([Values(1, 20)] int pictures)
        {
            var (menu, _) = Open(_folder);
            using var _1 = menu;
            var he = new Player(null) { IsReady = true, BreaksAt = pictures };
            using var _2 = new Lent(he, null);
            menu.Start();
            ToBanner(menu, "ba_lim");
            menu.Tap("Next");
            menu.Pass(500);
            for (var i = 0; i < 30; i++) menu.Pass(50);
            Assert.IsFalse(StageFigures.Has("u01"), "he broke");
            Assert.IsTrue(he.IsHidden);
            Assert.AreEqual("figure_u01", menu.Part("Stage/Figure").Art);
            CollectionAssert.IsEmpty(menu.Faults);
        }

        /// <summary>
        /// What Unity tells the stage once, at the start of the app, is still there after these tests: the scene tests come after them in the same app, and without it nobody plays there (run 53124614302).
        /// </summary>
        [Test]
        public void WhatUnityToldTheStageStays()
        {
            Func<string, bool> has = _ => true;
            Func<string, IStageFigure?> of = _ => null;
            IStageCutIn? cutIn = new Before();
            var real = (StageFigures.Has, StageFigures.Of, StageFigures.CutIn);
            try
            {
                (StageFigures.Has, StageFigures.Of, StageFigures.CutIn) = (has, of, cutIn);
                var (here, pieces) = (new SummonScreenTests(), new ScreenshotTests());
                foreach (var (before, test, after) in new (Action, Action, Action)[] { (here.NewPhone, here.TheBannerPlaysTheHero, here.ThrowAway), (pieces.NewPhone, pieces.PiecesForThePreviewOfWhoPlays, pieces.ThrowAway) })
                {
                    before();
                    try { test(); }
                    finally { after(); }
                    Assert.AreEqual((has, of, cutIn), (StageFigures.Has, StageFigures.Of, StageFigures.CutIn));
                }
            }
            finally { (StageFigures.Has, StageFigures.Of, StageFigures.CutIn) = real; }
        }

        /// <summary>In Unity SummonFeature says who plays once for the whole app: afterwards as it was, not empty.</summary>
        internal sealed class Lent : IDisposable
        {
            private readonly (Func<string, bool> Has, Func<string, IStageFigure?> Of, IStageCutIn? CutIn) _unity = (StageFigures.Has, StageFigures.Of, StageFigures.CutIn);

            public Lent(IStageFigure he, IStageCutIn? cutIn) => (StageFigures.Has, StageFigures.Of, StageFigures.CutIn) = (u => u == "u01", _ => he, cutIn);

            public void Dispose() => (StageFigures.Has, StageFigures.Of, StageFigures.CutIn) = _unity;
        }

        /// <summary>Each of his moves takes a second.</summary>
        internal sealed class Player : IStageFigure
        {
            private readonly Before? _cutIn;
            private double _since;

            public Player(Before? cutIn) => _cutIn = cutIn;

            public bool IsReady { get; set; }
            public bool IsHidden { get; private set; }
            public bool IsSeen { get; private set; }

            /// <summary>Drawings that it takes until he is in the picture: the first ones have no place on the page yet.</summary>
            public int SeenAfter { get; set; }

            /// <summary>Where he was drawn last.</summary>
            public string? On { get; private set; }

            /// <summary>Those that a finger asked for.</summary>
            public List<string> AtOnce { get; } = new List<string>();
            public List<string> Played { get; } = new List<string>();

            /// <summary>The picture at which it goes wrong. 0: never.</summary>
            public int BreaksAt { get; set; }
            private int _drawn;
            public int Drawn => _drawn;

            public bool Play(string action, bool atOnce)
            {
                if (_drawn > 0 && _drawn == BreaksAt) return false;
                _since = 0;
                Played.Add(action);
                if (atOnce) AtOnce.Add(action);
                return true;
            }

            public bool Advance(double seconds)
            {
                Assert.IsFalse(_cutIn?.IsOn == true, "the fight waits for it");
                return (_since += seconds) >= 1;
            }

            public void Draw(string ground)
            {
                CollectionAssert.Contains(new[] { "Stage/Ground", "Before/Ground" }, ground);
                (On, IsHidden) = (ground, false);
                if (_drawn >= SeenAfter) IsSeen = true;
                if (++_drawn == BreaksAt) StageFigures.Has = _ => false;
            }

            public void Hide() => (IsHidden, IsSeen) = (true, false);
        }

        internal sealed class Before : IStageCutIn
        {
            private double _since;

            public List<string> Shown { get; } = new List<string>();
            public bool IsOn { get; private set; }

            public bool Begin(string unit, string action)
            {
                Assert.AreEqual("u01", unit);
                if (action == "skill") return false;
                Shown.Add(action);
                (_since, IsOn) = (0, true);
                return true;
            }

            public bool Advance(double seconds) => (_since += seconds) >= .8;
            public void Draw(string ground) => Assert.AreEqual("Stage/Ground", ground);
            public void Hide() => IsOn = false;
        }

        /// <summary>He stands there twice as large as before (a whole figure 405 high, his head 54), and no two banners have the same picture, however many there are and whoever they are about.</summary>
        [Test]
        public void TheHeroIsLargeAndNoPictureComesTwice()
        {
            var (menu, summon) = Open(_folder);
            using var _1 = menu;
            menu.Start();
            menu.Tap("Tabs/Summon");
            menu.Pass(1000);
            var hero = menu.Pieces.Single(p => p.Id == "Banner/ba_lim/Hero");
            Assert.AreEqual("banner_u01", hero.Picture);
            Assert.That(hero.Box.Height, Is.GreaterThanOrEqualTo(440), "from the hip up, as high as the card");

            BannerInfo Of(string id, SummonKind kind, string? about) => new BannerInfo { Id = id, Kind = kind, Featured = about };
            var many = PaperMenu.Config.Tables.BannerTable.All.Select(b => Of(b.Id, (SummonKind)Enum.Parse(typeof(SummonKind), b.Kind.ToString()), b.Featured))
                .Concat(HeroArt.Painted.Select(u => Of("x_" + u, SummonKind.Limited, u))).Append(Of("y", SummonKind.Standard, null)).ToArray();
            var pictures = SummonPage.Pictures(menu.Desk, many);
            Assert.AreEqual(many.Length, pictures.Distinct().Count(), string.Join(" ", pictures));
            foreach (var picture in pictures.Where(p => p != "stage_gate")) CollectionAssert.Contains(BannerArt.All, picture);
        }

        /// <summary>The card in the list says the chance of the best that the next summon can bring, in the very digits of the server, also after they changed.</summary>
        [Test]
        public void TheCardSaysTheChanceOfTheServer()
        {
            var (menu, summon) = Open(_folder);
            using var _1 = menu;
            menu.Start();
            menu.Tap("Tabs/Summon");
            menu.Pass(1000);
            string? Card(string id) => menu.Part("Banner/" + id).Text3;
            void Again()
            {
                menu.Desk.Load(menu.Desk.Page!);
                menu.Pass(100);
                Fits();
            }
            // Beside the hero there is half a card for it. tools/ui found it too long there in Unity.
            void Fits() => CollectionAssert.IsEmpty(menu.Moved().Where(p => p.Id.StartsWith("Banner/", StringComparison.Ordinal) && p.Id.EndsWith("/Line", StringComparison.Ordinal) && !Game.UiKit.Tests.Letters.Fit(p, menu.Look)).Select(p => p.Text + ": " + Game.UiKit.Tests.Letters.Width(p.Text, menu.Look.Role(p.Role)) + " of " + p.Box.Width));
            Fits();
            Assert.AreEqual(3, summon.Banners.Count);
            foreach (var info in summon.Banners.Select(b => b.Info))
            {
                var best = info.Next.Tiers[0];
                Assert.IsFalse(best.OfBanner);
                Assert.AreEqual($"Next summon: {(info.Kind == SummonKind.Equipment ? "5 stars" : "Ascended")} {best.Percent} %", Card(info.Id), info.Id);
            }
            Assert.AreEqual("Next summon: Ascended 1.63 %", Card("ba_lim"), "neither the one of each of them, nor of the last of 11");

            var limited = summon.Banners[0].Info;
            limited.Next.Tiers[0].Percent = "17.05";
            Again();
            Assert.AreEqual("Next summon: Ascended 17.05 %", Card("ba_lim"));
            // With a line of his own it is his chance, wherever the line stands, and never that of his tier.
            limited.Next.Tiers = new[]
            {
                new TierChance { Tier = SummonTier.Ascended, Percent = "4.44", Items = Array.Empty<ItemChance>() },
                new TierChance { Tier = SummonTier.Star5, OfBanner = true, Percent = "1.03", Items = new[] { new ItemChance { Id = "u01", Featured = true, Percent = "1.0300" } } },
            };
            Again();
            Assert.AreEqual("This hero, next summon: 1.03 %", Card("ba_lim"));
            limited.Next.Sure = true;
            Again();
            Assert.IsFalse(Card("ba_lim")!.Contains('%'), "what is sure has no chance beside it");
            StringAssert.StartsWith("Next, for sure: ", Card("ba_lim"));
            limited.Next = new NextPull { Pull = 13, Tiers = Array.Empty<TierChance>() };
            Again();
            Assert.That(Card("ba_lim"), Is.Null.Or.Empty, "no number of our own");
        }

        /// <summary>On every page of a stage and on every glass no word lies under something that can be tapped: the arrows stand in the middle of the glass, and the words of a small one come down to them.</summary>
        [Test]
        public void NothingToTapLiesOverTheWordsOfTheStage()
        {
            var found = new List<string>();
            foreach (var (name, glass) in PaperMenu.Glasses)
                foreach (var banner in new[] { "ba_lim", "ba_std", "ba_gear" })
                {
                    using var menu = Open(Path.Combine(_folder, name + banner), glass).Menu;
                    menu.Start();
                    ToBanner(menu, banner);
                    var (pages, seen) = (menu.Part("Dots").Max, 0);
                    for (var page = 0; page < pages; page++)
                    {
                        // Of the stage itself a finger drags the whole page, and that is no button.
                        var taps = menu.Pieces.Where(p => p.Hit != null && !p.Id.StartsWith("Stage/", StringComparison.Ordinal)).ToArray();
                        foreach (var arrow in new[] { "Previous", "Next" }) Assert.IsTrue(taps.Any(p => p.Id.StartsWith(arrow, StringComparison.Ordinal)), arrow);
                        foreach (var word in menu.Pieces.Where(p => p.Kind == PieceKind.Word && p.Text != "" && p.Id.StartsWith("Stage/", StringComparison.Ordinal)))
                        {
                            seen++;
                            var said = Said(menu, word);
                            foreach (var tap in taps.Where(t => Lies(t.Hit!.Value, said) || Lies(t.Box, said))) found.Add($"{name} {banner} page {page}: {tap.Id} over {word.Id} '{word.Text}'");
                        }
                        menu.Tap("Next");
                        menu.Pass(500);
                    }
                    Assert.Greater(seen, 5, name + " " + banner);
                }
            Assert.IsEmpty(found);

            static bool Lies(Box a, Box b) => a.X < b.Right && b.X < a.Right && a.Y < b.Bottom && b.Y < a.Bottom;
        }

        /// <summary>The portal keeps its shape: on a tablet it was half as wide again as high, and the words lay over its rim (the play on the tablet, 1 January 2027).</summary>
        [Test]
        public void ThePortalIsRoundOnEveryGlass()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
                foreach (var banner in new[] { "ba_lim", "ba_std", "ba_gear" })
                {
                    using var menu = Open(Path.Combine(_folder, name + banner + "round"), glass).Menu;
                    menu.Start();
                    ToBanner(menu, banner);
                    var (ring, ground) = (menu.Place("Stage/Portal"), menu.Place("Stage/Ground"));
                    Assert.AreEqual(ring.Width, ring.Height, .1f, name + banner);
                    Assert.AreEqual(glass.Width / 2, ring.MiddleX, 1, name + banner);
                    Assert.That(ring.Y, Is.GreaterThan(ground.Y), name + banner);
                    Assert.That(ring.Bottom, Is.LessThanOrEqualTo(menu.Place("Stage/Title").Y - 10), name + banner + ": no words on its rim");
                    Assert.That(ring.Height, Is.GreaterThan(.9f * (menu.Place("Stage/Title").Y - 10 - ground.Y)), name + banner + ": all the room over the words");
                    var last = Enumerable.Range(0, 4).Last(i => i == 0 || menu.Part("Stage/Line/" + i).Text != null);
                    Assert.That(menu.Place("Stage/Line/" + last).Bottom, Is.LessThanOrEqualTo(ground.Bottom).And.GreaterThan(ground.Bottom - 40), name + banner);
                }
        }

        /// <summary>Where the letters themselves stand in their room.</summary>
        private static Box Said(PaperMenu menu, Piece word)
        {
            var size = menu.Desk.Look.Role(word).Size;
            var wide = Math.Min(word.Box.Width, PlayerNames.Wide(word.Text) * size);
            var x = word.Align == "center" ? word.Box.MiddleX - wide / 2 : word.Align == "right" ? word.Box.Right - wide : word.Box.X;
            return new Box(x, word.Box.MiddleY - size * .4f, wide, size * .8f);
        }

        /// <summary>Equipment has no moves. A banner about nobody shows the best it has, and counts to its free choice.</summary>
        [Test]
        public void OtherBanners()
        {
            var (menu, summon) = Open(_folder);
            using var _1 = menu;
            menu.Start();
            ToBanner(menu, "ba_gear");
            StringAssert.StartsWith("Items ", menu.Part("Room").Text);
            Assert.AreEqual(2, menu.Part("Dots").Max);
            menu.Tap("Next");
            menu.Pass(400);
            Assert.AreEqual(5, Enumerable.Range(1, 6).Count(i => menu.Place("Stage/Star/" + i).X < 1080));
            Assert.IsNull(menu.Part("Stage/Move").Text);
            menu.Tap("Back");
            menu.Pass(700);
            menu.Tap("Banner/ba_std");
            menu.Pass(700);
            Assert.AreEqual(5, menu.Part("Dots").Max, "poster and two units");
            Assert.AreEqual("31/60", menu.Part("Counter").Text);
            Assert.AreEqual("Choice", menu.Part("Counter").Text2);
            Assert.AreEqual("No end", menu.Part("End/Words").Text);

            // Not earned yet: one can look, and a tap says why not.
            menu.Tap("Counter");
            menu.Pass(300);
            menu.Tap("Pick/u04");
            menu.Tap("Choose");
            menu.Pass(300);
            Assert.AreEqual("You need a few more summons for the free choice.", ((MessagePopUp)menu.Desk.PopUp!).Says);
            menu.Tap("Close");
            menu.Pass(300);
            menu.Tap("Close");
            summon.Banners[1].Info.Choice = new ChoiceInfo { After = 60, Ready = true };
            menu.Desk.Load(menu.Desk.Page!);
            menu.Pass(300);
            Assert.AreEqual("!", menu.Part("Counter").Mark);
            menu.Tap("Counter");
            menu.Pass(300);
            menu.Tap("Pick/u04");
            Assert.AreEqual(State.Selected, menu.Part("Pick/u04").State);
            menu.Tap("Choose");
            menu.Pass(300);
            Assert.AreEqual(4, menu.Player.Units.Count, "it asks first");
            menu.Hold = true;
            menu.Tap("Yes");
            menu.Pass(400);
            Assert.IsTrue(menu.Tap("Close"));
            Assert.IsInstanceOf<ChoosePopUp>(menu.Desk.PopUp, "it stays until the portal opens");
            menu.Hold = false;
            menu.Pass(400);
            Assert.AreEqual(5, menu.Player.Units.Count);
            Assert.AreEqual("u04", ((RevealPopUp)menu.Desk.PopUp!).Now.Cards.Single().Id, "the portal opens for it too");
            menu.Tap("Close");
            menu.Pass(300);
            menu.Tap("Close");
            menu.Pass(400);
            Assert.IsFalse(menu.Has("Counter"), "an account has one, and this banner counts to nothing else");
        }

        /// <summary>
        /// One tap away, and every text exactly the one the server sent. All numbers in the stand-in are odd ones, so whatever is worked
        /// out or rounded in the app is seen here.
        /// </summary>
        [Test]
        public void Chances()
        {
            var (menu, summon) = Open(_folder);
            using var _1 = menu;
            menu.Start();
            ToBanner(menu, "ba_lim");
            Assert.IsTrue(menu.Tap("Details"));
            menu.Pass(300);
            var lines = Lines(menu);
            var info = summon.Banners[0].Info;
            foreach (var tier in info.Next.Tiers.Concat(info.Next.LastOfMulti).Concat(summon.Banners[0].Rows.SelectMany(r => r.Each.Concat(r.LastOfMulti))))
            {
                CollectionAssert.Contains(lines, (tier.Tier == SummonTier.Ascended ? "Ascended" : "4 stars", tier.Percent + " %"));
                foreach (var item in tier.Items) CollectionAssert.Contains(lines, ("     " + Things.Name(PaperMenu.Words, item.Id), item.Percent + " %"));
            }
            // Each in its own place: the next one, the last of the many, and the same two for everybody.
            var order = info.Next.Tiers.Concat(info.Next.LastOfMulti).Concat(summon.Banners[0].Rows.SelectMany(r => r.Each.Concat(r.LastOfMulti))).SelectMany(t => t.Items.Select(i => i.Percent).Prepend(t.Percent)).Select(p => p + " %");
            CollectionAssert.AreEqual(order, lines.Select(l => l.Number).Where(n => n != ""));
            // Nothing that the server did not send.
            var sent = new HashSet<string>(order);
            Assert.IsEmpty(lines.Where(l => l.Number != "" && !sent.Contains(l.Number)));
            var words = lines.Select(l => l.Words).ToArray();
            CollectionAssert.Contains(words, "Your next summon, number 13");
            CollectionAssert.Contains(words, "Ascended for sure at least every 73 summons");
            CollectionAssert.Contains(words, "Kaeda Voss for sure within 146 summons");
            CollectionAssert.Contains(words, "Of all Ascended, 51.30 % are Kaeda Voss");
            CollectionAssert.Contains(words, "Everybody, from summon 61 on");
            CollectionAssert.DoesNotContain(words, "These hold again after your promised Kaeda Voss:");
            menu.Tap("Close");
            menu.Pass(300);

            // The promise of the featured one, and one sure inside of the many: then nothing is said about the last of them.
            info.Counters = new PullCounters { SinceBest = 70, Pulls = 31, FeaturedSure = true };
            info.Next = new NextPull { Pull = 71, FeaturedSure = true, Tiers = new[] { new TierChance { Tier = SummonTier.Ascended, Percent = "61.60", Items = new[] { new ItemChance { Id = "u01", Featured = true, Percent = "61.6000" } } } } };
            menu.Desk.Load(menu.Desk.Page!);
            menu.Pass(100);
            Assert.AreEqual("Your next summon: Ascended 61.60 %", menu.Part("Stage/Line/0").Text);
            Assert.AreEqual("Your next Ascended is Kaeda Voss for sure", menu.Part("Stage/Line/2").Text);
            menu.Tap("Counter");
            menu.Pass(300);
            words = Lines(menu).Select(l => l.Words).ToArray();
            CollectionAssert.Contains(words, "One of the 11 is Ascended for sure");
            CollectionAssert.Contains(words, "These hold again after your promised Kaeda Voss:");
            CollectionAssert.DoesNotContain(words, "The last of 11, if none of them was Ascended yet");
            info.Next.Sure = true;
            menu.Tap("Close");
            menu.Desk.Load(menu.Desk.Page!);
            menu.Pass(300);
            Assert.AreEqual("Your next summon is Ascended for sure", menu.Part("Stage/Line/0").Text);
        }

        /// <summary>Of three pages the middle one has both.</summary>
        [Test]
        public void TheArrowsAreAPair()
        {
            var (menu, summon) = Open(_folder);
            using var _1 = menu;
            summon.Pulled(120);
            menu.Start();
            ToBanner(menu, "ba_lim");
            menu.Tap("Details");
            menu.Tap("Pulls");
            menu.Pass(300);
            menu.Tap("Older");
            menu.Pass(300);
            Assert.AreEqual(("before", "next"), (menu.Part("Newer").Icon, menu.Part("Older").Icon));
            var (newer, older) = (menu.Place("Newer"), menu.Place("Older"));
            Assert.AreEqual((newer.Y, newer.Width, newer.Height), (older.Y, older.Width, older.Height));
            Assert.Less(newer.X, older.X);
        }

        [Test]
        public void OwnPullsAPageAtATime()
        {
            var (menu, summon) = Open(_folder);
            using var _1 = menu;
            summon.Pulled(120);
            menu.Start();
            ToBanner(menu, "ba_lim");
            menu.Tap("Details");
            menu.Hold = true;
            menu.Tap("Pulls");
            menu.Pass(300);
            Assert.AreEqual(State.Loading, menu.Part("Coming").State);
            Assert.IsTrue(menu.Has("Close"), "one can always go");
            menu.Hold = false;
            menu.Pass(300);
            Assert.AreEqual("Maren Sol, 4 stars", menu.Part("Line/0").Text);
            Assert.AreEqual("1 h ago", menu.Part("Number/0").Text);
            Assert.IsFalse(menu.Has("Newer"));
            menu.Tap("Older");
            menu.Pass(300);
            Assert.AreEqual("51 h ago".Replace("51 h", "2 d"), menu.Part("Number/0").Text);
            menu.Tap("Older");
            menu.Pass(300);
            Assert.IsFalse(menu.Has("Older"));
            menu.Tap("Newer");
            menu.Tap("Newer");
            menu.Pass(300);
            Assert.AreEqual("1 h ago", menu.Part("Number/0").Text);
            menu.Tap("Chances");
            menu.Pass(300);
            Assert.AreEqual("Your next summon, number 13", menu.Part("Line/0").Text);
        }

        [Test]
        public void Price()
        {
            var (menu, summon) = Open(_folder);
            using var _1 = menu;
            menu.Player.Wallet["crystals"] = 1050; // 1,000 free ones and 50 bought ones
            menu.Start();
            menu.Hold = true;
            ToBannerWhileHeld(menu);
            Assert.AreEqual(State.Loading, menu.Part("Single").State, "no pull before the page is there");
            menu.Hold = false;
            menu.Pass(300);
            Assert.AreEqual(("1 summon", "7", "crystal"), (menu.Part("Single").Text, menu.Part("Single").Text2, menu.Part("Single").Icon));
            Assert.AreEqual(("11 summons", "64"), (menu.Part("Multi").Text, menu.Part("Multi").Text2));
            Assert.AreEqual("Free 1,000", menu.Part("Free").Text);
            Assert.AreEqual("Bought 50", menu.Part("Paid").Text);

            Assert.IsTrue(menu.Tap("Multi"));
            menu.Pass(300);
            Assert.AreEqual(("1,000", "50", "64"), (menu.Part("FreeCount").Text, menu.Part("PaidCount").Text, menu.Part("Price").Text));
            Assert.AreEqual("Free crystals are used first.", menu.Part("How").Text);
            Assert.AreEqual(0, summon.Done.Count);
            menu.Tap("Close");
            menu.Pass(300);
            Assert.AreEqual(0, summon.Done.Count, "nothing went");
            menu.Tap("Multi");
            menu.Pass(300);
            menu.Tap("Yes");
            menu.Pass(300);
            var sent = summon.Done.Single();
            Assert.AreEqual(("ba_lim", "ba_lim-v3", true, 31), (sent.BannerId, sent.Version, sent.Multi, sent.SeenPulls));
            Assert.AreEqual(986, menu.Desk.Player.Crystals);
            menu.Tap("Close");
            menu.Tap("Close");
            menu.Tap("Close");
            menu.Pass(300);

            // More than the free ones: it says how many bought ones go.
            summon.Banners[0].Info.PriceSingle = 1003;
            menu.Player.Wallet["crystals"] = 1009;
            menu.Desk.Refresh();
            menu.Pass(300);
            menu.Tap("Single");
            menu.Pass(300);
            Assert.AreEqual("Free crystals are used first. 3 bought ones are used too.", menu.Part("How").Text);
            menu.Tap("Close");
            menu.Pass(300);

            // Not enough: the button is dull, and nothing is asked of the server.
            menu.Player.Wallet["crystals"] = 1002;
            menu.Desk.Refresh();
            menu.Pass(300);
            Assert.AreEqual("off", menu.Part("Single").Tint);
            menu.Tap("Single");
            menu.Pass(300);
            Assert.AreEqual("This costs 1,003. You have 1,002.", ((MessagePopUp)menu.Desk.PopUp!).Says);
            Assert.AreEqual(1, summon.Done.Count);
        }

        /// <summary>The server refuses: nothing is lost, the words are ours, and the page shows how it is now.</summary>
        [Test]
        public void WhatChangedMeanwhile()
        {
            var (menu, summon) = Open(_folder);
            using var _1 = menu;
            menu.Start();
            ToBanner(menu, "ba_lim");
            summon.Banners[0].Info.Counters = new PullCounters { SinceBest = 14, Pulls = 33 };
            menu.Tap("Single");
            menu.Pass(300);
            menu.Tap("Yes");
            menu.Pass(300);
            StringAssert.Contains("somewhere else", ((MessagePopUp)menu.Desk.PopUp!).Says);
            Assert.AreEqual("14/73", menu.Part("Counter").Text);
            Assert.IsEmpty(Directory.Exists(_folder) ? Directory.GetFiles(_folder) : Array.Empty<string>(), "it never happened, so nothing is remembered");
            menu.Tap("Close");
            menu.Pass(300);
            menu.Tap("Single");
            menu.Pass(300);
            menu.Tap("Yes");
            menu.Pass(300);
            Assert.AreEqual(1, summon.Done.Count);
        }

        /// <summary>Its end comes while the page stands: the buttons are dull at once, the server is asked once, and Back works.</summary>
        [Test]
        public void ItEndsWhileThePlayerLooks()
        {
            var (menu, summon) = Open(_folder);
            using var _1 = menu;
            menu.Start();
            summon.Banners[0].Info.EndsAtMs = menu.Desk.Now.ToUnixTimeMilliseconds() + 5000;
            ToBanner(menu, "ba_lim");
            var asked = menu.Server.Calls.Count(c => c == "GetBanner");
            menu.Pass(5500);
            Assert.AreEqual("This summon has ended", menu.Part("End/Words").Text);
            Assert.AreEqual("off", menu.Part("Single").Tint);
            menu.Tap("Close");
            menu.Pass(10_000);
            Assert.AreEqual(asked + 1, menu.Server.Calls.Count(c => c == "GetBanner"), "it is asked once and no more");
            Assert.IsNull(menu.Desk.PopUp);
            menu.Tap("Single");
            menu.Pass(300);
            StringAssert.Contains("not open any more", ((MessagePopUp)menu.Desk.PopUp!).Says);
            menu.Tap("Close");
            menu.Pass(300);
            Assert.IsTrue(menu.Tap("Back"));
            menu.Pass(700);
            Assert.IsFalse(menu.Has("Banner/ba_lim"));
            Assert.AreEqual(0, summon.Done.Count);
        }

        /// <summary>
        /// While the box asks, the page learns of another price, or of a pull on another phone. The player gets what the box says or
        /// nothing at all, and never pays what he did not see.
        /// </summary>
        [TestCase(true)]
        [TestCase(false)]
        public void OnlyWhatTheBoxSaidIsBought(bool price)
        {
            var (menu, summon) = Open(_folder);
            using var _1 = menu;
            var info = summon.Banners[0].Info;
            info.Counters = new PullCounters { SinceBest = 72, Pulls = 100 };
            menu.Start();
            ToBanner(menu, "ba_lim");
            menu.Tap("Single");
            menu.Pass(300);
            if (price) (info.PriceSingle, info.Version) = (700, "v4");
            else info.Counters = new PullCounters { SinceBest = 0, Pulls = 101 }; // the sure one is used up
            menu.Desk.Refresh();
            menu.Pass(300);
            Assert.AreEqual("7", menu.Part("Price").Text);
            menu.Tap("Yes");
            menu.Pass(300);
            Assert.AreEqual(0, summon.Done.Count);
            Assert.AreEqual(1460, menu.Player.Wallet["crystals"]);
            StringAssert.Contains("Nothing was taken.", ((MessagePopUp)menu.Desk.PopUp!).Says);
            menu.Tap("Close");
            menu.Pass(300);
            Assert.AreEqual(price ? "700" : "7", menu.Part("Single").Text2);
            menu.Tap("Single");
            menu.Pass(300);
            menu.Tap("Yes");
            menu.Pass(300);
            Assert.AreEqual(1, summon.Done.Count);
        }

        /// <summary>We switched it off: its buttons are dull before anybody taps, and the words are those of the server.</summary>
        [Test]
        public void ASwitchedOffBannerSaysSoBefore()
        {
            var (menu, summon) = Open(_folder);
            using var _1 = menu;
            menu.Player.Off.Add(new SwitchedOff { Kind = SwitchKinds.Banner, Name = "ba_lim", Text = "The portal is being mended." });
            menu.Start();
            ToBanner(menu, "ba_lim");
            Assert.AreEqual(("off", "off"), (menu.Part("Single").Tint, menu.Part("Multi").Tint));
            menu.Tap("Multi");
            menu.Pass(300);
            Assert.AreEqual("The portal is being mended.", ((MessagePopUp)menu.Desk.PopUp!).Says);
            menu.Tap("Close");
            menu.Pass(300);
            menu.Tap("Back");
            menu.Pass(700);
            menu.Tap("Banner/ba_std");
            menu.Pass(700);
            Assert.IsNull(menu.Part("Single").Tint, "only that one");
        }

        /// <summary>The table that stands open says what the page has learned meanwhile.</summary>
        [Test]
        public void TheDetailsAreNeverOld()
        {
            var (menu, summon) = Open(_folder);
            using var _1 = menu;
            menu.Start();
            ToBanner(menu, "ba_lim");
            menu.Tap("Details");
            menu.Pass(300);
            Assert.AreEqual("1.63 %", menu.Part("Number/1").Text);
            summon.Banners[0].Info.Next.Tiers[0].Percent = "0.11";
            menu.Desk.Refresh();
            menu.Pass(300);
            Assert.AreEqual("0.11 %", menu.Part("Number/1").Text);

            // An answer for a page of own pulls that the player has left already is not shown in place of the one he sees.
            summon.Pulled(120);
            menu.Tap("Pulls");
            menu.Pass(300);
            menu.Hold = true;
            menu.Tap("Older");
            menu.Pass(100);
            menu.Tap("Newer");
            menu.Pass(100);
            menu.LetOneCome();
            menu.Pass(100);
            Assert.IsTrue(menu.Has("Coming"), "that was the older page");
            menu.LetOneCome();
            menu.Pass(100);
            Assert.AreEqual("1 h ago", menu.Part("Number/0").Text);
            menu.Hold = false;
        }

        /// <summary>T-101: a table of chances says what its own banner has, also when an answer about the one before comes late.</summary>
        [Test]
        public void TheDetailsAreOfTheirOwnBanner()
        {
            var (menu, summon) = Open(_folder);
            using var _1 = menu;
            menu.Start();
            ToBanner(menu, "ba_lim");
            var other = summon.Banners.First(b => b.Info.Id != "ba_lim").Info.Id;
            var before = menu.Server.Slow;
            var late = new List<TaskCompletionSource<bool>>();
            menu.Server.Slow = () =>
            {
                late.Add(new TaskCompletionSource<bool>());
                return late[^1].Task;
            };
            menu.Desk.Load(menu.Desk.Page!);
            menu.Server.Slow = before;
            menu.Tap("Back");
            menu.Pass(700);
            menu.Tap("Banner/" + other);
            menu.Pass(700);
            menu.Tap("Details");
            menu.Pass(300);
            string All() => string.Join("|", menu.Ids.Select(i => menu.Part(i).Text));
            var said = All();
            Assert.IsNotEmpty(late);
            foreach (var answer in late) answer.SetResult(true);
            menu.Pass(300);
            Assert.AreEqual(said, All());
        }

        /// <summary>Nobody sees the stage under a pop-up, so it stands still there.</summary>
        [Test]
        public void TheStageWaitsUnderAPopUp()
        {
            var (menu, _) = Open(_folder);
            using var _1 = menu;
            menu.Start();
            ToBanner(menu, "ba_lim");
            menu.Tap("Details");
            menu.Pass(BannerView.PosterStays * 2);
            menu.Tap("Close");
            menu.Pass(300);
            Assert.IsNotNull(menu.Part("Stage/Title").Text, "still the poster");
        }

        /// <summary>The clock of the server is behind ours, so it still has the banner: it is asked once and not with every picture.</summary>
        [Test]
        public void AnEndThatTheServerDoesNotSeeYet()
        {
            var (menu, summon) = Open(_folder);
            using var _1 = menu;
            menu.Start();
            var then = menu.Desk.Now.ToUnixTimeMilliseconds();
            summon.Clock = () => then;
            summon.Banners[0].Info.EndsAtMs = then + 5000;
            menu.Tap("Tabs/Summon");
            menu.Pass(700);
            var lists = menu.Server.Calls.Count(c => c == "GetBanners");
            menu.Pass(8000);
            Assert.AreEqual(lists + 1, menu.Server.Calls.Count(c => c == "GetBanners"));
            Assert.IsFalse(menu.Tap("Banner/ba_lim"), "nobody enters it any more");
            summon.Banners[0].Info.EndsAtMs = menu.Desk.Now.ToUnixTimeMilliseconds() + 3000;
            menu.Desk.Load(menu.Desk.Page!);
            menu.Pass(100);
            Assert.IsTrue(menu.Tap("Banner/ba_lim"));
            menu.Pass(700);
            var asked = menu.Server.Calls.Count(c => c == "GetBanner");
            menu.Pass(8000);
            Assert.That(menu.Server.Calls.Count(c => c == "GetBanner"), Is.LessThanOrEqualTo(asked + 1));
            Assert.AreEqual("off", menu.Part("Single").Tint);
            Assert.IsNull(menu.Desk.PopUp);
        }

        /// <summary>Where the law or an age forbids it, bought crystals buy no pull, and free ones still do.</summary>
        [Test]
        public void Closed()
        {
            foreach (var why in new[] { DoorReason.Closed, DoorReason.Age, DoorReason.Country, DoorReason.AccountLeaves, (DoorReason)99 })
            {
                var (menu, summon) = Open(Path.Combine(_folder, why.ToString()), null, new MenuPlace("Shop", _ => { }));
                using var _1 = menu;
                summon.Door = new DoorInfo { Door = PrivacyDoor.PaidPull, Why = why };
                summon.Banners[0].Info.PriceMulti = 1001;
                menu.Start();
                ToBanner(menu, "ba_lim");
                Assert.AreEqual("off", menu.Part("Multi").Tint, why.ToString());
                Assert.IsNull(menu.Part("Single").Tint, why.ToString());
                menu.Tap("Multi");
                menu.Pass(300);
                var says = ((MessagePopUp)menu.Desk.PopUp!).Says;
                StringAssert.Contains("Free crystals work as always.", says);
                if (why == DoorReason.Age)
                    foreach (var word in new[] { "age", "old", "young", "yet", "birth", "adult", "change" }) Assert.IsFalse(says.ToLowerInvariant().Split(' ', '.', ',').Contains(word), word);
                menu.Tap("Close");
                menu.Pass(300);
                Assert.AreEqual(0, summon.Done.Count);
                menu.Tap("Single");
                menu.Pass(300);
                menu.Tap("Yes");
                menu.Pass(300);
                Assert.AreEqual(1, summon.Done.Count, "seven free crystals");
            }

            // The server says nothing about it: that is no yes.
            var (silent, three) = Open(Path.Combine(_folder, "silent"));
            using var _3 = silent;
            three.Door = null;
            three.Banners[0].Info.PriceMulti = 1001;
            silent.Start();
            ToBanner(silent, "ba_lim");
            Assert.AreEqual("off", silent.Part("Multi").Tint);

            // Too few crystals and no way to buy a pull with bought ones: nobody is sent to the shop for them.
            var (poor, two) = Open(_folder, null, new MenuPlace("Shop", _ => { }));
            using var _2 = poor;
            two.Door = new DoorInfo { Door = PrivacyDoor.PaidPull, Why = DoorReason.Country };
            poor.Player.Wallet["crystals"] = 3;
            poor.Start();
            ToBanner(poor, "ba_lim");
            poor.Tap("Single");
            poor.Pass(300);
            Assert.IsFalse(poor.Has("Yes"));
        }

        /// <summary>A page that only stands there builds nothing, and nothing of a pop-up lies under its buttons.</summary>
        [Test]
        public void NothingIsBuiltWhileItStands()
        {
            var (menu, summon) = Open(_folder);
            using var _1 = menu;
            menu.Start();
            ToBanner(menu, "ba_lim");
            menu.Pass(BannerView.PosterStays + 500);
            var screens = menu.Opened.Count;
            menu.Built();
            menu.Pass(12_000); // three moves, live
            Assert.AreEqual(screens, menu.Opened.Count);
            Assert.That(menu.Built(), Is.LessThan(30), "only its words are built, once for a move");
            menu.Tap("Next");
            menu.Pass(500);
            menu.Tap("Next");
            menu.Pass(1000);
            Assert.AreEqual(screens, menu.Opened.Count, "the stage slides without another screen");

            menu.Tap("Details");
            menu.Pass(300);
            var foot = menu.Place("Close").Y;
            menu.Built();
            for (var y = 0; y <= 4000; y += 40)
            {
                menu.Scroll(y);
                menu.Pass(17);
            }
            Assert.That(menu.Pieces.Where(p => p.Window != null).Max(p => p.Window!.Value.Bottom), Is.LessThanOrEqualTo(foot));
        }

        [Test]
        public void EveryTextIsThere()
        {
            var ids = typeof(TextIds).GetFields(BindingFlags.Public | BindingFlags.Static).Select(f => (string)f.GetValue(null)!).Where(id => !id.EndsWith(".", StringComparison.Ordinal)).ToArray();
            Assert.IsNotEmpty(ids);
            Assert.IsEmpty(ids.Where(id => !PaperMenu.Words.HasText(id)));
            var codes = typeof(SummonErrorCodes).GetFields(BindingFlags.Public | BindingFlags.Static).Select(f => (string)f.GetValue(null)!)
                .Concat(new[] { PrivacyErrorCodes.Closed, PrivacyErrorCodes.NotForThisAccount, PrivacyErrorCodes.CountryClosed, PrivacyErrorCodes.AccountLeaves, ErrorCodes.NotFound });
            Assert.IsEmpty(codes.Where(c => !PaperMenu.Words.HasText("refused." + c)));
        }

        /// <summary>Each line as the player reads it, over the whole table: the list has only so many rows as fit.</summary>
        internal static (string Words, string Number)[] Lines(PaperMenu menu)
        {
            var all = new Dictionary<int, (string, string)>();
            for (var y = 0f; ; y += 200)
            {
                menu.Scroll(y);
                menu.Pass(20);
                foreach (var id in menu.Ids.Where(i => i.StartsWith("Line/", StringComparison.Ordinal) && i != "Line/End").ToArray())
                    all[(int)menu.Part(id).Rect.Y] = (menu.Part(id).Text ?? "", menu.Part("Number/" + id.Substring(5)).Text ?? "");
                if (menu.ListAt < y - 1) return all.OrderBy(l => l.Key).Select(l => l.Value).ToArray();
            }
        }

        private static void ToBannerWhileHeld(PaperMenu menu)
        {
            menu.Hold = false;
            menu.Tap("Tabs/Summon");
            menu.Pass(700);
            menu.Hold = true;
            menu.Tap("Banner/ba_lim");
            menu.Pass(700);
        }
    }
}
