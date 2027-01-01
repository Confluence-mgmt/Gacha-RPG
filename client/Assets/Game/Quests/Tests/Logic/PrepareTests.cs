using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.App;
using Game.BattleView;
using Game.Config;
using Game.Contracts;
using Game.Menu;
using Game.Menu.Tests;
using Game.Net.Tests;
using Game.Sim;
using Game.Sim.FromConfig;
using Game.UiKit;
using NUnit.Framework;
using Element = Game.UiKit.Element;

namespace Game.Quests.Tests
{
    /// <summary>The team, its equipment, Auto and Battle.</summary>
    public sealed class PrepareTests
    {
        private PaperMenu _menu = null!;
        private QuestCalls _calls = null!;
        private readonly List<FightOrder> _fights = new List<FightOrder>();

        private Func<FightOrder, bool> _before = null!;
        private Func<MenuDesk, BattleInfo, FightOrder?, Task<(FightOrder? Order, MenuPopUp? Instead)>>? _goOn;
        private Action<Guid>? _over;

        [SetUp]
        public void Open()
        {
            _menu = new PaperMenu(QuestPlaces.All().Append(new MenuPlace(QuestPlaces.Units, () => new Page())).Append(new MenuPlace(QuestPlaces.Columns, () => new Page()) { Feature = "Equipment" }).ToArray());
            _calls = new QuestCalls(_menu.Player, PaperMenu.Config);
            _menu.Player.Energy.Points = 100;
            _menu.Player.Teams.Add(new TeamInfo { Number = 3, Units = new long[] { 105, 0, 0, 0 } });
            _fights.Clear();
            // In Unity, Resume has set its own: it reads the disk on another thread, so no fight is there right after the tap. Its tests are in Resume.
            (_before, _goOn, _over) = (QuestFight.Open, QuestFight.GoOn, QuestFight.Over);
            (QuestFight.GoOn, QuestFight.Over) = (null, null);
            QuestFight.Open = order =>
            {
                _fights.Add(order);
                return true;
            };
            _menu.Start();
            _menu.Desk.Go("Quests");
            _menu.Pass(900);
        }

        [TearDown]
        public void Close()
        {
            _menu.Dispose();
            (QuestFight.Open, QuestFight.GoOn, QuestFight.Over) = (_before, _goOn, _over); // in Unity the scene tests come after these and need the real one
        }

        private void Tap(string id)
        {
            Assert.IsTrue(_menu.Tap(id), id + " takes no tap; there are " + string.Join(", ", _menu.Ids));
            _menu.Pass(900);
        }

        private void Says(string title, string text)
        {
            Assert.AreEqual(title, _menu.Part("Box").Text);
            Assert.AreEqual(text, _menu.Part("Box").Text2);
        }

        /// <summary>T-245: whoever goes into the fight stands there as in the fight.</summary>
        [Test]
        public void NobodyStandsStill() => Game.Units.Tests.TeamStripTests.Breathes(glass =>
        {
            var menu = new PaperMenu(glass, QuestPlaces.All().ToArray());
            _ = new QuestCalls(menu.Player, PaperMenu.Config);
            menu.Player.Energy.Points = 100;
            menu.Start();
            menu.Desk.Go(new PreparePage("s2_4"));
            menu.Pass(1000);
            return menu;
        }, "Member/1/", "prepare");

        /// <summary>The server was updated and this app was not. It says so before anything is taken, and the player can go on with everything else.</summary>
        [Test]
        public void AnOldAppIsToldToUpdate()
        {
            Tap("Stage/s2_4");
            _calls.SimVersion++;
            var energy = _menu.Player.Energy.Points;
            Tap(MenuFrame.Main);
            Says(PaperMenu.Words.Text(Menu.TextIds.UpdateTitle), PaperMenu.Words.Text(Menu.TextIds.UpdateBody));
            StringAssert.Contains("try again later", _menu.Part("Box").Text2, "the store may not have it yet");
            Assert.AreEqual((energy, 0, 0), (_menu.Player.Energy.Points, _fights.Count, _menu.Faults.Count));
            Tap("Close");
            Assert.IsFalse(_menu.Has("Box"));

            // The store had it, or the last old server is gone: the same tap works.
            _calls.SimVersion--;
            Tap(MenuFrame.Main);
            Assert.AreEqual(1, _fights.Count);
        }

