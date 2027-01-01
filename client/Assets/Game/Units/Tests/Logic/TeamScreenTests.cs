using System;
using System.Linq;
using Game.Contracts;
using Game.Menu;
using Game.Menu.Tests;
using Game.Net.Tests;
using Game.UiKit;
using NUnit.Framework;

namespace Game.Units.Tests
{
    public sealed class TeamScreenTests
    {
        private static PaperMenu Open(Action<FakePlayer>? with = null)
        {
            var menu = new PaperMenu(UnitPlaces.All().ToArray());
            menu.Player.WithUnits().WithGear();
            with?.Invoke(menu.Player);
            menu.Start();
            menu.Tap("Tabs/Units");
            menu.Pass(1000);
            return menu;
        }

        private static long[] Saved(PaperMenu menu, int number) => menu.Player.Teams.Single(t => t.Number == number).Units;

        /// <summary>T-079, done when 1: four figures, teams by a finger, a team by itself, save and load.</summary>
        [Test]
        public void Teams()
        {
            using var menu = Open();
            Assert.AreEqual("Edit team", menu.Part("Title").Text);
            Assert.AreEqual("Team 1", menu.Part("Team").Text);
            Assert.AreEqual("unit-card", menu.Part("Member/1/0").Part);
            Assert.AreEqual("Leader", menu.Part("Member/1/0").Flag);
            Assert.AreEqual("Lv 88", menu.Part("Member/1/0").Text);
            Assert.AreEqual("plus", menu.Part("Member/1/2").Icon, "a free place");
            Assert.AreEqual("Lv 61", menu.Part("Member/1/3").Text);

            // By a finger, by an arrow, and round the end. A team nobody has filled is four free places.
            menu.Swipe("Member/1/1", 1);
            menu.Pass(500);
            Assert.AreEqual("Team 2", menu.Part("Team").Text);
            for (var i = 0; i < 4; i++) Assert.AreEqual("plus", menu.Part("Member/2/" + i).Icon);
            menu.Tap("Before");
            menu.Tap("Before");
            menu.Pass(500);
            Assert.AreEqual("Team 10", menu.Part("Team").Text);
            Assert.AreEqual("orb_on", menu.Part("Dot/10").Art);
            Assert.IsEmpty(menu.Server.Calls.Where(c => c == "SaveTeam"), "looking changes nothing");

            // The server is asked, and only what it answers is shown.
            menu.Hold = true;
            menu.Tap("Auto");
            menu.Pass(100);
            Assert.AreEqual("plus", menu.Part("Member/10/0").Icon);
            menu.Tap("Auto");
            menu.Hold = false;
            menu.Pass(500);
            CollectionAssert.AreEqual(new long[] { 101, 102, 105, 104 }, Saved(menu, 10), "one who hits, one who helps, one who heals, one who breaks");
            Assert.AreEqual(1, menu.Server.Calls.Count(c => c == "SaveTeam"), "a second tap is no second call");
            Assert.AreEqual("Lv 88", menu.Part("Member/10/0").Text);

            // Load: another team comes here. Something was here, so it asks.
            menu.Tap("Keep");
            menu.Pass(500);
            Assert.IsFalse(menu.Has("Load/10"), "it stands there already");
            Assert.IsFalse(menu.Has("Load/3"), "nothing to load");
            Assert.IsTrue(menu.Has("Save/3"));
            menu.Tap("Load/1");
            menu.Pass(500);
            menu.Tap("Close");
            menu.Pass(500);
            CollectionAssert.AreEqual(new long[] { 101, 102, 105, 104 }, Saved(menu, 10), "he said no");
            menu.Tap("Keep");
            menu.Pass(500);
            menu.Tap("Load/1");
            menu.Pass(500);
            menu.Tap("Yes");
            menu.Pass(500);
            CollectionAssert.AreEqual(new long[] { 101, 102, 0, 104 }, Saved(menu, 10));

            // Save under a number that is free: no question.
            menu.Tap("Keep");
            menu.Pass(500);
            menu.Tap("Save/3");
            menu.Pass(500);
            Assert.IsNull(menu.Desk.PopUp);
            CollectionAssert.AreEqual(new long[] { 101, 102, 0, 104 }, Saved(menu, 3));
            Assert.AreEqual("Team 10", menu.Part("Team").Text);
        }

