using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.App;
using Game.BattleView;
using Game.Contracts;
using Game.Menu;
using Game.Menu.Tests;
using Game.Net.Tests;
using Game.Quests;
using Game.Quests.Tests;
using Game.Sim;
using Game.UiKit;
using NUnit.Framework;

namespace Game.Results.Tests
{
    /// <summary>Fights that follow each other by themselves, with the real sim, the real net code and nobody at the glass. No Unity.</summary>
    public sealed class ByItselfTests
    {
        private const string Easy = "s1_3", After = "s1_4", Last = "s1_10";

        private PaperMenu _menu = null!;
        private QuestCalls _quests = null!;
        private ResultCalls _calls = null!;
        private FightOrder? _order;
        private string _folder = "";
        private readonly List<bool> _awake = new List<bool>();
        private Action _putBack = null!;

        [SetUp]
        public void SetUp()
        {
            _folder = Path.Combine(Path.GetTempPath(), "by-itself-" + Guid.NewGuid().ToString("N"));
            _menu = new PaperMenu(ScreenshotTests.Everything());
            _quests = new QuestCalls(_menu.Player, PaperMenu.Config);
            _calls = new ResultCalls(_menu.Player, _quests, PaperMenu.Config);
            _menu.Player.Energy.Points = 100;
            var before = (QuestFight.Open, QuestFight.Result, QuestFight.GoOn, QuestFight.Over, MenuPlaces.First, AfterTheFight.Keeper, Runs: ByItself.Keeper, ByItself.Awake);
            _putBack = () =>
            {
                (QuestFight.Open, QuestFight.Result, QuestFight.GoOn, QuestFight.Over) = (before.Open, before.Result, before.GoOn, before.Over);
                (MenuPlaces.First, AfterTheFight.Keeper, ByItself.Keeper, ByItself.Awake) = (before.First, before.Keeper, before.Runs, before.Awake);
            };
            QuestFight.Open = order =>
            {
                _order = order;
                return true;
            };
            (QuestFight.GoOn, QuestFight.Over) = (null, null);
            QuestFight.Result = AfterTheFight.Waiting;
            MenuPlaces.First = AfterTheFight.First;
            ByItself.Awake = _awake.Add;
            _awake.Clear();
            _order = null;
            NewApp();
        }