        [Test]
        public void TwoTaps()
        {
            _menu.Server.Arrived.Clear();
            Tap("Stage/s2_4");
            Tap(MenuFrame.Main);
            var fight = _fights.Single();
            Assert.AreEqual("s2_4", fight.Stage);
            Assert.AreEqual(77UL, fight.Seed);
            CollectionAssert.AreEqual(new[] { "u01", "u02", "u04" }, fight.Party.Select(u => u.UnitId), "the free place is left out");
            var asked = _calls.Started.Single();
            CollectionAssert.AreEqual(new long[] { 101, 102, 104 }, asked.Units);
            CollectionAssert.AreEqual(new BattleAuto?[3], asked.Auto, "nothing was saved, so each as a new unit has it");
            Assert.AreEqual(_calls.Battle!.Token, QuestFight.Now!.Token);
            Assert.AreEqual(93, _menu.Desk.Player.Daily.Energy.Points, "what the server took");
            Assert.AreEqual(_calls.Battle.StartHash, BattleFingerprint.Of(RulesFromConfig.Make(PaperMenu.Config), SetupFromConfig.Make(PaperMenu.Config, fight.Stage, fight.Party), fight.Seed));
        }

        [Test]
        public void TeamsAndEquipment()
        {
            Tap("Stage/s2_4");
            Assert.AreEqual("Team 1", _menu.Part("Team").Text);
            Assert.AreEqual("Leader", _menu.Part("Member/1/0").Flag);
            Assert.AreEqual("Lv 88", _menu.Part("Member/1/0").Text);
            Tap("Before");
            Assert.AreEqual("Team " + PaperMenu.Config.Box!.Teams, _menu.Part("Team").Text, "round the end");
            Tap("Next");
            _menu.Swipe("Member/1/0", 1);
            _menu.Pass(500);
            Assert.AreEqual("Team 2", _menu.Part("Team").Text);
            Assert.AreEqual("off", _menu.Part(MenuFrame.Main).Tint);
            Tap(MenuFrame.Main);
            Assert.AreEqual("Nobody is in this team. Choose somebody first.", ((MessagePopUp)_menu.Desk.PopUp!).Says);
            Tap("Close");
            Assert.IsEmpty(_calls.Started);
            Tap("Next");
            // Both lead to the pages of the units, with the team that stands here.
            Tap("Member/3/1");
            Assert.AreEqual(3, _menu.Desk.Page!.With);
            _menu.Player.Teams[1].Units[1] = 101;
            _menu.Desk.Player.Take(_menu.Player.Teams[1]);
            Tap("Back");
            Assert.AreEqual("Team 3", _menu.Part("Team").Text);
            Assert.AreEqual("Lv 88", _menu.Part("Member/3/1").Text, "as it is now");
            Tap("Equipment");
            Assert.AreEqual(3, _menu.Desk.Page!.With);
            Tap("Back");
            Tap(MenuFrame.Main);
            CollectionAssert.AreEqual(new long[] { 105, 101 }, _calls.Started.Single().Units);
        }

        /// <summary>T-246: who waits, what he is weak to, the level it is made for, and how strong this team is. Another team has another number, and it is asked for once, not for each team that one only passes.</summary>
        [Test]
        public void WhoWaitsAndHowStrongTheTeamIs()
        {
            int Asked() => _menu.Server.Calls.Count(c => c == "GetGrowth");
            Tap("Stage/s2_4");
            Assert.AreEqual(("Drowned Crusader", "earth"), (_menu.Part("Foe").Text, _menu.Part("Weak/0").Icon));
            Assert.AreEqual("Made for level 25, your team: 74", _menu.Part("MadeFor").Text, "88, 74 and 61");
            var strong = _menu.Part("Strength").Text;
            StringAssert.StartsWith("Your strength ", strong);
            var before = Asked();
            Assert.AreEqual(3, before, "one for each of them");
            for (var i = 0; i < 2; i++)
            {
                _menu.Tap("Next");
                _menu.Pass(50);
            }
            Assert.IsFalse(_menu.Has("Strength"), "nobody knows it yet, so nothing is claimed");
            _menu.Pass(1000);
            Assert.AreEqual(before + 1, Asked(), "team 3 has one, and team 2 was only passed");
            Assert.AreNotEqual(strong, _menu.Part("Strength").Text);
        }

