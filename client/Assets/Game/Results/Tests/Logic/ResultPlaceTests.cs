using System;
using System.IO;
using System.Linq;
using Game.BattleView;
using Game.Menu;
using Game.Menu.Tests;
using Game.Quests;
using Game.Quests.Tests;
using Game.UiKit;
using Game.UiKit.Tests;
using NUnit.Framework;

namespace Game.Results.Tests
{
    /// <summary>Where things stand on the glass, against the measures of the recording: README.md.</summary>
    public sealed class ResultPlaceTests
    {
        /// <summary>Page, part, then left, right, top and bottom on a glass 1871 high without a rim, as in docs/REFERENCE_TOUR.md.</summary>
        private static readonly (string Page, string Id, float Left, float Right, float Top, float Bottom, bool AtFoot)[] Table =
        {
            ("one", "Head", 284, 796, 260, 344, false),
            ("one", "Next", 700, 950, 1761, 1833, true),
            ("two", "Again", 44, 264, 1734, 1838, true),
            ("two", "Ok", 400, 686, 1734, 1838, true),
            ("two", "Details", 750, 1036, 1734, 1838, true),
            ("two", "Total/Band", 10, 1070, 1524, 1696, true),
            ("details", "Panel", 36, 1046, 250, 1566, false),
            ("details", "Tab/Dealt", 104, 304, 320, 428, false),
            ("details", "Tab/Break", 776, 976, 320, 428, false),
            ("details", "Unit 1/Face", 130, 298, 482, 650, false),
            ("details", "Unit 2/Face", 130, 298, 702, 870, false),
            ("details", "Unit 1/Bar", 322, 944, 606, 646, false),
            ("details", "Close", 376, 706, 1408, 1512, false),
        };

        /// <summary>Holds the places and writes the pieces for the preview, on a tall phone, a small one and a tablet.</summary>
        [Test]
        public void Places()
        {
            var open = QuestFight.Open;
            var (keeper, first, runs) = (AfterTheFight.Keeper, MenuPlaces.First, ByItself.Keeper);
            try
            {
                foreach (var (name, glass) in PaperMenu.Glasses)
                {
                    Draw(name, glass, true);
                    Draw(name, glass, false);
                    DrawMany(name, glass);
                }
            }
            finally
            {
                MenuPlaces.First = first;
                QuestFight.Open = open;
                (AfterTheFight.Keeper, ByItself.Keeper) = (keeper, runs);
            }
            Assert.IsNotEmpty(Directory.GetFiles(Path.Combine(PaperMenu.Repo, "client/Build/pieces/Plain/Results-one")));
        }

        /// <summary>T-235: a defeat with books, one that leads to the yard, and one by the clock. EveryPage measures them with the largest words too.</summary>
        [Test]
        public void WaysOnAfterADefeat()
        {
            var first = MenuPlaces.First;
            var keeper = AfterTheFight.Keeper;
            try
            {
                foreach (var (name, glass) in PaperMenu.Glasses)
                    foreach (var page in new[] { "books", "yard", "time" })
                    {
                        const string Stage = "s2_4";
                        using var menu = new PaperMenu(glass, Game.Quests.Tests.ScreenshotTests.Everything());
                        var quests = new QuestCalls(menu.Player, PaperMenu.Config);
                        _ = new ResultCalls(menu.Player, quests, PaperMenu.Config) { Says = Contracts.BattleResult.Lost };
                        menu.Player.Energy.Points = 100;
                        foreach (var unit in menu.Player.Units) unit.Level = 12;
                        foreach (var book in PaperMenu.Config.Growth!.Xp.Items) menu.Player.Wallet[book.Id] = page == "books" ? 40 : 0;
                        LostFights.Use(null, _ => { });
                        AfterTheFight.Keeper = new ResultKeeper(null, _ => { });
                        MenuPlaces.First = AfterTheFight.First;
                        menu.Start();
                        menu.Desk.End();
                        quests.Battle = new Contracts.BattleInfo { Token = Guid.NewGuid(), Stage = Stage };
                        var ticks = page == "time" ? PaperMenu.Config.Combat.Battle.TimeLimitMs / 1000 * Sim.SimInfo.TicksPerSecond : 900;
                        AfterTheFight.Keeper.Keep(new FightResult(App.SignIn.Player, Stage, new long[] { 101, 102, 104 },
                            new Contracts.FinishBattleRequest { RequestId = Guid.NewGuid(), Token = quests.Battle.Token, Ticks = ticks, AppVersion = "1" }, Array.Empty<UnitSums>()));
                        menu.ComeBack();
                        menu.Pass(3000);
                        menu.WritePieces("Results-lost-" + page, name);
                        Assert.IsTrue(menu.Has("Grow"), page + " on " + name);
                        Assert.AreEqual(page == "time" ? "Time is up" : "Defeat", menu.Part("Head").Text);
                    }
            }
            finally
            {
                LostFights.Use(null, _ => { });
                (AfterTheFight.Keeper, MenuPlaces.First) = (keeper, first);
            }
        }

