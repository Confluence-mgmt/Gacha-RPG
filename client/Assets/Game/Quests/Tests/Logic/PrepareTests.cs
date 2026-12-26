using System;
using System.Collections.Generic;
using System.Linq;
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

        [SetUp]
        public void Open()
        {
            _menu = new PaperMenu(QuestPlaces.All().Append(new MenuPlace(QuestPlaces.Units, () => new Page())).Append(new MenuPlace(QuestPlaces.Columns, () => new Page()) { Feature = "Equipment" }).ToArray());
            _calls = new QuestCalls(_menu.Player, PaperMenu.Config);
            _menu.Player.Energy.Points = 100;
            _menu.Player.Teams.Add(new TeamInfo { Number = 3, Units = new long[] { 105, 0, 0, 0 } });
            _fights.Clear();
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
            QuestFight.Open = _ => false;
        }

        private void Tap(string id)
        {
            Assert.IsTrue(_menu.Tap(id), id + " takes no tap; there are " + string.Join(", ", _menu.Ids));
            _menu.Pass(900);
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
            Assert.IsEmpty(asked.Auto, "as each unit has it");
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
            StringAssert.Contains("A Broken Bellows", _menu.Part("Box").Text2);
            Tap("GoOn");
            Assert.AreEqual("s1_5", _fights.Single().Stage);
            Tap(MenuFrame.Main);
            Tap("GiveUp");
            Assert.AreEqual("The battle is over, and 6 energy came back.", ((MessagePopUp)_menu.Desk.PopUp!).Says);
            Assert.AreEqual(106, _menu.Desk.Player.Daily.Energy.Points);
            Tap("Close");
            Tap(MenuFrame.Main);
            Assert.AreEqual("s2_4", _fights.Last().Stage);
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
            StringAssert.Contains("update", ((MessagePopUp)_menu.Desk.PopUp!).Says);
            Assert.AreEqual(100, _menu.Desk.Player.Daily.Energy.Points);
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
