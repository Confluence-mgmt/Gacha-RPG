using System;
using System.Linq;
using Game.Contracts;
using Game.Menu;
using Game.Menu.Tests;
using Game.Net.Tests;
using Game.UiKit;
using Game.UiKit.Tests;
using NUnit.Framework;

namespace Game.ArenaScreens.Tests
{
    /// <summary>The Arena: its page, the teams before the fight, the entrance, and the way back with the medals.</summary>
    public sealed class ArenaScreenTests
    {
        private ArenaApp _app = null!;

        [SetUp]
        public void Open() => _app = new ArenaApp();

        [TearDown]
        public void Close() => _app.Dispose();

        private ArenaCalls Arena => _app.Arena;
        private PaperMenu Menu => _app.Menu;
        private static string Words(string id, params (string, object?)[] with) => PaperMenu.Words.Text(id, with);

        /// <summary>Opponents, teams, entrance, fight, medals, shop.</summary>
        [Test]
        public void TheWholeWay()
        {
            _app.Go();
            Assert.IsInstanceOf<ArenaPage>(_app.Page);
            var his = Arena.Info.Opponents[1];
            StringAssert.Contains("64,050", Menu.Part("Row/1/Power").Text);
            _app.Tap("Row/1");
            Assert.IsInstanceOf<ArenaTeamPage>(_app.Page);
            Assert.IsFalse(UiKit.Parts.Answers(Menu.Part("Theirs/0")), "T-234: the others only show");
            Assert.IsTrue(UiKit.Parts.Answers(Menu.Part("Mine/0")), "the own ones lead to the choice");
            Assert.IsTrue(Menu.Has("Theirs/3") && Menu.Has("Mine/2"));

            _app.Tap(MenuFrame.Main, 300);
            Assert.AreEqual(his.Id, Arena.Started.Single().OpponentId);
            CollectionAssert.IsEmpty(Arena.Started[0].Auto, "auto as each unit comes");
            Assert.Less(Menu.Place("Theirs/0").X, 0, "they still come in");
            Assert.IsNull(_app.Order, "first both teams stand there");
            Menu.Pass(300);
            Assert.AreEqual(5, Menu.Place("Theirs/0").X, 1);
            Assert.AreEqual(5, Menu.Place("Mine/0").X, 1);
            Menu.Pass(EntrancePopUp.StandsMs);
            _app.Scene();
            _app.ToTheEnd();

            Assert.IsInstanceOf<ArenaEndPage>(_app.Page);
            Assert.IsTrue(Menu.Has("Mine/0"));
            Assert.IsFalse(UiKit.Parts.Answers(Menu.Part("Mine/0")), "T-234: here a hero only shows");
            Assert.IsTrue(Arena.Finished.Single().Won);
            Assert.AreEqual("1.0", Arena.Finished[0].AppVersion, "only what the server takes");
            Assert.AreEqual(Words("arena.won"), Menu.Part("Head").Text);
            StringAssert.Contains("5", Menu.Part("Got/arena_medal").Text);
            Assert.AreEqual(Words("arena.new_rank", ("rank", "D")), Menu.Part("Stand").Text);
            CollectionAssert.IsEmpty(_app.Kept, "the server has it");

            _app.Tap(MenuFrame.Main);
            Assert.IsInstanceOf<ArenaPage>(_app.Page);
            StringAssert.Contains("145", Menu.Part("Shop").Text);
            Assert.AreEqual(Things.Icon("arena_medal"), Menu.Part("Shop").Icon, "the star is the Echo Token");
            Assert.IsTrue(Menu.Has("None"), "the list is used up");
            _app.Tap("Find");
            Assert.AreEqual(1, Arena.Found);
            Assert.IsTrue(Menu.Has("Row/4"));
            Assert.AreEqual(State.Disabled, Menu.Part("Find").State);
            _app.Tap("Shop");
            Assert.AreEqual("sh_arena", _app.Page!.With);
            Assert.IsTrue(PaperMenu.Config.Tables.ShopRowTable.All.Any(s => s.Id == "sh_arena"));
            CollectionAssert.IsEmpty(_app.Reports);
        }