        /// <summary>
        /// The fight that ResultSceneTests plays in the real scenes: with these numbers it is over soon, won with much health and lost with little. A change of the kits that makes it long is seen here
        /// and not first in Unity.
        /// </summary>
        [Test]
        public void TheFightOfTheScenesIsShort([Values(true, false)] bool wins)
        {
            var open = QuestFight.Open;
            try
            {
                using var menu = new PaperMenu(PaperMenu.Glasses[0].Glass, Game.Quests.Tests.ScreenshotTests.Everything());
                _ = new QuestCalls(menu.Player, PaperMenu.Config) { Health = wins ? 20_000 : 10 };
                menu.Player.Energy.Points = 100;
                FightOrder? order = null;
                QuestFight.Open = o =>
                {
                    order = o;
                    return true;
                };
                menu.Start();
                Assert.IsTrue(menu.Desk.Go("Quests"));
                menu.Pass(1000);
                foreach (var tap in new[] { "Stage/" + QuestCalls.Next, MenuFrame.Main })
                {
                    Assert.IsTrue(menu.Tap(tap), tap);
                    menu.Pass(1000);
                }
                var fight = order!.Start(PaperMenu.Config);
                fight.SkipMoment();
                var steps = 0;
                for (; steps < 5000 && !fight.IsOver; steps++) fight.Pass(.1f);
                Assert.Less(steps, 1000, "100 s, and the scene has 500");
                Assert.AreEqual(wins ? Sim.BattleOutcome.Victory : Sim.BattleOutcome.Defeat, fight.State.Outcome);
            }
            finally
            {
                QuestFight.Open = open;
            }
        }

        /// <summary>Everything that can be said below the rank at once: it ends above Next, with a free stage and with the goods of an event, which are never there together.</summary>
        [Test]
        public void ManyNotesEndAboveNext()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
                foreach (var isFree in new[] { true, false }) ManyNotes(name, glass, isFree);
        }

        private static void ManyNotes(string name, Glass size, bool isFree)
        {
            using var menu = new PaperMenu(size, Game.Quests.Tests.ScreenshotTests.Everything());
            menu.Start();
            var reply = new Contracts.FinishBattleReply
            {
                Result = Contracts.BattleResult.Won,
                FreeAgain = isFree,
                Loot = new Contracts.StageLoot { Halved = true },
                Sold = new Contracts.AutoSold { Items = new[] { new Contracts.AutoSoldLine { Count = 12 } }, Gold = 123_456 },
                Rank = new Contracts.RankEarned { Gained = 1000, Before = new Contracts.RankProgress { Rank = 41, Xp = 5, Need = 10 }, After = new Contracts.RankProgress { Rank = 42, Xp = 5, Need = 10 }, Energy = new Contracts.EnergyInfo() },
            };
            reply.Received.Lines = new[] { new Contracts.ReceivedLine { As = Contracts.ReceivedAs.GoodsInMail, Id = "gold", Count = 5, MailId = 7 } }
                .Concat(isFree ? Array.Empty<Contracts.ReceivedLine>() : new[] { new Contracts.ReceivedLine { As = Contracts.ReceivedAs.Goods, Id = "rope_strand", Count = 12 } }).ToArray();
            var fight = new FightResult(Guid.NewGuid(), QuestCalls.Next, Array.Empty<long>(), new Contracts.FinishBattleRequest { RequestId = Guid.NewGuid(), Token = Guid.NewGuid() }, new[] { new UnitSums("u01", new long[] { 1, 0, 0, 0 }) });
            menu.Player.Server.Change<Contracts.FinishBattleRequest, Contracts.FinishBattleReply>("IBattleService/FinishBattle", _ => reply);
            menu.Desk.Go(new ResultPage(fight));
            menu.Pass(4000);
            menu.WritePieces("Results-notes" + (isFree ? "-free" : ""), name);
            var notes = menu.Part("Notes");
            Assert.AreEqual(isFree ? 5 : 4, notes.Text!.Split('\n').Length);
            var role = menu.Look.Role(notes.Role!);
            var lines = Wrap.Lines(notes.Text, 900, line => Letters.Width(line, role)).Count();
            Assert.LessOrEqual(menu.Place("Notes").Y + lines * role.Size * Wrap.Lead, menu.Place("Next").Y, lines + " lines on " + name);
            Assert.LessOrEqual(menu.Place("Rank").Bottom, menu.Place("Notes").Y + 8);
            // He is seen to his hips also then: the goals were as high as with nothing to say, and covered him from his chest down on a low glass.
            var hero = menu.Place("Hero");
            Assert.GreaterOrEqual((menu.Place("Floor").Y - hero.Y) / hero.Height, .5f, name + ": so much of him is seen");
            if (!isFree) Assert.Less(menu.Place("Event/rope_strand").Bottom, menu.Place("Rank").Y + 20);
        }