        /// <summary>The longest names there are: no title runs out of its plate, and a Hard stage still says so.</summary>
        [Test]
        public void EveryTitleFits()
        {
            // The plate goes on for 62 units behind the place of its words (UiKit, TitlePlate), to its slanted end. 20 of them may be used.
            // Known: the last letter of these two reaches the slant, 22 and 30 over that place, as it did before T-246. The plate is the kit's.
            var known = new[] { "The Guard Without Blood", "The Road Through the Sea" };
            var over = new HashSet<string>();
            foreach (var stage in PaperMenu.Config.Tables.StageTable.All.Where(s => s.Story != null))
            {
                Assert.IsTrue(_menu.Desk.Go(new PreparePage(stage.Id)));
                _menu.Pass(900);
                foreach (var (id, more) in new[] { ("Title/Title", 20f), ("Level", 0f), ("MadeFor", 0f), ("Foe", 0f) })
                {
                    var word = _menu.Pieces.Single(p => p.Kind == PieceKind.Word && p.Id == id);
                    if (Game.UiKit.Tests.Letters.Width(word.Text, _menu.Look.Role(word.Role)) > word.Box.Width + more) over.Add(word.Text);
                }
                Assert.AreEqual(stage.Story!.HardOf != null, _menu.Part("Level").Text!.Contains("Hard"), stage.Id);
                Tap("Back");
            }
            CollectionAssert.AreEquivalent(known, over);
        }

        /// <summary>The number is a help and no gate: without it the fight begins all the same.</summary>
        [Test]
        public void WithoutTheStrengthTheFightBegins()
        {
            _menu.Player.Growth = _ => throw FakeServer.Refused("growth_unit_unknown");
            Tap("Stage/s2_4");
            Assert.IsFalse(_menu.Has("Strength"));
            Tap(MenuFrame.Main);
            Assert.AreEqual(1, _fights.Count);
        }

        /// <summary>Without the tick nothing happens by itself. The tick and the team stay as they were for the next stage, also after a fight.</summary>
        [Test]
        public void Auto()
        {
            Tap("Stage/s2_4");
            Assert.IsTrue(_menu.Part("Auto").On);
            Tap("Auto");
            Tap(MenuFrame.Main);
            var auto = _calls.Started.Single().Auto;
            Assert.AreEqual(3, auto.Length);
            var setup = _fights.Single().Party[0].Auto;
            Assert.IsTrue(setup.Modes.Length == 5 && setup.Modes.All(m => m == AutoMode.Off));
            Assert.AreEqual(AutoProblem.None, AutoCheck.Find(RulesFromConfig.Make(PaperMenu.Config).Auto, setup), "the server takes it");
            _menu.ComeBack();
            Assert.IsFalse(_menu.Part("Auto").On);
            Tap("Back");
            Tap("Stage/s2_3");
            Assert.IsFalse(_menu.Part("Auto").On);
        }

        /// <summary>The app was closed in a fight: go on with that very one, or give it up and get back what it cost.</summary>
        [Test]
        public void OneIsStillOpen()
        {
            _calls.Battle = QuestCalls.Make(PaperMenu.Config, new StartBattleRequest { Stage = "s1_5", Units = new long[] { 102 } }, _menu.Player.Units, 6);
            Tap("Stage/s2_4");
            Tap(MenuFrame.Main);
            Assert.IsEmpty(_fights);
            StringAssert.Contains("The Captain of the Breach", _menu.Part("Box").Text2);
            Tap("GoOn");
            Assert.AreEqual("s1_5", _fights.Single().Stage);
            Assert.AreEqual(_calls.Battle!.Token, QuestFight.Now!.Token);
            _menu.ComeBack();
            Tap(MenuFrame.Main);
            Tap("GiveUp");
            Says("Battle given up", "The battle is over, and 6 energy came back.");
            Assert.IsNull(QuestFight.Now);
            Assert.AreEqual(106, _menu.Desk.Player.Daily.Energy.Points);
            Tap("Close");
            Tap(MenuFrame.Main);
            Assert.AreEqual("s2_4", _fights.Last().Stage);
        }