        /// <summary>Whoever stands somewhere already is only replaced after a question, whichever button does it.</summary>
        [Test]
        public void AFilledTeamIsAskedFor()
        {
            using var menu = Open(p => p.Teams.Add(new TeamInfo { Number = 2, Units = new long[] { 105, 0, 0, 0 } }));
            void No(string says)
            {
                menu.Pass(500);
                StringAssert.Contains(says, ((MessagePopUp)menu.Desk.PopUp!).Says);
                Assert.IsEmpty(menu.Server.Calls.Where(c => c == "SaveTeam"));
                menu.Tap("Close");
                menu.Pass(500);
                Assert.IsEmpty(menu.Server.Calls.Where(c => c == "SaveTeam"));
            }
            menu.Tap("Auto");
            No("replaced");
            menu.Tap("Keep");
            menu.Pass(500);
            menu.Tap("Save/2");
            No("under number 2");
            menu.Tap("Auto");
            menu.Pass(500);
            menu.Tap("Yes");
            menu.Pass(500);
            CollectionAssert.AreEqual(new long[] { 101, 102, 105, 104 }, Saved(menu, 1));
            CollectionAssert.AreEqual(new long[] { 105, 0, 0, 0 }, Saved(menu, 2));
        }

        [Test]
        public void SomebodyElseStandsThere()
        {
            using var menu = Open();
            menu.Tap("Member/1/2");
            menu.Pass(1000);
            Assert.AreEqual("Choose a unit", menu.Part("Title").Text);
            Assert.IsFalse(menu.Has("Empty"), "it is empty already");
            // Who stands in this team already changes places. u05 is the only one of light, u01 is fire and first.
            menu.Tap("Card/0");
            menu.Pass(1000);
            CollectionAssert.AreEqual(new long[] { 0, 102, 101, 104 }, Saved(menu, 1));
            Assert.AreEqual("Edit team", menu.Part("Title").Text);
            Assert.AreEqual("Lv 88", menu.Part("Member/1/2").Text);

            menu.Tap("Member/1/2");
            menu.Pass(1000);
            Assert.AreEqual(State.Selected, menu.Part("Card/0").State);
            menu.Tap("Empty");
            menu.Pass(1000);
            CollectionAssert.AreEqual(new long[] { 0, 102, 0, 104 }, Saved(menu, 1));
        }

        /// <summary>All four go: the team is empty, and everything still works.</summary>
        [Test]
        public void AnEmptyTeam()
        {
            using var menu = Open(p => p.Teams.Clear());
            Assert.AreEqual("Team 1", menu.Part("Team").Text);
            menu.Tap("Keep");
            menu.Pass(500);
            Assert.IsFalse(menu.Has("Load/2"));
            menu.Tap("Close");
            menu.Pass(500);
            menu.Tap("Auto");
            menu.Pass(500);
            menu.Tap("Auto");
            menu.Pass(500);
            StringAssert.Contains("strongest", ((MessagePopUp)menu.Desk.PopUp!).Says);
            menu.Tap("Close");
            menu.Pass(300);
            foreach (var at in new[] { 0, 1, 2, 3 })
            {
                menu.Tap("Member/1/" + at);
                menu.Pass(1000);
                menu.Tap("Empty");
                menu.Pass(1000);
            }
            CollectionAssert.AreEqual(new long[4], Saved(menu, 1));
            Assert.AreEqual("plus", menu.Part("Member/1/0").Icon);
        }

        /// <summary>No player at all, or units that this app does not know yet: the page stands.</summary>
        [Test]
        public void ABoxWithoutAnybody()
        {
            using var menu = Open(p =>
            {
                p.Units.Clear();
                p.Units.Add(FakePlayer.Unit(900, "u99", 9, 3));
            });
            Assert.AreEqual("plus", menu.Part("Member/1/0").Icon, "who is gone leaves a free place");
            menu.Tap("Auto");
            menu.Pass(500);
            CollectionAssert.AreEqual(new long[] { 900, 0, 0, 0 }, Saved(menu, 1));
            // This app does not know him yet: a shadow on a platform without light, and no number that is not true.
            Assert.AreEqual(("stand_nobody", "platform_free", "strip_wall_empty"), (menu.Part("Member/1/0").Art!.Replace(TeamStrip.BreathedOut, ""), menu.Pieces.Single(p => p.Id == "Member/1/0/Platform").Picture, menu.Part("Strip").Art));
            Assert.IsFalse(menu.Has("Power"));
            menu.Tap("Units_list");
            menu.Pass(1000);
            Assert.AreEqual("Lv 3", menu.Part("Card/0").Text);
        }

