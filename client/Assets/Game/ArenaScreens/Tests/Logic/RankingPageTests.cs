using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.Menu.Tests;
using Game.MenuPages;
using Game.Net.Tests;
using Game.UiKit;
using Game.UiKit.Tests;
using NUnit.Framework;

namespace Game.ArenaScreens.Tests
{
    /// <summary>Ticket T-187: the best of the season, the own place and what is missing to the next one.</summary>
    public sealed class RankingPageTests
    {
        private ArenaApp _app = null!;

        [SetUp]
        public void Open() => _app = new ArenaApp();

        [TearDown]
        public void Close() => _app.Dispose();

        private RankingCalls Ranking => _app.Ranking;
        private PaperMenu Menu => _app.Menu;
        private static string Words(string id, params (string, object?)[] with) => PaperMenu.Words.Text(id, with);

        private void Go()
        {
            _app.Go();
            _app.Tap("Ranking");
            Assert.IsInstanceOf<ArenaRankingPage>(_app.Page);
        }

        private string Mine() => Number("Me/Place");

        /// <summary>A number of a column, whose digits are parts of their own: Rating.0/3 is the last digit of the rating in the fourth row, Me/Rating.0 that of the player.</summary>
        private string Number(string id)
        {
            var cut = id.LastIndexOf('/');
            var row = char.IsDigit(id[id.Length - 1]);
            string Digit(int i) => row ? id.Substring(0, cut) + "." + i + id.Substring(cut) : id + "." + i;
            return string.Concat(Enumerable.Range(0, 12).Select(Digit).Where(Menu.Has).Reverse().Select(d => Menu.Part(d).Text));
        }

        private void Again()
        {
            Menu.Desk.Load(_app.Page!);
            Menu.Pass(1000);
        }

        /// <summary>The index of the player in the list, from the parts that show it now. The podium has 0 to 2.</summary>
        private Dictionary<int, (string Name, string Place)> Rows() => Menu.Ids.Where(id => id.StartsWith("Name/", StringComparison.Ordinal) && char.IsDigit(id[id.Length - 1]))
            .Select(id => (Index: (int)Math.Round((Menu.Part(id).Numbers[1] - ArenaRankingPage.FirstName) / ArenaRankingPage.Down) + 3, Name: Menu.Part(id).Text + Menu.Part("Alone/" + id.Substring(5)).Text + Menu.Part("Tag/" + id.Substring(5)).Text, Place: Number("Place/" + id.Substring(5))))
            .GroupBy(r => r.Index).ToDictionary(g => g.Key, g => (g.First().Name, g.First().Place));

        /// <summary>Scrolls down in steps of a finger until nothing more comes, and says who stood in each row last.</summary>
        private Dictionary<int, (string Name, string Place)> ToTheEnd(Action<int>? each = null)
        {
            var seen = Rows();
            var at = 0f;
            for (var step = 0; step < 400; step++)
            {
                each?.Invoke(step);
                Menu.Scroll(at += 500);
                Menu.Pass(100);
                foreach (var row in Rows()) seen[row.Key] = row.Value;
                if (Menu.ListAt < at - 1) return seen;
            }
            Assert.Fail("no end");
            return seen;
        }

        private static string Called(RankingCalls.Person p) => p.IsHidden ? Words("arena.ranking.hidden") : p.IsMe ? Words("arena.you") + "#" + p.Tag : p.Name == "" ? "Player " + p.Tag : p.Name + "#" + PlayerNames.Digits(p.Tag);

        // ---- 1

        /// <summary>One tap from the Arena. The first three on their metal, everybody in the right row, and the own place at the foot between its neighbours.</summary>
        [Test]
        public void ShowsThePlaces()
        {
            Go();
            Assert.AreEqual(Words("arena.ranking"), Menu.Part(MenuFrame.Title).Text);
            CollectionAssert.AreEqual(new[] { "chosen", "silver", "bronze" }, Enumerable.Range(0, 3).Select(i => Menu.Part("First/" + i).Tint));
            CollectionAssert.AreEqual(new[] { "Luna", "Kestrel", "Ondine" }, Enumerable.Range(0, 3).Select(i => Menu.Part("First/" + i + "/Name").Text));
            CollectionAssert.AreEqual(new[] { "2,603", "2,596", "2,589" }.Select(n => Words("arena.rating", ("rating", n))), Enumerable.Range(0, 3).Select(i => Menu.Part("First/" + i + "/Rating").Text));
            Assert.Less(Menu.Place("First/0").Y, Menu.Place("First/1").Y, "the first one stands higher");
            Assert.AreEqual(("Bramble#100148", "4"), Rows()[3]);
            StringAssert.Contains("December", Menu.Part("When").Text);
            StringAssert.Contains("120", Menu.Part("When").Text);

            void Between(string gap)
            {
                Assert.AreEqual(Words("arena.you"), Menu.Part("Me/Name").Text);
                Assert.AreEqual(gap, Menu.Part("Gap").Text);
                Assert.Greater(Menu.Place("Me/Row").Y, Menu.Place("Near/0/Row").Y);
                Assert.Less(Menu.Place("Me/Row").Y, Menu.Place("Near/2/Row").Y);
            }
            Between(Words("arena.ranking.gap", ("rating", "7"), ("place", "41")));
            Assert.AreEqual(("41", "42", "43"), (Number("Near/0/Place"), Mine(), Number("Near/2/Place")));
            Menu.Scroll(2000);
            Menu.Pass(100);
            Assert.AreEqual("42", Mine(), "always in sight");

            _app.Tap("Season/last");
            Assert.IsTrue(Ranking.Asked.Last().LastSeason);
            Assert.AreEqual(0, Menu.ListAt);
            StringAssert.Contains("November 2026", Menu.Part("When").Text);
            Assert.AreEqual(Words("arena.rating", ("rating", "2,393")), Menu.Part("First/0/Rating").Text);
            Assert.AreEqual("17", Mine());
            _app.Tap("Season/now");
            Assert.AreEqual(Words("arena.rating", ("rating", "2,603")), Menu.Part("First/0/Rating").Text);
            Menu.Scroll(2000);
            Menu.Pass(100);
            _app.Tap("Season/now");
            Assert.AreEqual(0, Menu.ListAt, "the chosen tab leads to the top again");

            // What the season brought, when the server has said it about this very month.
            _app.Arena.Info.LastSeason = new ArenaSeasonResult { Year = 2026, Month = 11, League = ArenaLeague.Master, Gives = FakePlayer.Goods(("arena_medal", 900)) };
            _app.Tap("Fight");
            Assert.IsInstanceOf<ArenaPage>(_app.Page);
            Go();
            _app.Tap("Near/Open");
            _app.Tap("Opponents");
            Assert.IsInstanceOf<ArenaPage>(_app.Page);
            Assert.IsNull(Menu.Desk.PopUp);
            Go();
            _app.Tap("Season/last");
            StringAssert.Contains("900", Menu.Part("Gap").Text);
            ArenaPlaces.Info!.LastSeason!.Month = 10;
            Again();
            Assert.AreEqual(Words("arena.ranking.yours"), Menu.Part("Gap").Text);
        }

        /// <summary>Two with the same rating share the better place and its metal, also when that is not on the podium. What is missing leads to the next better place.</summary>
        [Test]
        public void EqualRatings()
        {
            foreach (var i in new[] { 1, 2, 3 }) Ranking.Now[i].Rating = Ranking.Now[0].Rating;
            Ranking.Now[40].Rating = Ranking.Now[41].Rating;
            Go();
            Assert.IsTrue(Enumerable.Range(0, 3).All(i => Menu.Part("First/" + i + "/Place").Text == "1" && Menu.Part("First/" + i).Tint == "chosen"));
            Assert.AreEqual(("1", "disc", "ready"), (Rows()[3].Place, Menu.Part("Medal/0").Art, Menu.Part("Medal/0").Tint));
            Assert.AreEqual("41", Mine());
            Assert.AreEqual(Words("arena.ranking.gap", ("rating", "14"), ("place", "40")), Menu.Part("Gap").Text);
        }