        /// <summary>Where the recording has it (README.md): what hangs at the top 140 lower for our higher glass, what stands at the foot as far from the bottom.</summary>
        [Test]
        public void Page()
        {
            _app.Go();
            foreach (var (id, x, y, width) in new[] { ("League/Sign", 47f, 492f, 150f), ("League", 216, 492, 816), ("Progress", 216, 572, 816), ("Defense", 47, 786, 986), ("Row/0", 47, 1040, 986), ("Row/1", 47, 1244, 986) })
            {
                var at = Menu.Place(id);
                Assert.AreEqual(x, at.X, 1, id);
                Assert.AreEqual(y, at.Y, 1, id);
                Assert.AreEqual(width, at.Width, 1, id);
            }
            Assert.AreEqual(4, Menu.Part("Tries").Count);
            Assert.AreEqual(5, Menu.Part("Tries").Max);
            Assert.AreEqual(Words("arena.house"), Menu.Part("Row/4/Name").Text);
            Assert.AreEqual(Words("arena.opponent"), Menu.Part("Row/0/Name").Text);
            StringAssert.Contains("4", Menu.Part("Row/4/Gives").Text);
            StringAssert.Contains("5", Menu.Part("Row/0/Gives").Text);
            Assert.AreEqual(Words("arena.league.fighter", ("rank", "E")), Menu.Part("League").Text);
            foreach (var id in new[] { "Rewards", "Shop" }) Assert.LessOrEqual(Menu.Place(id).Bottom, Menu.Place("Tabs/Home").Y, id);
            Assert.LessOrEqual(Menu.Place("Back").Right, Menu.Place("Rewards").X);
        }

        /// <summary>What a Beginner and a Master see instead of badges.</summary>
        [Test]
        public void EachClassHasItsWay()
        {
            (Arena.Info.League, Arena.Info.Rank, Arena.Info.Wins, Arena.Info.WinsNeeded) = (ArenaLeague.Beginner, "", 7, 10);
            _app.Go();
            Assert.AreEqual(.7f, Menu.Part("Progress").Value, .01f);
            Assert.AreEqual(Words("arena.league.beginner"), Menu.Part("League").Text);
            (Arena.Info.League, Arena.Info.Rating) = (ArenaLeague.Master, 1532);
            Arena.Info.Opponents[0].Rating = 1540;
            Menu.Desk.Go(MenuFrame.Home);
            Menu.Pass(1000);
            _app.Go();
            StringAssert.Contains("1,532", Menu.Part("Progress").Text);
            StringAssert.Contains("1,540", Menu.Part("Row/0/Gives").Text);
            _app.Begin();
            _app.ToTheEnd();
            Assert.AreEqual(Words("arena.rating_moved", ("rating", "1,548"), ("moved", "+16")), Menu.Part("Stand").Text2);
        }

        /// <summary>Why no fight can begin is known before: a tap says it, or leads to what is missing.</summary>
        [Test]
        public void WhyNoFightCanBegin()
        {
            Arena.Info.Refused = ArenaErrorCodes.NoTries;
            _app.Go();
            Assert.AreEqual("off", Menu.Part("Row/0").Tint);
            _app.Tap("Row/0");
            Assert.AreEqual(Words("refused.arena_no_tries"), Menu.Part("Box").Text2);
            _app.Tap("Close");
            (Arena.Info.Refused, Arena.Info.Defense) = (ArenaErrorCodes.NoDefense, Array.Empty<long>());
            Menu.Desk.Load(_app.Page!);
            Menu.Pass(1000);
            Assert.AreEqual(Words("arena.defense_none"), Menu.Part("Defense").Text);
            _app.Tap("Row/0");
            Assert.IsNotNull(Menu.Desk.PopUp, "the window to choose a team");
            Assert.IsInstanceOf<ArenaPage>(_app.Page);
        }

        /// <summary>Every code that the Arena refuses with has words of its own.</summary>
        [Test]
        public void EveryRefusalHasWords() => CollectionAssert.IsEmpty(typeof(ArenaErrorCodes).GetFields().Select(f => (string)f.GetValue(null)!).Where(code => !PaperMenu.Words.HasText("refused." + code)));

        [Test]
        public void TheDefenseIsChosen()
        {
            _app.Go();
            _app.Tap("Defense");
            Assert.AreEqual(State.Disabled, Menu.Part("Take").State, "he has a fourth kind");
            _app.Tap("Unit/3");
            _app.Tap("Take");
            Assert.AreEqual(4, Arena.Defended.Single().Units.Length);
            Assert.AreEqual(1, Arena.Defended.Count);
            StringAssert.Contains("70,000", Menu.Part("Defense").Text2);
        }

