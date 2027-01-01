using System;
using System.Linq;
using System.Reflection;
using Game.Contracts;
using Game.Home;
using Game.Menu;
using Game.Menu.Tests;
using Game.Net.Tests;
using Game.UiKit;
using Game.UiKit.Tests;
using Game.Units;
using NUnit.Framework;

namespace Game.Expedition.Tests
{
    /// <summary>The map, who goes, the chest, and the button on Home, without Unity.</summary>
    public sealed class ExpeditionPageTests
    {
        private PaperMenu _menu = null!;
        private FakeExpedition _server = null!;
        private ExpeditionWatch _watch = null!;

        [TearDown]
        public void Close()
        {
            _menu?.Dispose();
            ExpeditionPage.Still = ChestPopUp.Still = null;
        }

        /// <summary>Done when 4: round, in its place, and the sign says how many chests wait, from the second in which one is due.</summary>
        [Test]
        public void TheButtonOnHome()
        {
            Open(home: true, before: () => _server.Away("gate", 1.99875, 101)); // 4.5 seconds are left
            Assert.IsNull(_menu.Part("Expedition").Mark, "nobody is back");
            Assert.AreEqual(("icon-button", "round", "Expedition"), (_menu.Part("Expedition").Part, _menu.Part("Expedition").Form, _menu.Part("Expedition").Text));
            Pass(4000);
            Assert.AreEqual("1", _menu.Part("Expedition").Mark);
            _menu.Server.TimeMs += 10_000; // the stand-in for the server has a clock that a test moves by hand
            _menu.Tap("Expedition");
            Pass(1000);
            Assert.IsTrue(_menu.Tap("Open/0"));
            Pass(4000);
            Assert.IsTrue(_menu.Tap("Close"));
            Pass(1000);
            Assert.IsTrue(_menu.Tap("Tabs/Home"));
            Pass(1000);
            Assert.IsInstanceOf<HomePage>(_menu.Desk.Page);
            Assert.IsNull(_watch.Mark);
            Assert.IsNull(_menu.Part("Expedition").Mark);
        }

        /// <summary>Before the first way is open there is no button, and in the first session neither.</summary>
        [Test]
        public void NoButtonBeforeItsTime()
        {
            Open(home: true, before: () => _server.Places.ForEach(p => p.Open = false));
            Assert.IsFalse(_menu.Has("Expedition"));
            _server["gate"].Open = true;
            _menu.ComeBack(); // from the fight that opened it
            Pass(1000);
            Assert.IsTrue(_menu.Has("Expedition"));
        }

        [Test]
        public void TheMapSaysWhoIsWhere()
        {
            Open(before: () =>
            {
                _server.Away("gate", 2.5, 101);
                _server.Away("harbor", .8, 102, 104);
                _server["tree"].Open = false;
            });
            Assert.AreEqual("They are back!", _menu.Part("Time/0").Text);
            Assert.IsTrue(_menu.Has("Chest/0") && _menu.Has("Open/0"));
            Assert.AreEqual("5 h 12 min", _menu.Part("Time/1").Text);
            Assert.AreEqual(.8f / 6, _menu.Part("Bar/1").Value, .001f);
            Assert.AreEqual(new[] { "stand_u02", "stand_u04" }, new[] { _menu.Part("Hero/1/0").Art, _menu.Part("Hero/1/1").Art });
            Assert.IsFalse(_menu.Has("Chest/1") || _menu.Has("Open/1") || _menu.Has("Send/1"));
            Assert.AreEqual("Win stage 2-10 first", _menu.Part("Time/2").Text);
            Assert.IsFalse(_menu.Has("Send/2"));
            // They walk, and a minute later the plate says so.
            var before = _menu.Place("Hero/1/0").Y;
            _menu.Pass(200);
            Assert.AreNotEqual(before, _menu.Place("Hero/1/0").Y);
            _menu.Pass(60_000);
            Assert.AreEqual("5 h 11 min", _menu.Part("Time/1").Text);
            // Who wants less movement sees them stand.
            ExpeditionPage.Still = () => true;
            _menu.Pass(100);
            before = _menu.Place("Hero/1/0").Y;
            _menu.Pass(200);
            Assert.AreEqual(before, _menu.Place("Hero/1/0").Y);
        }