        /// <summary>The own row has two neighbours also at the ends, and says so when there is nothing above.</summary>
        [TestCase(1, "Me")]
        [TestCase(2, "Near/0")]
        [TestCase(120, "Near/0")]
        public void AtTheEnds(int me, string first)
        {
            Ranking.Fill(120, me);
            Go();
            var rows = Menu.Ids.Where(id => id == "Me/Row" || id.StartsWith("Near/", StringComparison.Ordinal) && id.EndsWith("/Row", StringComparison.Ordinal)).ToArray();
            Assert.AreEqual(3, rows.Length);
            Assert.AreEqual(first + "/Row", rows[0]);
            Assert.AreEqual(me.ToString(), Mine());
            if (me == 1) Assert.AreEqual(Words("arena.ranking.lead"), Menu.Part("Gap").Text);
        }

        /// <summary>Up, down, the same, new, and no sign at all when there is nothing to compare with.</summary>
        [Test]
        public void HowThePlacesChanged()
        {
            Go();
            for (var i = 0; i < 4; i++)
            {
                var p = Ranking.Now[i + 3];
                var before = 1 + Ranking.Now.Count(o => o.Before > p.Before);
                Assert.AreEqual(p.Before == 0 || before == i + 4 ? ("clear", 0f) : ("icon_back", before > i + 4 ? 90f : -90f), (Menu.Part("Sign/" + i).Art, Menu.Part("Sign/" + i).Turn));
                Assert.AreEqual(p.Before == 0 ? Words("arena.ranking.new") : "", Menu.Part("New/" + i).Text);
                Assert.AreEqual(p.Before == 0 || before == i + 4 ? "" : (before - i - 4).ToString("+0;-0"), Menu.Part("Moved/" + i).Text);
            }
            Ranking.Moves = false;
            Again();
            Assert.IsTrue(Enumerable.Range(0, 4).All(i => Menu.Part("Sign/" + i).Art == "clear" && Menu.Part("Moved/" + i).Text == ""));
        }

        // ---- 2

        /// <summary>To the last place, in steps of a finger, with the pages one after another and each with the season of the first.</summary>
        [Test]
        public void PagesFit()
        {
            Ranking.Fill(170, 42);
            Go();
            Assert.IsTrue(Ranking.Asked.All(r => r.Page == 0), "not before a finger goes there");
            Right(ToTheEnd());
            Assert.IsTrue(Ranking.Asked.Skip(1).All(r => r.Season == Ranking.Season));
            Assert.AreEqual(3, Ranking.Asked.Max(r => r.Page));

            // The month ends between two pages: from the top again, in the new one, and it is said.
            Again();
            Menu.Scroll(0);
            Menu.Pass(100);
            Again();
            Ranking.Turn(130);
            Menu.Scroll(5600);
            Menu.Pass(1500);
            Assert.AreEqual(Words("refused.arena_ranking_over"), Menu.Part("Box").Text2);
            _app.Tap("Close");
            Assert.AreEqual(0, Menu.ListAt);
            StringAssert.Contains("January", Menu.Part("When").Text);
            Right(ToTheEnd());
            _app.Tap("Season/last");
            StringAssert.Contains("December 2026", Menu.Part("When").Text);
            Assert.AreEqual(Words("arena.rating", ("rating", "2,603")), Menu.Part("First/0/Rating").Text, "not the last season from before");
        }

        /// <summary>Row for row what the server would say now.</summary>
        private void Right(Dictionary<int, (string Name, string Place)> seen)
        {
            var all = Ranking.Now.OrderByDescending(p => p.Rating).ToArray();
            CollectionAssert.AreEqual(all.Skip(3).Select(Called), Enumerable.Range(3, all.Length - 3).Select(i => seen.TryGetValue(i, out var row) ? row.Name : "nobody"));
            CollectionAssert.AreEqual(all.Skip(3).Select(p => (1 + all.Count(o => o.Rating > p.Rating)).ToString()), Enumerable.Range(3, all.Length - 3).Select(i => seen[i].Place));
        }

        /// <summary>
        /// Others fight while one scrolls: somebody climbs over the end of a page, or falls over it, near or far. In the list that is here afterwards everybody stands
        /// once, the better rating first. Whoever changed the place far above is there as a moment before.
        /// </summary>
        [TestCase(55, 2400, TestName = "PagesFitWhenOneClimbs")]
        [TestCase(20, 2100, TestName = "PagesFitWhenOneFalls")]
        [TestCase(20, 1500, TestName = "PagesFitWhenOneFallsFar")]
        [TestCase(165, 2590, TestName = "PagesFitWhenOneClimbsFar")]
        [TestCase(110, 2590, TestName = "PagesFitWhenOneClimbsTwoPages")]
        public void PagesFitWhenOthersMove(int who, int rating)
        {
            Ranking.Fill(170, 42);
            foreach (var at in new[] { 1, 2, 3 })
            {
                Ranking.Fill(170, 42);
                Menu.Desk.Go(MenuFrame.Home);
                Menu.Pass(1000);
                Go();
                Ranking.Before = r =>
                {
                    if (r.Page == at) Ranking.Now[who].Rating = rating + 3; // nobody else has it
                };
                ToTheEnd();
                Ranking.Before = null;
                Assert.AreEqual(rating + 3, Ranking.Now[who].Rating);
                var seen = Rows();
                Menu.Scroll(0);
                Menu.Pass(300);
                for (var y = 0; y < 26000; y += 500)
                {
                    Menu.Scroll(y);
                    Menu.Pass(50);
                    foreach (var row in Rows()) seen[row.Key] = row.Value;
                }
                var top = Enumerable.Range(0, 3).Select(i => Menu.Part("First/" + i + "/Name").Text!);
                CollectionAssert.AreEquivalent(Ranking.Now.Select(Called), Ranking.Now.OrderByDescending(p => p.Rating).Take(3).Select(Called).Concat(seen.Values.Select(v => v.Name)));
                CollectionAssert.AreEqual(Ranking.Now.OrderByDescending(p => p.Rating).Take(3).Select(p => p.Name), top);
                var places = seen.OrderBy(v => v.Key).Select(v => int.Parse(v.Value.Place)).ToArray();
                CollectionAssert.AreEqual(places.OrderBy(p => p), places);
                Assert.AreEqual(seen.Values.Single(v => v.Name.StartsWith(Words("arena.you") + "#", StringComparison.Ordinal)).Place, Mine(), "the own place at the foot is that of the list");
            }
        }

        /// <summary>Somebody falls far while the next page comes: the one who moved up over its end is there at once, and not only when the player gets to where the other one fell.</summary>
        [TestCase(1, 20)]
        [TestCase(2, 20)]
        [TestCase(2, 70)]
        public void NobodyIsLeftOutMeanwhile(int page, int who)
        {
            Ranking.Fill(400, 0);
            Go();
            Ranking.Before = r =>
            {
                if (r.Page == page) Ranking.Now[who].Rating = 100;
            };
            var seen = Rows();
            for (var y = 0; y < 5800 + 6700 * (page - 1); y += 300)
            {
                Menu.Scroll(y);
                Menu.Pass(100);
            }
            Assert.AreEqual(page, Ranking.Asked.Max(r => r.Page));
            for (var y = 0; y < 5800 + 6700 * (page - 1); y += 300)
            {
                Menu.Scroll(y);
                Menu.Pass(100);
                foreach (var row in Rows()) seen[row.Key] = row.Value;
            }
            var now = Ranking.Now.OrderByDescending(p => p.Rating).Select(Called).ToArray();
            CollectionAssert.AreEqual(now.Skip(3).Take(50 * page), Enumerable.Range(3, 50 * page).Select(i => seen[i].Name));
        }