        /// <summary>
        /// Find 18 of the second round, and T-274: gold, XP and rank stood where the recording has them on its low glass, a tall phone was empty below, and the one who won it was as small as a stamp. Now all of it
        /// stands on the foot of the glass, and the hero has nearly half of it. Nothing lies over his face.
        /// </summary>
        private static void FillsTheGlass(PaperMenu menu, string name, Glass glass)
        {
            Box gold = menu.Place("Gold"), xp = menu.Place("Xp"), rank = menu.Place("Rank"), hero = menu.Place("Hero"), notes = menu.Place("Notes"), next = menu.Place("Next");
            Assert.AreEqual("numberBig", menu.Part("Gold").Role);
            Assert.Less(menu.Place("All").Bottom, gold.Y, name);
            Assert.Greater(xp.X, gold.Right, name);
            Assert.GreaterOrEqual(hero.Height / glass.Height, .45f, name);
            Assert.Less(gold.Bottom, rank.Y + 12, name);
            Assert.Less(rank.Bottom, notes.Y, name);
            Assert.Less(notes.Bottom, next.Y + 8, name);
            Assert.Less(next.Y - rank.Bottom, 240, name + ": no empty end");
            // The upper half of him is free: what is written there stands beside him, or over his head.
            var upper = new Box(hero.X + hero.Width * .25f, hero.Y + hero.Height * .04f, hero.Width * .5f, hero.Height * .46f);
            foreach (var id in menu.Ids.Where(i => i != "Hero" && i != "Hero/Light" && i != EndPage.Anywhere && !i.StartsWith("Air/", StringComparison.Ordinal) && !i.StartsWith("Top", StringComparison.Ordinal)))
                Assert.IsNull(menu.Place(id).Within(upper), id + " lies over him on " + name);
        }

