using System;
using System.Collections.Generic;
using System.Linq;
using Game.ArenaScreens;
using Game.ArenaScreens.Tests;
using Game.Contracts;
using Game.Menu;
using Game.Menu.Tests;
using Game.MenuPages;
using Game.MenuPages.Tests;
using Game.Net.Tests;
using Game.Quests;
using Game.Quests.Tests;
using Game.RaidScreens;
using Game.RaidScreens.Tests;
using Game.RoomScreens;
using Game.RoomScreens.Tests;
using Game.UiKit;
using Game.UiKit.Tests;
using NUnit.Framework;

namespace Game.PlayerNameScreen.Tests
{
    /// <summary>Ticket T-175: a bad name is reported from every screen that shows it.</summary>
    public sealed class NameReportScreenTests
    {
        private const string Report = NameReport.Button, Yes = "Sure";

        /// <summary>The app shows it with a question mark for the sign that nobody sees. The server has to get it as it is.</summary>
        private const string Raw = "Bad\u200BBert", Shown = "Bad?Bert";

        /// <summary>The server's side of a report.</summary>
        private sealed class ReportCalls
        {
            public ReportCalls(FakePlayer player) => player.Server.Change<ReportNameRequest, NameReportedReply>("INameReportService/ReportName", r =>
            {
                Sent.Add((r.From, r.EntryId, r.Tag, r.Name));
                return Refuses == null ? new NameReportedReply { Done = true } : throw FakeServer.Refused(Refuses);
            });

            public string? Refuses { get; set; }

            public List<(NamePlace From, Guid Entry, int Tag, string Name)> Sent { get; } = new List<(NamePlace, Guid, int, string)>();
        }

        /// <summary>A place where somebody stands, from the moment at which one sees the name.</summary>
        private sealed class Stand : IDisposable
        {
            private readonly IDisposable[] _more;

            public Stand(PaperMenu menu, params IDisposable[] more) => (Menu, Calls, _more) = (menu, new ReportCalls(menu.Player), more);

            public PaperMenu Menu { get; }
            public ReportCalls Calls { get; }

            /// <summary>The part that opens the window with the button, or the button itself.</summary>
            public string Person { get; set; } = "";

            /// <summary>What the server has to get.</summary>
            public NamePlace From { get; set; }
            public Guid Entry { get; set; }
            public int Tag { get; set; }

            /// <summary>The call that brings the list with the name. Null: it comes by itself.</summary>
            public string? Asks { get; set; }

            /// <summary>The page itself has the button.</summary>
            public bool OnThePage => Person == "";

            public FakeRooms? Rooms { get; set; }

            /// <summary>Time for the whole app, with a room in it.</summary>
            public Action<float>? Passes { get; set; }

            public void Pass(float milliseconds)
            {
                if (Passes != null) Passes(milliseconds);
                else Menu.Pass(milliseconds);
            }

            public void Tap(params string[] ids)
            {
                foreach (var id in ids)
                {
                    Assert.IsTrue(Menu.Tap(id), id + " takes no tap; there are " + string.Join(", ", Menu.Ids));
                    Pass(1000);
                }
            }

            public void Dispose()
            {
                foreach (var one in _more) one.Dispose();
                Menu.Dispose();
            }
        }

        private static string Words(string id, params (string, object?)[] with) => PaperMenu.Words.Text(id, with);