        /// <summary>
        /// Somebody climbs over two pages just between two answers, so that the pages have them twice, and once more others move while it is asked all over again.
        /// They stand there once, and are not taken for two people: they can move on later.
        /// </summary>
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void WhoeverMovesMeanwhileIsNotTwo(int times)
        {
            Ranking.Fill(400, 0);
            Go();
            Menu.Scroll(5800);
            Menu.Pass(1000);
            Assert.AreEqual(1, Ranking.Asked.Max(r => r.Page));
            var movers = new[] { 110, 120, 130 }.Select(i => Ranking.Now[i]).ToArray();
            var moved = 0;
            var there = false;
            Ranking.Before = r =>
            {
                there |= r.Page == 2;
                // Page 2 has the mover already, and the next answer is that of a page above.
                if (there && r.Page < 2 && moved < times) movers[moved].Rating = 2608 - moved++;
            };
            Menu.Scroll(12_000);
            Menu.Pass(1000);
            Assert.AreEqual(times, moved);
            Ranking.Before = null;
            var seen = FromTheTop(144);
            foreach (var p in movers.Take(times).Skip(1)) Assert.AreEqual(1, Names(seen).Count(n => n == Called(p)) + Winners().Count(n => n == p.Name), p.Name);
            CollectionAssert.AreEqual(Ranking.Now.OrderByDescending(p => p.Rating).Select(Called).Skip(3).Take(140), Enumerable.Range(3, 140).Select(i => seen[i].Name));

            // And later the same one goes down again.
            movers[0].Rating = 900;
            Again();
            Right(ToTheEndFromTheTop());
        }

        private static IEnumerable<string> Names(Dictionary<int, (string Name, string Place)> seen) => seen.Values.Select(v => v.Name);

        private IEnumerable<string> Winners() => Enumerable.Range(0, 3).Select(i => Menu.Part("First/" + i + "/Name").Text!);

        private Dictionary<int, (string Name, string Place)> FromTheTop(int rows)
        {
            var seen = new Dictionary<int, (string Name, string Place)>();
            for (var y = 0; y < rows * ArenaRankingPage.Down - 1200; y += 300)
            {
                Menu.Scroll(y);
                Menu.Pass(50);
                foreach (var row in Rows()) seen[row.Key] = row.Value;
            }
            return seen;
        }

        /// <summary>The own rating changes and nobody else crosses the end of a page: the place at the foot goes along with that in the list.</summary>
        [Test]
        public void TheOwnPlaceGoesAlong()
        {
            Ranking.Fill(170, 121);
            Go();
            Menu.Scroll(5800);
            Menu.Pass(1000);
            Ranking.Before = r =>
            {
                if (r.Page == 2) Ranking.Now[120].Rating = Ranking.Now[125].Rating - 1;
            };
            Menu.Scroll(12_000);
            Menu.Pass(1000);
            Assert.AreEqual("126", Mine());
        }

        /// <summary>Many are gone before the last page was looked at again, such as after a deletion of accounts: what was behind them does not stay.</summary>
        [Test]
        public void PagesThatAreGone()
        {
            Ranking.Fill(260, 0);
            Go();
            Menu.Scroll(12_000);
            Menu.Pass(1000);
            Menu.Scroll(12_000);
            Menu.Pass(1000);
            var there = false;
            Ranking.Before = r =>
            {
                if (r.Page == 3) there = true;
                else if (there && Ranking.Now.Count > 120) Ranking.Now.RemoveRange(110, Ranking.Now.Count - 110);
            };
            Menu.Scroll(19_200);
            Menu.Pass(1000);
            Assert.AreEqual(110, Ranking.Now.Count);
            Ranking.Before = null;
            var seen = ToTheEndFromTheTop();
            Right(seen);
            Assert.AreEqual(109, seen.Keys.Max(), "nobody behind the last one");
        }

        /// <summary>The month ends while this season stands there. What the other tab had is of the month before last by now, and nobody sees it again.</summary>
        [Test]
        public void TheOtherTabIsNotOfAnotherMonth()
        {
            Go();
            _app.Tap("Season/last");
            _app.Tap("Season/now");
            Ranking.Turn(10);
            Again();
            Menu.Hold = true;
            _app.Tap("Season/last");
            Assert.IsTrue(Menu.Has("Coming/0") && !Menu.Has("First/0"));
            Menu.Hold = false;
            Menu.Pass(1000);
            StringAssert.Contains("December", Menu.Part("When").Text);
        }

