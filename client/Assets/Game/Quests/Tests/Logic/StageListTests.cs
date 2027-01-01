using System;
using System.Linq;
using Game.Menu.Tests;
using Game.UiKit;
using NUnit.Framework;

namespace Game.Quests.Tests
{
    /// <summary>T-246: a row says which stage it is, and what is normal, hard and done is seen without reading.</summary>
    public sealed class StageListTests
    {
        private PaperMenu _menu = null!;

        [SetUp]
        public void Open()
        {
            _menu = new PaperMenu(QuestPlaces.All().ToArray());
            _ = new QuestCalls(_menu.Player, PaperMenu.Config);
            _menu.Start();
        }

        [TearDown]
        public void Close() => _menu.Dispose();

        private void Show(Menu.MenuPage page)
        {
            Assert.IsTrue(_menu.Desk.Go(page));
            _menu.Pass(1200);
        }

        private (string? Row, string? Plate) Colors(string stage) => (_menu.Part("Stage/" + stage).Tint, _menu.Part("Number/" + stage + "/Plate").Tint);

        [Test]
        public void NumberAndKind()
        {
            Show(new StoryListPage(new Spot(2, 2)));
            Assert.AreEqual("The Green Deep", _menu.Part("Title").Text, "the plate says where one is");
            Assert.AreEqual(("2-4", "2-3"), (_menu.Part("Number/s2_4").Text, _menu.Part("Number/s2_3").Text));
            Assert.AreEqual("Camp of the Faithful", _menu.Part("Name/s2_4").Text);
            var (open, done) = (Colors("s2_4"), Colors("s2_3"));
            Assert.AreEqual("defense", open.Row);
            Assert.AreNotEqual(open.Row, done.Row, "what is done is quiet");
            Assert.AreEqual(open.Plate, done.Plate, "and still a normal one");

            Show(new StoryListPage(new Spot(1, 1)));
            Assert.AreEqual("1-1", _menu.Part("Number/h1_1").Text, "a Hard one is where its Normal one is");
            StringAssert.Contains("Hard", _menu.Part("Name/h1_1").Text, "not by the color alone");
            var hard = Colors("h1_1");
            Assert.AreEqual(("danger", "danger"), hard);
            _menu.Player.Progress.Stages.Single(s => s.Id == "h1_1").Won = true;
            _menu.Desk.Refresh();
            _menu.Pass(300);
            Assert.AreEqual((done.Row, "danger"), Colors("h1_1"), "done and hard are both seen");
        }

        [Test]
        public void WhatItCosts()
        {
            Show(new StoryListPage(new Spot(2, 2)));
            Assert.AreEqual(("Battles 3", "7"), (_menu.Part("Battles/s2_4").Text, _menu.Part("Energy/s2_4").Text));
            Assert.AreEqual("icon_energy", _menu.Part("Energy/s2_4/Sign").Art);
        }

        /// <summary>A stage of the day has no number: it is in no chapter.</summary>
        [Test]
        public void NoNumberOutsideTheStory()
        {
            Show(new DailyListPage("d_xp"));
            Assert.IsTrue(_menu.Has("Name/d_xp_1"));
            CollectionAssert.IsEmpty(_menu.Ids.Where(i => i.StartsWith("Number/", StringComparison.Ordinal)));
        }

        /// <summary>The whole row still takes the finger, also where the number and the name lie on it.</summary>
        [Test]
        public void TheRowTakesTheFinger()
        {
            Show(new StoryListPage(new Spot(2, 2)));
            foreach (var id in new[] { "Number/s2_4", "Number/s2_4/Plate", "Name/s2_4", "Energy/s2_4/Sign" }) Assert.IsFalse(Parts.CanBeTouched(_menu.Part(id)), id);
            Assert.IsTrue(_menu.Tap("Stage/s2_4"));
        }
    }
}