        /// <summary>
        /// The rows lie over his legs. Between them slivers of a coat and of fire showed, so he and his light end behind one plate that lets nothing through: for every hero that is painted, with all goals
        /// reached, with one open, and on a stage that has none.
        /// </summary>
        [Test]
        public void HeEndsBehindOnePlate([Values(0, 1, 2, 3)] int size)
        {
            var (name, glass) = PaperMenu.Glasses[size];
            var left = (glass.Width - 1080) / 2;
            var seen = 0;
            foreach (var hero in HeroArt.Painted)
                foreach (var stage in new[] { "s1_5", "fire_giant_first" })
                {
                    using var at = new ChestTests.Stand(glass) { As = stage, Sums = _ => new[] { new UnitSums(hero, new long[] { 1, 0, 0, 0 }) } };
                    at.Fight();
                    at.Menu.Tap(EndPage.Anywhere);
                    at.Menu.Pass(1900); // breathed in: as tall as he gets
                    var what = hero + " after " + stage + " on " + name;
                    var plate = at.Menu.Place("Floor");
                    foreach (var id in new[] { "Hero", "Hero/Light" })
                    {
                        var box = at.Menu.Place(id);
                        Assert.Less(box.Y, plate.Y, what);
                        Assert.LessOrEqual(box.Bottom, plate.Bottom, id + " of " + what);
                        Assert.GreaterOrEqual(box.X, plate.X, id + " of " + what);
                        Assert.LessOrEqual(box.Right, plate.Right, id + " of " + what);
                    }
                    var rows = at.Menu.Ids.Where(i => i.StartsWith("Goal/", StringComparison.Ordinal) && i.Count(c => c == '/') == 1 || i is "All" or "Gold/Strip" or "Xp/Strip").ToArray();
                    Assert.AreEqual(stage == "s1_5", rows.Any(i => i.StartsWith("Goal/", StringComparison.Ordinal)), what);
                    foreach (var id in rows) Assert.AreEqual(at.Menu.Place(id), at.Menu.Place(id).Within(plate), id + " stands on the plate, " + what);
                    var order = at.Menu.Pieces.Select(p => p.Id).ToList();
                    Assert.Less(order.IndexOf("Hero"), order.IndexOf("Floor"), what);
                    Assert.Less(order.IndexOf("Floor"), rows.Min(r => order.IndexOf(r)), what);
                    Assert.That(plate.Y, Is.InRange(rows.Min(r => at.Menu.Place(r).Y) - 24, rows.Min(r => at.Menu.Place(r).Y)), "it ends just over the first row: " + what);
                    seen++;
                }
            Assert.Greater(seen, 10);
        }

        /// <summary>
        /// Unity measured "Next" over the rank bar on a small phone and on a tablet. It and its sign lie on nothing but the ground and him who stands there: with nothing to say below the bar and with all that
        /// can be said, on a stage with goals and on one without, with a new rank, and with the largest words.
        /// </summary>
        [Test]
        public void NextLiesOnNothing([Values(0, 1, 2, 3)] int size, [Values(1, 1.3f)] float letters, [Values] bool saysAll, [Values("s1_5", "fire_giant_first")] string stage)
        {
            var before = KitFiles.LetterScale;
            try
            {
                KitFiles.LetterScale = letters;
                var (name, glass) = PaperMenu.Glasses[size];
                using var at = new ChestTests.Stand(glass) { As = stage };
                at.Calls.Also = reply =>
                {
                    reply.Rank = new Contracts.RankEarned { Gained = 123_456, Before = new Contracts.RankProgress { Rank = 199, Xp = 5, Need = 1_234_567 }, After = new Contracts.RankProgress { Rank = saysAll ? 200 : 199, Xp = 9, Need = 1_234_567 }, Energy = saysAll ? new Contracts.EnergyInfo() : null };
                    if (!saysAll) return;
                    reply.FreeAgain = true;
                    (reply.Loot ??= new Contracts.StageLoot()).Halved = true;
                    reply.Sold = new Contracts.AutoSold { Items = new[] { new Contracts.AutoSoldLine { Count = 1234 } }, Gold = 123_456_789 };
                    reply.Received.Lines = reply.Received.Lines.Append(new Contracts.ReceivedLine { As = Contracts.ReceivedAs.GoodsInMail, Id = "gold", Count = 5, MailId = 7 }).ToArray();
                };
                at.Fight();
                at.Menu.Tap(EndPage.Anywhere);
                at.Menu.Pass(1000);
                if (saysAll) // the window of the new rank lies over all of it, and goes
                {
                    Assert.IsTrue(at.Menu.Tap("Ok"));
                    at.Menu.Pass(1000);
                }
                Assert.IsNull(at.Menu.Desk.PopUp);
                Assert.AreEqual(saysAll, at.Menu.Has("Notes"));
                Assert.IsTrue(at.Menu.Has("Rank"));
                foreach (var next in new[] { "Next", "Next/Sign" })
                    foreach (var id in at.Menu.Ids.Where(i => i != EndPage.Anywhere && i != "Place" && !i.StartsWith("Next", StringComparison.Ordinal) && !i.StartsWith("Hero", StringComparison.Ordinal) && !i.StartsWith("Air/", StringComparison.Ordinal)))
                        Assert.IsNull(at.Menu.Place(next).Within(at.Menu.Place(id)), $"{next} lies on {id}, {name}, letters {letters}");
            }
            finally { KitFiles.LetterScale = before; }
        }