        /// <summary>The list was another one by now. The refusal brings the new one, and the page of the old opponent goes.</summary>
        [Test]
        public void AnOpponentWhoIsGone()
        {
            _app.Go();
            _app.Tap("Row/0");
            Arena.List();
            _app.Tap(MenuFrame.Main);
            Assert.AreEqual(Words("refused.arena_not_offered"), Menu.Part("Box").Text2);
            _app.Tap("Close");
            Assert.IsInstanceOf<ArenaPage>(_app.Page);
            Assert.AreEqual(Arena.Info.Opponents[0].Power, 61_300);
            Assert.IsNull(_app.Order);
        }

        /// <summary>Without the tick nothing happens by itself: each way of each unit is off.</summary>
        [Test]
        public void WithoutAuto()
        {
            _app.Go();
            _app.Tap("Row/0");
            _app.Tap("Auto");
            _app.Tap(MenuFrame.Main);
            Assert.IsTrue(Arena.Started[0].Auto.Length == Arena.Started[0].Units.Length && Arena.Started[0].Auto.All(a => a!.Modes.Length == 5 && a.Modes.All(m => m == (int)Sim.AutoMode.Off)));
            Quests.QuestPlaces.ChoiceOf(Menu.Desk).Auto = true;
        }

        /// <summary>The clock of the server says when something comes. Each time is asked for once, and never with every picture.</summary>
        [Test]
        public void ItAsksAgainWhenATryComesBack()
        {
            Arena.Info.NextTryAtMs = Menu.Server.TimeMs + (long)Menu.Time + 5000;
            _app.Go();
            var before = Arena.Opened.Count;
            Menu.Pass(3000);
            Assert.AreEqual(before, Arena.Opened.Count);
            Arena.Info.Tries = 5;
            Menu.Pass(3000);
            Assert.AreEqual(before + 1, Arena.Opened.Count);
            Assert.AreEqual(5, Menu.Part("Tries").Count);
            Menu.Pass(60_000);
            Assert.AreEqual(before + 1, Arena.Opened.Count, "once");
        }

        /// <summary>Also when a fight runs out, when the season ends, and after ten minutes in any case. Not all phones ask in the same second after a season.</summary>
        [Test]
        public void ItAsksAgainWhenSomethingEnds([Values("fight", "season", "")] string what)
        {
            var at = Menu.Server.TimeMs + (long)Menu.Time + 20_000;
            Arena.Info.NextTryAtMs = 0;
            if (what == "fight") (Arena.Info.FightEndsAtMs, Arena.Info.Refused) = (at, ArenaErrorCodes.FightOpen);
            if (what == "season") Arena.Info.SeasonEndsAtMs = at;
            _app.Go();
            var before = Arena.Opened.Count;
            Menu.Pass(18_000);
            Assert.AreEqual(before, Arena.Opened.Count);
            if (what == "fight") (Arena.Info.FightEndsAtMs, Arena.Info.Refused) = (null, null);
            if (what == "season") Arena.Info.SeasonEndsAtMs += 30 * 86_400_000L;
            Menu.Pass(what == "fight" ? 3000 : what == "season" ? 2000 + MenuDesk.DaySpread : ArenaPage.AgainMs - 25_000);
            Assert.AreEqual(before + (what == "" ? 0 : 1), Arena.Opened.Count);
            if (what == "") Menu.Pass(10_000);
            Assert.AreEqual(before + 1, Arena.Opened.Count);
        }

        /// <summary>The server was updated and this app was not: no try is taken, and the list stays.</summary>
        [Test]
        public void AnOldAppIsToldToUpdate()
        {
            _app.Go();
            _app.Tap("Row/0");
            var (tries, list) = (Arena.Info.Tries, Arena.Info.Opponents.Length);
            Arena.SimVersion++;
            _app.Tap(MenuFrame.Main);
            Assert.AreEqual((Words("update_required.title"), Words("update_required.body")), (Menu.Part("Box").Text, Menu.Part("Box").Text2));
            _app.Tap("Close");
            Assert.IsInstanceOf<ArenaTeamPage>(_app.Page);
            Assert.AreEqual((tries, list), (Arena.Info.Tries, Arena.Info.Opponents.Length));
        }