        private static readonly Dictionary<string, Func<Glass, string, Stand>> Places = new Dictionary<string, Func<Glass, string, Stand>>
        {
            ["friend"] = (glass, name) => Friends(glass, name, "friends"),
            ["friend-waiting"] = (glass, name) => Friends(glass, name, "waiting"),
            ["friend-sent"] = (glass, name) => Friends(glass, name, "sent"),
            ["friend-met"] = (glass, name) => Friends(glass, name, "met"),
            ["friend-blocked"] = (glass, name) => Friends(glass, name, "blocked"),
            ["guild-member"] = (glass, name) => Guild(glass, name, "members"),
            ["guild-asking"] = (glass, name) => Guild(glass, name, "asking"),
            ["guild-invited"] = (glass, name) => Guild(glass, name, "invited"),
            ["room"] = (glass, name) => Room(glass, name, false),
            ["results"] = (glass, name) => Room(glass, name, true),
            ["raid"] = (glass, name) => Raid(glass, name, "top"),
            ["raid-friends"] = (glass, name) => Raid(glass, name, "friends"),
            ["arena"] = (glass, name) => Arena(glass, name, null),
            ["arena-no-tries"] = (glass, name) => Arena(glass, name, ArenaErrorCodes.NoTries),
            ["arena-no-defense"] = (glass, name) => Arena(glass, name, ArenaErrorCodes.NoDefense),
            ["arena-end"] = ArenaEnd,
            ["ranking-podium"] = (glass, name) => ArenaRanking(glass, name, 1, "First/1"),
            ["ranking"] = (glass, name) => ArenaRanking(glass, name, 3, "Row/0"),
            ["ranking-near"] = (glass, name) => ArenaRanking(glass, name, 37, "Around/1/Row", "Near/Open"),
        };

        private static IEnumerable<string> PlaceNames() => Places.Keys;

        private static Stand Friends(Glass glass, string name, string tab)
        {
            var menu = new PaperMenu(glass, MenuPagesPlaces.All().ToArray());
            menu.Player.WithMenuPages();
            var friends = menu.Player.WithSocial().Friends;
            var id = Guid.NewGuid();
            var later = menu.Server.TimeMs + 86_400_000 * 7;
            friends.Friends = new[] { new FriendInfo { Id = id, Name = name, Tag = 4242, Rank = 9 } };
            friends.Waiting = new[] { new WaitingInfo { Id = id, Name = name, Tag = 4242, Rank = 9 } };
            friends.Sent = new[] { new SentInfo { Id = id, Name = name, Tag = 4242, EndsAtMs = later } };
            friends.Met = new[] { new MetInfo { Id = id, Name = name, Tag = 4242, AtMs = menu.Server.TimeMs } };
            friends.Blocked = new[] { new BlockedInfo { Id = id, Name = name, Tag = 4242, AtMs = menu.Server.TimeMs } };
            var stand = new Stand(menu) { Person = "Person/0", From = NamePlace.Friends, Entry = id, Tag = 4242, Asks = "GetFriends" };
            menu.Start();
            menu.Desk.Go("Friends");
            stand.Pass(1000);
            stand.Tap("Lists/" + tab);
            return stand;
        }

        private static Stand Guild(Glass glass, string name, string tab)
        {
            var menu = new PaperMenu(glass, MenuPagesPlaces.All().ToArray());
            menu.Player.WithMenuPages();
            var social = menu.Player.WithSocial();
            var member = SocialCalls.Member(4242, GuildPlace.Member);
            member.Name = name;
            social.In(SocialCalls.Guild("Night Lanterns", false, 2), GuildPlace.Leader, member);
            var later = menu.Server.TimeMs + 86_400_000 * 7;
            social.Mine!.Asking = new[] { new GuildAskingInfo { Id = Guid.NewGuid(), Name = name, Tag = 4242, Rank = 20 } };
            social.Mine!.Invited = new[] { new GuildInvitedInfo { Id = Guid.NewGuid(), Name = name, Tag = 4242, EndsAtMs = later } };
            var at = Array.FindIndex(social.Mine!.Members, m => !m.IsMe);
            var stand = new Stand(menu)
            {
                Person = "Person/" + (tab == "members" ? at : 0),
                From = NamePlace.Guild,
                Entry = tab == "members" ? social.Mine!.Members[at].Id : tab == "asking" ? social.Mine!.Asking[0].Id : social.Mine!.Invited[0].Id,
                Tag = 4242,
                Asks = "GetGuild",
            };
            menu.Start();
            menu.Desk.Go("Guild");
            stand.Pass(1000);
            stand.Tap("Lists/" + tab);
            return stand;
        }

