using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Contracts;
using Game.FirstSession;
using Game.Home;
using Game.Menu;
using Game.Menu.Tests;
using Game.Quests;
using Game.Quests.Tests;
using Game.Units;
using Game.Units.Tests;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>T-237: after the story the glowing button of Home leads to what helps most next. The server names the same stage with an open goal for ever, and a robot stood 35 fights in a row before it.</summary>
    [NonParallelizable]
    public sealed class AfterTheStoryTests
    {
        private const string First = "fire_giant_first";

        private string _folder = "";
        private PaperMenu _menu = null!;

        [SetUp]
        public void SetUp()
        {
            _folder = Path.Combine(Path.GetTempPath(), "way-" + Guid.NewGuid().ToString("N"));
            _menu = new PaperMenu(HomePlaces.All().Concat(QuestPlaces.All()).Concat(UnitPlaces.All()).Concat(SessionPlaces.All()).ToArray());
            _menu.Player.WithUnits().WithItems();
            _ = new QuestCalls(_menu.Player, PaperMenu.Config);
            _menu.Player.WakesAsAtLaunch();
            _menu.Player.Energy.Points = 100;
            NewApp();
            // Everything is won, and at three stages a goal is left.
            _menu.Player.Progress.Session.Step = SessionStep.Finished;
            foreach (var stage in _menu.Player.Progress.Stages)
            {
                stage.Won = true;
                foreach (var goal in stage.Goals) goal.Done = !(stage.Id is "s1_3" or "s1_5" or "s2_1") || goal.Id != "three";
            }
            _menu.Player.Progress.Next = new NextInfo { Kind = NextKind.BonusGoals, Stage = "s1_3" };
        }

        [TearDown]
        public void TearDown()
        {
            LostFights.Use(null, _ => { });
            _menu.Dispose();
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        /// <summary>
        /// Sixty evenings' worth of taps, won or lost, with teams that are awake and ones that are not, and the app starts anew in between: never the same fight four times in a row, always a page
        /// with a fight, and every stage with a goal left has had its two tries.
        /// </summary>
        [Test]
        public void TheGlowMovesOn([Values] bool awake, [Values(3, 45, 70)] int level)
        {
            foreach (var unit in _menu.Player.Units) (unit.Tier, unit.Level) = (awake ? 3 : 2, level);
            _menu.Start();
            var fights = new List<string>();
            for (var i = 0; i < 60; i++)
            {
                fights.Add(Fight(i % 5 != 0));
                if (i % 7 == 0) NewApp();
            }
            for (var i = 3; i < fights.Count; i++) Assert.IsFalse(fights.Skip(i - 3).Take(4).Distinct().Count() == 1, "four times in a row at " + i + ": " + string.Join(" ", fights));
            foreach (var stage in new[] { "s1_3", "s1_5", "s2_1" }) Assert.AreEqual(2, fights.Count(f => f == stage), stage + " in " + string.Join(" ", fights));
            Assert.AreEqual(!awake && level >= 60, fights.Contains(First), "the giant has what wakes them");
        }

        /// <summary>The line on the button says what for: the goal that is open, the giant, the hero who can wake.</summary>
        [Test]
        public void TheButtonSaysWhatFor()
        {
            foreach (var unit in _menu.Player.Units) (unit.Tier, unit.Level) = (3, 90);
            _menu.Start();
            Assert.AreEqual("Goal left: " + Stages.Asks(_menu.Desk, PaperMenu.Config.Tables.StageTable.FindById("s1_3").Story!.Goals.Single(g => g.Id == "three")), Line());

            foreach (var unit in _menu.Player.Units) (unit.Tier, unit.Level) = (2, 70);
            _menu.Player.Wallet["soul"] = 0;
            _menu.Desk.Refresh();
            ToHome();
            Assert.AreEqual("To wake a hero: " + PaperMenu.Words.Name("stage." + First), Line());

            // Embers for one, and the fragments of nobody: the dear price.
            _menu.Player.Wallet["soul"] = 179;
            _menu.Player.Wallet["gold"] = 200_000;
            _menu.Desk.Refresh();
            ToHome();
            StringAssert.StartsWith("To wake a hero", Line());
            _menu.Player.Wallet["soul"] = 180;
            _menu.Desk.Refresh();
            ToHome();
            Assert.AreEqual(PaperMenu.Words.Name("unit.u01") + " can wake", Line());
            Tap("Continue");
            Assert.IsInstanceOf<EvolvePage>(_menu.Desk.Page);
            Assert.AreEqual("Awaken", _menu.Part("Main").Text, "and it can be done there");
        }

        /// <summary>Not enough energy for the giant: something else that he can pay, and only when there is nothing the page that sells some.</summary>
        [Test]
        public void WhatHeCanPayComesFirst()
        {
            foreach (var unit in _menu.Player.Units) (unit.Tier, unit.Level) = (2, 70);
            _menu.Player.Energy.Points = 13;
            _menu.Start();
            StringAssert.StartsWith("Goal left", Line());
            _menu.Player.Energy.Points = 14;
            _menu.Desk.Refresh();
            ToHome();
            StringAssert.StartsWith("To wake a hero", Line());
        }

        /// <summary>While the story goes on, the way is what the server says, however often he was there.</summary>
        [Test]
        public void TheStoryStaysTheStory()
        {
            _menu.Player.Progress.Next = new NextInfo { Kind = NextKind.Story, Stage = "s2_4" };
            _menu.Start();
            for (var i = 0; i < 5; i++) Assert.AreEqual("s2_4", Fight(true));
        }

        private string? Line() => _menu.Part("Continue").Text2;

        /// <summary>One tap on the button and the fight behind it. The stage by the title of its page.</summary>
        private string Fight(bool won)
        {
            ToHome();
            Tap("Continue");
            for (var i = 0; i < 6 && _menu.Desk.Page is EnhancePage; i++) Tap("Back"); // the books: he does not want to
            Assert.IsInstanceOf<PreparePage>(_menu.Desk.Page);
            var title = _menu.Part("Title").Text;
            var stage = PaperMenu.Config.Tables.StageTable.All.First(s => Stages.Name(_menu.Desk, s.Id) == title).Id;
            if (won) LostFights.Won(stage);
            else LostFights.Lost(stage, new long[] { 101, 102, 104 });
            return stage;
        }

        private void ToHome()
        {
            _menu.Desk.Go(MenuFrame.Home);
            _menu.Pass(1000);
            while (_menu.Desk.PopUp != null && _menu.Has("Close")) Tap("Close"); // the reward of the day
        }

        private void NewApp() => LostFights.Use(_folder, text => throw new AssertionException(text));

        private void Tap(string id)
        {
            Assert.IsTrue(_menu.Tap(id), id + " takes no tap: " + string.Join(", ", _menu.Ids));
            _menu.Pass(1000);
        }
    }
}