        /// <summary>
        /// Unity's picture of the small phone showed the rank bar under the edge of the glass: it opens a page on the tall one, gives it a smaller glass and lets nobody tell the page. A phone that is unfolded and
        /// a tablet that is turned do tell it (MenuDesk.OtherGlass): then each part stands where it stands when the page is opened there.
        /// </summary>
        [Test]
        public void OnAnotherGlassItStandsAsIfOpenedThere([Values(1, 2, 3)] int other, [Values] bool isDrops, [Values] bool isAsleep)
        {
            Glass tall = PaperMenu.Glasses[0].Glass, low = PaperMenu.Glasses[other].Glass;
            var high = low.Height - low.Above - low.Below;
            ChestTests.Stand Open(Glass glass)
            {
                var at = new ChestTests.Stand(glass) { As = "s1_5" };
                if (isDrops) at.ToTheDrops();
                else at.Fight();
                at.Menu.Tap(EndPage.Anywhere + (isDrops ? "/Up" : ""));
                at.Menu.Pass(3000);
                return at;
            }
            using var turned = Open(tall);
            using var there = Open(low);
            (string, float, float, float, float)[] Parts(ChestTests.Stand at) => at.Menu.Ids.Where(i => !i.StartsWith("Top", StringComparison.Ordinal) && !i.StartsWith("Air/", StringComparison.Ordinal) && !i.StartsWith("Hero", StringComparison.Ordinal) && !i.EndsWith("/Edge", StringComparison.Ordinal)) // these breathe
                .Select(i => at.Menu.Part(i)).Where(e => e.At != "middle").Select(e => (e.Id, e.Rect.X, e.Rect.Y, e.Rect.Width, e.Rect.Height)).ToArray();
            CollectionAssert.AreNotEqual(Parts(there), Parts(turned), "it stands elsewhere on a low glass");
            turned.Menu.High = high;
            // For Unity's pictures no time passes meanwhile (ILooksAgain).
            if (isAsleep) for (var i = 0; i < 5; i++) turned.Menu.Pass(.02f);
            else turned.Menu.Pass(2000);
            CollectionAssert.AreEqual(Parts(there), Parts(turned));
        }

        /// <summary>He comes in from the side. Who wants less shaking finds him in his place from the first picture on, and it is the same place.</summary>
        [Test]
        public void HeStandsInHisPlaceAlsoWithoutMotion([Values(0, 1, 2, 3)] int size)
        {
            var still = DropsPage.Still;
            try
            {
                Box Stands(bool isStill, float after)
                {
                    DropsPage.Still = () => isStill;
                    using var menu = new PaperMenu(PaperMenu.Glasses[size].Glass, Game.Quests.Tests.ScreenshotTests.Everything());
                    menu.Start();
                    var fight = new FightResult(Guid.NewGuid(), QuestCalls.Next, Array.Empty<long>(), new Contracts.FinishBattleRequest { RequestId = Guid.NewGuid(), Token = Guid.NewGuid() }, new[] { new UnitSums("u01", new long[] { 1, 0, 0, 0 }) });
                    menu.Player.Server.Change<Contracts.FinishBattleRequest, Contracts.FinishBattleReply>("IBattleService/FinishBattle", _ => new Contracts.FinishBattleReply { Result = Contracts.BattleResult.Won, Loot = new Contracts.StageLoot() });
                    menu.Desk.Go(new ResultPage(fight));
                    for (var i = 0; i < 120 && !menu.Has("Hero"); i++) menu.Pass(PaperMenu.Picture);
                    menu.Pass(after);
                    return menu.Place("Hero");
                }
                var comes = Stands(false, 0);
                var stands = Stands(false, 3000);
                Assert.Greater(comes.MiddleX - stands.MiddleX, 100, "he comes from the side");
                foreach (var after in new[] { 0f, 100, 3000 }) Assert.AreEqual(stands.MiddleX, Stands(true, after).MiddleX, .5f, "after " + after);
            }
            finally { DropsPage.Still = still; }
        }