        private static Stand Room(Glass glass, string name, bool isOver)
        {
            var menu = new PaperMenu(glass, RoomPlaces.All().Concat(QuestPlaces.All()).ToArray());
            _ = new QuestCalls(menu.Player, PaperMenu.Config);
            menu.Player.Energy.Points = 100;
            var rooms = new FakeRooms(menu.Player, PaperMenu.Config);
            var stand = new Stand(menu, rooms) { Person = "Unit/1", From = NamePlace.Room, Tag = 222_222, Passes = Pass, Rooms = rooms };
            menu.Start();
            System.Threading.SynchronizationContext.SetSynchronizationContext(new InTurn()); // the menu puts the one from before back
            menu.Desk.Go(RoomPlaces.Room, QuestCalls.Giant);
            stand.Pass(1000);
            stand.Tap("Kind/friends");
            var room = rooms.Mine!;
            foreach (var tag in new[] { 222_222, 333_333 }) room.Sit(tag);
            room.Seats[1].Name = name;
            room.Moved();
            stand.Pass(1000);
            if (!isOver) return stand;
            foreach (var seat in room.Seats.Where(s => !s.IsPlayer)) room.Ready(seat, true);
            stand.Pass(1000);
            stand.Tap(MenuFrame.Main);
            stand.Pass(4500);
            var met = new MetInfo { Id = Guid.NewGuid(), Name = name, Tag = 222_222 };
            room.End(RoomOutcome.Won, new RoomReward { Outcome = RoomOutcome.Won, First = new FirstBattleInfo { People = new[] { met, new MetInfo { Id = Guid.NewGuid(), Tag = 333_333 } } } });
            stand.Pass(1000);
            (stand.Person, stand.From, stand.Entry, stand.Asks) = ("Met/0", NamePlace.Friends, met.Id, "GetLastRoomFight");
            return stand;

            void Pass(float milliseconds)
            {
                for (var left = milliseconds; left > .01f; left -= 50)
                {
                    rooms.Pass(Math.Min(50, left));
                    menu.Pass(Math.Min(50, left));
                }
            }
        }

        /// <summary>As in RoomScreenTests: whoever waits goes on here and at once.</summary>
        private sealed class InTurn : System.Threading.SynchronizationContext
        {
            public override void Post(System.Threading.SendOrPostCallback d, object? state) => d(state);
        }

        /// <summary>As the one of Unity: whatever comes back waits until this thread runs it.</summary>
        private sealed class NextPicture : System.Threading.SynchronizationContext
        {
            private readonly System.Collections.Concurrent.BlockingCollection<Action> _waits = new System.Collections.Concurrent.BlockingCollection<Action>();

            public override void Post(System.Threading.SendOrPostCallback d, object? state) => _waits.Add(() => d(state));

            public void RunUntil(Func<bool> isSo)
            {
                while (!isSo())
                {
                    Assert.IsTrue(_waits.TryTake(out var next, 30_000), "nothing came back");
                    next!();
                }
            }
        }

        private static Stand Raid(Glass glass, string name, string who)
        {
            var menu = new PaperMenu(glass, RoomPlaces.All().Concat(QuestPlaces.All()).Append(RaidPlaces.Raid()).ToArray());
            _ = new QuestCalls(menu.Player, PaperMenu.Config);
            var raid = new RaidCalls(menu.Player, PaperMenu.Config);
            var row = who == "top" ? raid.Wins.Top[1] : raid.Wins.Friends[0];
            row.Name = name;
            var stand = new Stand(menu, new FakeRooms(menu.Player, PaperMenu.Config)) { Person = who == "top" ? "Row/1" : "Row/0", From = NamePlace.WeeklyRaid, Tag = row.Tag, Asks = "GetWeeklyRaidRanking" };
            menu.Start();
            menu.Desk.Go(RaidPlaces.Id);
            stand.Pass(1000);
            if (who != "top") stand.Tap("Who/" + who);
            return stand;
        }