        /// <summary>
        /// T-101: he has gone on before the answer to Battle is there. No fight and no window opens over the next page. The fight that was paid is
        /// there still: the next tap on Battle asks about it.
        /// </summary>
        [Test]
        public void WhoHasGoneOnIsNotTakenIntoAFight([Values("starts", "open", "short")] string answer)
        {
            Tap("Stage/s2_4");
            if (answer == "open") _calls.Battle = QuestCalls.Make(PaperMenu.Config, new StartBattleRequest { Stage = "s1_5", Units = new long[] { 102 } }, _menu.Player.Units, 6);
            if (answer == "short") _menu.Player.Energy.Points = 0;
            _menu.Hold = true;
            Assert.IsTrue(_menu.Tap(MenuFrame.Main));
            _menu.Pass(100);
            Assert.IsTrue(_menu.Desk.Go(QuestPlaces.Columns));
            _menu.Hold = false;
            _menu.Pass(1500);
            Assert.IsEmpty(_fights);
            Assert.IsNotInstanceOf<OpenBattlePopUp>(_menu.Desk.PopUp);
            Assert.IsNotInstanceOf<EnergyPopUp>(_menu.Desk.PopUp);
            Assert.IsInstanceOf<Page>(_menu.Desk.Page);
            if (answer != "starts") return;
            Assert.IsNull(_menu.Desk.PopUp);
            Assert.AreEqual(93, _menu.Desk.Player.Daily.Energy.Points, "it was paid");
            _menu.Desk.Back();
            _menu.Pass(900);
            Tap(MenuFrame.Main);
            Tap("GoOn");
            Assert.AreEqual("s2_4", _fights.Single().Stage);
        }

        /// <summary>The same after he gave one up.</summary>
        [Test]
        public void WhoHasGoneOnReadsNothingAboutTheOldFight()
        {
            _calls.Battle = QuestCalls.Make(PaperMenu.Config, new StartBattleRequest { Stage = "s1_5", Units = new long[] { 102 } }, _menu.Player.Units, 6);
            Tap("Stage/s2_4");
            Tap(MenuFrame.Main);
            _menu.Hold = true;
            _menu.Tap("GiveUp");
            _menu.Pass(100);
            Assert.IsTrue(_menu.Desk.Go(QuestPlaces.Columns));
            _menu.Hold = false;
            _menu.Pass(1500);
            Assert.IsNull(_menu.Desk.PopUp);
            Assert.AreEqual(106, _menu.Desk.Player.Daily.Energy.Points);
        }

        /// <summary>While the pop-up asks what is open, and when that is over by then, nobody is locked in.</summary>
        [Test]
        public void TheOpenOneIsOverMeanwhile()
        {
            _calls.Battle = QuestCalls.Make(PaperMenu.Config, new StartBattleRequest { Stage = "s1_5", Units = new long[] { 102 } }, _menu.Player.Units, 6);
            _calls.Battle.FinishWithinMs = 0;
            Tap("Stage/s2_4");
            Tap(MenuFrame.Main);
            Assert.IsFalse(_menu.Has("GoOn"), "its time is over");
            Tap("Close");
            _menu.Hold = true;
            _menu.Tap(MenuFrame.Main);
            _menu.Pass(100);
            _calls.Battle = null;
            _menu.Hold = false;
            _menu.Pass(500);
            Assert.IsNull(_menu.Desk.PopUp);
            Tap(MenuFrame.Main);
            Assert.AreEqual(1, _fights.Count);
        }

        /// <summary>An older app would play another fight. It gives it back before anything is lost.</summary>
        [Test]
        public void AnotherVersion()
        {
            _calls.Off = 1;
            Tap("Stage/s2_4");
            Tap(MenuFrame.Main);
            Assert.IsEmpty(_fights);
            Assert.IsNull(_calls.Battle, "it was given up");
            Says("Update the game", "This version of the game would play that battle in another way, so it has ended. 7 energy came back. Please update the game and try again.");
            Assert.AreEqual(100, _menu.Desk.Player.Daily.Energy.Points);
            Assert.IsNull(QuestFight.Now);
            Tap("Close");

            // Too often today: then nothing comes back, and nobody says that it did.
            _calls.Back = 0;
            Tap(MenuFrame.Main);
            Says("Update the game", "This version of the game would play that battle in another way, so it has ended. No energy came back. Please update the game and try again.");
        }