        private static string CardOf(PaperMenu menu, long unit) =>
            menu.Ids.Single(i => i.StartsWith("Card/", StringComparison.Ordinal) && i != "Card/End" && menu.Part(i).Text == "Lv " + menu.Player.Units.Single(u => u.Id == unit).Level);

        /// <summary>A hero whom the app takes for somebody else, and the server for a second u01.</summary>
        private static PaperMenu OpenWithASecretDouble()
        {
            var menu = Open(p => p.Units.Add(FakePlayer.Unit(111, "u04", 1, 7)));
            menu.Player.Units.Single(u => u.Id == 111).Unit = "u01";
            return menu;
        }

        /// <summary>T-234: a second copy of a hero of this team is dull before the tap and says why. It is not, when it takes the place of the first one.</summary>
        [Test]
        public void ADoubleIsDull()
        {
            using var menu = Open(p => p.Units.Add(FakePlayer.Unit(111, "u01", 1, 7)));
            menu.Tap("Member/1/2");
            menu.Pass(1000);
            var twin = CardOf(menu, 111);
            Assert.AreEqual(("off", "Double"), (menu.Part(twin).Tint, menu.Part(twin).Flag));
            string Face(string card) => menu.Pieces.Single(p => p.Id == card + "/Face").Tint;
            Assert.AreEqual(("off", ""), (Face(twin), Face(CardOf(menu, 101))), "and it looks like that");
            foreach (var other in new long[] { 101, 102, 104, 105 }) Assert.AreNotEqual("off", menu.Part(CardOf(menu, other)).Tint, other.ToString());
            menu.Tap(twin);
            menu.Pass(300);
            StringAssert.Contains("twice", ((MessagePopUp)menu.Desk.PopUp!).Says);
            Assert.IsEmpty(menu.Server.Calls.Where(c => c == "SaveTeam"), "nobody has to ask the server for that");
            menu.Tap("Close");
            menu.Pass(300);
            Assert.IsTrue(menu.Tap("Back"));
            menu.Pass(1000);

            // At the place of the first one it is a change like any other.
            menu.Tap("Member/1/0");
            menu.Pass(1000);
            Assert.AreNotEqual("off", menu.Part(CardOf(menu, 111)).Tint);
            menu.Tap(CardOf(menu, 111));
            menu.Pass(1000);
            CollectionAssert.AreEqual(new long[] { 111, 102, 0, 104 }, Saved(menu, 1));

            // The list looks at the team that it is for, not at the first one.
            Assert.IsFalse(menu.Player.Teams.Any(t => t.Number == 2));
            menu.Tap("Next");
            menu.Pass(1000);
            menu.Tap("Member/2/0");
            menu.Pass(1000);
            foreach (var free in new long[] { 101, 111 }) Assert.AreNotEqual("off", menu.Part(CardOf(menu, free)).Tint, free + ": nobody stands in team 2");
            menu.Tap(CardOf(menu, 101));
            menu.Pass(1000);
            menu.Tap("Member/2/1");
            menu.Pass(1000);
            Assert.AreEqual(("off", "Double"), (menu.Part(CardOf(menu, 111)).Tint, menu.Part(CardOf(menu, 111)).Flag), "in team 1 he is the one who stands there");
            Assert.AreNotEqual("off", menu.Part(CardOf(menu, 101)).Tint);
            Assert.IsTrue(menu.Tap("Back"));
            menu.Pass(1000);

            // In a list that is for no team nobody is dull.
            menu.Tap("Units_list");
            menu.Pass(1000);
            Assert.AreNotEqual("off", menu.Part(CardOf(menu, 101)).Tint);
        }