        private static Stand Arena(Glass glass, string name, string? refused)
        {
            var app = new ArenaApp(glass);
            var his = app.Arena.Info.Opponents[0];
            (his.Name, his.Tag) = (name, 4242);
            if (refused != null) app.Arena.Info.Refused = refused;
            if (refused == ArenaErrorCodes.NoTries) app.Arena.Info.Tries = 0;
            if (refused == ArenaErrorCodes.NoDefense) app.Arena.Info.Defense = Array.Empty<long>();
            var stand = new Stand(app.Menu, app) { Person = "Row/0", From = NamePlace.Arena, Entry = his.Id, Tag = 4242, Asks = "OpenArena" };
            app.Go();
            return stand;
        }

        private static Stand ArenaRanking(Glass glass, string name, int at, string person, params string[] way)
        {
            var app = new ArenaApp(glass);
            var his = app.Ranking.Now[at];
            (his.Name, his.Tag, his.IsHidden) = (name, 4242, false);
            var stand = new Stand(app.Menu, app) { Person = person, From = NamePlace.ArenaRanking, Tag = 4242, Asks = "GetArenaRanking" };
            app.Go();
            stand.Tap(way.Prepend("Ranking").ToArray());
            return stand;
        }

        private static Stand ArenaEnd(Glass glass, string name)
        {
            var app = new ArenaApp(glass);
            var his = app.Arena.Info.Opponents[0];
            (his.Name, his.Tag) = (name, 4242);
            var stand = new Stand(app.Menu, app) { From = NamePlace.Arena, Tag = 4242 };
            app.Begin();
            stand.Entry = app.Arena.Fight!.Token;
            app.ToTheEnd();
            return stand;
        }

        // ---- 1

        /// <summary>The person, the button, the yes. Then a thank you, and all is as before. What the server gets is what it sent.</summary>
        [TestCaseSource(nameof(PlaceNames))]
        public void FromEveryPlace(string place)
        {
            using var stand = Places[place](PaperMenu.Glasses[0].Glass, Raw);
            var menu = stand.Menu;
            var taps = new[] { stand.Person, Report, Yes }.Where(id => id != "").ToArray();
            Assert.LessOrEqual(taps.Length, 3);
            stand.Tap(taps.Take(taps.Length - 1).ToArray());
            Assert.AreEqual(Words("report.title"), menu.Part("Box").Text);
            StringAssert.StartsWith(Shown + " #" + PlayerNames.Digits(stand.Tag) + "\n", menu.Part("Box").Text2);
            Assert.IsEmpty(stand.Calls.Sent, "nothing is sent before the yes");
            stand.Tap(Yes);
            Assert.AreEqual((stand.From, stand.Entry, stand.Tag, Raw), stand.Calls.Sent.Single());
            Assert.AreEqual((Words("report.thanks"), Words("report.thanks_about")), (menu.Part("Box").Text, menu.Part("Box").Text2));
            stand.Tap("Close");
            Assert.IsNull(place == "results" || place == "ranking-near" ? null : menu.Desk.PopUp);
            Assert.IsTrue(menu.Has(stand.OnThePage || place == "arena" ? Report : stand.Person), "back where the name stood");
        }

        /// <summary>"Player" and a number are ours, so there is no button. All else that the window can do is still there.</summary>
        [TestCaseSource(nameof(PlaceNames))]
        public void NoButtonWithoutAName(string place)
        {
            using var stand = Places[place](PaperMenu.Glasses[0].Glass, "");
            if (!stand.OnThePage) stand.Menu.Tap(stand.Person);
            stand.Pass(1000);
            Assert.IsFalse(stand.Menu.Has(Report));
            if (place == "friend") Assert.IsTrue(stand.Menu.Has("Block"));
            if (place == "arena-no-tries") Assert.AreEqual(Words("refused." + ArenaErrorCodes.NoTries), stand.Menu.Part("Box").Text2);
        }

