using System;
using System.Collections.Generic;
using System.Linq;
using Game.Menu;
using Game.Menu.Tests;
using Game.UiKit;
using Game.UiKit.Tests;
using NUnit.Framework;

namespace Game.Quests.Tests
{
    /// <summary>T-246: a row says which stage it is, and what is normal, hard and done is seen without reading.</summary>
    public sealed class StageListTests
    {
        /// <summary>T-273: the picture above a few stages takes only the room that is free, for words of every size. With the largest ones it pushed the banner that leads on out of sight.</summary>
        [Test]
        public void TheBannerUnderAFewStagesIsSeen([Values(1, 1.15f, 1.3f)] float letters, [Values("tall 1", "tall 2", "small 1", "tablet 1")] string what)
        {
            var (glass, stages) = (what.Split(' ')[0], int.Parse(what.Split(' ')[1]));
            KitFiles.LetterScale = letters;
            try
            {
                using var menu = new PaperMenu(PaperMenu.Glasses.Single(g => g.Name == glass).Glass, ScreenshotTests.Everything());
                _ = new QuestCalls(menu.Player, PaperMenu.Config);
                menu.Start();
                Assert.IsTrue(menu.Desk.Go(new Few(stages)));
                menu.Pass(1000);
                var lead = menu.Pieces.First(p => p.Id == MenuFrame.Lead);
                Assert.LessOrEqual(lead.Box.Bottom, lead.Window!.Value.Bottom + .5f, "the banner is seen whole");
                Assert.That(menu.Pieces.First(p => p.Id.StartsWith("Stage/", StringComparison.Ordinal)).Box.Y - menu.Place("Picture").Bottom, Is.InRange(10f, 60f), "the picture ends right above the first row");
                Assert.LessOrEqual(EmptyEnd.Of(menu.Pieces.ToArray(), PaperMenu.Glasses.Single(g => g.Name == glass).Glass), EmptyEnd.Most);
            }
            finally { KitFiles.LetterScale = 1; }
        }

        /// <summary>Every height of a glass, not only the three that the other tests look at: on 1080 x 2400 the banner under two stages was missing, and the page of an event with one stage ended in nothing.</summary>
        [Test]
        public void NoHeightLeavesAHole([Values(1, 1.15f, 1.3f)] float letters, [Values(false, true)] bool ofAnEvent, [Values(1, 2, 3, 4)] int stages)
        {
            KitFiles.LetterScale = letters;
            var faults = new List<string>();
            try
            {
                for (var high = 1800; high <= 2640; high += 20)
                {
                    var glass = new Glass(1080, high, 90, 60);
                    using var menu = new PaperMenu(glass, ScreenshotTests.Everything());
                    var calls = new QuestCalls(menu.Player, PaperMenu.Config);
                    menu.Start();
                    if (ofAnEvent)
                    {
                        var it = calls.Events.First(e => e.Stages.Length > 0);
                        it.Stages = Enumerable.Range(0, stages).Select(i => it.Stages[i % it.Stages.Length].Stage).Distinct().Concat(new[] { "s1_1", "s1_2", "s1_3", "s1_4" }).Take(stages).Select(id => new Contracts.EventStageInfo { Stage = id }).ToArray();
                        menu.Desk.Go(new EventListPage(it));
                    }
                    else menu.Desk.Go(new Few(stages));
                    menu.Pass(1000);
                    var empty = EmptyEnd.Of(menu.Pieces.ToArray(), glass) ?? 1;
                    if (empty > EmptyEnd.Most) faults.Add($"{high}: {empty:P0} empty");
                    // Two stages and the banner fit when the picture above them is as small as it gets.
                    float end = MenuFrame.AboveBack - (Placing.DrawnHeight - Placing.DrawnAbove - Placing.DrawnBelow - glass.Safe.Height) - Placing.Air, above = ofAnEvent ? 33 + 240 : 56;
                    if (stages > 2 || 479 + (above + stages * 276 + 298) * letters > end - Placing.Air) continue;
                    var lead = menu.Pieces.FirstOrDefault(p => p.Id == MenuFrame.Lead);
                    if (lead == null) faults.Add(high + ": no banner");
                    else if (lead.Box.Bottom > lead.Window!.Value.Bottom + .5f) faults.Add(high + ": the banner is cut");
                }
            }
            finally { KitFiles.LetterScale = 1; }
            CollectionAssert.IsEmpty(faults);
        }

        private sealed class Few : StageListPage
        {
            private readonly int _many;
            public Few(int many) => _many = many;
            protected override string Picture => BannerArt.OfPlace(1, 1);
            protected override IReadOnlyList<Config.Stage> Rows() => Stages.Of(Desk, 1).Take(_many).ToArray();
        }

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