        /// <summary>Not in the recording: the refusal of the server in its words, and nothing changed.</summary>
        [Test]
        public void TheServerSaysNo()
        {
            using var menu = OpenWithASecretDouble();
            menu.Tap("Member/1/2");
            menu.Pass(1000);
            menu.Tap(CardOf(menu, 111));
            menu.Pass(1000);
            StringAssert.Contains("twice", ((MessagePopUp)menu.Desk.PopUp!).Says);
            CollectionAssert.AreEqual(new long[] { 101, 102, 0, 104 }, Saved(menu, 1));
            menu.Tap("Close");
            menu.Pass(300);
            Assert.IsTrue(menu.Tap("Back"));
            menu.Pass(1000);
            Assert.AreEqual("plus", menu.Part("Member/1/2").Icon);
        }

        /// <summary>
        /// Every tap is a team of its own: one that was refused leaves nothing behind for the next, and what is on its way does not change
        /// under a second tap.
        /// </summary>
        [Test]
        public void EveryTapIsItsOwnTeam()
        {
            using var menu = OpenWithASecretDouble();
            menu.Tap("Member/1/2");
            menu.Pass(1000);
            menu.Tap(CardOf(menu, 111)); // the same unit twice
            menu.Pass(1000);
            StringAssert.Contains("twice", ((MessagePopUp)menu.Desk.PopUp!).Says);
            menu.Tap("Close");
            menu.Pass(300);
            string Card(string level) => menu.Ids.Single(i => i.StartsWith("Card/", StringComparison.Ordinal) && i != "Card/End" && menu.Part(i).Text == level);
            var (free, other) = (Card("Lv " + menu.Player.Units.Single(u => u.Id == 105).Level), Card("Lv 88"));
            for (var i = 0; i < 4; i++) menu.Server.Accidents.Enqueue(FakeServer.Accident.LostOnTheWay);
            menu.Hold = true;
            menu.Tap(free);
            menu.Tap(other);
            menu.Hold = false;
            menu.Pass(500);
            menu.Tap("Yes");
            menu.Pass(1000);
            Assert.IsEmpty(menu.Faults);
            CollectionAssert.AreEqual(new long[] { 101, 102, 105, 104 }, Saved(menu, 1));
        }

        /// <summary>The answer comes when the player looks at something else already: he stays there.</summary>
        [Test]
        public void ALateAnswerThrowsNobodyOut()
        {
            using var menu = Open();
            menu.Tap("Member/1/2");
            menu.Pass(1000);
            menu.Hold = true;
            menu.Tap("Card/0");
            menu.Pass(100);
            Assert.IsTrue(menu.Tap("Back"));
            menu.Pass(1000);
            Assert.AreEqual("Edit team", menu.Part("Title").Text);
            menu.Hold = false;
            menu.Pass(1000);
            Assert.IsInstanceOf<UnitsPage>(menu.Desk.Page);
            CollectionAssert.AreEqual(new long[] { 0, 102, 101, 104 }, Saved(menu, 1));
        }

        [Test]
        public void AnAnswerThatComesTooLate()
        {
            using var menu = Open();
            menu.Tap("Auto");
            menu.Pass(300);
            menu.Hold = true;
            menu.Tap("Yes");
            menu.Pass(100);
            menu.Tap("Tabs/Home");
            menu.Pass(1000);
            menu.Hold = false;
            menu.Pass(1000);
            Assert.IsNull(menu.Desk.PopUp);
            CollectionAssert.AreEqual(new long[] { 101, 102, 105, 104 }, menu.Desk.Player.Box.Teams.Single().Units);
        }

        /// <summary>Switched off, or not open yet: the button is dull and says it in the words of the server.</summary>
        [Test]
        public void WhatIsOffSaysSo()
        {
            using var menu = Open(p => p.Off.Add(new SwitchedOff { Kind = SwitchKinds.Feature, Name = "Growth", Text = "The forge rests." }));
            Assert.AreEqual("off", menu.Part("Units_enhance").Tint);
            menu.Tap("Units_enhance");
            menu.Pass(500);
            StringAssert.Contains("The forge rests.", ((MessagePopUp)menu.Desk.PopUp!).Says);
            menu.Tap("Close");
            menu.Pass(300);
            Assert.IsTrue(menu.Tap("Units_list"));
            menu.Pass(1000);
            Assert.AreEqual("Unit list", menu.Part("Title").Text);
        }
    }
}
