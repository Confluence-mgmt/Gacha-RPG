using System;
using System.IO;
using System.Linq;
using Game.BattleView;
using Game.Contracts;
using Game.Equip;
using Game.FirstSession;
using Game.Home;
using Game.Menu;
using Game.Menu.Tests;
using Game.Net.Tests;
using Game.Quests;
using Game.Quests.Tests;
using Game.Results;
using Game.Results.Tests;
using Game.Units;
using Game.Units.Tests;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>T-235: whoever loses learns what to do next. From the defeat to the books, and from there back into the fight, over the pages of five features.</summary>
    [NonParallelizable]
    public sealed class AfterADefeatTests
    {
        private const string Hopeless = "s2_4", Easy = "s1_3";

        private string _folder = "";
        private PaperMenu _menu = null!;
        private QuestCalls _quests = null!;
        private FightOrder? _order;
        private Func<FightOrder, bool> _open = null!;
        private Func<MenuDesk, MenuPage?>? _first;

        [SetUp]
        public void SetUp()
        {
            _folder = Path.Combine(Path.GetTempPath(), "lost-" + Guid.NewGuid().ToString("N"));
            _menu = new PaperMenu(HomePlaces.All().Concat(QuestPlaces.All()).Concat(UnitPlaces.All()).Concat(EquipPlaces.All()).Concat(SessionPlaces.All()).ToArray());
            _menu.Player.WithUnits().WithGear().WithItems();
            _quests = new QuestCalls(_menu.Player, PaperMenu.Config);
            _ = new ResultCalls(_menu.Player, _quests, PaperMenu.Config);
            _menu.Player.Energy.Points = 100;
            (_open, _first) = (QuestFight.Open, MenuPlaces.First);
            QuestFight.Open = order =>
            {
                _order = order;
                return true;
            };
            MenuPlaces.First = AfterTheFight.First;
            NewApp();
            _menu.Player.Progress.Session.Step = SessionStep.Finished;
            _menu.Player.Progress.Next = new NextInfo { Kind = NextKind.Story, Stage = Hopeless };
        }

        [TearDown]
        public void TearDown()
        {
            (QuestFight.Open, MenuPlaces.First) = (_open, _first);
            LostFights.Use(null, _ => { });
            _menu.Dispose();
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        /// <summary>The result page leads to Enhance for the weakest of this team, the main button there to the books for all, and then back to the fight. All of it with the one button that is orange.</summary>
        [Test]
        public void ADefeatLeadsToEnhance()
        {
            Lose();
            Assert.AreEqual("Defeat", _menu.Part("Head").Text);
            Assert.AreEqual(("main-button", "second-button"), (_menu.Part("Grow").Part, _menu.Part("Ok").Part), "one thing is next, and it is not OK");
            StringAssert.Contains(PaperMenu.Words.Name("unit.u04"), _menu.Part("Grow/Words").Text);
            Tap("Grow");
            Assert.IsInstanceOf<EnhancePage>(_menu.Desk.Page);
            Assert.AreEqual("61/90", _menu.Part("Line/0/Now").Text, "the weakest of the three who fought, and not the one at level 40 who stayed at home");
            Assert.AreEqual(("Books for the team", (string?)null), (_menu.Part("Main").Text, _menu.Part("Main").Tint));
            Tap("Main");
            Assert.IsInstanceOf<ShareBooksPopUp>(_menu.Desk.PopUp);
            Tap("Share", 3000);
            Tap("Close");
            Assert.AreEqual("To the battle", _menu.Part("Main").Text);
            Tap("Main");
            Assert.IsInstanceOf<PreparePage>(_menu.Desk.Page);
            Assert.AreEqual(PaperMenu.Words.Name("stage." + Hopeless), _menu.Part("Title").Text);
            Tap("Back");
            Assert.IsInstanceOf<StageListPage>(_menu.Desk.Page, "nothing of the defeat lies on the way any more");
        }

        /// <summary>Without books, or when nobody can use them, there is no button that leads nowhere, and OK is next as always.</summary>
        [Test]
        public void WithoutBooksThereIsNoSuchButton([Values(false, true)] bool isFull)
        {
            if (isFull) foreach (var unit in _menu.Player.Units) unit.Level = 90;
            else foreach (var book in new[] { "xp_big", "xp_fire" }) _menu.Player.Wallet[book] = 0;
            Lose();
            Assert.AreEqual("Defeat", _menu.Part("Head").Text);
            Assert.IsFalse(_menu.Has("Grow"));
            Assert.AreEqual("main-button", _menu.Part("Ok").Part);
        }

        /// <summary>
        /// The glowing button of Home, after a defeat with books in the bag: to the books and not into the fight, as often as he taps it and also after a new start of the app. As soon as the books
        /// are used it leads into the fight again.
        /// </summary>
        [Test]
        public void TheGlowDoesNotRunIntoTheWall()
        {
            Lose();
            Tap("Ok");
            for (var i = 0; i < 2; i++)
            {
                ToHome();
                Assert.AreEqual("Your books help first", _menu.Part("Continue").Text2 ?? _menu.Part("Continue").Text);
                Tap("Continue");
                Assert.IsInstanceOf<EnhancePage>(_menu.Desk.Page, "tap " + i);
                Tap("Back");
                Assert.IsInstanceOf<PreparePage>(_menu.Desk.Page, "who does not want to can fight all the same");
                NewApp(); // it stands in the file
            }
            ToHome();
            Tap("Continue");
            Tap("Main");
            Tap("Share", 3000);
            Tap("Close");
            ToHome();
            Tap("Continue");
            Assert.IsInstanceOf<PreparePage>(_menu.Desk.Page);

            // New books: they help too, for he has not won there yet.
            _menu.Player.Wallet["xp_big"] = 200;
            _menu.Desk.Refresh();
            ToHome();
            Tap("Continue");
            Assert.IsInstanceOf<EnhancePage>(_menu.Desk.Page);
        }

        /// <summary>
        /// Books used up, and the team still below what the stage is made for: the way leads by the Practice Yard, from the result, from Enhance and from Home. Three times at most, and never
        /// without the energy for it. Then the fight again, and after another defeat it begins anew.
        /// </summary>
        [Test]
        public void WithoutBooksTheWayLeadsByTheYard()
        {
            const string Yard = "d_xp_1", Next = "Win more books";
            _menu.Player.Items.RemoveAll(i => i.WornBy == 0); // or the way leads by Auto equip as well: GearBeforeTheFightTests
            foreach (var unit in _menu.Player.Units) unit.Level = 12;
            foreach (var book in new[] { "xp_big", "xp_fire" }) _menu.Player.Wallet[book] = 0;
            Lose();
            Assert.AreEqual((Next, "second-button"), (_menu.Part("Grow").Text, _menu.Part("Ok").Part));
            StringAssert.Contains(PaperMenu.Words.Name("stage." + Yard), _menu.Part("Grow/Words").Text);
            Tap("Grow");
            At(Yard);

            for (var i = 0; i < 3; i++)
            {
                ToHome();
                StringAssert.Contains(PaperMenu.Words.Name("stage." + Yard), _menu.Part("Continue").Text2 ?? _menu.Part("Continue").Text);
                Tap("Continue");
                At(Yard);
                if (i == 1) LostFights.Lost(Yard, new long[] { 101, 102, 104 }); // also this one does not take the place of the one that matters
                else LostFights.Won(Yard);
                NewApp();
            }
            ToHome();
            Tap("Continue");
            At(Hopeless);

            LostFights.Lost(Hopeless, new long[] { 101, 102, 104 });
            _menu.Player.Wallet["xp_big"] = 3;
            _menu.Desk.Refresh();
            ToHome();
            Tap("Continue");
            Assert.AreEqual("Books for the team", _menu.Part("Main").Text, "what lies there comes first");
            Tap("Main");
            Tap("Share", 3000);
            Tap("Close");
            Assert.AreEqual(Next, _menu.Part("Main").Text);
            Tap("Main");
            At(Yard);

            _menu.Player.Energy.Points = 3;
            _menu.Desk.Refresh();
            ToHome();
            Tap("Continue");
            Assert.AreNotEqual(PaperMenu.Words.Name("stage." + Yard), _menu.Has("Title") ? _menu.Part("Title").Text : null, "no energy for it");
            _menu.Player.Energy.Points = 100;
            foreach (var unit in _menu.Player.Units) unit.Level = 25;
            _menu.Desk.Refresh();
            ToHome();
            Tap("Continue");
            At(Hopeless); // it is made for 25

            void At(string stage)
            {
                Assert.IsInstanceOf<PreparePage>(_menu.Desk.Page);
                Assert.AreEqual(PaperMenu.Words.Name("stage." + stage), _menu.Part("Title").Text);
            }
        }

        /// <summary>
        /// He loses with the very level that the stage is made for. The same team would run into the same wall: the glow led there, and of a hundred new players three lost three times. So the way goes by the
        /// yard until the team has grown, over the real pages, and then into the fight.
        /// </summary>
        [Test]
        public void ADefeatAtTheRightLevelLeadsByTheYardToo()
        {
            foreach (var unit in _menu.Player.Units) unit.Level = 25; // it is made for 25
            foreach (var book in new[] { "xp_big", "xp_fire" }) _menu.Player.Wallet[book] = 0;
            Lose();
            Assert.AreEqual("Your team needs to be stronger for this battle. " + PaperMenu.Words.Name("stage.d_xp_1") + " brings books.", _menu.Part("Grow/Words").Text, "its level is not the reason");
            Tap("Ok");
            Assert.IsNotNull(LostFights.Yard(_menu.Desk, Hopeless));
            NewApp();
            Assert.IsNotNull(LostFights.Yard(_menu.Desk, Hopeless), "it stands in the file");
            ToHome();
            Tap("Continue");
            Assert.IsInstanceOf<PreparePage>(_menu.Desk.Page);
            Assert.AreEqual(PaperMenu.Words.Name("stage.d_xp_1"), _menu.Part("Title").Text);
            foreach (var (level, leads) in new[] { (29, true), (30, false) })
            {
                foreach (var unit in _menu.Player.Units) unit.Level = level;
                _menu.Desk.Refresh();
                _menu.Pass(500);
                Assert.AreEqual(leads, LostFights.Yard(_menu.Desk, Hopeless) != null, "level " + level);
            }

            // One fight in the yard does not make it forget with what it lost.
            foreach (var unit in _menu.Player.Units) unit.Level = 27;
            _menu.Desk.Refresh();
            _menu.Pass(500);
            LostFights.Won("d_xp_1");
            NewApp();
            Assert.IsNotNull(LostFights.Yard(_menu.Desk, Hopeless), "27 is more than the stage is made for, and less than he needs");
            foreach (var unit in _menu.Player.Units) unit.Level = 30;
            _menu.Desk.Refresh();
            _menu.Pass(500);
            Assert.IsNull(LostFights.Yard(_menu.Desk, Hopeless), "five more than when he lost, and not than after the yard");

            // A file from before knows no level. It is noted with the first look.
            File.WriteAllText(Directory.GetFiles(_folder, "*.lost").Single(), Hopeless + " 0 101 102 104");
            foreach (var unit in _menu.Player.Units) unit.Level = 25;
            _menu.Desk.Refresh();
            _menu.Pass(500);
            NewApp();
            Assert.IsNotNull(LostFights.Yard(_menu.Desk, Hopeless));
        }

        /// <summary>
        /// He loses below the level of the stage, and has books: the result asks for the books first. The level of the defeat is noted all the same, before he uses them. Grown past the level of the stage
        /// he goes into the fight, and not into the yard.
        /// </summary>
        [Test]
        public void TheLevelOfTheDefeatIsNotedBeforeTheBooksAreUsed()
        {
            foreach (var unit in _menu.Player.Units) unit.Level = 22;
            Lose();
            StringAssert.StartsWith("You still have books", _menu.Part("Grow/Words").Text);
            Tap("Ok");
            foreach (var book in new[] { "xp_big", "xp_fire" }) _menu.Player.Wallet[book] = 0;
            foreach (var unit in _menu.Player.Units) unit.Level = 26;
            _menu.Desk.Refresh();
            NewApp();
            ToHome();
            Tap("Continue");
            Assert.IsInstanceOf<PreparePage>(_menu.Desk.Page);
            Assert.AreEqual(PaperMenu.Words.Name("stage." + Hopeless), _menu.Part("Title").Text);
        }

        /// <summary>Nobody of the team can take a book any more: the yard would give him what helps nobody. With one who can, it is a way again.</summary>
        [Test]
        public void WhoeverCannotGrowIsNotLedToTheYard()
        {
            foreach (var unit in _menu.Player.Units) (unit.Tier, unit.Level) = (0, 40);
            _menu.Player.Wallet["xp_big"] = 500;
            const string Made40 = "s3_1";
            Assert.AreEqual(40, PaperMenu.Config.Tables.StageTable.FindById(Made40).Level);
            _menu.Start();
            LostFights.Lost(Made40, new long[] { 101, 102, 104 });
            Assert.IsNull(LostFights.Help(_menu.Desk, Made40));
            Assert.IsNull(LostFights.Yard(_menu.Desk, Made40));
            _menu.Player.Units.Single(u => u.Id == 102).Tier = 1;
            _menu.Player.Wallet["xp_big"] = 0;
            _menu.Desk.Refresh();
            _menu.Pass(500);
            Assert.IsNotNull(LostFights.Yard(_menu.Desk, Made40));
        }

        /// <summary>He loses the yard itself, with nothing else kept: the way does not lead into it once more. A lower one, if there is one. And it is forgotten when he wins it.</summary>
        [Test]
        public void ALostYardIsNotItsOwnWay()
        {
            var team = new long[] { 101, 102, 104 };
            foreach (var book in new[] { "xp_big", "xp_fire" }) _menu.Player.Wallet[book] = 0;
            foreach (var unit in _menu.Player.Units) unit.Level = 12;
            _menu.Start();
            CollectionAssert.IsSubsetOf(new[] { "d_xp_1", "d_xp_2" }, _menu.Desk.Player.Progress.Daily.Select(d => d.Id));
            LostFights.Lost("d_xp_1", team);
            Assert.IsNull(LostFights.Yard(_menu.Desk, "d_xp_1"), "there is none below it, and none above it either");

            foreach (var unit in _menu.Player.Units) unit.Level = 32;
            _menu.Desk.Refresh();
            _menu.Pass(1000);
            LostFights.Won("d_xp_1");
            for (var i = 0; i < 5; i++) LostFights.Lost("d_xp_2", team); // each time he loses it, it begins anew
            Assert.AreEqual("d_xp_1", LostFights.Yard(_menu.Desk, "d_xp_2"));
            for (var i = 0; i < 3; i++) LostFights.Won("d_xp_1");
            Assert.IsNull(LostFights.Yard(_menu.Desk, "d_xp_2"), "often enough");
            LostFights.Lost("d_xp_2", team);
            Assert.AreEqual("d_xp_1", LostFights.Yard(_menu.Desk, "d_xp_2"));
            LostFights.Won("d_xp_2");
            Assert.IsNull(LostFights.Yard(_menu.Desk, "d_xp_2"), "he has won it");
        }

        /// <summary>He wins it at last, over the real pages: nothing leads to the books any more, though more of them lie there.</summary>
        [Test]
        public void AWinForgetsTheDefeat()
        {
            Lose();
            Tap("Ok");
            Assert.IsNotNull(LostFights.Help(_menu.Desk, Hopeless));
            _quests.Health = 20_000_000;
            Fight();
            Assert.IsFalse(_menu.Has("Grow"));
            Assert.IsNull(LostFights.Help(_menu.Desk, Hopeless));
            NewApp();
            Assert.IsNull(LostFights.Help(_menu.Desk, Hopeless), "also in the file");
            Assert.IsNotNull(TeamBooks.Weakest(_menu.Desk, new long[] { 101, 102, 104 }), "books there are");
        }

        /// <summary>The account is deleted, and its files with it: the app does not remember the defeat either.</summary>
        [Test]
        public void TheDefeatGoesWithTheAccount()
        {
            _menu.Start();
            LostFights.Lost(Hopeless, new long[] { 101, 102, 104 });
            Assert.IsNotNull(LostFights.Help(_menu.Desk, Hopeless));
            Directory.Delete(_folder, true);
            Game.App.AccountPlaces.ForgetMemories();
            Assert.IsNull(LostFights.Help(_menu.Desk, Hopeless));
        }

        /// <summary>Only the fight that he lost: another one, and one that he has won since, begin as always.</summary>
        [Test]
        public void OnlyTheFightThatWasLost()
        {
            Lose();
            Tap("Ok");
            _menu.Player.Progress.Next = new NextInfo { Kind = NextKind.Story, Stage = Easy };
            _menu.Desk.Refresh();
            ToHome();
            Tap("Continue");
            Assert.IsInstanceOf<PreparePage>(_menu.Desk.Page);

            LostFights.Lost(Easy, new long[] { 101, 102, 104 });
            ToHome();
            Tap("Continue");
            Assert.IsInstanceOf<EnhancePage>(_menu.Desk.Page);
            LostFights.Won(Hopeless);
            Assert.IsNotNull(LostFights.Help(_menu.Desk, Easy));
            LostFights.Won(Easy);
            Assert.IsNull(LostFights.Help(_menu.Desk, Easy));
        }

        private void Lose()
        {
            _quests.Health = 10;
            _menu.Start();
            Fight();
        }

        private void Fight()
        {
            ToHome();
            Tap("Quests");
            Tap("Stage/" + Hopeless);
            Tap(MenuFrame.Main);
            ResultCalls.Play(PaperMenu.Config, _order!, (order, fight, tally, phase) => AfterTheFight.Ended(order, fight, tally, phase, null));
            _menu.Desk.End();
            _menu.ComeBack();
            _menu.Pass(500);
        }

        private void ToHome()
        {
            _menu.Desk.Go(MenuFrame.Home);
            _menu.Pass(1000);
            while (_menu.Desk.PopUp != null && _menu.Has("Close")) Tap("Close"); // the reward of the day
        }

        private void NewApp()
        {
            AfterTheFight.Keeper = new ResultKeeper(_folder, text => throw new AssertionException(text));
            LostFights.Use(_folder, text => throw new AssertionException(text));
        }

        private void Tap(string id, float wait = 1000)
        {
            Assert.IsTrue(_menu.Tap(id), id + " takes no tap: " + string.Join(", ", _menu.Ids));
            _menu.Pass(wait);
        }
    }
}