        /// <summary>A stage that only the server has is no fight for this app either.</summary>
        [Test]
        public void AStageThatTheAppDoesNotKnow()
        {
            _calls.Battle = QuestCalls.Make(PaperMenu.Config, new StartBattleRequest { Stage = "s1_5", Units = new long[] { 102 } }, _menu.Player.Units, 6);
            _calls.Battle.Stage = "s9_9";
            Tap("Stage/s2_4");
            Tap(MenuFrame.Main);
            Tap("GoOn");
            Assert.IsEmpty(_fights);
            Assert.IsNull(_calls.Battle, "it was given up");
            Assert.IsNull(QuestFight.Now);
        }

        [Test]
        public void GivingUpBringsNothing()
        {
            _calls.Battle = QuestCalls.Make(PaperMenu.Config, new StartBattleRequest { Stage = "s1_5", Units = new long[] { 102 } }, _menu.Player.Units, 0);
            Tap("Stage/s2_4");
            Tap(MenuFrame.Main);
            Assert.AreEqual("You are in the middle of The Captain of the Breach. Go on, or give it up.", _menu.Part("Box").Text2);
            Tap("GiveUp");
            Says("Battle given up", "The battle is over. No energy came back.");
        }

        /// <summary>The start ended an old battle whose time was over. The player reads it before the new one begins.</summary>
        [Test]
        public void AnOldOneWasClosed()
        {
            _calls.Old = new ClosedBattle { Stage = "s1_5", CostBack = 6 };
            Tap("Stage/s2_4");
            Tap(MenuFrame.Main);
            Assert.IsEmpty(_fights);
            Says("An old battle has ended", "The time for The Captain of the Breach was over. 6 energy came back.");
            Tap("Yes");
            Assert.AreEqual("s2_4", _fights.Single().Stage);
            Assert.IsFalse(_menu.Has("Box"), "he reads it once");

            _menu.ComeBack();
            _calls.Battle = null;
            _calls.Old = new ClosedBattle { Stage = "s1_5" };
            Tap(MenuFrame.Main);
            Says("An old battle has ended", "The time for The Captain of the Breach was over. No energy came back.");
        }

        /// <summary>
        /// T-138: he has gone on before the answer to Battle says that an old one was closed. Nothing opens over the next page. He reads it as soon as
        /// he is back at the battle or at any list of battles, once, and no fight begins with it: the next tap on Battle asks about the new one.
        /// </summary>
        [Test]
        public void TheNewsWaits([Values("back", "at once", "quests", "scene")] string way)
        {
            _calls.Old = new ClosedBattle { Stage = "s1_5", CostBack = 6 };
            Tap("Stage/s2_4");
            _menu.Hold = true;
            Assert.IsTrue(_menu.Tap(MenuFrame.Main));
            _menu.Pass(100);
            Assert.IsTrue(_menu.Desk.Go(way == "quests" ? MenuFrame.Home : QuestPlaces.Columns));
            if (way != "at once") _menu.Pass(700); // else the page with Battle still leaves
            if (way == "scene") _menu.ComeBack(); // the answer finds nobody
            _menu.Hold = false;
            _menu.Pass(1500);
            Assert.IsNull(_menu.Desk.PopUp);

            if (way == "quests") _menu.Desk.Go("Quests");
            else _menu.Desk.Back();
            _menu.Pass(900);
            Says("An old battle has ended", "The time for The Captain of the Breach was over. 6 energy came back.");
            _menu.Desk.Refresh();
            _menu.Pass(300);
            Tap("Close");
            Assert.IsNull(_menu.Desk.PopUp, "once");
            Assert.IsEmpty(_fights);
            _menu.ComeBack();
            Assert.IsNull(_menu.Desk.PopUp, "once");
            if (way == "quests") Tap("Stage/s2_4");
            Tap(MenuFrame.Main);
            Tap("GoOn");
            Assert.AreEqual("s2_4", _fights.Single().Stage);
            Assert.IsNull(_menu.Desk.PopUp as MessagePopUp);
        }