        /// <summary>The server plays with newer numbers than this page has asked for: it says so, and the next tap asks for them first.</summary>
        [Test]
        public void TheNumbersHaveChanged()
        {
            _app.Go();
            _app.Tap("Row/0");
            Arena.StartRefused = BattleErrorCodes.OtherConfig;
            _app.Tap(MenuFrame.Main);
            Assert.AreEqual(Words("refused." + BattleErrorCodes.OtherConfig), Menu.Part("Box").Text2);
            _app.Tap("Close");
            Assert.IsInstanceOf<ArenaTeamPage>(_app.Page);
            Arena.StartRefused = null;
            int Asked() => Menu.Server.Arrived.Count(a => a.Call.EndsWith("/GetConfigVersion", StringComparison.Ordinal));
            var before = Asked();
            _app.Tap(MenuFrame.Main);
            Assert.AreEqual(before + 1, Asked());
            Assert.AreEqual(1, Arena.Started.Count, "not with the old numbers");
            _app.Tap(MenuFrame.Main, 300);
            Assert.IsTrue(Menu.Has("Anywhere"));
        }

        /// <summary>
        /// What tools/ui finds in the pictures of Unity, found here: words stay in their own box and on the one that they lie on, no two tap areas
        /// share anything, and a list ends inside its board.
        /// </summary>
        [Test]
        public void NothingLiesOnAnother()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                _app.Dispose();
                _app = new ArenaApp(glass);
                _app.Go();
                Check(name + ", page");
                var board = Menu.Pieces.First(p => p.Id == "Board").Box;
                foreach (var p in Menu.Pieces.Where(p => p.Id.StartsWith("Row/", StringComparison.Ordinal))) Assert.LessOrEqual(p.Window!.Value.Bottom, board.Bottom, "the list on " + name);
                _app.Tap("Row/1");
                Check(name + ", teams");
            }

            void Check(string where)
            {
                var all = Menu.Pieces.ToArray();
                foreach (var word in all.Where(p => p.Kind == PieceKind.Word && p.Text != ""))
                {
                    var high = Menu.Look.Role(word.Role).Size * 1.2f;
                    Assert.IsTrue(Letters.Fit(word, Menu.Look), $"{word.Id} \"{word.Text}\" is wider than its place, {where}");
                    // A bar keeps its words above it.
                    foreach (var bar in all.Where(p => p.Counts == "box" && word.Id == p.Id + "/Name" && p.Box.Y >= word.Box.Bottom))
                        Assert.LessOrEqual(word.Box.MiddleY + (high / 2), bar.Box.Y, $"{word.Id} \"{word.Text}\" hangs into its bar, {where}");
                }
                var hits = all.Where(p => p.Hit != null && p.Counts != "scrim").Select(p => (p.Id, Hit: Seen(p))).Where(p => p.Hit.Width > 0 && p.Hit.Height > 0).ToArray();
                foreach (var (one, a) in hits)
                    foreach (var (other, b) in hits.Where(o => string.CompareOrdinal(one, o.Id) < 0))
                        Assert.IsTrue(a.Right <= b.X || b.Right <= a.X || a.Bottom <= b.Y || b.Bottom <= a.Y, $"{one} and {other} share a place to tap, {where}");
            }