        /// <summary>The own row, whoever is hidden, and a team of ours have no button, whatever the server says they are called.</summary>
        [Test]
        public void NotForMyselfAndNotForOurs()
        {
            using (var stand = Raid(PaperMenu.Glasses[0].Glass, Raw, "friends"))
            {
                Assert.IsTrue(stand.Menu.Part("Row/1").Text == Words("raid.you"));
                Assert.IsFalse(stand.Menu.Tap("Row/1"));
                Assert.IsFalse(stand.Menu.Tap("Mine"));
                stand.Tap("Who/me");
                Assert.IsFalse(stand.Menu.Tap("Row/0"), "the own weeks");
            }
            using (var app = new ArenaApp())
            {
                var house = app.Arena.Info.Opponents.First(o => o.House != null);
                (house.Name, house.Tag) = (Raw, 0);
                app.Go();
                app.Tap("Row/" + Array.IndexOf(app.Arena.Info.Opponents, house));
                Assert.IsTrue(app.Menu.Has("Theirs/Name"));
                Assert.IsFalse(app.Menu.Has(Report));
            }
        }

        /// <summary>A second tap that was meant for something else, and the No.</summary>
        [Test]
        public void NothingIsSentByAccident()
        {
            using var stand = Friends(PaperMenu.Glasses[0].Glass, Raw, "friends");
            stand.Tap(stand.Person);
            Assert.IsTrue(stand.Menu.Tap(Report));
            stand.Pass(300);
            Assert.IsFalse(stand.Menu.Tap(Yes), "too soon to have read it");
            stand.Pass(1000);
            stand.Tap("Close");
            Assert.IsNull(stand.Menu.Desk.PopUp);
            Assert.IsEmpty(stand.Calls.Sent);
        }

        /// <summary>The others go on with the room meanwhile. After a fight the question stays, for it is not about the room.</summary>
        [Test]
        public void TheOthersMayGoOn()
        {
            using var stand = Room(PaperMenu.Glasses[0].Glass, Raw, true);
            stand.Tap(stand.Person, Report);
            stand.Rooms!.Mine!.Again();
            stand.Pass(1000);
            Assert.AreEqual(RoomStage.Lobby, stand.Rooms.Mine!.Stage);
            stand.Tap(Yes);
            Assert.AreEqual(1, stand.Calls.Sent.Count);
        }

        /// <summary>Everybody shall see the countdown, and the host may stop it: nothing lies over it.</summary>
        [Test]
        public void NothingLiesOverTheCountdown()
        {
            foreach (var taps in new[] { new[] { "Unit/1" }, new[] { "Unit/1", Report } })
            {
                using var stand = Room(PaperMenu.Glasses[0].Glass, Raw, false);
                stand.Tap(taps);
                Assert.IsNotNull(stand.Menu.Desk.PopUp);
                var room = stand.Rooms!.Mine!;
                foreach (var seat in room.Seats) room.Ready(seat, true);
                stand.Pass(500);
                Assert.AreEqual(RoomStage.Countdown, room.Stage);
                Assert.IsNull(stand.Menu.Desk.PopUp);
            }
        }

        /// <summary>No window opens over the countdown either: not by a tap on a seat, and not when the answer to a report comes only then. The line of the room says it.</summary>
        [Test]
        public void NothingOpensOverTheCountdown([Values(null, ErrorCodes.NotFound)] string? refuses)
        {
            using var stand = Room(PaperMenu.Glasses[0].Glass, Raw, false);
            var room = stand.Rooms!.Mine!;
            stand.Calls.Refuses = refuses;
            stand.Tap("Unit/1", Report);
            // The answer is on its way. It comes back on this thread, as in Unity: nobody else may touch the page meanwhile.
            var (late, slow) = (new System.Threading.Tasks.TaskCompletionSource<bool>(), stand.Menu.Server.Slow);
            stand.Menu.Server.Slow = () => late.Task;
            var unity = new NextPicture();
            System.Threading.SynchronizationContext.SetSynchronizationContext(unity);
            Assert.IsTrue(stand.Menu.Tap(Yes));
            foreach (var seat in room.Seats) room.Ready(seat, true);
            stand.Pass(500);
            Assert.AreEqual(RoomStage.Countdown, room.Stage);
            stand.Menu.Server.Slow = slow;
            Assert.IsTrue(stand.Menu.Desk.Busy);
            late.SetResult(true);
            unity.RunUntil(() => !stand.Menu.Desk.Busy);
            stand.Pass(500);
            Assert.AreEqual(1, stand.Calls.Sent.Count);
            Assert.AreEqual(RoomStage.Countdown, room.Stage);
            Assert.IsNull(stand.Menu.Desk.PopUp);
            var line = stand.Menu.Pieces.Single(p => p.Kind == PieceKind.Word && p.Text == Words(refuses == null ? "report.thanks_about" : "menu.refused_title"));
            Assert.IsTrue(Letters.Fit(line, stand.Menu.Look));
            stand.Menu.Tap("Unit/1");
            stand.Pass(100);
            Assert.IsNull(stand.Menu.Desk.PopUp, "the window about somebody");
        }