        /// <summary>T-138: the app went away while it stood there unread. It is there again.</summary>
        [Test]
        public void TheNewsIsReadBeforeItGoes()
        {
            _calls.Old = new ClosedBattle { Stage = "s1_5", CostBack = 6 };
            Tap("Stage/s2_4");
            Tap(MenuFrame.Main);
            Assert.IsInstanceOf<MessagePopUp>(_menu.Desk.PopUp);
            _menu.ComeBack();
            Says("An old battle has ended", "The time for The Captain of the Breach was over. 6 energy came back.");
            Tap("Close");
            _menu.ComeBack();
            Assert.IsNull(_menu.Desk.PopUp);
        }

        /// <summary>Two were closed before he read of the first: he reads of both, in their order, and of none while an answer is still on its way.</summary>
        [Test]
        public void TwoOldOnesAreBothTold()
        {
            _calls.Old = new ClosedBattle { Stage = "s1_5", CostBack = 6 };
            Tap("Stage/s2_4");
            _menu.Hold = true;
            Assert.IsTrue(_menu.Tap(MenuFrame.Main));
            _menu.Pass(100);
            Assert.IsTrue(_menu.Desk.Go(QuestPlaces.Columns));
            _menu.Hold = false;
            _menu.Pass(1500);

            var first = _calls.Started.Single();
            _calls.Battle = null;
            _calls.Old = new ClosedBattle { Stage = "s1_4" };
            _menu.Hold = true;
            QuestFight.Start(_menu.Desk, first.Stage, first.Units, false, first.ConfigHash, () => { });
            _menu.Desk.Back();
            _menu.Pass(900);
            Assert.IsTrue(_menu.Desk.Busy);
            Assert.IsNull(_menu.Desk.PopUp, "not over an answer that is on its way");
            _menu.Hold = false;
            _menu.Pass(1500);
            Says("An old battle has ended", "The time for The Captain of the Breach was over. 6 energy came back.");
            Tap("Close");
            Says("An old battle has ended", "The time for " + Stages.Name(_menu.Desk, "s1_4") + " was over. No energy came back.");
            Tap("Close");
            Assert.IsNull(_menu.Desk.PopUp);
        }

        /// <summary>The time of the open one ends while the player thinks about it.</summary>
        [Test]
        public void TheTimeRunsOutMeanwhile()
        {
            _calls.Battle = QuestCalls.Make(PaperMenu.Config, new StartBattleRequest { Stage = "s1_5", Units = new long[] { 102 } }, _menu.Player.Units, 6);
            _calls.Battle.FinishWithinMs = 5000;
            Tap("Stage/s2_4");
            Tap(MenuFrame.Main);
            Assert.IsTrue(_menu.Has("GoOn"));
            _menu.Pass(5000);
            Assert.IsFalse(_menu.Has("GoOn"));
            Assert.AreEqual("The time for The Captain of the Breach is over. Give it up and get 6 energy back.", _menu.Part("Box").Text2);
            Tap("GiveUp");
            Assert.IsNull(_calls.Battle);
        }

        /// <summary>While the scene loads nothing takes a tap, and the fight that is coming is not given up.</summary>
        [Test]
        public void OnlyOneTapWhileTheFightLoads()
        {
            Tap("Stage/s2_4");
            Tap(MenuFrame.Main);
            foreach (var id in new[] { MenuFrame.Main, "Back", "Auto", "Tabs/Home" }) Assert.IsFalse(_menu.Tap(id), id);
            Assert.IsTrue(_menu.Desk.BackPressed(), "nor the gesture");
            _menu.Pass(3000);
            Assert.IsTrue(_menu.Has("Cost"));
            Assert.AreEqual(1, _fights.Count);
            Assert.AreEqual(1, _calls.Started.Count);
            _menu.ComeBack();
            Tap("Back");
            Assert.IsTrue(_menu.Has("Stage/s2_4"), "afterwards all is as before");
        }

        /// <summary>A fight that cannot open leaves nobody behind a dark sheet.</summary>
        [Test]
        public void AnotherOneLoadsAlready()
        {
            QuestFight.Open = _ => false;
            Tap("Stage/s2_4");
            Tap(MenuFrame.Main);
            Assert.IsNull(_menu.Desk.PopUp);
        }