        /// <summary>On a small glass the podium is lower and one neighbour is there: two whole rows. Also when the glass becomes another one while the page stands.</summary>
        [Test]
        public void WholeRowsOnEveryGlass()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                _app.Dispose();
                _app = new ArenaApp(glass);
                Go();
                var rows = name == "high" ? 4 : name == "tall" ? 3 : 2;
                var window = Menu.Pieces.First(p => p.Id == "Row/0").Window!.Value;
                Assert.GreaterOrEqual(window.Bottom, Menu.Place("Row/" + (rows - 1)).Bottom, name);
                Assert.LessOrEqual(window.Bottom, Menu.Place("Row/" + rows).Y, name);
                Assert.AreEqual(rows > 2, Menu.Has("Near/2/Row"), name);
            }
            _app.Dispose();
            _app = new ArenaApp(PaperMenu.Glasses.Single(g => g.Name == "small").Glass);
            Go();
            Assert.IsFalse(Menu.Has("Near/2/Row"));
            Menu.High = 2100;
            Menu.Pass(100);
            Assert.IsTrue(Menu.Has("Near/2/Row"), "a tall one by now");
        }

        /// <summary>At rest the list ends with a whole row, and that one is to be read: the dark begins below its words, or takes the first third of itself, where it is hardly there. When the finger has pushed the list up, the end is as soft as every other.</summary>
        [Test]
        public void TheLastRowAtRestIsReadable()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                _app.Dispose();
                _app = new ArenaApp(glass);
                Go();
                Box Edge() => Menu.Pieces.Single(p => p.Id == "List/Foot edge").Box;
                var end = Edge();
                var words = Menu.Pieces.Where(p => p.Kind == PieceKind.Word && p.Text != "" && p.Window is { } w && p.Box.Y < end.Bottom && p.Box.Bottom > w.Y).ToArray();
                Assert.Greater(words.Length, 5, name);
                foreach (var word in words) Assert.LessOrEqual(word.Box.MiddleY + Menu.Desk.Look.Role(word).Size * .36f, end.Y + end.Height / 3, $"{word.Id} '{word.Text}' on {name}");
                Menu.Scroll(400);
                Menu.Pass(100);
                Assert.Greater(Edge().Height, 3 * end.Height, name);
            }
        }

        /// <summary>Two people with the same name and the same six digits are two, and they do not make the app ask for ever.</summary>
        [Test]
        public void TwoOfTheSameName()
        {
            Ranking.Fill(170, 42);
            foreach (var i in new[] { 10, 120 }) (Ranking.Now[i].Name, Ranking.Now[i].Tag, Ranking.Now[i].IsHidden) = ("Luna", 4242, false);
            Go();
            var seen = ToTheEnd();
            Assert.AreEqual((seen[10].Name, "Luna#004242"), (seen[120].Name, seen[10].Name));
            Right(Rows().Concat(seen.Where(s => !Rows().ContainsKey(s.Key))).ToDictionary(r => r.Key, r => r.Value));
            var asked = Ranking.Asked.Count;
            Menu.Pass(20_000);
            Assert.AreEqual(asked, Ranking.Asked.Count);
            Assert.Less(asked, 14, "all over again once, and not with every page");
        }

        /// <summary>
        /// Ticket T-200: people climb and fall between any two answers, over all pages. A list still comes to an end after 40 questions, also when a thousand places are
        /// read anew, and in what is shown then nobody stands twice. When it is quiet again, all of them are right.
        /// </summary>
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void CallsAreCapped(int seed)
        {
            Ranking.Fill(1000, 0);
            Ranking.Moves = false;
            var random = new Random(seed);
            var asked = 0;
            Func<GetArenaRankingRequest, Task<ArenaRanking>> ask = Ask;
            Task<ArenaRanking> Ask(GetArenaRankingRequest request)
            {
                asked++;
                for (var i = 0; i < 3; i++) Ranking.Now[random.Next(Ranking.Now.Count)].Rating = 2_700_000 + random.Next(1_000_000);
                return Task.FromResult(Ranking.Answer(request));
            }
            var list = Load(1);
            while (list.More)
            {
                asked = 0;
                list = list.NextAsync(ask, false).Result;
                Once(list);
            }
            Assert.AreEqual(20, list.Pages);
            for (var pages = 1; pages <= 20; pages++) Assert.AreEqual(pages, Load(pages).Pages);

            RankingList Load(int pages)
            {
                asked = 0;
                var loaded = RankingList.LoadAsync(ask, false, pages).Result;
                Once(loaded);
                return loaded;
            }

            void Once(RankingList shown)
            {
                Assert.LessOrEqual(asked, 40, shown.Pages + " pages");
                var twice = shown.Places.Where(p => p.Tag != 0).GroupBy(p => (p.Tag, p.Name)).Where(g => g.Count() > 1).Select(g => g.Key).ToArray();
                CollectionAssert.IsEmpty(twice, shown.Pages + " pages");
            }

            asked = 0;
            var calm = RankingList.LoadAsync(r =>
            {
                asked++;
                return Task.FromResult(Ranking.Answer(r));
            }, false, 20).Result;
            Assert.LessOrEqual(asked, 40);
            CollectionAssert.AreEqual(Ranking.Now.OrderByDescending(p => p.Rating).Select(p => p.IsHidden ? 0 : p.Tag), calm.Places.Select(p => p.Tag));
        }

        /// <summary>
        /// One player wins or loses while fourteen to twenty pages are read anew, somewhere, at any moment. Nobody may be missing then, and nobody be there twice.
        /// When the one who moves is not shown, no answer says so, and only a second look finds it: from 18 pages on there are too few questions for all of that.
        /// </summary>
        [TestCase(false, 0)]
        [TestCase(true, 4)]
        public void NobodyIsLostFarDown(bool hidden, int most)
        {
            Ranking.Moves = false;
            var lost = new List<string>();
            var questions = 0;
            for (var seed = 1; seed <= 200; seed++)
            {
                Ranking.Fill(1000, 0);
                var random = new Random(seed);
                var (pages, asked) = (14 + random.Next(7), 0);
                var (who, when, by) = (Ranking.Now.Take(50 * pages).Where(p => p.IsHidden == hidden).OrderBy(_ => random.Next()).First(), 1 + random.Next(2 * pages), (seed % 2 == 0 ? 40 : 1500) * (random.Next(2) * 2 - 1));
                var list = RankingList.LoadAsync(r =>
                {
                    if (++asked == when) who.Rating += by + 3;
                    return Task.FromResult(Ranking.Answer(r));
                }, false, pages).Result;
                questions = Math.Max(questions, asked);
                var there = list.Places.Where(p => p.Tag != 0).Select(p => p.Tag).ToArray();
                CollectionAssert.AllItemsAreUnique(there, "seed " + seed);
                // Whoever crossed the end of the last page is not one of these.
                var missing = Ranking.Now.OrderByDescending(p => p.Rating).Take(50 * pages - 1).Where(p => !p.IsHidden).Select(p => p.Tag).Except(there).ToArray();
                if (missing.Length > 0) lost.Add($"seed {seed}, {pages} pages, at question {when} by {by}: {string.Join(" ", missing)}");
            }
            TestContext.Out.WriteLine("LOST " + lost.Count + " of 200, hidden " + hidden);
            Assert.LessOrEqual(lost.Count, most, string.Join("\n", lost));
            Assert.LessOrEqual(questions, RankingList.MostCalls);
        }

        /// <summary>
        /// Somebody leaps out of the pages that are here to far below, or from there right into them, at any question. All between move by one place, and he himself stands nowhere twice. So whoever
        /// goes over the end of a page then would be on neither: not on the one that was asked for before, and not on the one that is asked for after. leaps: how often it happens for one list.
        /// </summary>
        [Test]
        public void NobodyIsLostWhenOneLeaps([Values] bool isNext, [Values] bool isOut, [Values(1, 2)] int leaps)
        {
            Ranking.Moves = false;
            var lost = new List<string>();
            for (var seed = 1; seed <= 200; seed++)
            {
                Ranking.Fill(1000, 0);
                var random = new Random(seed);
                var (pages, asked) = (3 + random.Next(8), 0);
                var when = Enumerable.Range(0, leaps).Select(_ => 1 + random.Next(isNext ? pages : 2 * pages)).ToArray();
                var movers = new HashSet<RankingCalls.Person>();
                Task<ArenaRanking> Ask(GetArenaRankingRequest request)
                {
                    asked++;
                    foreach (var _ in when.Where(w => w == asked))
                    {
                        var order = Ranking.Now.Where(p => !p.IsHidden && !movers.Contains(p)).OrderByDescending(p => p.Rating).ToArray();
                        // The last page is left out: who goes over its end is not one of these.
                        var (inside, outside) = (order.Take(40 * (pages - 1)).ToArray(), order.Skip(50 * pages + 50).ToArray());
                        var who = isOut ? inside[random.Next(inside.Length)] : outside[random.Next(outside.Length)];
                        who.Rating = (isOut ? outside[random.Next(outside.Length)] : inside[random.Next(inside.Length)]).Rating + 1;
                        movers.Add(who);
                    }
                    return Task.FromResult(Ranking.Answer(request));
                }
                RankingList list;
                if (isNext)
                {
                    list = RankingList.LoadAsync(r => Task.FromResult(Ranking.Answer(r)), false, pages - 1).Result;
                    list = list.NextAsync(Ask, false).Result;
                }
                else list = RankingList.LoadAsync(Ask, false, pages).Result;
                Assert.AreEqual(pages, list.Pages);
                Assert.LessOrEqual(asked, RankingList.MostCalls);
                var there = list.Places.Where(p => p.Tag != 0).Select(p => p.Tag).ToArray();
                CollectionAssert.AllItemsAreUnique(there, "seed " + seed);
                var missing = Ranking.Now.OrderByDescending(p => p.Rating).Take(50 * pages - leaps).Where(p => !p.IsHidden && !movers.Contains(p)).Select(p => p.Tag).Except(there).ToArray();
                if (missing.Length > 0) lost.Add($"seed {seed}, {pages} pages, at question {string.Join(" and ", when)} of {asked}: {string.Join(" ", missing)}");
            }
            Assert.IsEmpty(lost, "{0} of 200\n{1}", lost.Count, string.Join("\n", lost.Take(8)));
        }

        /// <summary>Two people of one name are both there also when all twenty pages are read at once.</summary>
        [Test]
        public void TwoOfTheSameNameInALongList()
        {
            Ranking.Fill(1000, 0);
            Ranking.Moves = false;
            foreach (var i in new[] { 10, 990 }) (Ranking.Now[i].Name, Ranking.Now[i].Tag, Ranking.Now[i].IsHidden) = ("Luna", 4242, false);
            var asked = 0;
            var list = RankingList.LoadAsync(r =>
            {
                asked++;
                return Task.FromResult(Ranking.Answer(r));
            }, false, 20).Result;
            Assert.LessOrEqual(asked, 40);
            Assert.AreEqual((1000, 2), (list.Places.Count, list.Places.Count(p => p.Tag == 4242)));
        }

        /// <summary>The last place that can be turned to is 1,000.</summary>
        [Test]
        public void ItEndsAtAThousand()
        {
            Ranking.Fill(1100, 1090);
            Ranking.Moves = false; // the stand-in counts slowly
            Go();
            var seen = ToTheEnd();
            Assert.AreEqual((999, "1,000"), (seen.Keys.Max(), seen[999].Place));
            Assert.AreEqual("1,090", Mine());
            Assert.IsFalse(Menu.Has("More"));
        }

        /// <summary>A finger that moves the list builds as good as nothing.</summary>
        [Test]
        public void WalkingIsCheap()
        {
            Go();
            Menu.Scroll(2000);
            Menu.Pass(1000);
            Menu.Built();
            for (var y = 2000; y < 4000; y += 40)
            {
                Menu.Scroll(y);
                Menu.Pass(16);
                var there = Rows();
                var top = (int)((y - (ArenaRankingPage.FirstRow - 656)) / ArenaRankingPage.Down) + 3;
                for (var i = top; i < top + 6; i++) Assert.IsTrue(there.ContainsKey(i), "no row " + i + " at " + y);
            }
            Assert.Less(Menu.Built(), 40, "15 rows of ten pieces went by"); // 17 on the day it was written
        }

        /// <summary>A row that walked under the finger is the same, piece for piece, as one that was built where it stands: each digit in its own place, no medal and no arrow of somebody else.</summary>
        [Test]
        public void AWalkedRowIsLikeANewOne()
        {
            var random = new Random(206);
            foreach (var p in Ranking.Now) p.Rating = random.Next(3) == 0 ? p.Rating : p.Rating / 10 + random.Next(9); // three, four and five signs, in all places
            foreach (var p in Ranking.Now.Take(60)) p.Rating += 11_000;
            Go();
            foreach (var to in new[] { 300, 1500, 1700, 4100, 9000, 5200, 5000, 700, 0 })
            {
                for (var at = Menu.ListAt; Math.Abs(at - to) > 1;)
                {
                    at = to > at ? Math.Min(to, at + 260) : Math.Max(to, at - 260);
                    Menu.Scroll(at);
                    Menu.Pass(16);
                }
                var walked = Look();
                Again();
                Assert.AreEqual(to, Menu.ListAt, 1f);
                CollectionAssert.AreEqual(Look(), walked, "at " + to);
            }

            string[] Look() => Menu.Ids.Where(id => char.IsDigit(id[id.Length - 1]) && id.Contains('/') && Menu.Part(id) is { At: "list" }).Select(id => Menu.Part(id))
                .Select(e => $"{e.Id} {e.Part} {e.Form} {string.Join(",", e.Numbers.Select(n => n.ToString("F1")))} {e.Text} {e.Role} {e.Art} {e.Tint} {e.Turn}").OrderBy(s => s, StringComparer.Ordinal).ToArray();
        }

        /// <summary>The own face has a golden edge and nobody else's. A place without a change stands in the middle of its row, one with a change makes room for it below.</summary>
        [Test]
        public void TheOwnEdgeAndTheMiddleOfAPlace()
        {
            Go();
            Assert.AreEqual("ready", Menu.Part("Me/Edge").Tint);
            var others = Menu.Ids.Where(i => i.StartsWith("Edge/", StringComparison.Ordinal) && char.IsDigit(i[i.Length - 1]) || i.StartsWith("Near/", StringComparison.Ordinal) && i.EndsWith("/Edge", StringComparison.Ordinal)).ToArray();
            Assert.Greater(others.Length, 5);
            foreach (var id in others) Assert.AreEqual("bone", Menu.Part(id).Tint, id);

            float Middle(int row) => Menu.Part("Place.0/" + row).Rect.MiddleY - Menu.Part("Row/" + row).Rect.MiddleY;
            // What changed stands beside the place since the sign of the place hangs over the end of its row (T-282): so all places stand in the middle.
            bool Changed(int row) => Menu.Part("Moved/" + row).Text != "" || Menu.Part("New/" + row).Text != "";
            var rows = Enumerable.Range(0, 8).ToLookup(Changed);
            Assert.IsTrue(rows[true].Any() && rows[false].Any());
            foreach (var row in rows[false]) Assert.AreEqual(0, Middle(row), 1f, "row " + row);
            foreach (var row in rows[true]) Assert.AreEqual(0, Middle(row), 1f, "row " + row);
        }

        /// <summary>A medal lies behind the first three places of the list only, as when somebody shares the third. From the fourth on it is a shield (T-282).</summary>
        [Test]
        public void NoMedalForTheFourth()
        {
            Go();
            foreach (var id in Menu.Ids.Where(i => i.StartsWith("Medal/", StringComparison.Ordinal) && char.IsDigit(i[i.Length - 1]))) Assert.AreEqual("shield", Menu.Part(id).Art, id);
        }

        /// <summary>An answer to a tab that was left comes too late and changes nothing.</summary>
        [Test]
        public void TheOtherTabMeanwhile()
        {
            Go();
            Menu.Hold = true;
            _app.Tap("Season/last");
            Assert.IsTrue(Menu.Has("Coming/0"));
            _app.Tap("Season/now");
            Assert.IsTrue(Menu.Has("First/0"), "it is still here");
            Menu.LetOneCome();
            Menu.Desk.Player.Take(Menu.Player.Name); // everything is written anew
            Menu.Pass(300);
            StringAssert.Contains("December", Menu.Part("When").Text);
            Assert.AreEqual(Words("arena.rating", ("rating", "2,603")), Menu.Part("First/0/Rating").Text);
            Menu.Hold = false;
            Menu.Pass(1000);
            StringAssert.Contains("December", Menu.Part("When").Text);
            Assert.AreEqual(Words("arena.rating", ("rating", "2,603")), Menu.Part("First/0/Rating").Text);
        }

        // ---- 3

        /// <summary>The same word and the same picture for all of them, the place and the rating as for others, no tap, and nothing that says why.</summary>
        [Test]
        public void Nameless()
        {
            foreach (var i in new[] { 1, 4, 5, 42 }) Ranking.Now[i].IsHidden = true;
            Go();
            Assert.AreEqual((Words("arena.ranking.hidden"), "icon_hooded"), (Menu.Part("First/1/Name").Text, Menu.Part("First/1/Face").Art));
            Assert.AreEqual(Words("arena.rating", ("rating", "2,596")), Menu.Part("First/1/Rating").Text);
            Assert.IsFalse(Menu.Tap("First/1"));
            foreach (var row in new[] { 1, 2 })
            {
                Assert.AreEqual((Words("arena.ranking.hidden"), "", "icon_hooded"), (Menu.Part("Alone/" + row).Text, Menu.Part("Tag/" + row).Text, Menu.Part("Face/" + row).Art));
                Assert.IsFalse(Menu.Tap("Row/" + row));
            }
            Assert.AreEqual(Words("arena.ranking.hidden"), Menu.Part("Near/2/Alone").Text);
            Assert.IsNull(Menu.Desk.PopUp);
        }

        /// <summary>From the podium, from the list and from the neighbours. The own name and one that is not there have no button.</summary>
        [Test]
        public void CanBeReported()
        {
            var sent = new List<(NamePlace, Guid, int, string)>();
            string? refuses = null;
            Menu.Player.Server.Change<ReportNameRequest, NameReportedReply>("INameReportService/ReportName", r =>
            {
                sent.Add((r.From, r.EntryId, r.Tag, r.Name));
                return refuses == null ? new NameReportedReply { Done = true } : throw FakeServer.Refused(refuses);
            });
            const string raw = "Bad\u200BBert";
            foreach (var i in new[] { 0, 3, 36 }) (Ranking.Now[i].Name, Ranking.Now[i].Tag, Ranking.Now[i].IsHidden) = (raw, 4242 + i, false);
            Go();
            foreach (var (way, tag) in new[] { (new[] { "First/0" }, 4242), (new[] { "Row/0" }, 4245), (new[] { "Near/Open", "Around/0/Row" }, 4278) })
            {
                foreach (var id in way.Append(NameReport.Button).Append("Sure").Append("Close")) _app.Tap(id);
                Assert.AreEqual((NamePlace.ArenaRanking, Guid.Empty, tag, raw), sent.Last());
            }
            Assert.IsInstanceOf<ArenaNearPopUp>(Menu.Desk.PopUp);
            Assert.IsFalse(Menu.Tap("Around/5/Row"), "that is the player");

            // The name is gone: the list and the window about the neighbours are asked for anew.
            refuses = ErrorCodes.NotFound;
            _app.Tap("Around/0/Row");
            _app.Tap(NameReport.Button);
            Ranking.Now[36].Name = "Kindbert";
            _app.Tap("Sure");
            Assert.AreEqual(Words("report.gone"), Menu.Part("Box").Text2);
            _app.Tap("Close");
            Assert.AreEqual("Kindbert", Menu.Part("Around/0/Name").Text);
            _app.Tap("Close");
            Ranking.Now[3].Name = "";
            Again();
            _app.Tap("Row/0");
            Assert.IsFalse(Menu.Has(NameReport.Button), "Player and digits are ours");
            Assert.AreEqual(4, sent.Count);
        }

        /// <summary>Ticket T-200: a player who may not be shown and "no place yet" have signs that stand for nothing else in the game, and the pictures are there. The raid's ranking (T-220) has the hood for the same people, and its own test says that nobody else there gets it.</summary>
        [Test]
        public void OwnSigns()
        {
            Assert.AreNotEqual(RankingRow.HiddenSign, RankingRow.NoPlaceSign);
            var game = Path.Combine(PaperMenu.Repo, "client/Assets/Game");
            var raid = new[] { "/RaidScreens/Logic/RaidPage.cs", "/RaidScreens/Tests/Logic/RaidScreenTests.cs" };
            foreach (var sign in new[] { RankingRow.HiddenSign, RankingRow.NoPlaceSign })
            {
                Assert.IsTrue(File.Exists(Path.Combine(PaperMenu.Repo, "client/Assets/Art/UiKit/Resources/Looks/Plain/Pictures/icon_" + sign + ".png")), sign);
                var others = Directory.GetFiles(game, "*.cs", SearchOption.AllDirectories).Where(f => !f.Replace('\\', '/').Contains("/ArenaScreens/") && !(sign == RankingRow.HiddenSign && raid.Any(f.Replace('\\', '/').EndsWith)) && File.ReadAllText(f) is var code && (code.Contains("\"" + sign + "\"") || code.Contains("icon_" + sign)));
                CollectionAssert.IsEmpty(others, sign + " means something else already");
            }
            foreach (var i in new[] { 1, 4, 42 }) Ranking.Now[i].IsHidden = true;
            Go();
            foreach (var id in new[] { "First/1/Face", "Face/1", "Near/2/Face" }) Assert.AreEqual("icon_" + RankingRow.HiddenSign, Menu.Part(id).Art, id);
            Assert.AreNotEqual("icon_" + RankingRow.HiddenSign, Menu.Part("Face/0").Art);
            Assert.IsFalse(Shown().Overlaps(Taken), "with everybody there");
            // Every hero has the picture for one of the first three cards.
            foreach (var i in new[] { 0, 2, 3 }) Ranking.Now[i].Rating = 3000 - i;
            Again();
            foreach (var (place, i) in new[] { (1, 2), (2, 3) }) Assert.AreEqual("bust_" + Ranking.Now[i].Portrait, Menu.Part("First/" + place + "/Face").Art, "the others of the first three");
            for (var hero = 1; hero <= 15; hero++)
            {
                Ranking.Now[0].Portrait = "u" + hero.ToString("00");
                Again();
                Assert.AreEqual("bust_" + (HeroArt.Painted.Contains(Ranking.Now[0].Portrait) ? Ranking.Now[0].Portrait : HeroArt.Nobody), Menu.Part("First/0/Face").Art);
                Assert.IsTrue(File.Exists(Path.Combine(PaperMenu.Repo, "client/Assets/Art/Heroes/Resources/Looks/Plain/Pictures", Menu.Part("First/0/Face").Art + ".png")), Ranking.Now[0].Portrait);
            }

            Ranking.Fill(30, 0);
            Again();
            Assert.AreEqual(RankingRow.NoPlaceSign, Menu.Part("Me").Icon, "this season");
            Assert.IsFalse(Shown().Overlaps(Taken), "without a place");
            Ranking.Last.Clear();
            _app.Tap("Season/last");
            Assert.AreEqual(RankingRow.NoPlaceSign, Menu.Part("Me").Icon, "last season");
            Assert.AreEqual(RankingRow.NoPlaceSign, Menu.Part("None").Icon);
            Assert.IsFalse(Shown().Overlaps(Taken), "nobody last season");
            Menu.Desk.Go(ArenaPlaces.Id);
            Menu.Pass(1000);
            Menu.Hold = true;
            _app.Tap("Ranking");
            Assert.IsTrue(Menu.Has("Coming/0"));
            Assert.AreEqual((RankingRow.HiddenSign, RankingRow.NoPlaceSign), (Menu.Part("Coming/0").Icon, Menu.Part("Me").Icon), "while it comes");
            Menu.Hold = false;
        }

        /// <summary>The helmet of Units and the swords of Equip.</summary>
        private static readonly string[] Taken = { "icon_units", "icon_arena", "icon_equip" };

        /// <summary>The pictures of this page, without the frame of the menus.</summary>
        private HashSet<string> Shown() => new HashSet<string>(Menu.Pieces.Where(p => p.Kind == PieceKind.Picture && new[] { "First/", "Face/", "Near/", "Me", "None", "Coming/", "Free" }.Any(own => p.Id.StartsWith(own, StringComparison.Ordinal))).Select(p => p.Picture));

        /// <summary>
        /// Ticket T-200: in a column each digit has the same room, whichever it is, so that ones stand below ones and tens below tens. Of the ratings in the list and at the
        /// foot, and of the places that have as many digits. No digit is wider than its room, and the number is as far to the right as the word above it.
        /// </summary>
        [Test]
        public void OneWidth()
        {
            foreach (var more in new[] { 0, 10_000 })
            {
                Ranking.Fill(120, 42);
                foreach (var p in Ranking.Now) p.Rating += more;
                Ranking.Moves = false;
                Menu.Desk.Go(MenuFrame.Home);
                Menu.Pass(1000);
                Go();
                var ratings = Enumerable.Range(0, 8).Select(i => "Rating/" + i).Concat(new[] { "Near/0/Rating", "Me/Rating", "Near/2/Rating" }).Select(Digits).ToArray();
                StringAssert.Contains("1", string.Concat(ratings.SelectMany(r => r).Select(d => d.Text)), "the narrow one is among them");
                Even(ratings);
                Assert.AreEqual(Menu.Place("Rows/Rating").Right, ratings[0][0].Box.Right, 3);
                Assert.AreEqual((2582 + more).ToString("N0", System.Globalization.CultureInfo.InvariantCulture), Number("Rating/0"));
                Even(Enumerable.Range(0, 6).Select(i => Digits("Place/" + i)));
                Even(new[] { "Near/0/Place", "Near/2/Place" }.Select(Digits)); // on smaller shields than his own (T-282)
            }

            // From the right to the left.
            (string Text, Box Box)[] Digits(string id)
            {
                var cut = id.LastIndexOf('/');
                var row = char.IsDigit(id[id.Length - 1]);
                return Enumerable.Range(0, 12).Select(i => row ? id.Substring(0, cut) + "." + i + id.Substring(cut) : id + "." + i).Where(Menu.Has)
                    .Where(d => !string.IsNullOrEmpty(Menu.Part(d).Text)).Select(d => (Menu.Part(d).Text!, Menu.Place(d))).ToArray();
            }

            void Even(IEnumerable<(string Text, Box Box)[]> column)
            {
                var all = column.ToArray();
                Assert.IsTrue(all.All(n => n.Length == all[0].Length));
                foreach (var digits in all)
                {
                    Assert.IsTrue(digits.All(d => d.Text.Length == 1), string.Concat(digits.Select(d => d.Text)));
                    // The middle of each digit stands below that of the one above it, and two digits beside each other are always as far apart.
                    for (var i = 0; i < digits.Length; i++) Assert.AreEqual(all[0][i].Box.MiddleX, digits[i].Box.MiddleX, .02f);
                    var apart = Enumerable.Range(1, digits.Length - 1).Where(i => char.IsDigit(digits[i].Text[0]) && char.IsDigit(digits[i - 1].Text[0])).Select(i => digits[i - 1].Box.MiddleX - digits[i].Box.MiddleX).ToArray();
                    foreach (var way in apart) Assert.AreEqual(apart[0], way, .02f);
                    for (var i = 1; i < digits.Length; i++) Assert.LessOrEqual(digits[i].Box.Right, digits[i - 1].Box.X + .01f, "none reaches into the next");
                }
            }
        }

        /// <summary>For a player who wants larger words the ratings and the places in the list are larger, and all digits of a column by the same step: a narrow 1 not more than the 4 beside it.</summary>
        [Test]
        public void LargeDigitsStayEven()
        {
            _app.Dispose();
            KitFiles.LetterScale = 1.3f;
            try
            {
                _app = new ArenaApp();
                foreach (var p in Ranking.Now) p.Rating += 10_000;
                Go();
                var digits = Menu.Pieces.Where(p => p.Kind == PieceKind.Word && p.Text != "" && (p.Id.Contains("Rating.") || p.Id.Contains("Place."))).ToArray();
                Assert.AreEqual(10, digits.Select(d => d.Text).Where(t => char.IsDigit(t[0])).Distinct().Count(), "all ten are there");
                // The places at the foot, 54 high already, have no more height in their low rows: there all of them stay as drawn.
                foreach (var (column, foot, least) in new[] { ("Rating.", false, 1.1f), ("Rating.", true, 1.1f), ("Place.", false, 1.1f), ("Place.", true, 1f) })
                {
                    var scales = digits.Where(d => d.Id.Contains(column) && foot == !d.Id.StartsWith(column, StringComparison.Ordinal)).Select(d => (d.Text, d.Scale)).Distinct().ToArray();
                    Assert.AreEqual(1, scales.Select(d => d.Scale).Distinct().Count(), column + " " + string.Join(" ", scales));
                    Assert.GreaterOrEqual(scales[0].Scale, least, column);
                }
            }
            finally { KitFiles.LetterScale = 1; }
        }

        /// <summary>With larger words the list is taller, and the cards of the first three with it: the hero, the name and the rating stay on them.</summary>
        [TestCase(1f)]
        [TestCase(1.3f)]
        public void TheCardsHoldTheirWords(float letters)
        {
            KitFiles.LetterScale = letters;
            try
            {
                foreach (var (name, glass) in PaperMenu.Glasses)
                {
                    _app.Dispose();
                    _app = new ArenaApp(glass);
                    Go();
                    for (var i = 0; i < 3; i++)
                    {
                        Box Drawn(string id) => Menu.Pieces.Single(p => p.Id == "First/" + i + id).Box;
                        var card = Drawn("");
                        foreach (var id in new[] { "/Ground", "/Face", "/Name", "/Rating" })
                        {
                            Assert.GreaterOrEqual(Drawn(id).Y, card.Y, name + " " + i + id);
                            Assert.LessOrEqual(Drawn(id).Bottom, card.Bottom, name + " " + i + id);
                        }
                        Assert.GreaterOrEqual(Drawn("/Ground").Height, card.Height - 2 * 12 * letters - 1, "the ground grows with the card, or the page looks through at its foot");
                    }
                }
            }
            finally { KitFiles.LetterScale = 1; }
        }

        // ---- 4

        [Test]
        public void EveryState()
        {
            // Loading: the shapes of what will come, on both tabs.
            Menu.Hold = true;
            Menu.Desk.Go(ArenaPlaces.Id);
            Menu.Hold = false;
            Menu.Pass(1000);
            Menu.Hold = true;
            _app.Tap("Ranking");
            Assert.AreEqual((State.Loading, State.Loading), (Menu.Part("Coming/0").State, Menu.Part("Me").State));
            Assert.IsTrue(Menu.Has("Season/last"));
            Menu.Hold = false;
            Menu.Pass(1000);
            Assert.IsTrue(Menu.Has("First/0") && !Menu.Has("Coming/0"));

            // A season has just begun: who will stand here, and the way to the last one.
            Ranking.Turn();
            Menu.Desk.Go(MenuFrame.Home);
            Menu.Pass(1000);
            Go();
            Assert.AreEqual((Words("arena.ranking.empty"), Words("arena.ranking.empty_about", ("wins", 5))), (Menu.Part("Free").Text, Menu.Part("Free/About").Text));
            Assert.IsFalse(Menu.Tap("First/0"));
            var best = PaperMenu.Config.Arena!.Places[0];
            StringAssert.Contains("x" + best.Gives[0].Count, Menu.Part("First/0/Gives").Text);
            StringAssert.Contains(Words("arena.ranking.from", ("rating", best.MinRating.ToString("N0", System.Globalization.CultureInfo.InvariantCulture))), Menu.Part("First/0/Gives").Text);
            _app.Tap("Season/last");
            Assert.IsTrue(Menu.Has("First/0"));

            // The table is being made. It comes by itself.
            Ranking.NotReady = true;
            Again();
            Assert.AreEqual(Words("arena.ranking.turns"), Menu.Part("None").Text2);
            Assert.IsFalse(Menu.Has("Me"));
            Ranking.NotReady = false;
            Menu.Pass(ArenaPage.TurnsMs + 1000);
            Assert.IsTrue(Menu.Has("First/0"));

            // Nobody last season.
            Ranking.Last.Clear();
            Again();
            Assert.AreEqual(Words("arena.ranking.nobody"), Menu.Part("None").Text);
            Assert.AreEqual(Words("arena.ranking.not_then"), Menu.Part("Me").Text);
            _app.Tap("Season/to-now");
            Assert.AreEqual(State.Selected, Menu.Part("Season/now").State);

            // No line: the desk says so, and behind its window stands a button of the page.
            Menu.Desk.Go(MenuFrame.Home);
            Menu.Pass(1000);
            _app.Go();
            Ranking.Fill(120, 42);
            Menu.Server.Offline = true;
            _app.Tap("Ranking");
            Menu.Pass(20_000);
            Assert.AreEqual(Words("offline.title"), Menu.Part("Box").Text);
            _app.Tap("Close");
            Assert.AreEqual((Words("arena.ranking.failed"), Words("arena.ranking.failed_about")), (Menu.Part("None").Text, Menu.Part("None").Text2));
            Menu.Server.Offline = false;
            _app.Tap("Retry");
            Assert.IsTrue(Menu.Has("First/0") && !Menu.Has("None"));

            // A refusal, in its own words.
            Menu.Desk.Go(MenuFrame.Home);
            Menu.Pass(1000);
            Ranking.Refuses = ArenaErrorCodes.Closed;
            Go();
            Menu.Pass(20_000);
            _app.Tap("Close");
            Assert.AreEqual(Words("refused.arena_closed"), Menu.Part("None").Text2);
        }

        /// <summary>The next page does not come. It is asked for once and then by a tap, and what is here stays.</summary>
        [Test]
        public void TheNextPageDoesNotCome()
        {
            Go();
            Ranking.Refuses = ErrorCodes.TryAgain;
            Menu.Scroll(5600);
            Menu.Pass(20_000);
            var asked = Ranking.Asked.Count;
            _app.Tap("Close");
            Menu.Pass(20_000);
            Assert.AreEqual(asked, Ranking.Asked.Count, "not over and over");
            Assert.AreEqual(Words("arena.ranking.more"), Menu.Part("More").Text);
            Ranking.Refuses = null;
            _app.Tap("More");
            Assert.AreEqual(1, Ranking.Asked.Max(r => r.Page));
            Right(ToTheEndFromTheTop());
        }

        private Dictionary<int, (string Name, string Place)> ToTheEndFromTheTop()
        {
            Menu.Scroll(0);
            Menu.Pass(300);
            return ToTheEnd();
        }

        /// <summary>Why the player has no place yet: no Master, or some wins are missing.</summary>
        [Test]
        public void WithoutAPlace()
        {
            Ranking.Fill(30, 0);
            Go();
            Assert.AreEqual(Words("arena.ranking.no_master", ("league", Words("arena.league.fighter", ("rank", "E"))), ("way", Words("arena.badges", ("count", 4), ("most", 5)))), Menu.Part("Me").Text2);
            Assert.IsFalse(Menu.Has("Near/Open"));
            _app.Tap(MenuFrame.Back);
            (_app.Arena.Info.League, _app.Arena.Info.SeasonWins) = (ArenaLeague.Master, 3);
            Menu.Desk.Go(MenuFrame.Home);
            Menu.Pass(1000);
            Go();
            Assert.AreEqual(Words("arena.ranking.wins", ("wins", 2)), Menu.Part("Me").Text2);
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void OnlyAFew(int count)
        {
            Ranking.Fill(count, count);
            Go();
            Assert.AreEqual(Math.Min(3, count), Enumerable.Range(0, 3).Count(i => Menu.Has("First/" + i)));
            Assert.AreEqual(count - Math.Min(3, count), Rows().Count);
            Assert.AreEqual(count.ToString(), Mine());
            _app.Tap("Near/Open");
            Assert.AreEqual(count, Menu.Ids.Count(id => id.StartsWith("Around/", StringComparison.Ordinal) && id.EndsWith("/Row", StringComparison.Ordinal)));
        }

        /// <summary>The month ends while the page stands there: it asks by itself, some time within a minute, and once.</summary>
        [Test]
        public void TheSeasonEndsByItself()
        {
            Ranking.EndsAtMs = Menu.Server.TimeMs + (long)Menu.Time + 20_000;
            Go();
            var asked = Ranking.Asked.Count;
            Menu.Pass(17_000);
            Assert.AreEqual(asked, Ranking.Asked.Count);
            Ranking.Turn(10);
            // Nobody asks in the very second in which it ends, or all phones would.
            Menu.Pass(Ranking.EndsAtMs!.Value + 900 - Menu.Server.TimeMs - Menu.Time);
            Assert.AreEqual(asked, Ranking.Asked.Count);
            Ranking.EndsAtMs = null;
            Menu.Pass(200 + MenuDesk.DaySpread);
            Assert.AreEqual(asked + 1, Ranking.Asked.Count);
            StringAssert.Contains("January", Menu.Part("When").Text);
        }

        // ---- 5

        /// <summary>The longest names and numbers on every glass: each word in its place, no two places to tap on each other, and the list inside its board. It also writes the pieces for the preview.</summary>
        [Test]
        public void Pictures()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
                foreach (var wide in new[] { "", "-wide" })
                {
                    _app.Dispose();
                    _app = new ArenaApp(glass);
                    if (wide != "")
                    {
                        Ranking.Fill(1100, 1090);
                        Ranking.Now[0].Rating = 12_600;
                        foreach (var p in Ranking.Now) (p.Rating, p.Name) = (p.Rating + 10_000, "WWWWWWWWWWWW");
                    }
                    _app.Arena.Info.LastSeason = new ArenaSeasonResult { Year = 2026, Month = 11, League = ArenaLeague.Master, Gives = FakePlayer.Goods(("arena_medal", 900), ("crystals", 150)) };
                    _app.Go();
                    Look("Arena-page");
                    _app.Tap("Ranking");
                    Look("Ranking-page");
                    Menu.Scroll(ArenaRankingPage.FirstRow - 660 + 3 * ArenaRankingPage.Down);
                    Menu.Pass(200);
                    Look("Ranking-list");
                    _app.Tap("Near/Open");
                    Look("Ranking-near");
                    if (wide != "") continue;
                    _app.Tap("Close");
                    _app.Tap("Season/last");
                    Look("Ranking-last");
                    Ranking.Turn();
                    Menu.Desk.Go(MenuFrame.Home);
                    Menu.Pass(1000);
                    Go();
                    Look("Ranking-empty");
                    Menu.Hold = true;
                    _app.Tap("Season/last");
                    Look("Ranking-loading");
                    Menu.Hold = false;
                    Menu.Pass(1000);
                    Ranking.Last.Clear();
                    Again();
                    Look("Ranking-last-empty");
                    Menu.Desk.Go(MenuFrame.Home);
                    Menu.Pass(1000);
                    Ranking.Refuses = ArenaErrorCodes.Closed;
                    Go();
                    Menu.Pass(20_000);
                    _app.Tap("Close");
                    Look("Ranking-error");

                    void Look(string page)
                    {
                        if (wide == "" || page != "Arena-page") Menu.WritePieces(page + wide, name);
                        Fits(page + wide + " on " + name);
                    }
                }
        }

        private void Fits(string where)
        {
            var all = Menu.Pieces.ToList();
            all = all.Skip(all.FindLastIndex(p => p.Id == "Shade") + 1).ToList();
            foreach (var word in all.Where(p => p.Kind == PieceKind.Word && p.Text != "")) Assert.IsTrue(word.Text.Contains("\n") ? word.Text.Split('\n').All(l => Letters.Width(l, Menu.Look.Role(word.Role)) <= word.Box.Width) : Letters.Fit(word, Menu.Look), $"{word.Id} \"{word.Text}\" is wider than its place, {where}");
            if (all.FirstOrDefault(p => p.Id == "Board") is { } board && all.FirstOrDefault(p => p.Id.StartsWith("Row/", StringComparison.Ordinal)) is { } row) Assert.LessOrEqual(row.Window!.Value.Bottom, board.Box.Bottom, where);
            if (all.FirstOrDefault(p => p.Id == "Board") is { } over && all.FirstOrDefault(p => p.Id.StartsWith("Row/", StringComparison.Ordinal)) is { } first) Assert.Greater(first.Window!.Value.Y, over.Box.Y + 8, where);
            var hits = all.Where(p => p.Hit != null).Select(p => (p.Id, Hit: Seen(p))).Where(p => p.Hit.Height > 0).ToArray();
            foreach (var (one, a) in hits)
                foreach (var (other, b) in hits.Where(o => string.CompareOrdinal(one, o.Id) < 0))
                    Assert.IsTrue(a.Right <= b.X || b.Right <= a.X || a.Bottom <= b.Y || b.Bottom <= a.Y, $"{one} and {other} share a place to tap, {where}");

            static Box Seen(Piece p)
            {
                var hit = p.Hit!.Value;
                if (p.Window is not { } window) return hit;
                var top = Math.Max(hit.Y, window.Y);
                return new Box(hit.X, top, hit.Width, Math.Max(0, Math.Min(hit.Bottom, window.Bottom) - top));
            }
        }
    }
}