        /// <summary>The app counts by the clock of the server. Set the phone ahead and nothing is there earlier: there is nothing in the page that asks the phone.</summary>
        [Test]
        public void TheClockOfThePhoneIsNotAsked()
        {
            foreach (var file in System.IO.Directory.GetFiles(System.IO.Path.Combine(KitFiles.Assets, "Game/Expedition"), "*.cs", System.IO.SearchOption.AllDirectories).Where(f => !f.Contains("Tests")))
                foreach (var word in new[] { "DateTime.", "DateTimeOffset.UtcNow", "DateTimeOffset.Now", "Stopwatch" })
                    StringAssert.DoesNotContain(word, System.IO.File.ReadAllText(file), file);
        }

        /// <summary>Two taps send the strongest who are free. Who is away is marked and does not go twice.</summary>
        [Test]
        public void TwoTapsAndTheyAreGone()
        {
            Open(before: () => _server.Away("gate", 1, 101));
            _menu.Tap("Send/1");
            Pass(1000);
            Assert.AreEqual(("head_u02", "head_u04"), (_menu.Part("Group/0").Art, _menu.Part("Group/1").Art));
            _menu.Tap("Card/3"); // the last one: Kaeda, who is at the gate
            Pass(1000);
            Assert.IsInstanceOf<MessagePopUp>(_menu.Desk.PopUp);
            _menu.Tap("Close");
            Pass(1000);
            _menu.Tap("Card/2");
            Pass(300);
            Assert.AreEqual(("head_u04", "head_u05"), (_menu.Part("Group/0").Art, _menu.Part("Group/1").Art), "the new one takes the place of the first");
            _menu.Tap("Main");
            Pass(1000);
            Assert.IsInstanceOf<ExpeditionPage>(_menu.Desk.Page);
            CollectionAssert.AreEqual(new long[] { 104, 105 }, _server["harbor"].Journey!.UnitIds);
            Assert.AreEqual("6 h", _menu.Part("Time/1").Text);
        }

        [Test]
        public void TooFewDoNotGo()
        {
            Open();
            _menu.Tap("Send/1");
            Pass(1000);
            _menu.Tap("Card/0");
            Pass(300);
            _menu.Tap("Main");
            Pass(500);
            Assert.IsInstanceOf<MessagePopUp>(_menu.Desk.PopUp);
            Assert.IsNull(_server["harbor"].Journey);
        }

        /// <summary>A storm of taps asks once. The chest falls, opens and gives, and what it gives is counted at the top.</summary>
        [Test]
        public void TheChestOpensOnce()
        {
            Open(before: () => _server.Away("tree", 13, 101, 102, 104));
            _menu.Hold = true;
            for (var i = 0; i < 5; i++) _menu.Tap("Open/2");
            _menu.Hold = false;
            Pass(200);
            Assert.AreEqual(1, _menu.Server.Arrived.Count(call => call.ToString()!.Contains("OpenChest")));
            Assert.IsInstanceOf<ChestPopUp>(_menu.Desk.PopUp);
            Assert.AreEqual("184,250", _menu.Part("Top/Gold").Text, "it counts when it is taken");
            Assert.IsFalse(_menu.Desk.PopUp!.HasClose);
            Pass(3000);
            Assert.AreEqual(new[] { "4,000", "12", "2" }, Enumerable.Range(0, 3).Select(i => _menu.Part("Got/" + i + "/Count").Text).ToArray());
            _menu.Tap("Close");
            Pass(2500);
            Assert.AreEqual("188,250", _menu.Part("Top/Gold").Text);
            Assert.AreEqual(46, _menu.Desk.Player.Count("xp_big"));
            Assert.IsTrue(_menu.Has("Send/2"));
        }

        /// <summary>One tap ends the show, and nothing is lost when the app goes away in the middle of it.</summary>
        [Test]
        public void ATapEndsTheShow()
        {
            Open(before: () => _server.Away("gate", 3, 101));
            _menu.Tap("Open/0");
            Pass(400);
            _menu.Tap("Skip");
            Pass(50);
            Assert.AreEqual("300", _menu.Part("Got/0/Count").Text);
            _menu.ComeBack();
            Pass(500);
            Assert.AreEqual("184,550", _menu.Part("Top/Gold").Text);
        }

        /// <summary>Another phone was faster: the player reads it, and the map is as it is now.</summary>
        [Test]
        public void AnotherPhoneWasFaster()
        {
            Open(before: () => _server.Away("gate", 3, 101));
            _server["gate"].Journey = null;
            _menu.Tap("Open/0");
            Pass(1000);
            Assert.IsTrue(_menu.Pieces.Any(p => p.Text == "This chest was opened already."));
            _menu.Tap("Close");
            Pass(1000);
            Assert.IsTrue(_menu.Has("Send/0"));
        }