        /// <summary>The thank you that is there already goes when the countdown begins, and so does the word that the name is gone.</summary>
        [Test]
        public void TheThankYouMakesRoom([Values(null, ErrorCodes.NotFound)] string? refuses)
        {
            using var stand = Room(PaperMenu.Glasses[0].Glass, Raw, false);
            var room = stand.Rooms!.Mine!;
            stand.Calls.Refuses = refuses;
            stand.Tap("Unit/1", Report, Yes);
            Assert.IsInstanceOf<MessagePopUp>(stand.Menu.Desk.PopUp);
            foreach (var seat in room.Seats) room.Ready(seat, true);
            stand.Pass(500);
            Assert.AreEqual(RoomStage.Countdown, room.Stage);
            Assert.IsNull(stand.Menu.Desk.PopUp);
        }

        /// <summary>Without a defense team the window about somebody has the way to one as well. Somebody without a name, and a team of ours, lead there at once, as before.</summary>
        [Test]
        public void WithoutADefenseBothCanBeDone()
        {
            using var stand = Arena(PaperMenu.Glasses[0].Glass, Raw, ArenaErrorCodes.NoDefense);
            stand.Tap(stand.Person);
            Assert.AreEqual(Words("refused." + ArenaErrorCodes.NoDefense), stand.Menu.Part("Words").Text);
            stand.Tap("Defend");
            Assert.IsInstanceOf<UnitsPopUp>(stand.Menu.Desk.PopUp);

            using var nameless = Arena(PaperMenu.Glasses[0].Glass, "", ArenaErrorCodes.NoDefense);
            nameless.Tap(nameless.Person);
            Assert.IsInstanceOf<UnitsPopUp>(nameless.Menu.Desk.PopUp);
        }

        // ---- 2

        private static IEnumerable<string> Codes() => typeof(NameReportsErrorCodes).GetFields().Select(f => (string)f.GetRawConstantValue()!).Append(PrivacyErrorCodes.Closed);

        [TestCaseSource(nameof(Codes))]
        public void EveryRefusalIsTold(string code)
        {
            Assert.IsTrue(PaperMenu.Words.HasText("refused." + code), "no words for " + code);
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                using var stand = Friends(glass, Raw, "friends");
                stand.Calls.Refuses = code;
                stand.Tap(stand.Person, Report, Yes);
                Assert.AreEqual((Words("menu.refused_title"), Words("refused." + code)), (stand.Menu.Part("Box").Text, stand.Menu.Part("Box").Text2));
                Fits(stand.Menu, name);
                stand.Tap("Close");
                Assert.IsNull(stand.Menu.Desk.PopUp, "said once");
            }
        }