        /// <summary>When everything stands he breathes, with his feet where they are, and sparks rise. Who wants less movement has a still page.</summary>
        [Test]
        public void SomethingLivesAtRest([Values(true, false)] bool isStill)
        {
            var still = DropsPage.Still;
            try
            {
                DropsPage.Still = () => isStill;
                using var at = new ChestTests.Stand();
                at.Fight();
                foreach (var what in new[] { "Hero", "Drop/2/Edge" })
                {
                    at.Menu.Pass(6000);
                    if (what != "Hero") Assert.IsNull(((DropsPage)at.Menu.Desk.Page!).Now);
                    var built = at.Menu.Opened.Count;
                    Box from = at.Menu.Place(what), spark = at.Menu.Place("Air/0");
                    at.Menu.Pass(1900);
                    Box to = at.Menu.Place(what), later = at.Menu.Place("Air/0");
                    Assert.AreEqual(isStill, from.Equals(to), what);
                    Assert.AreEqual(isStill, spark.Equals(later), what);
                    if (what == "Hero") Assert.AreEqual(from.Bottom, to.Bottom, .1f, "his feet");
                    Assert.AreEqual(built, at.Menu.Opened.Count, "nothing is built anew for it");
                    if (what == "Hero") at.Menu.Tap(EndPage.Anywhere);
                }
            }
            finally { DropsPage.Still = still; }
        }

        private static void Draw(string name, Glass glass, bool wins)
        {
            using var menu = new PaperMenu(glass, Game.Quests.Tests.ScreenshotTests.Everything());
            var quests = new QuestCalls(menu.Player, PaperMenu.Config) { Health = wins ? 20_000 : 10 };
            var calls = new ResultCalls(menu.Player, quests, PaperMenu.Config);
            menu.Player.Energy.Points = 100;
            AfterTheFight.Keeper = new ResultKeeper(null, _ => { });
            MenuPlaces.First = AfterTheFight.First;
            FightOrder? order = null;
            QuestFight.Open = o =>
            {
                order = o;
                return true;
            };
            void Look(string page)
            {
                menu.WritePieces("Results-" + page, name);
                var side = (glass.Width - 1080) / 2;
                foreach (var (_, id, left, right, top, bottom, foot) in Table.Where(t => t.Page == page))
                {
                    var box = menu.Place(id);
                    var down = foot ? glass.Height - glass.Below - 1871 : glass.Above;
                    Assert.IsTrue(Math.Abs(left + side - box.X) < 8 && Math.Abs(right + side - box.Right) < 8 && Math.Abs(top + down - box.Y) < 8 && Math.Abs(bottom + down - box.Bottom) < 8,
                        page + " " + id + " on " + name + ": " + (box.X - side) + " " + (box.Right - side) + " " + (box.Y - down) + " " + (box.Bottom - down));
                }
            }
            void Tap(string id, float wait = 1000)
            {
                Assert.IsTrue(menu.Tap(id), id + " on " + name);
                menu.Pass(wait);
            }
            menu.Start();
            Assert.IsTrue(menu.Desk.Go("Quests"));
            menu.Pass(1000);
            Tap("Stage/" + QuestCalls.Next);
            Tap(MenuFrame.Main);
            menu.Desk.End();
            if (wins)
            {
                calls.Own = Enumerable.Range(0, 7).Select(i => calls.Own[i % calls.Own.Length]).ToArray();
                calls.Also = reply =>
                {
                    reply.Sold = new Contracts.AutoSold { Items = new[] { new Contracts.AutoSoldLine { Count = 2 } }, Gold = 1500 };
                    reply.FreeAgain = true;
                };
            }
            if (!wins) calls.No = Contracts.ErrorCodes.Internal;
            ResultCalls.Play(PaperMenu.Config, order!, AfterTheFight.Ended);
            menu.ComeBack();
            menu.Pass(3000);
            if (!wins)
            {
                menu.Faults.Clear();
                Tap("Close");
                Look("waiting");
                calls.No = null;
                Tap("Send", 3000);
                Look("lost");
                return;
            }
            Look("one");
            FillsTheGlass(menu, name, glass);
            Tap(EndPage.Anywhere, 350 + ChestShow.FirstMs + 240);
            Look("chests");
            menu.Pass(4000);
            Look("two");
            Tap("Details", 2000);
            Look("details");
        }