        [Test]
        public void EveryWordIsThere()
        {
            foreach (var field in typeof(TextIds).GetFields(BindingFlags.Public | BindingFlags.Static)) Assert.IsTrue(PaperMenu.Words.HasText((string)field.GetValue(null)!), field.Name);
            foreach (var field in typeof(ExpeditionErrorCodes).GetFields(BindingFlags.Public | BindingFlags.Static)) Assert.IsTrue(PaperMenu.Words.HasText("refused." + field.GetValue(null)), field.Name);
            foreach (var place in PaperMenu.Config.Expedition!.Places) Assert.IsTrue(PaperMenu.Words.HasName("expedition." + place.Id), place.Id);
        }

        [Test]
        public void PiecesForThePreview()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                Open(glass: glass, before: () =>
                {
                    _server.Away("gate", 2.5, 101);
                    _server.Away("harbor", 2.3, 102, 104);
                    _server["tree"].Open = false;
                });
                Write("Expedition", name);
                _menu.Tap("Open/0");
                _menu.Pass(1150);
                Write("Expedition-chest", name);
                _menu.Pass(3000);
                Write("Expedition-chest-open", name);
                _menu.Dispose();
                Open(glass: glass, before: () => _server.Away("gate", .9, 105));
                Write("Expedition-free", name);
                _menu.Tap("Send/2");
                _menu.Pass(1000);
                Write("Expedition-send", name);
                _menu.Dispose();
                Open(glass: glass, before: () =>
                {
                    _server.Away("gate", 1.99, 105);
                    _server.Away("harbor", 5.2, 103, 110);
                    _server.Away("tree", 7, 107, 115, 101);
                });
                Write("Expedition-all-away", name);
                _menu.Dispose();
                Open(home: true, glass: glass, before: () => _server.Away("gate", 2.5, 101));
                Write("Expedition-home", name);
                _menu.Dispose();
            }
        }

        private void Write(string page, string glass)
        {
            CollectionAssert.IsEmpty(_menu.Pieces.Where(p => p.Kind == PieceKind.Word && !Letters.Fit(p, _menu.Look)).Select(p => $"{p.Id} \"{p.Text}\""), page + " " + glass);
            _menu.WritePieces(page, glass);
        }

        /// <summary>The map, or Home with its button.</summary>
        private void Open(bool home = false, Action? before = null, Glass? glass = null)
        {
            _watch = new ExpeditionWatch();
            // As UnitsFeature does at the start of the app.
            TeamStrip.Read(System.IO.File.ReadAllText(System.IO.Path.Combine(KitFiles.Assets, "Game/Units/Resources/" + TeamStrip.Figures + ".txt")));
            var places = MenuFrame.Tabs.Skip(1).Select(id => new MenuPlace(id, _ => { })).Append(ExpeditionPlaces.Map(_watch));
            if (home) places = places.Append(new MenuPlace(MenuFrame.Home, () => new HomePage())).Concat(new[] { "Quests", "Arena", "Exploring", "Town", "Join", "Raid", "Missions", "Gifts", "Items" }.Select(id => new MenuPlace(id, _ => { })));
            _menu = new PaperMenu(glass ?? PaperMenu.Glasses[0].Glass, places.ToArray());
            foreach (var (id, unit, level) in new[] { (103L, "u03", 35), (107L, "u07", 30), (110L, "u10", 28), (115L, "u15", 24), (108L, "u08", 20) })
                if (glass != null) _menu.Player.Units.Add(FakePlayer.Unit(id, unit, 2, level));
            _server = new FakeExpedition(_menu.Player);
            before?.Invoke();
            _menu.Start();
            if (home)
            {
                Pass(1000);
                return;
            }
            _menu.Desk.Go(ExpeditionPlaces.Expedition);
            _menu.Pass(1000);
        }

        /// <summary>As the keeper of the scene does it: the watch sees every picture.</summary>
        private void Pass(float milliseconds)
        {
            for (var left = milliseconds; left > 0; left -= 50)
            {
                _menu.Pass(Math.Min(50, left));
                _watch.Tick(Math.Min(50, left), _menu.Desk);
            }
        }
    }
}