        /// <summary>The menus went while the answer was on its way, or another player signed in: his is not the fight of the one before.</summary>
        [Test]
        public void TheFightBelongsToOnePlayer()
        {
            try
            {
                SignIn.Enter(Guid.NewGuid(), () => DateTimeOffset.UtcNow);
                Tap("Stage/s2_4");
                Tap(MenuFrame.Main);
                Assert.IsNotNull(QuestFight.Now);
                SignIn.Enter(Guid.NewGuid(), () => DateTimeOffset.UtcNow);
                Assert.IsNull(QuestFight.Now);
                _fights.Clear();
                _menu.Desk.End();
                QuestFight.Enter(_menu.Desk, _calls.Battle!, 0);
                Assert.IsEmpty(_fights, "nobody is there any more who wanted it");
                Assert.IsNull(QuestFight.Now);
            }
            finally { SignIn.Leave(); }
        }

        /// <summary>Without the config of the server no fight can begin, so a tap asks for it again.</summary>
        [Test]
        public void TheConfigIsAskedForAgain()
        {
            _menu.Server.Accidents.Enqueue(FakeServer.Accident.Fault);
            Tap("Stage/s2_4");
            _menu.Faults.Clear();
            Tap("Close");
            Assert.AreEqual("off", _menu.Part(MenuFrame.Main).Tint);
            Tap(MenuFrame.Main);
            Assert.IsNull(_menu.Part(MenuFrame.Main).Tint);

            // The server has another one since.
            _calls.Config = new string('b', 64);
            Tap(MenuFrame.Main);
            StringAssert.Contains("The game has changed", ((MessagePopUp)_menu.Desk.PopUp!).Says);
            Tap("Close");
            _calls.Config = new string('a', 64);
            _menu.Server.Arrived.Clear();
            Tap(MenuFrame.Main);
            CollectionAssert.Contains(_menu.Server.Calls, "GetConfigVersion");
            Tap(MenuFrame.Main);
            Assert.AreEqual(1, _fights.Count);
        }

        /// <summary>Between the list and Battle something was switched off, or the energy went elsewhere.</summary>
        [Test]
        public void ShutOrShortMeanwhile()
        {
            Tap("Stage/s2_4");
            _menu.Player.Energy = new EnergyInfo { Points = 1, Cap = 119, RefillPoints = 119, RefillPrice = FakePlayer.Goods(("crystals", 50)), RefillsLeft = 3, Offer = "offer-1" };
            _menu.Desk.Refresh();
            _menu.Pass(100);
            Tap(MenuFrame.Main);
            Assert.IsTrue(_menu.Desk.PopUp is EnergyPopUp);
            Tap("Close");
            _menu.Player.Off.Add(new SwitchedOff { Kind = SwitchKinds.Feature, Name = "Battles", Text = "We mend the arena." });
            _menu.Desk.Refresh();
            _menu.Pass(100);
            Tap(MenuFrame.Main);
            Assert.AreEqual("We mend the arena.", ((MessagePopUp)_menu.Desk.PopUp!).Says);
            Assert.IsEmpty(_calls.Started, "the app says it before the server has to");
        }

        /// <summary>The first week ends while the page stands there.</summary>
        [Test]
        public void TheFreeWeekEnds()
        {
            _menu.Player.Energy.StoryFreeUntilMs = _menu.Desk.Now.ToUnixTimeMilliseconds() + 4000;
            _menu.Desk.Refresh();
            _menu.Pass(100);
            Assert.AreEqual(("Battles 3", "0"), (_menu.Part("Battles/s2_4").Text, _menu.Part("Energy/s2_4").Text));
            Tap("Stage/s2_4");
            Assert.AreEqual("Energy cost: 0", _menu.Part("Cost").Text);
            _menu.Pass(4000);
            Assert.AreEqual("Energy cost: 7", _menu.Part("Cost").Text);
            _menu.Player.Energy.StoryFreeUntilMs = _menu.Desk.Now.ToUnixTimeMilliseconds() + 4000;
            _menu.Desk.Refresh();
            Tap("Back");
            Assert.AreEqual(("Battles 3", "0"), (_menu.Part("Battles/s2_4").Text, _menu.Part("Energy/s2_4").Text));
            _menu.Pass(4000);
            Assert.AreEqual(("Battles 3", "7"), (_menu.Part("Battles/s2_4").Text, _menu.Part("Energy/s2_4").Text));
        }