        /// <summary>Many fights by themselves: the page between two, the button over the fight, and the sum. These pages are ours, so only their order is held.</summary>
        private static void DrawMany(string name, Glass glass)
        {
            using var menu = new PaperMenu(glass, Game.Quests.Tests.ScreenshotTests.Everything());
            var quests = new QuestCalls(menu.Player, PaperMenu.Config);
            var calls = new ResultCalls(menu.Player, quests, PaperMenu.Config);
            menu.Player.Rank = new Contracts.RankProgress { Rank = 42, Xp = 5030, Need = 24_000 };
            menu.Player.Energy.Points = 100;
            (AfterTheFight.Keeper, ByItself.Keeper) = (new ResultKeeper(null, _ => { }), new ByItselfKeeper(null, _ => { }));
            MenuPlaces.First = AfterTheFight.First;
            FightOrder? order = null;
            QuestFight.Open = o =>
            {
                order = o;
                return true;
            };
            var ids = new[] { "enhance_small", "xp_fire", "eq_worn_storm_glass", "stone_magic", "boost_hp", "giant_fire_fragment", "eq_polished_warding_bell", "xp_big" };
            void Play(int number)
            {
                calls.Also = reply => reply.Sold = new Contracts.AutoSold { Items = new[] { new Contracts.AutoSoldLine { Count = 1 } }, Gold = 300 };
                calls.Own = ids.Take(3 + number).Select((id, i) => ResultCalls.Thing(Contracts.DropKind.Material, id, 1 + (i * number) % 4)).Append(ResultCalls.Thing(Contracts.DropKind.Currency, "gold", 800 + 120 * number)).ToArray();
                menu.Desk.End();
                ResultCalls.Play(PaperMenu.Config, order!, AfterTheFight.Ended);
                menu.ComeBack();
            }
            void Tap(string id)
            {
                Assert.IsTrue(menu.Tap(id), id + " on " + name);
                menu.Pass(1000);
            }
            menu.Start();
            menu.Desk.Go(new StoryListPage(new Spot(1)));
            menu.Pass(1000);
            Tap("Stage/s1_3");
            Tap("Keep");
            Tap("Go/next");
            Tap("Many/5");
            Tap("Start");
            PreviewFile.Write(Path.Combine(PaperMenu.Repo, "client/Build"), "Results-stop", name, Pieces(StopSign.Of(QuestFight.Now!.Token, PaperMenu.Words)!.Layout, menu.Look, glass), menu.Look, glass);
            for (var i = 1; i <= 5; i++)
            {
                Play(i);
                if (i == 2)
                {
                    menu.Pass(900);
                    menu.WritePieces("Results-between", name);
                    Assert.Less(menu.Place("Page").Bottom + 2 * 112, menu.Place("Band").Y, "ten kinds find room on " + name);
                    Assert.Less(menu.Place("Band").Bottom, menu.Place("Stop").Y);
                }
                if (i < 5) menu.Pass(ResultPage.StandMs + 1000);
            }
            for (var i = 0; i < 1000 && !menu.Has("Thing/3"); i++) menu.Pass(PaperMenu.Picture);
            menu.WritePieces("Results-sum-early", name); // the numbers run up and the things land
            menu.Pass(2000);
            menu.WritePieces("Results-sum", name);
            CollectionAssert.IsSubsetOf(new[] { "item_worn_storm_glass", "item_polished_warding_bell" }, menu.Pieces.Where(p => p.Id.StartsWith("Thing/", StringComparison.Ordinal)).Select(p => p.Picture), "each as itself (T-283)");
            Assert.IsTrue(menu.Desk.Page is SumPage);
            Assert.IsTrue(menu.Has("Thing/8") && menu.Has("Sold"));
            Assert.Less(menu.Place("Page").Bottom + 24, menu.Place("Ok").Y, "ten kinds find room on " + name);
        }

        private static Piece[] Pieces(ScreenLayout layout, Look look, Glass glass)
        {
            var placing = new Placing(glass, layout);
            return layout.Elements.SelectMany(e => Parts.Build(e, placing.Rect(e), look)).ToArray();
        }
    }
}