            static Box Seen(Piece p)
            {
                var hit = p.Hit!.Value;
                if (p.Window is not { } window) return hit;
                float top = Math.Max(hit.Y, window.Y), end = Math.Min(hit.Bottom, window.Bottom);
                return new Box(hit.X, top, hit.Width, Math.Max(0, end - top));
            }
        }

        /// <summary>Every name of a unit stays on its card, in the letters that the card chose for it.</summary>
        [Test]
        public void NamesStayOnTheirCards()
        {
            var units = PaperMenu.Config.Tables.UnitTable.All.Select(u => u.Id).ToArray();
            for (var i = 0; i < units.Length; i += 4)
            {
                foreach (var o in Arena.Info.Opponents) o.Units = units.Skip(i).Take(4).ToArray();
                _app.Go();
                _app.Tap("Row/0");
                var words = Menu.Pieces.Where(p => p.Kind == PieceKind.Word && p.Id.StartsWith("Theirs/", StringComparison.Ordinal) && p.Id.EndsWith("/Band/Level", StringComparison.Ordinal)).ToArray();
                Assert.AreEqual(Math.Min(4, units.Length - i), words.Length);
                foreach (var p in words) Assert.IsTrue(Letters.Fit(p, Menu.Look), p.Text + " as " + p.Role);
                Menu.Desk.Go(MenuFrame.Home);
                Menu.Pass(1000);
            }
        }

        /// <summary>The answer is lost. Whatever it settled must not be settled a second time under another name.</summary>
        [Test]
        public void TheSameQuestionUntilAnAnswer()
        {
            for (var i = 0; i < 4; i++) Menu.Server.Accidents.Enqueue(FakeServer.Accident.LostAnswer);
            Menu.Desk.Go(ArenaPlaces.Id);
            Menu.Pass(20_000);
            _app.Tap("Yes"); // the page asks once more
            var sent = Menu.Server.Arrived.Where(a => a.Call.EndsWith("/OpenArena", StringComparison.Ordinal)).Select(a => MessagePack.MessagePackSerializer.Deserialize<OpenArenaRequest>(a.Bytes).RequestId).ToArray();
            Assert.Greater(sent.Length, 2);
            Assert.AreEqual(1, sent.Take(sent.Length - 1).Distinct().Count());
            Assert.AreNotEqual(sent[0], sent.Last(), "an answer that is so old says how it was, so one more asks how it is");
        }

        /// <summary>A fight that ran out is told once, with what it took.</summary>
        [Test]
        public void AFightThatRanOut()
        {
            Arena.Expired = new ArenaExpired { Token = Guid.NewGuid(), RatingMoved = -12 };
            _app.Go();
            StringAssert.Contains("-12", Menu.Part("Box").Text2);
            _app.Tap("Close");
            Menu.Pass(1000);
            Assert.IsFalse(Menu.Has("Box"));
        }

        /// <summary>A Master waits for the table of the season.</summary>
        [Test]
        public void TheSeasonTurns()
        {
            (Arena.Info.SeasonTurns, Arena.Info.Refused, Arena.Info.Opponents) = (true, ArenaErrorCodes.SeasonTurns, Array.Empty<ArenaOpponent>());
            _app.Go();
            Assert.AreEqual(Words("arena.season_over"), Menu.Part("None").Text);
            Assert.IsFalse(Menu.Has("Find"));
            var before = Arena.Opened.Count;
            Menu.Pass(ArenaPage.TurnsMs + 1000);
            Assert.AreEqual(before + 1, Arena.Opened.Count);
        }

        [Test]
        public void Rewards()
        {
            Arena.Info.LastSeason = new ArenaSeasonResult { Year = 2026, Month = 11, League = ArenaLeague.Fighter, Rank = "f", Gives = FakePlayer.Goods(("arena_medal", 140)) };
            _app.Go();
            _app.Tap("Rewards");
            StringAssert.Contains("140", Menu.Part("Line/0").Text2);
            StringAssert.Contains("5", Menu.Part("Line/1").Text2);
            StringAssert.Contains("D", Menu.Part("Line/3").Text, "the next rank");
            _app.Tap("Close");
            Assert.IsFalse(Menu.Has("Line/0"));
        }

        /// <summary>Writes the pieces for the preview, on a tall phone, a small one and a tablet. What takes a tap lies over nothing else that does.</summary>
        [Test]
        public void Pictures()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                _app.Dispose();
                _app = new ArenaApp(glass);
                void Look(string page)
                {
                    Menu.WritePieces("Arena-" + page, name);
                    var hits = Menu.Ids.Where(id => id is "Rewards" or "Shop" or "Back" or "Defense" or "Find" or "Change" or "Auto" or "Main" or "Later").Distinct().Where(id => Menu.Desk.PopUp == null).ToArray();
                    foreach (var one in hits)
                        foreach (var other in hits.Where(o => string.CompareOrdinal(one, o) < 0))
                        {
                            var (a, b) = (Menu.Place(one), Menu.Place(other));
                            Assert.IsTrue(a.Right <= b.X + 1 || b.Right <= a.X + 1 || a.Bottom <= b.Y + 1 || b.Bottom <= a.Y + 1, one + " and " + other + " on " + name + ", " + page);
                        }
                }
                _app.Go();
                Look("page");
                _app.Tap("Rewards");
                Look("rewards");
                _app.Tap("Close");
                _app.Tap("Row/1");
                Look("teams");
                _app.Tap(MenuFrame.Main, 1000);
                Look("entrance");
                Menu.Pass(EntrancePopUp.StandsMs);
                _app.Scene();
                _app.Play(50);
                Menu.Desk.End();
                _app.Back();
                Look("open");
                _app.ToTheEnd();
                Look("won");
            }
        }
    }
}