        [TearDown]
        public void TearDown()
        {
            _putBack(); // in Unity the scene tests need the real ones
            SignIn.Leave();
            _menu.Dispose();
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        /// <summary>Again or on to the next, how often, and what it costs, before the fight and after it.</summary>
        [Test]
        public void TheChoice()
        {
            Prepare(Easy);
            Tap("Keep");
            Assert.AreEqual(State.Selected, _menu.Part("Go/again").State);
            Assert.AreEqual(Name(Easy), _menu.Part("Way").Text);
            Assert.AreEqual("25", _menu.Part("Price").Text, "five times 5");
            Assert.AreEqual("100", _menu.Part("Held").Text);
            Assert.IsFalse(_menu.Has("Enough"));
            Tap("Many/3");
            Assert.AreEqual("15", _menu.Part("Price").Text);

            // Without a limit there is a price for each, and how far the energy goes.
            Tap("Many/0");
            Assert.AreEqual(PaperMenu.Words.Text(Quests.TextIds.KeepCostEach), _menu.Part("Price/Word").Text);
            Assert.AreEqual("5", _menu.Part("Price").Text);
            Assert.AreEqual("Enough for now: 20", _menu.Part("Enough").Text);

            // On to the next: up to the end of the chapter and not further, each stage with its own price.
            Tap("Go/next");
            var way = PaperMenu.Config.Tables.StageTable.All.Where(s => s.Story is { Chapter: 1, HardOf: null } story && story.Number >= 3).OrderBy(s => s.Story!.Number).ToArray();
            Assert.AreEqual(8, way.Length);
            Assert.AreEqual(Name(Easy) + " to " + Name(Last), _menu.Part("Way").Text);
            Assert.AreEqual(way.Sum(s => s.Energy).ToString(), _menu.Part("Price").Text);
            Tap("Many/3");
            Assert.AreEqual(Name(Easy) + " to " + Name("s1_5"), _menu.Part("Way").Text);
            Assert.AreEqual(way.Take(3).Sum(s => s.Energy).ToString(), _menu.Part("Price").Text);

            // More than there is energy for: it says how far it goes.
            _menu.Player.Energy.Points = 11;
            _menu.Desk.Refresh();
            _menu.Pass(100);
            Assert.AreEqual("Enough for now: 2", _menu.Part("Enough").Text);
            Assert.AreEqual("low", _menu.Part("Held").Role);
            _menu.Player.Energy.Points = 100;
            _menu.Desk.Refresh();
            _menu.Pass(100);
            Tap("Close");
            Assert.IsEmpty(_quests.Started, "only Start begins one");

            Tap("Keep");
            Tap("Start");
            Assert.AreEqual(Easy, _quests.Started.Single().Stage);
            Assert.IsFalse(_order!.FollowsByItself, "for the first one he tapped");
            Won();
            Assert.AreEqual("Battle 1 of 3", _menu.Part("Head").Text);
            Assert.AreEqual(Name(After), _menu.Part("Coming/Stage").Text);
            Wait();
            Assert.AreEqual(After, _quests.Started[1].Stage);
            Assert.IsTrue(_order!.FollowsByItself, "nobody tapped for this one, so its card is short");
            CollectionAssert.AreEqual(_quests.Started[0].Units, _quests.Started[1].Units);
        }

        /// <summary>After a win of a single fight the next one of many is the stage behind it, or this one again.</summary>
        [TestCase(true)]
        [TestCase(false)]
        public void TheChoiceOnTheResult(bool next)
        {
            Prepare(Easy);
            Tap(MenuFrame.Main);
            Won();
            Assert.IsNull(ByItself.Now);
            Tap(EndPage.Anywhere);
            Tap(EndPage.Anywhere, 4000);
            Tap("Keep");
            Tap(next ? "Go/next" : "Go/again");
            Tap("Many/3");
            Assert.AreEqual(next ? Name(After) + " to " + Name("s1_6") : Name(Easy), _menu.Part("Way").Text);
            Tap("Start");
            Assert.AreEqual(next ? After : Easy, _quests.Started[1].Stage);
            Won();
            Assert.AreEqual("Battle 1 of 3", _menu.Part("Head").Text);
        }

        /// <summary>A stage of the day, a boss of an event: there is only this one again. The last of a chapter too.</summary>
        [TestCase("d_xp_1")]
        [TestCase(Last)]
        public void NothingToGoOnTo(string stage)
        {
            Prepare(stage);
            QuestPlaces.ChoiceOf(_menu.Desk).Next = true; // it was chosen before, elsewhere
            Tap("Keep");
            Assert.AreEqual(State.Disabled, _menu.Part("Go/next").State);
            Assert.AreEqual(State.Selected, _menu.Part("Go/again").State);
            Tap("Start");
            Won();
            Wait();
            Assert.AreEqual(stage, _quests.Started[1].Stage);
        }

        /// <summary>In the first session there is one glowing place on each page, and not this button.</summary>
        [Test]
        public void NotInTheFirstSession()
        {
            _menu.Player.Progress.Session.Step = SessionStep.LaterStages;
            Prepare(Easy);
            Assert.IsFalse(_menu.Has("Keep"));
        }

        /// <summary>Each end: how it comes, the sentence that says why, and how many fights were begun until then. After it no other one begins.</summary>
        [TestCase("done", "All 3 battles are done.", 3)]
        [TestCase("lost", "Your team lost at {stage}.", 2)]
        [TestCase("energy", "There is not enough energy for the next battle.", 2)]
        [TestCase("units", "Your box is full. Make some room first.", 2)]
        [TestCase("items", "Your box is full. Make some room first.", 2)]
        [TestCase("mail", "Your box is full. Make some room first.", 2)]
        [TestCase("rank", "You reached rank 43!", 2)]
        [TestCase("unlock", "Something new is open: Arena.", 2)]
        [TestCase("chapter", "This was the last stage of the chapter.", 2)]
        [TestCase("closed", "The next stage is not open yet.", 2)]
        [TestCase("line", "The connection was lost.", 2)]
        [TestCase("line to begin", "The connection was lost.", 3)]
        [TestCase("differs", "The last battle did not count, and you got 5 energy back. Please update the game.", 2)]
        [TestCase("late", "The time for the last battle had run out.", 2)]
        [TestCase("over", "The last battle had ended before, perhaps on another phone.", 2)]
        [TestCase("log", "The last battle did not count. Please update the game.", 2)]
        [TestCase("off", "The next battle could not begin.", 2)]
        [TestCase("refused", "The next battle could not begin.", 3)]
        [TestCase("server energy", "There is not enough energy for the next battle.", 3)]
        [TestCase("still open", "The next battle could not begin.", 3)]
        [TestCase("other version", "The next battle could not begin.", 3)]
        [TestCase("unit gone", "Not all units of this team are in your box any more.", 2)]
        [TestCase("left", "You left the last battle.", 2)]
        [TestCase("app closed", "The game was closed.", 2)]
        public void EveryStop(string what, string why, int begun)
        {
            if (what == "unlock") _menu.Player.Progress.Unlocks.Single(u => u.What == Unlock.Arena).Open = false;
            var next = what == "chapter" || what == "closed";
            Prepare(what == "chapter" ? "s1_9" : what == "closed" ? "s2_3" : Easy);
            Tap("Keep");
            if (next) Tap("Go/next");
            Tap("Many/" + (what == "done" ? 3 : 10));
            Tap("Start");
            Won();
            Wait();
            Assert.AreEqual(2, _quests.Started.Count, "the first win ends nothing");
            Assert.IsTrue(ByItself.Now!.GoesOn);

            var player = _menu.Player;
            if (what == "done")
            {
                Won();
                Wait();
            }
            if (what == "energy") player.Energy.Points = 4;
            if (what == "units") player.UnitPlaces = player.Units.Count;
            if (what == "items") player.ItemPlaces = player.Items.Count;
            if (what == "mail") _calls.Also = r => r.Received.Lines = r.Received.Lines.Append(new ReceivedLine { As = ReceivedAs.ItemInMail, Id = "eq_yoke_hammer", Count = 1, MailId = 12 }).ToArray();
            if (what == "rank") _calls.Also = r => r.Rank!.After = new RankProgress { Rank = 43, Xp = 1, Need = 9000 };
            if (what == "unlock") player.Progress.Unlocks.Single(u => u.What == Unlock.Arena).Open = true;
            if (what == "closed") Assert.AreEqual(QuestCalls.Next, _quests.Started[1].Stage);
            if (what == "differs") _calls.Says = BattleResult.Differs;
            _calls.No = what == "late" ? BattleErrorCodes.TooLate : what == "over" ? BattleErrorCodes.Over : what == "log" ? BattleErrorCodes.BadLog : null;
            if (what == "off") player.Off.Add(new SwitchedOff { Kind = SwitchKinds.Feature, Name = "Battles", Text = "We mend the arena." });
            if (what == "unit gone") player.Units.RemoveAll(u => u.Id == _quests.Started[0].Units[0]);

            if (what == "left") _menu.ComeBack();
            else if (what == "app closed") SecondLogin();
            else if (what == "line")
            {
                _menu.Server.Offline = true;
                Play();
                Wait();
                Assert.AreEqual(2, _quests.Started.Count);
                _menu.Server.Offline = false;
                while (_menu.Desk.PopUp is MessagePopUp) Tap("Yes");
            }
            else
            {
                if (what == "lost") _calls.Says = BattleResult.Lost;
                Play();
                if (what == "refused") _quests.Refuses = BattleErrorCodes.TooManyStarts;
                if (what == "server energy") _quests.Refuses = DailyErrorCodes.NotEnoughEnergy;
                if (what == "still open") _quests.Refuses = BattleErrorCodes.StillOpen;
                if (what == "other version") _quests.Off = 1;
                if (what == "line to begin")
                {
                    // The start arrives, and every answer to it is lost. Nobody knows, so the same one goes out again with a tap. That fight is the last.
                    _menu.Pass(1000);
                    for (var i = 0; i < 4; i++) _menu.Server.Accidents.Enqueue(FakeServer.Accident.LostAnswer);
                    Wait();
                    Assert.AreEqual(3, _quests.Started.Count);
                    Tap("Yes");
                    Won();
                }
                Wait();
            }
            while (_menu.Desk.PopUp is MessagePopUp) Tap("Close");
            Wait();
            Assert.IsTrue(_menu.Desk.Page is SumPage, _menu.Desk.Page!.ToString());
            Assert.IsNull(_menu.Desk.PopUp);
            Assert.AreEqual(why.Replace("{stage}", Name(Easy)), _menu.Part("Why").Text);
            _menu.Pass(60_000);
            Assert.AreEqual(begun, _quests.Started.Count);
            Assert.IsFalse(_awake.Last(), "the glass may go dark again");
            Tap("Ok");
            if (what != "app closed") Assert.IsTrue(_menu.Desk.Page is StageListPage, _menu.Desk.Page.ToString());
            Assert.IsNull(ByItself.Now);
            _menu.ComeBack();
            Assert.IsFalse(_menu.Desk.Page is AfterPage, "it is told once");
        }

        /// <summary>The sum is heard while it runs up, and then no more.</summary>
        [Test]
        public void TheSumIsHeard()
        {
            _menu.Start();
            var (before, heard) = (Cues.Listener, new List<Cue>());
            Cues.Listener = heard.Add;
            try
            {
                _menu.Desk.Go(new SumPage(new ByItselfRun(Guid.NewGuid(), Easy, new long[0], false, 0, 1, new Unlock[0])));
                _menu.Pass(SumPage.RunMs + 1000);
                CollectionAssert.Contains(heard, Cue.Count);
                heard.Clear();
                _menu.Pass(1000);
                Assert.IsEmpty(heard);
            }
            finally { Cues.Listener = before; }
        }

        /// <summary>A box that is full already gets no fights that nobody looks at.</summary>
        [Test]
        public void NotWithAFullBox()
        {
            _menu.Player.UnitPlaces = _menu.Player.Units.Count;
            Prepare(Easy);
            Keep(5);
            Assert.AreEqual("Your box is full. Make some room first.", ((MessagePopUp)_menu.Desk.PopUp!).Says);
            Assert.IsEmpty(_quests.Started);
            Assert.IsNull(ByItself.Now);
        }

        /// <summary>One tap, wherever it comes: in the fight, on the short page, while the next one is being begun, with the gesture. The fight that runs is fought and counted.</summary>
        [TestCase("fight", 1)]
        [TestCase("page", 1)]
        [TestCase("gesture", 1)]
        [TestCase("start", 2)]
        public void OneTapStops(string where, int begun)
        {
            Prepare(Easy);
            Keep(10);
            Assert.IsTrue(_awake.Last(), "nobody touches the glass, and it stays on");
            var sign = StopSign.Of(QuestFight.Now!.Token, PaperMenu.Words)!;
            var button = sign.Layout.Elements.Single();
            Assert.AreEqual("Stop after this (1/10)", button.Text);
            if (where == "fight")
            {
                Assert.IsTrue(sign.Tapped(button.Id));
                Assert.AreEqual("Stops after this", sign.Layout.Elements.Single().Text);
                Assert.IsFalse(sign.Tapped(button.Id), "once is enough");
                Assert.IsNull(StopSign.Of(QuestFight.Now.Token, PaperMenu.Words));
            }
            Won();
            if (where == "page") Tap("Stop", 0);
            if (where == "gesture") Assert.IsTrue(_menu.Desk.BackPressed());
            if (where == "start")
            {
                _menu.Pass(1000);
                _menu.Hold = true;
                _menu.Pass(ResultPage.StandMs - 1900);
                Assert.IsTrue(_menu.Desk.Busy);
                Tap("Stop", 0);
                _menu.Hold = false;
                _menu.Pass(100);
                Won();
            }
            Wait();
            Assert.AreEqual("You stopped it.", _menu.Part("Why").Text);
            Assert.AreEqual(begun.ToString(), _menu.Part("Won").Text);
            Assert.AreEqual(begun, _quests.Started.Count);
            Assert.AreEqual(begun, _calls.Finished.Count);
        }

        /// <summary>He tapped Stop, and then the last fight was lost: that says more.</summary>
        [Test]
        public void ADefeatSaysMoreThanTheTap()
        {
            Prepare(Easy);
            Keep(10);
            StopSign.Of(QuestFight.Now!.Token, PaperMenu.Words)!.Tapped(StopSign.Id);
            _calls.Says = BattleResult.Lost;
            Play();
            Wait();
            Assert.AreEqual("Your team lost at " + Name(Easy) + ".", _menu.Part("Why").Text);
        }

        /// <summary>From the answer of the server on the phone knows which fight is the one of the run, also after the app was closed in it.</summary>
        [Test]
        public void TheFightIsOnThePhone()
        {
            Prepare(Easy);
            Keep(10);
            Won();
            Wait();
            NewApp();
            var run = ByItself.Now!;
            Assert.AreEqual(_quests.Battle!.Token, run.Token);
            Assert.IsFalse(run.Counted);
        }

        /// <summary>Whether it goes on is only known when the player was asked for anew. That answer is late: no fight begins before it.</summary>
        [Test]
        public void WaitsForThePlayer()
        {
            Prepare(Easy);
            Keep(10);
            _menu.Desk.End();
            ResultCalls.Play(PaperMenu.Config, _order!, AfterTheFight.Ended);
            _menu.Hold = true;
            _menu.ComeBack();
            _menu.LetOneCome();
            _menu.Pass(20_000);
            Assert.AreEqual(1, _calls.Finished.Count);
            Assert.AreEqual(1, _quests.Started.Count);
            _menu.Hold = false;
            Wait();
            Assert.AreEqual(2, _quests.Started.Count);
        }

        /// <summary>After a Hard stage comes the next Hard one.</summary>
        [Test]
        public void HardAfterHard()
        {
            Prepare(QuestCalls.Hard);
            Assert.AreEqual("h1_2", ByItself.NextOf(_menu.Desk, "h1_1"));
            Assert.AreEqual("s1_2", ByItself.NextOf(_menu.Desk, "s1_1"));
            Assert.IsNull(ByItself.NextOf(_menu.Desk, "h1_10"));
        }

        /// <summary>The free week ends in the middle: not one point of energy goes without a tap. Also when it ends within a minute, or while the page waits under a window.</summary>
        [TestCase("between")]
        [TestCase("soon")]
        [TestCase("under a window")]
        [TestCase("the server is ahead")]
        public void TheFreeWeekEnds(string how)
        {
            _menu.Player.Energy.StoryFreeUntilMs = _menu.Server.TimeMs + 86_400_000;
            Prepare(Easy);
            Tap("Keep");
            Assert.AreEqual("0", _menu.Part("Price").Text);
            Tap("Many/10");
            Tap("Start");
            Won();
            Wait();
            Assert.AreEqual(2, _quests.Started.Count);
            var begun = 2;
            if (how == "between" || how == "soon") _menu.Player.Energy.StoryFreeUntilMs = _menu.Server.TimeMs + (how == "soon" ? 50_000 : -1);
            Won();
            if (how == "under a window")
            {
                _menu.Desk.Open(new MessagePopUp("a", "b", "c"));
                _menu.Server.TimeMs += 86_400_000;
                _menu.Pass(1000);
                Tap("Close");
            }
            if (how == "the server is ahead")
            {
                _menu.Pass(1000);
                _menu.Player.Energy = new EnergyInfo { Points = 100, Cap = 119 }; // the phone does not know it yet
                Wait();
                Assert.IsFalse(ByItself.Now!.GoesOn, "this one took energy, so it is the last");
                Won();
                begun = 3;
            }
            Wait();
            Assert.AreEqual("The story costs energy again.", _menu.Part("Why").Text);
            Assert.AreEqual(begun, _quests.Started.Count);
            Assert.AreEqual(how == "the server is ahead" ? 95 : 100, _menu.Player.Energy.Points);
        }

        /// <summary>It ends while the sheet stands there: the new price is shown, and only a tap after that begins.</summary>
        [Test]
        public void TheSheetSaysTheNewPrice()
        {
            _menu.Player.Energy.StoryFreeUntilMs = _menu.Server.TimeMs + 86_400_000;
            Prepare(Easy);
            Tap("Keep");
            _menu.Server.TimeMs += 86_400_000;
            Tap("Start", 0);
            Assert.IsEmpty(_quests.Started);
            Assert.AreEqual("25", _menu.Part("Price").Text);
            _menu.Pass(100);
            Tap("Start");
            Assert.AreEqual(1, _quests.Started.Count);
            Assert.IsFalse(ByItself.Now!.Free);
        }

        /// <summary>The server plays with another config by now: its prices may be others.</summary>
        [Test]
        public void AnotherConfigEndsIt()
        {
            Prepare(Easy);
            Keep(10);
            _menu.Player.ConfigHash = _quests.Config = new string('b', 64);
            Won();
            Wait();
            Assert.AreEqual("The game was changed. Look at the price first.", _menu.Part("Why").Text);
            Assert.AreEqual(1, _quests.Started.Count);
        }

        /// <summary>Energy that is exactly enough is enough, and the sheet counts the same way.</summary>
        [Test]
        public void ExactlyEnough()
        {
            _menu.Player.Energy.Points = 10;
            Prepare(Easy);
            Tap("Keep");
            Tap("Many/3");
            Assert.AreEqual("Enough for now: 2", _menu.Part("Enough").Text);
            Tap("Start");
            Won();
            Wait();
            Assert.AreEqual(2, _quests.Started.Count);
            Assert.AreEqual(0, _menu.Player.Energy.Points);
            Won();
            Wait();
            Assert.AreEqual("There is not enough energy for the next battle.", _menu.Part("Why").Text);
        }

        /// <summary>The win is counted, and then the player cannot be asked for: no other fight begins on old numbers.</summary>
        [Test]
        public void TheReloadFails()
        {
            Prepare(Easy);
            Keep(10);
            _menu.Desk.End();
            ResultCalls.Play(PaperMenu.Config, _order!, AfterTheFight.Ended);
            _menu.Hold = true;
            _menu.ComeBack();
            _menu.LetOneCome();
            _menu.Server.Offline = true;
            _menu.Hold = false;
            _menu.Pass(1000);
            _menu.Server.Offline = false;
            for (var i = 0; i < 20 && _menu.Desk.PopUp is MessagePopUp; i++) Tap("Yes");
            Wait();
            Assert.AreEqual("The connection was lost.", _menu.Part("Why").Text);
            Assert.AreEqual("1", _menu.Part("Won").Text);
            Assert.AreEqual(1, _quests.Started.Count);
        }

        /// <summary>The first start brings no fight, in the ways that no refusal tells: nothing stays, and the glass may go dark.</summary>
        [TestCase("update")]
        [TestCase("other version")]
        [TestCase("lost for good")]
        [TestCase("page left")]
        [TestCase("scene taken")]
        public void NothingStaysOfTheFirst(string how)
        {
            Prepare(Easy);
            if (how == "update") _quests.SimVersion++;
            if (how == "other version") _quests.Off = 1;
            if (how == "lost for good") _quests.Refuses = ErrorCodes.RequestIdReused;
            if (how == "scene taken") QuestFight.Open = _ => false;
            if (how == "page left")
            {
                Tap("Keep");
                _menu.Hold = true;
                Tap("Start", 100);
                Assert.IsTrue(_menu.Desk.Go("Home"));
                _menu.Pass(1000);
                _menu.Hold = false;
                _menu.Pass(100);
            }
            else Keep(3);
            Assert.AreEqual(1, _quests.Started.Count);
            Assert.IsNull(ByItself.Now);
            Assert.IsFalse(_awake.Last());
        }

        /// <summary>The next stage is there, but not open: after a win only this one again is offered.</summary>
        [Test]
        public void TheNextIsNotOpenOnTheResult()
        {
            Prepare(QuestCalls.Next);
            Tap(MenuFrame.Main);
            Won();
            Tap(EndPage.Anywhere);
            Tap(EndPage.Anywhere, 4000);
            Assert.IsNotNull(ByItself.NextOf(_menu.Desk, QuestCalls.Next));
            Tap("Keep");
            Assert.AreEqual(State.Disabled, _menu.Part("Go/next").State);
        }

        /// <summary>Another player signs in on this phone: the run of the first is over, and his own page tells him.</summary>
        [Test]
        public void AnotherPlayer()
        {
            var first = Guid.NewGuid();
            SignIn.Enter(first, () => DateTimeOffset.UtcNow);
            SignIn.Changed += ByItself.PlayerChanged;
            try
            {
                Prepare(Easy);
                Keep(10);
                Won();
                Wait();
                Assert.IsTrue(_awake.Last());
                SignIn.Enter(first, () => DateTimeOffset.UtcNow); // the app came back to the front
                Assert.IsTrue(_awake.Last() && ByItself.Now!.GoesOn);
                SignIn.Enter(Guid.NewGuid(), () => DateTimeOffset.UtcNow);
                Assert.IsFalse(_awake.Last());
                Assert.IsNull(ByItself.Now);
                Assert.IsFalse(ByItself.Keeper.Of(first)!.GoesOn);
            }
            finally { SignIn.Changed -= ByItself.PlayerChanged; }
        }

        /// <summary>A fight that stands alone has no such button.</summary>
        [Test]
        public void NoSignOverASingleFight()
        {
            Prepare(Easy);
            Tap(MenuFrame.Main);
            Assert.IsNull(StopSign.Of(QuestFight.Now!.Token, PaperMenu.Words));
            Assert.IsNull(StopSign.Of(null, PaperMenu.Words));
        }

        /// <summary>One of many has a page of its own right after it: the fight asks nobody early and shows nothing, and the page asks once.</summary>
        [Test]
        public void NoLootInTheFight()
        {
            var (server, given) = (QuickAnswer.Server, 0);
            QuickAnswer.Server = () => _menu.Connection;
            try
            {
                Prepare(Easy);
                Keep(3);
                _menu.Desk.End();
                ResultCalls.Play(PaperMenu.Config, _order!, (order, fight, tally, phase) => AfterTheFight.Ended(order, fight, tally, phase, _ => given++));
                Assert.AreEqual((0, 0), (given, _calls.Finished.Count));
                _menu.ComeBack();
                Assert.AreEqual("Battle 1 of 3", _menu.Part("Head").Text);
                Assert.AreEqual((0, 1), (given, _calls.Finished.Count));
            }
            finally { QuickAnswer.Server = server; }
        }

        /// <summary>Between two fights what this one brought, at the end everything together, and it is what the server gave.</summary>
        [Test]
        public void TheSum()
        {
            var gold = _menu.Player.Wallet["gold"];
            var crystals = _menu.Player.Wallet["crystals"];
            _menu.Player.Progress.Stages.Single(s => s.Id == "s1_4").Goals[0].Done = false;
            _calls.Also = r => r.Sold = new AutoSold { Items = new[] { new AutoSoldLine { Count = 2 } }, Gold = 100 };
            Prepare(Easy);
            Tap("Keep");
            Tap("Go/next");
            Tap("Many/3");
            Tap("Start");
            for (var i = 1; i <= 3; i++)
            {
                Won();
                Assert.AreEqual("Battle " + i + " of 3", _menu.Part("Head").Text);
                Assert.AreEqual(Name("s1_" + (i + 2)), _menu.Part("Stage").Text);
                _menu.Pass(i < 3 ? 1200 : 200); // the last one stands only for a moment
                Assert.AreEqual("800", _menu.Part("Gold").Text);
                Assert.AreEqual("1,000", _menu.Part("Xp").Text);
                Assert.AreEqual("x5", _menu.Part("Drop/0").Text, "two by itself and three by Luck");
                Assert.AreEqual(i < 3, _menu.Has("Stop"));
                if (i < 3) Wait();
            }
            Wait();
            Assert.AreEqual("All 3 battles are done.", _menu.Part("Why").Text);
            Assert.AreEqual("3", _menu.Part("Won").Text);
            Assert.AreEqual((100 - _menu.Player.Energy.Points).ToString(), _menu.Part("Energy").Text);
            Assert.AreEqual("2,400", _menu.Part("Gold").Text);
            Assert.AreEqual(gold + 2400, _menu.Player.Wallet["gold"]);
            Assert.AreEqual("3,000", _menu.Part("Xp").Text);
            var run = ByItself.Now!;
            Assert.AreEqual(15, run.Count("xp_big"));
            Assert.AreEqual(_menu.Player.Wallet["crystals"] - crystals, run.Count("crystals"), "what the goals gave is in it");
            Assert.Greater(run.Count("crystals"), 0);
            Assert.AreEqual("300", _menu.Part("Sold").Text);
            Assert.AreEqual(run.Things.Count - 1, Enumerable.Range(0, 15).Count(i => _menu.Has("Thing/" + i)), "gold has a row of its own");
            Assert.AreEqual("Crystals", _menu.Part("Thing/0/Name").Text, "what is rare comes first");
            Tap("Details");
            Assert.IsTrue(_menu.Desk.PopUp is DetailsPopUp);
            Tap("Close");

            // And on from there, with a sum of its own.
            Tap("Keep");
            Tap("Start");
            Assert.AreEqual("s1_6", _quests.Started[3].Stage);
            Won();
            Assert.AreEqual("Battle 1 of 3", _menu.Part("Head").Text);
            Assert.AreEqual(800, ByItself.Now!.Count("gold"));
        }

        /// <summary>One fight of three was lost, or did not count: the sum says how many were won, and the energy that came back was not used.</summary>
        [TestCase(BattleResult.Lost, 10)]
        [TestCase(BattleResult.Differs, 5)]
        public void NotAllWon(BattleResult end, int energy)
        {
            Prepare(Easy);
            Keep(3);
            Won();
            Wait();
            _calls.Says = end;
            Won();
            Wait();
            Assert.AreEqual("1 of 2", _menu.Part("Won").Text);
            Assert.AreEqual(energy.ToString(), _menu.Part("Energy").Text);
            Assert.AreEqual("800", _menu.Part("Gold").Text);
        }

        /// <summary>
        /// The app dies at every place between two fights: the end is not sent, its answer is lost, it is counted, the start is under way, its answer is lost.
        /// Afterwards everything was given and paid once, nothing begins by itself, and the sum has every fight that counted.
        /// </summary>
        [TestCase("before the end is sent")]
        [TestCase("the answer to the end is lost")]
        [TestCase("on the short page")]
        [TestCase("the answer to the start is lost")]
        [TestCase("in the next fight")]
        public void OnceEach(string where)
        {
            Prepare(Easy);
            Keep(10);
            Won();
            Wait();
            Assert.AreEqual(90, _menu.Player.Energy.Points);
            var begun = 2;
            if (where == "before the end is sent") _menu.Server.Offline = true;
            if (where == "the answer to the end is lost") for (var i = 0; i < 4; i++) _menu.Server.Accidents.Enqueue(FakeServer.Accident.LostAnswer);
            if (where == "in the next fight") begun = 2;
            else Play();
            if (where == "the answer to the start is lost")
            {
                _menu.Pass(1000);
                for (var i = 0; i < 4; i++) _menu.Server.Accidents.Enqueue(FakeServer.Accident.LostAnswer);
                _menu.Pass(5000);
                begun = 3;
            }
            _menu.Server.Offline = false;
            SecondLogin();
            _menu.Pass(60_000);
            Assert.IsTrue(_menu.Desk.Page is SumPage, _menu.Desk.Page!.ToString());
            Assert.AreEqual(begun, _quests.Started.Count, "nothing begins by itself after a start of the app");
            var ended = where == "in the next fight" ? 1 : 2;
            Assert.AreEqual(ended.ToString(), _menu.Part("Won").Text);
            Assert.AreEqual(ended, _calls.Finished.Count);
            Assert.AreEqual(184_250 + 800 * ended, _menu.Player.Wallet["gold"]);
            Assert.AreEqual((800 * ended).ToString("N0", System.Globalization.CultureInfo.InvariantCulture), _menu.Part("Gold").Text);
            Assert.AreEqual(100 - 5 * begun, _menu.Player.Energy.Points);
            Assert.AreEqual((5 * ended).ToString(), _menu.Part("Energy").Text);

            // The fight that is still open is the one that was paid for: Battle asks about it, and pays for no other.
            Tap("Ok");
            if (begun == ended) return;
            _menu.Desk.Go(new StoryListPage(new Spot(1)));
            _menu.Pass(1000);
            Tap("Stage/" + Easy);
            Tap(MenuFrame.Main);
            Assert.IsTrue(_menu.Desk.PopUp is OpenBattlePopUp);
            Tap("GoOn");
            Assert.AreEqual(100 - 5 * begun, _menu.Player.Energy.Points);
            Won();
            Assert.AreEqual("Result", _menu.Part("Head").Text, "it stands alone now");
        }

        /// <summary>However long the page stands and whatever is tapped, a page begins one fight.</summary>
        [Test]
        public void OneStartForEachPage()
        {
            Prepare(Easy);
            Keep(10);
            Won();
            _menu.Pass(1000);
            _menu.Hold = true;
            _menu.Pass(20_000);
            _menu.Desk.Refresh();
            _menu.Pass(20_000);
            _menu.Hold = false;
            _menu.Pass(20_000);
            Assert.AreEqual(2, _quests.Started.Count);
            Assert.AreEqual(90, _menu.Player.Energy.Points);
            Assert.AreEqual(1, _calls.Finished.Count);
        }

        /// <summary>The first fight does not begin: the player hears it as after Battle, and nothing of it stays.</summary>
        [TestCase("energy")]
        [TestCase("open")]
        [TestCase("refused")]
        public void TheFirstDoesNotBegin(string what)
        {
            Prepare(Easy);
            if (what == "energy") _menu.Player.Energy = new EnergyInfo { Points = 1, Cap = 119 }; // it went on another phone
            if (what == "refused") _quests.Refuses = BattleErrorCodes.TooManyStarts;
            if (what == "open") _quests.Battle = QuestCalls.Make(PaperMenu.Config, new StartBattleRequest { Stage = "s1_5", Units = new long[] { 102 } }, _menu.Player.Units, 6);
            Keep(3);
            Assert.IsTrue(what == "energy" ? _menu.Desk.PopUp is EnergyPopUp : what == "open" ? _menu.Desk.PopUp is OpenBattlePopUp : _menu.Desk.PopUp is MessagePopUp);
            Assert.IsNull(ByItself.Now);
            Assert.IsFalse(_awake.Last());
            _menu.ComeBack();
            Assert.IsTrue(_menu.Desk.Page is PreparePage);
        }

        /// <summary>The player leaves the very first fight: there is nothing to add up.</summary>
        [Test]
        public void LeftAtOnce()
        {
            Prepare(Easy);
            Keep(3);
            _menu.ComeBack();
            Assert.IsTrue(_menu.Desk.Page is PreparePage);
            Assert.IsNull(ByItself.Now);
        }

        /// <summary>Without the tick for single fights the units still play by themselves here: nobody is there to tap.</summary>
        [Test]
        public void AutoIsOn()
        {
            Prepare(Easy);
            Tap("Auto");
            Keep(3);
            Won();
            Wait();
            Assert.IsTrue(_quests.Started.All(s => s.Auto.Length == s.Units.Length && s.Auto.All(a => a == null)), "nothing was saved, so each as a new unit has it");
            Assert.IsFalse(QuestPlaces.ChoiceOf(_menu.Desk).Auto, "and the tick stays as he set it");
        }

        /// <summary>A file that is cut off or of another player is no run, and no error either.</summary>
        [Test]
        public void ABrokenFile()
        {
            Prepare(Easy);
            Keep(3);
            Won();
            var file = Directory.GetFiles(_folder, "*.by-itself").Single();
            var bytes = File.ReadAllBytes(file);
            foreach (var length in new[] { 0, 5, 40, bytes.Length / 2, bytes.Length - 1 })
            {
                File.WriteAllBytes(file, bytes.Take(length).ToArray());
                NewApp();
                Assert.IsNull(ByItself.Now, length.ToString());
            }
            File.WriteAllBytes(file, bytes);
            NewApp();
            var run = ByItself.Now!;
            Assert.AreEqual((Easy, 1, 1, 800L, 3), (run.Stage, run.Fights, run.Won, run.Count("gold"), run.Most));
            Assert.IsFalse(run.GoesOn);
            SignIn.Enter(Guid.NewGuid(), () => DateTimeOffset.UtcNow);
            Assert.IsNull(ByItself.Now);
        }

        [Test]
        public void TheKeeperForgetsWithTheAccount()
        {
            var player = Guid.NewGuid();
            ByItself.Keeper = new ByItselfKeeper(null, _ => { });
            ByItself.Keeper.Keep(new ByItselfRun(player, Easy, new long[0], false, 3, 1, new Unlock[0]));
            Assert.IsNotNull(ByItself.Keeper.Of(player));
            AccountPlaces.ForgetMemories();
            Assert.IsNull(ByItself.Keeper.Of(player));
        }

        /// <summary>A full phone: it goes on all the same.</summary>
        [Test]
        public void AFaultStopsNothing()
        {
            var says = 0;
            ByItself.Keeper = new ByItselfKeeper("no\0folder", _ => says++);
            Prepare(Easy);
            Keep(3);
            Won();
            Wait();
            Assert.AreEqual(2, _quests.Started.Count);
            Assert.Greater(says, 0);
        }

        private static string Name(string stage) => PaperMenu.Words.Name("stage." + stage);

        private void NewApp()
        {
            AfterTheFight.Keeper = new ResultKeeper(_folder, text => throw new AssertionException(text));
            ByItself.Keeper = new ByItselfKeeper(_folder, text => throw new AssertionException(text));
        }

        /// <summary>To the page with Battle, by the list that the stage stands in.</summary>
        private void Prepare(string stage)
        {
            _menu.Start();
            var chapter = PaperMenu.Config.Tables.StageTable.FindById(stage).Story?.Chapter;
            if (chapter == null) _menu.Desk.Go(QuestPlaces.Exploring);
            else _menu.Desk.Go(new StoryListPage(new Spot(chapter.Value)));
            _menu.Pass(1000);
            _menu.Desk.Go(new PreparePage(stage));
            _menu.Pass(1000);
        }

        private void Keep(int many)
        {
            Tap("Keep");
            Tap("Many/" + many);
            Tap("Start");
        }

        /// <summary>The fight is played to its end, and the menus come up again.</summary>
        private void Play()
        {
            _menu.Desk.End();
            ResultCalls.Play(PaperMenu.Config, _order!, AfterTheFight.Ended);
            _menu.ComeBack();
        }

        private void Won() => Play();

        /// <summary>Nobody taps.</summary>
        private void Wait() => _menu.Pass(ResultPage.StandMs + 1500);

        /// <summary>The app is closed and opened: only what lies on the phone is still there.</summary>
        private void SecondLogin()
        {
            _menu.Desk.End();
            _menu.Desk.Way.Forget();
            NewApp();
            QuestFight.Ended(QuestFight.Now?.Token ?? Guid.Empty, false);
            _menu.Desk.Server.ResendWaitingAsync();
            _menu.ComeBack();
        }

        private void Tap(string id, float wait = 1000)
        {
            Assert.IsTrue(_menu.Tap(id), id + " takes no tap; there are " + string.Join(", ", _menu.Ids));
            _menu.Pass(wait);
        }
    }
}
