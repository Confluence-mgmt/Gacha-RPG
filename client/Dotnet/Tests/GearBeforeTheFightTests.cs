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
using Game.UiKit;
using Game.Units;
using Game.Units.Tests;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>
    /// T-218: new players own two to five items and wear one, and nothing told them. Before a fight that is made for more than their level the glowing button leads to Auto equip, once for what lies
    /// there, and from there on into the fight.
    /// </summary>
    [NonParallelizable]
    public sealed class GearBeforeTheFightTests
    {
        private const string Hard = "s2_4", Says = "First put on better items";
        private static readonly Guid Me = Guid.NewGuid();

        private string _folder = "";
        private PaperMenu _menu = null!;
        private SessionMemory _memory = null!;

        [SetUp]
        public void SetUp()
        {
            _folder = Path.Combine(Path.GetTempPath(), "gear-" + Guid.NewGuid().ToString("N"));
            _memory = SessionPlaces.Memory;
            NewApp();
            Begin(PaperMenu.Glasses[0].Glass);
        }

        [TearDown]
        public void TearDown()
        {
            SessionPlaces.Memory = _memory;
            LostFights.Use(null, _ => { });
            _menu.Dispose();
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        /// <summary>One main button after the other: Continue, Auto equip, Finish, and there is Battle.</summary>
        [Test]
        public void TheGlowLeadsToAutoEquipAndOnIntoTheFight()
        {
            Assert.AreEqual(Says, Line());
            Tap("Continue");
            Assert.IsInstanceOf<ColumnsPage>(_menu.Desk.Page);
            Assert.AreEqual(("main-button", "second-button"), (_menu.Part("Auto").Part, _menu.Part("Finish").Part), "one thing is next");
            Tap("Auto", 5000);
            Assert.Greater(_menu.Player.Items.Count(i => i.WornBy != 0), 1);
            Assert.AreEqual(("second-button", "main-button"), (_menu.Part("Auto").Part, _menu.Part("Finish").Part), "it is done");
            Assert.IsNull(BetterGear.Newest(_menu.Desk, UnitsPage.TeamOf(_menu.Desk, 1)), "this phone and the server agree that nothing is left to do");
            Tap("Finish");
            Assert.IsInstanceOf<PreparePage>(_menu.Desk.Page);
            Assert.AreEqual(PaperMenu.Words.Name("stage." + Hard), _menu.Part("Title").Text);
            ToHome();
            Assert.AreNotEqual(Says, Line());
        }

        /// <summary>Whoever does not want to is not asked again, also after a new start of the app. For something newer he is, once.</summary>
        [Test]
        public void ItLeadsThereOnce()
        {
            Tap("Continue");
            Tap("Finish");
            Assert.IsInstanceOf<PreparePage>(_menu.Desk.Page, "he can fight all the same");
            for (var i = 0; i < 2; i++)
            {
                NewApp(); // it stands in the file
                ToHome();
                Assert.AreNotEqual(Says, Line());
                Tap("Continue");
                Assert.IsInstanceOf<PreparePage>(_menu.Desk.Page, "time " + i);
            }
            _menu.Player.Items.Add(new ItemInfo { Id = 400, Item = "eq_worn_clapper_spear", Level = 9 });
            _menu.Desk.Refresh();
            ToHome();
            Assert.AreEqual(Says, Line());
            Tap("Continue");
            Assert.IsInstanceOf<ColumnsPage>(_menu.Desk.Page);
        }

        /// <summary>Not before a fight that the team is strong enough for, and not when nothing free is better than what they wear.</summary>
        [Test]
        public void ElseItLeadsIntoTheFight([Values(false, true)] bool isEasy)
        {
            if (isEasy) foreach (var unit in _menu.Player.Units) unit.Level = 40;
            else _menu.Player.Items.RemoveAll(i => i.WornBy == 0);
            _menu.Desk.Refresh();
            ToHome();
            Assert.AreNotEqual(Says, Line());
            Tap("Continue");
            Assert.IsInstanceOf<PreparePage>(_menu.Desk.Page);
        }

        /// <summary>After a defeat with a better item there as well: first the books, then the yard, then the items, and the button says each time where it leads.</summary>
        [Test]
        public void BooksAndYardComeFirst()
        {
            var books = _menu.Player.Wallet.Where(w => w.Key.StartsWith("xp_", StringComparison.Ordinal)).ToDictionary(w => w.Key, w => w.Value);
            foreach (var book in books.Keys) _menu.Player.Wallet[book] = 0;
            LostFights.Lost(Hard, UnitsPage.TeamOf(_menu.Desk, 1).Where(u => u != null).Select(u => u!.Id).ToArray());
            void Leads<T>(string line, string? title = null)
            {
                _menu.Desk.Refresh();
                ToHome();
                Assert.AreEqual(line, Line());
                Tap("Continue");
                Assert.IsInstanceOf<T>(_menu.Desk.Page);
                if (title != null) Assert.AreEqual(title, _menu.Desk.Page!.Title);
            }
            var yard = PaperMenu.Words.Name("stage.d_xp_1");
            Leads<PreparePage>("Win books: " + yard, yard);
            foreach (var (book, count) in books) _menu.Player.Wallet[book] = count;
            Leads<EnhancePage>("Your books help first");
            LostFights.Won(Hard);
            Leads<ColumnsPage>(Says);
        }

        /// <summary>Home asks with every picture while a banner slides. Three thousand items took a fifth of a second each time, now it is a thousandth or two.</summary>
        [Test]
        public void AFullBagCostsNothing()
        {
            for (var i = 0; i < 3000; i++) _menu.Player.Items.Add(new ItemInfo { Id = 1000 + i, Item = "eq_worn_clapper_spear", Level = 1 });
            _menu.Desk.Refresh();
            _menu.Pass(1000);
            var team = UnitsPage.TeamOf(_menu.Desk, 1);
            Assert.IsNotNull(BetterGear.Newest(_menu.Desk, team));
            var best = double.MaxValue; // the best of many: another program may take the time of one
            for (var i = 0; i < 20; i++)
            {
                var clock = System.Diagnostics.Stopwatch.StartNew();
                BetterGear.Newest(_menu.Desk, team);
                best = Math.Min(best, clock.Elapsed.TotalMilliseconds);
            }
            TestContext.Out.WriteLine($"{best:0.00} ms");
            Assert.Less(best, 20);
        }

        /// <summary>From the team page it is as it was: Finish is what he sees first.</summary>
        [Test]
        public void ThePageItselfIsAsBefore()
        {
            _menu.Desk.Go(UnitPlaces.Columns, 1);
            _menu.Pass(1000);
            Assert.AreEqual(("second-button", "main-button"), (_menu.Part("Auto").Part, _menu.Part("Finish").Part));
        }

        /// <summary>For the preview, and with it for the measure of the places.</summary>
        [Test]
        public void PiecesForThePreview()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                _menu.Dispose();
                Directory.Delete(_folder, true);
                NewApp();
                Begin(glass);
                _menu.WritePieces("Home-items-help", name);
                Tap("Continue");
                _menu.WritePieces("Equip-columns-before-the-fight", name);
            }
        }

        private void Begin(Glass glass)
        {
            _menu = new PaperMenu(glass, HomePlaces.All().Concat(QuestPlaces.All()).Concat(UnitPlaces.All()).Concat(EquipPlaces.All()).Concat(SessionPlaces.All()).ToArray());
            _menu.Player.WithUnits().WithGear().WithItems();
            _ = new QuestCalls(_menu.Player, PaperMenu.Config);
            _menu.Player.Energy.Points = 100;
            foreach (var unit in _menu.Player.Units) unit.Level = 12;
            _menu.Player.Progress.Session.Step = SessionStep.Finished;
            _menu.Player.Progress.Next = new NextInfo { Kind = NextKind.Story, Stage = Hard };
            _menu.Start();
            ToHome();
        }

        private void NewApp()
        {
            Directory.CreateDirectory(_folder);
            SessionPlaces.Memory = new SessionMemory(_folder, () => Me, text => throw new AssertionException(text));
            LostFights.Use(_folder, text => throw new AssertionException(text));
        }

        private string? Line() => _menu.Part("Continue").Text2 ?? _menu.Part("Continue").Text;

        private void ToHome()
        {
            _menu.Desk.Go(MenuFrame.Home);
            _menu.Pass(1000);
            while (_menu.Desk.PopUp != null && _menu.Has("Close")) Tap("Close"); // the reward of the day, a scene of the story
        }

        private void Tap(string id, float wait = 1000)
        {
            Assert.IsTrue(_menu.Tap(id), id + " takes no tap: " + string.Join(", ", _menu.Ids));
            _menu.Pass(wait);
        }
    }
}