        /// <summary>The answer got lost: the same request again, and still one battle.</summary>
        [Test]
        public void ALostAnswer()
        {
            Tap("Stage/s2_4");
            for (var i = 0; i < 10; i++) _menu.Server.Accidents.Enqueue(FakeServer.Accident.LostAnswer);
            Tap(MenuFrame.Main);
            _menu.Server.Accidents.Clear();
            Assert.IsEmpty(_fights);
            Tap("Yes");
            Assert.AreEqual(1, _calls.Started.Count);
            Assert.AreEqual("s2_4", _fights.Single().Stage);
        }

        /// <summary>No answer, and the clock of the phone moved before Retry, forward or back: nobody can ask for that answer any more. The next tap finds the fight.</summary>
        [TestCase(25)]
        [TestCase(-2)]
        public void ALostStartAndAMovedClock(int hours)
        {
            Tap("Stage/s2_4");
            LoseAndMove(() => Tap(MenuFrame.Main), hours);
            Assert.IsEmpty(_fights);
            Assert.AreEqual(93, _menu.Desk.Player.Daily.Energy.Points, "it was paid, and the player sees it");
            Tap(MenuFrame.Main);

            Assert.IsTrue(_menu.Desk.PopUp is OpenBattlePopUp);
            Assert.AreEqual(93, _menu.Player.Energy.Points, "not paid twice");
            Tap("GoOn");
            Assert.AreEqual("s2_4", _fights.Single().Stage);
        }

        [TestCase(25)]
        [TestCase(-2)]
        public void ALostGivingUpAndAMovedClock(int hours)
        {
            Tap("Stage/s2_4");
            Tap(MenuFrame.Main);
            _menu.ComeBack();
            Tap(MenuFrame.Main);
            LoseAndMove(() => Tap("GiveUp"), hours);
            Assert.AreEqual(100, _menu.Desk.Player.Daily.Energy.Points, "it came back once");
            Assert.IsNull(QuestFight.Now);
            Tap(MenuFrame.Main);
            Assert.AreEqual(2, _fights.Count, "nothing is in the way of a new one");
        }

        private void LoseAndMove(Action tap, int hours)
        {
            for (var i = 0; i < 4; i++) _menu.Server.Accidents.Enqueue(FakeServer.Accident.LostAnswer);
            tap();
            _menu.Server.TimeMs += hours * 3_600_000L;
            Tap("Yes");
            Assert.AreEqual("No answer came", _menu.Part("Box").Text);
            Tap("Close");
            Assert.IsNull(_menu.Desk.PopUp);
        }

        /// <summary>The same words for each thing on both sides: a unit of the server is a unit of the fight, with items, tier and rules.</summary>
        [Test]
        public void AUnitOfTheServerIsAUnitOfTheFight()
        {
            var unit = QuestFight.ToSim(new BattleUnit
            {
                Unit = "u02",
                Tier = 3,
                MaxHealth = 10,
                Attack = 20,
                Defense = 30,
                Items = new[] { "eq_yoke_hammer", null, null },
                Worn = new[] { new BattleItem { StrengthBp = 1, PowerBp = 2, CooldownMs = 3 }, null, null },
                PlayerSlot = 1,
                UnitSlot = 2,
                Auto = new BattleAuto { Modes = new[] { 1, 2 }, Arts = 2, Rules = new[] { new BattleAutoRule { Condition = 1, Value = 5, Action = 4 } } },
            });
            Assert.AreEqual("u02", unit.UnitId);
            Assert.IsTrue(unit.Tier == (Tier)3);
            Assert.IsTrue(unit.MaxHealth == 10 && unit.Attack == 20 && unit.Defense == 30 && unit.PlayerSlot == 1 && unit.UnitSlot == 2);
            CollectionAssert.AreEqual(new[] { "eq_yoke_hammer", null, null }, unit.Equipment);
            Assert.IsTrue(unit.Worn[0] is { StrengthBp: 1, PowerBp: 2, CooldownMs: 3 } && unit.Worn[1] == null);
            Assert.IsTrue(unit.Auto.Modes.SequenceEqual(new[] { (AutoMode)1, (AutoMode)2 }) && unit.Auto.Arts == (Game.Sim.AutoArts)2);
            Assert.IsTrue(unit.Auto.Rules.Single() is { Condition: (Game.Sim.AutoCondition)1, Value: 5, Action: (ActionSlot)4 });
        }

        private sealed class Page : MenuPage
        {
            public override IEnumerable<Element> Parts() => Array.Empty<Element>();
        }
    }
}