        /// <summary>The name is not there any more: that is said, and the list is asked for again.</summary>
        [TestCaseSource(nameof(PlaceNames))]
        public void ANameThatIsGoneLoadsTheListAgain(string place)
        {
            using var stand = Places[place](PaperMenu.Glasses[0].Glass, Raw);
            stand.Calls.Refuses = ErrorCodes.NotFound;
            if (!stand.OnThePage) stand.Tap(stand.Person);
            stand.Tap(Report);
            var asked = Asked();
            stand.Tap(Yes);
            Assert.AreEqual(Words("report.gone"), stand.Menu.Part("Box").Text2);
            if (stand.Asks != null) Assert.Greater(Asked(), asked, "the list was not asked for");
            stand.Tap("Close");
            Assert.IsFalse(stand.Menu.Desk.PopUp is MessagePopUp, "said once");
            if (place == "arena") Assert.IsInstanceOf<ArenaPage>(stand.Menu.Desk.Page);

            int Asked() => stand.Menu.Server.Calls.Count(c => c == stand.Asks);
        }

        /// <summary>The results have the names of now after that.</summary>
        [Test]
        public void TheResultsSayTheNewName()
        {
            using var stand = Room(PaperMenu.Glasses[0].Glass, Raw, true);
            Assert.AreEqual(Shown, stand.Menu.Part("Met/0/Name").Text);
            var last = new RoomReward { Outcome = RoomOutcome.Won, First = new FirstBattleInfo { People = new[] { new MetInfo { Id = stand.Entry, Name = "Kindbert", Tag = 222_222 } } } };
            stand.Rooms!.Last = new LastRoomFight { Fight = stand.Rooms.Mine!.Fight, Outcome = RoomOutcome.Won, Reward = last };
            stand.Calls.Refuses = ErrorCodes.NotFound;
            stand.Tap(stand.Person, Report, Yes, "Close");
            Assert.AreEqual("Kindbert", stand.Menu.Part("Met/0/Name").Text);
        }

        /// <summary>No network: Retry sends the very same report.</summary>
        [Test]
        public void NoAnswerIsAskedAgain()
        {
            using var stand = Friends(PaperMenu.Glasses[0].Glass, Raw, "friends");
            stand.Tap(stand.Person, Report);
            stand.Menu.Server.Offline = true;
            stand.Tap(Yes);
            stand.Pass(20_000);
            stand.Menu.Server.Offline = false;
            stand.Tap("Yes");
            stand.Pass(3000);
            Assert.AreEqual(1, stand.Calls.Sent.Count);
            Assert.AreEqual(Words("report.thanks"), stand.Menu.Part("Box").Text);
        }

        // ---- How it looks

        [Test]
        public void TheWordsFitAndThePreview()
        {
            foreach (var (glassName, glass) in PaperMenu.Glasses)
                foreach (var name in new[] { "WWWWWWWWWWWW", "Luna" })
                    foreach (var (place, open) in Places)
                    {
                        using var stand = open(glass, name);
                        var where = place + " with " + name + " on " + glassName;
                        var wide = name == "Luna" ? "" : "-wide";
                        if (!stand.OnThePage)
                        {
                            stand.Menu.WritePieces("Report-" + place + "-page" + wide, glassName);
                            stand.Tap(stand.Person);
                        }
                        stand.Menu.WritePieces("Report-" + place + wide, glassName);
                        Fits(stand.Menu, where);
                        stand.Tap(Report);
                        Fits(stand.Menu, where + ", the question");
                        if (place == "friend") stand.Menu.WritePieces("Report-question" + wide, glassName);
                        stand.Tap(Yes);
                        Fits(stand.Menu, where + ", thank you");
                        if (place == "friend") stand.Menu.WritePieces("Report-thanks" + wide, glassName);
                    }
        }

        /// <summary>Every word of the window in front, and of our button wherever it stands.</summary>
        private static void Fits(PaperMenu menu, string where)
        {
            var all = menu.Pieces.ToList();
            var front = all.Skip(all.FindLastIndex(p => p.Id == "Shade") + 1);
            var words = front.Where(p => p.Kind == PieceKind.Word && p.Text != "" && (menu.Desk.PopUp != null || p.Id.StartsWith(Report, StringComparison.Ordinal))).ToArray();
            Assert.IsNotEmpty(words, where);
            foreach (var p in words) Assert.IsTrue(Letters.Fit(p, menu.Look), p.Id + " with " + p.Text + ", " + where);
        }
    }
}
