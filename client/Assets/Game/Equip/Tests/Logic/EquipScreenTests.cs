using System;
using System.Collections.Generic;
using System.Linq;
using Game.Contracts;
using Game.Menu;
using Game.Menu.Tests;
using Game.Net.Tests;
using Game.UiKit;
using Game.Units;
using Game.Units.Tests;
using NUnit.Framework;

namespace Game.Equip.Tests
{
    /// <summary>What the units wear: the four columns, one slot, Auto equip and Reset.</summary>
    public sealed class EquipScreenTests
    {
        private static PaperMenu Open(Action<FakePlayer>? with = null)
        {
            var menu = new PaperMenu(UnitPlaces.All().Concat(EquipPlaces.All()).ToArray());
            menu.Player.WithUnits().WithGear().WithItems();
            with?.Invoke(menu.Player);
            menu.Start();
            menu.Desk.Go(UnitPlaces.Tab);
            menu.Pass(1000);
            menu.Tap(UnitPlaces.Columns);
            menu.Pass(1000);
            return menu;
        }

        /// <summary>T-245: the tab and the columns.</summary>
        [Test]
        public void NobodyStandsStill([Values(EquipPlaces.Tab, UnitPlaces.Columns)] string place) => TeamStripTests.Breathes(glass =>
        {
            var menu = new PaperMenu(glass, UnitPlaces.All().Concat(EquipPlaces.All()).ToArray());
            menu.Player.WithUnits().WithGear().WithItems();
            menu.Start();
            menu.Desk.Go(place);
            menu.Pass(1000);
            return menu;
        }, "Member/", place);

        private static string Says(PaperMenu menu) => ((MessagePopUp)menu.Desk.PopUp!).Says;
        private static int Count(PaperMenu menu, string call) => menu.Server.Calls.Count(c => c == call);
        private static string Worn(PaperMenu menu) => string.Join(" ", menu.Player.Items.Where(i => i.WornBy != 0).OrderBy(i => (i.WornBy, i.Slot)).Select(i => i.WornBy + "." + i.Slot + "=" + i.Id));
        private static IEnumerable<string> Cards(PaperMenu menu) => menu.Ids.Where(i => i.StartsWith("Card/", StringComparison.Ordinal) && i != "Card/End");

        private static void TapCard(PaperMenu menu, string level, string icon, string? flag = null)
        {
            Assert.IsTrue(menu.Tap(Cards(menu).First(i => menu.Part(i).Text == level && menu.Part(i).Icon == icon && menu.Part(i).Flag == flag)));
            menu.Pass(300);
        }

        /// <summary>T-079, done when 2: the order of the fight, what each slot takes, Auto equip, Reset and Finish.</summary>
        [Test]
        public void Columns()
        {
            using var menu = Open(p => p.Wears(101, 0, 302));
            Assert.AreEqual("Equipment", menu.Part("Title").Text);
            Assert.AreEqual("Lv 88", menu.Part("Member/0").Text);
            Assert.AreEqual("Lv 74", menu.Part("Member/1").Text);
            Assert.AreEqual("Lv 61", menu.Part("Member/3").Text);
            Assert.IsFalse(menu.Has("Slot/2/0"), "nobody stands there");
            for (var i = 1; i < 4; i++) Assert.Less(menu.Place(i == 2 ? "Free/2" : "Member/" + i).X, 270f * i + 20);
            Assert.Less(menu.Place("Member/0").X, menu.Place("Member/1").X);
            Assert.Less(menu.Place("Member/1").X, menu.Place("Member/3").X);
            Assert.AreEqual("Old Breach Spear", menu.Part("Slot/0/0").Text);
            Assert.AreEqual("Up to 4 stars", menu.Part("Slot/0/1").Text);
            Assert.AreEqual("horn", menu.Part("Slot/0/1").Icon, "what goes in is a picture, not only a color");
            Assert.AreEqual("+24", menu.Part("Value/0/1/Worn").Text, "ATK of what it wears");
            Assert.AreEqual("off", menu.Part("Reset").Tint, "nothing to put back");

            menu.Tap("Auto");
            menu.Tap("Auto");
            menu.Pass(500);
            Assert.AreEqual("101.0=301 101.1=309 101.2=307 102.0=304 102.1=305 102.2=311 104.0=303", Worn(menu), "the best that is free and fits, from the first slot on");
            Assert.AreEqual(7, Count(menu, "Equip"), "a second tap does nothing more");
            Assert.AreEqual("Breach Spear", menu.Part("Slot/0/0").Text);
            Assert.IsNull(menu.Part("Reset").Tint);

            // Once more: there is nothing better.
            menu.Tap("Auto");
            menu.Pass(500);
            Assert.AreEqual(7, Count(menu, "Equip"));
            Assert.AreEqual(PaperMenu.Words.Text(TextIds.AutoSame), Says(menu));
            menu.Tap("Close");
            menu.Pass(300);

            // Reset asks, and puts back what was there.
            menu.Tap("Reset");
            menu.Pass(300);
            menu.Tap("Close");
            menu.Pass(300);
            Assert.AreEqual(7, Count(menu, "Equip"));
            menu.Tap("Reset");
            menu.Pass(300);
            menu.Tap("Yes");
            menu.Pass(500);
            Assert.AreEqual("101.0=302", Worn(menu));
            Assert.AreEqual("off", menu.Part("Reset").Tint);

            menu.Tap("Finish");
            menu.Pass(1000);
            Assert.IsInstanceOf<UnitsPage>(menu.Desk.Page);
        }

        /// <summary>The bar at the foot leads on from here as from every page, and what was put on stays on: it is with the server already. It was dull and dead without a word (the play with a slow thumb, 1 January 2027).</summary>
        [Test]
        public void TheBarAtTheFootLeadsOn()
        {
            using var menu = Open();
            menu.Desk.Go(UnitPlaces.Columns);
            menu.Pass(1000);
            Assert.IsInstanceOf<ColumnsPage>(menu.Desk.Page);
            foreach (var tab in MenuFrame.Tabs.Where(t => menu.Has("Tabs/" + t))) Assert.AreNotEqual("off", menu.Part("Tabs/" + tab).Tint, tab);
            menu.Tap("Auto");
            menu.Pass(3000);
            var worn = Count(menu, "Equip");
            Assert.That(worn, Is.GreaterThan(0));
            Assert.IsTrue(menu.Tap("Tabs/Units"));
            menu.Pass(1000);
            Assert.IsInstanceOf<UnitsPage>(menu.Desk.Page);
            Assert.AreEqual(worn, Count(menu, "Equip"), "nothing is taken back");
            Assert.IsNull(menu.Desk.PopUp);
        }

        /// <summary>A scythe is higher than the strip: title, team and power lie over it and not under it (the long play of 1 January 2027).</summary>
        [Test]
        public void NoWeaponLiesOverTheTitle()
        {
            using var menu = Open();
            menu.Desk.Go(UnitPlaces.Columns);
            menu.Pass(1000);
            var ids = menu.Pieces.Select(p => p.Id).ToList();
            var last = ids.FindLastIndex(i => i.StartsWith("Member/", StringComparison.Ordinal));
            Assert.That(last, Is.GreaterThan(0));
            foreach (var over in new[] { "Title", "Team", "Power" }) Assert.That(ids.IndexOf(over), Is.GreaterThan(last), over);
        }

        /// <summary>T-234: each button that has nothing to do is dull, and a tap says why. None of them asks the server for anything.</summary>
        [Test]
        public void NoButtonIsSilent()
        {
            using var menu = Open();
            void Dull(string button, string why)
            {
                Assert.AreEqual("off", menu.Part(button).Tint, button);
                var before = menu.Server.Calls.Count();
                menu.Tap(button);
                menu.Pass(300);
                Assert.AreEqual(why, Says(menu), button);
                Assert.AreEqual(before, menu.Server.Calls.Count(), button);
                menu.Tap("Close");
                menu.Pass(300);
                Assert.IsNull(menu.Desk.PopUp);
            }
            static string Text(string id) => PaperMenu.Words.Text(id);

            // The four columns: Reset at once, Auto equip as soon as everybody has the best.
            Dull("Reset", Text(TextIds.ResetNone));
            Assert.IsNull(menu.Part("Auto").Tint);
            menu.Tap("Auto");
            menu.Pass(1000);
            Dull("Auto", Text(TextIds.AutoSame));
            Assert.IsNull(menu.Part("Reset").Tint);

            // An item for a slot, and one that is not there.
            menu.Tap("Slot/0/0");
            menu.Pass(1000);
            Dull("Main", Text(TextIds.ItemFirst));
            menu.Tap("Back");
            menu.Pass(1000);
            // What came off meanwhile makes Auto equip awake again.
            menu.Player.Items.Single(i => i.WornBy == 101 && i.Slot == 0).WornBy = 0;
            menu.Desk.Refresh();
            menu.Pass(1000);
            Assert.IsNull(menu.Part("Auto").Tint);
            menu.Player.Items.Clear();
            menu.Tap("Slot/0/0");
            menu.Pass(1000);
            Dull("Main", Text(TextIds.NoItems));

            // Material: a limit break with nothing chosen, and the grid behind it.
            menu.Desk.Go(UnitPlaces.Break);
            menu.Pass(1000);
            menu.Tap("Card/0");
            menu.Pass(1000);
            Dull("Main", Text(Units.TextIds.MaterialFirst));
            menu.Tap("Place/0");
            menu.Pass(1000);
            Dull("Main", Text(Units.TextIds.SetFirst));
            menu.Desk.Go(UnitPlaces.Enhance);
            menu.Pass(1000);
            menu.Tap("Card/0");
            menu.Pass(1000);
            Dull("Main", Text(Units.TextIds.MaterialFirst));
        }

        /// <summary>
        /// T-234: Auto equip takes nothing from others, so its dull button does not say that nothing better exists. And what the server said before
        /// the last change does not count while it is asked again.
        /// </summary>
        [Test]
        public void AutoEquipSaysOnlyWhatIsTrue()
        {
            using var menu = Open(p =>
            {
                p.Items.RemoveAll(i => i.Id != 301);
                p.Units.Add(FakePlayer.Unit(120, "u01", 1, 7));
                p.Wears(120, 0, 301); // who is not in this team
            });
            Assert.AreEqual("off", menu.Part("Auto").Tint);
            menu.Tap("Auto");
            menu.Pass(300);
            StringAssert.Contains("No better item that fits is free", Says(menu));
            StringAssert.Contains("does not take what others wear", Says(menu));
            menu.Tap("Close");
            menu.Pass(300);
            menu.Tap("Slot/0/0");
            menu.Pass(1000);
            Assert.AreEqual("In use", menu.Part(Cards(menu).Single()).Flag, "there is a better one, and he can take it himself");
            TapCard(menu, "Lv 5", "blade", "In use");
            menu.Tap("Main");
            menu.Pass(300);
            menu.Tap("Yes");
            menu.Pass(1000);
            Assert.AreEqual("101.0=301", Worn(menu));
            Assert.AreEqual("off", menu.Part("Auto").Tint);

            // He takes it off. Until the server has answered, nobody knows that there is nothing for Auto equip.
            menu.Tap("Slot/0/0");
            menu.Pass(1000);
            TapCard(menu, "Lv 5", "blade", "Worn");
            menu.Hold = true;
            menu.Tap("Main");
            menu.Pass(300);
            menu.LetOneCome();
            menu.Pass(1000);
            Assert.IsInstanceOf<ColumnsPage>(menu.Desk.Page);
            Assert.AreEqual("", Worn(menu));
            Assert.IsNull(menu.Part("Auto").Tint, "asked again, not answered yet");
            menu.Hold = false;
            menu.Pass(300);
            Assert.IsNull(menu.Part("Auto").Tint);
            menu.Tap("Auto");
            menu.Pass(1000);
            Assert.AreEqual("101.0=301", Worn(menu));
            Assert.AreEqual("off", menu.Part("Auto").Tint);

            // Reset takes it off as well: what was true before its work is not said after it.
            menu.Hold = true;
            menu.Tap("Reset");
            menu.Pass(300);
            menu.Tap("Yes");
            menu.Pass(300);
            for (var i = 0; i < 20 && menu.Part("Reset").State == State.Loading; i++)
            {
                menu.LetOneCome();
                menu.Pass(100);
            }
            Assert.AreEqual("120.0=301", Worn(menu));
            Assert.AreNotEqual(State.Loading, menu.Part("Auto").State);
            Assert.IsNull(menu.Part("Auto").Tint, "the work is done, and the answer about now is on its way");
            menu.Hold = false;
            menu.Pass(300);
            Assert.AreEqual("off", menu.Part("Auto").Tint);
        }

        /// <summary>T-234: the server says no to an item that looked free. The dull button says its reason.</summary>
        [Test]
        public void ARefusedItemSaysWhy()
        {
            using var menu = Open();
            menu.Tap("Slot/0/0");
            menu.Pass(1000);
            foreach (var kind in new[] { "eq_clapper_spear", "eq_worn_clapper_spear" }) menu.Player.Items.Add(new ItemInfo { Id = 330 + kind.Length, Item = kind, Level = 1, WornBy = 101, Slot = 1 }); // meanwhile
            TapCard(menu, "Lv 1", "blade");
            Assert.AreEqual("off", menu.Part("Main").Tint);
            menu.Tap("Main");
            menu.Pass(300);
            Assert.AreEqual(Refusals.Long(menu.Desk, EquipmentErrorCodes.SameKindTwice), Says(menu));
            Assert.AreEqual(0, Count(menu, "Equip"));
        }

        /// <summary>One slot: only its type, the old and the new values, and what does not go says why.</summary>
        [Test]
        public void OneSlot()
        {
            using var menu = Open(p => p.Wears(104, 0, 301));
            menu.Tap("Slot/0/0");
            menu.Pass(1000);
            CollectionAssert.AreEquivalent(new[] { "blade", "blade", "blade", "blade" }, Cards(menu).Select(i => menu.Part(i).Icon));
            Assert.AreEqual("off", menu.Part("Main").Tint);
            TapCard(menu, "Lv 1", "blade");
            Assert.AreEqual("+0", menu.Part("Change/1").Text);
            Assert.AreEqual("+41", menu.Part("Change/1/Then").Text);
            Assert.AreEqual("Set", menu.Part("Main").Text);
            Assert.AreEqual(0, Count(menu, "Equip"), "nothing before Set");
            menu.Tap("Main");
            menu.Tap("Main");
            menu.Pass(1000);
            Assert.AreEqual("101.0=303 104.0=301", Worn(menu));
            Assert.AreEqual(1, Count(menu, "Equip"));
            Assert.IsInstanceOf<ColumnsPage>(menu.Desk.Page);
            Assert.AreEqual("Breach Spear", menu.Part("Slot/0/0").Text);

            // Another unit wears the better one: that is a question, and Reset gives it back to its owner.
            menu.Tap("Slot/0/0");
            menu.Pass(1000);
            TapCard(menu, "Lv 5", "blade", "In use");
            menu.Tap("Main");
            menu.Pass(300);
            StringAssert.Contains("wears this now", Says(menu));
            Assert.AreEqual(1, Count(menu, "Equip"));
            menu.Tap("Yes");
            menu.Pass(1000);
            Assert.AreEqual("101.0=301", Worn(menu));
            Assert.AreEqual("Up to 5 stars", menu.Part("Slot/3/0").Text, "the other one lost it");
            menu.Tap("Reset");
            menu.Pass(300);
            menu.Tap("Yes");
            menu.Pass(500);
            Assert.AreEqual("104.0=301", Worn(menu));

            // Too many stars for this slot: dull, and a tap says it.
            menu.Tap("Slot/0/2");
            menu.Pass(1000);
            var many = Cards(menu).Single(i => menu.Part(i).Tint == "off");
            menu.Tap(many);
            menu.Pass(300);
            StringAssert.Contains("too many stars", Says(menu));
            menu.Tap("Close");
            menu.Pass(300);
            Assert.AreEqual("off", menu.Part("Main").Tint);
        }

        /// <summary>A unit that is not in this team lost its item. Reset gives it back to that one too.</summary>
        [Test]
        public void ResetGivesBackToAnotherTeam()
        {
            using var menu = Open(p =>
            {
                p.Units.Single(u => u.Id == 105).Breaks = 5; // else its slot does not take three stars
                p.Wears(105, 2, 307);
            });
            menu.Tap("Slot/0/2");
            menu.Pass(1000);
            TapCard(menu, "Lv 4", "shield", "In use");
            menu.Tap("Main");
            menu.Pass(300);
            menu.Tap("Yes");
            menu.Pass(1000);
            Assert.AreEqual("101.2=307", Worn(menu));
            menu.Tap("Reset");
            menu.Pass(300);
            menu.Tap("Yes");
            menu.Pass(500);
            Assert.AreEqual("105.2=307", Worn(menu));
        }

        [Test]
        public void TakeOff()
        {
            using var menu = Open(p => p.Wears(101, 0, 301));
            menu.Tap("Slot/0/0");
            menu.Pass(1000);
            Assert.AreEqual("Worn", menu.Part("Card/0").Flag, "what it wears stands first");
            menu.Tap("Card/0");
            menu.Pass(300);
            Assert.AreEqual("Take off", menu.Part("Main").Text);
            menu.Tap("Main");
            menu.Pass(1000);
            Assert.AreEqual("", Worn(menu));
            Assert.AreEqual("Up to 5 stars", menu.Part("Slot/0/0").Text);
        }

        /// <summary>On another phone it went to somebody meanwhile. The server says no, nothing moves, and the page shows how it is.</summary>
        [Test]
        public void ItChangedMeanwhile()
        {
            using var menu = Open();
            menu.Tap("Slot/0/0");
            menu.Pass(1000);
            TapCard(menu, "Lv 5", "blade");
            menu.Player.Wears(104, 0, 301);
            menu.Tap("Main");
            menu.Pass(500);
            StringAssert.Contains("not as you saw it", Says(menu));
            menu.Tap("Close");
            menu.Pass(500);
            Assert.AreEqual("104.0=301", Worn(menu));
            Assert.AreEqual("In use", menu.Part(Cards(menu).Single(i => menu.Part(i).Text == "Lv 5")).Flag);
            Assert.AreEqual(1, Count(menu, "Equip"));
        }

        /// <summary>Another item was tapped before the answer for the first one was there: only the last one counts, and Set waits for it.</summary>
        [Test]
        public void AnOldAnswerIsNotHeard()
        {
            using var menu = Open();
            menu.Tap("Slot/0/0");
            menu.Pass(1000);
            TapCard(menu, "Lv 5", "blade");
            Assert.AreEqual("+56", menu.Part("Change/1/Then").Text);
            menu.Hold = true;
            var other = Cards(menu).Last();
            menu.Tap(other);
            menu.Pass(100);
            Assert.IsNull(menu.Part("Change/1/Then").Text, "the values of the one before are gone");
            Assert.AreEqual("off", menu.Part("Main").Tint);
            menu.Tap("Main");
            menu.Hold = false;
            menu.Pass(300);
            Assert.AreEqual(0, Count(menu, "Equip"));
            Assert.IsNull(menu.Part("Main").Tint);
        }

        /// <summary>He leaves while Auto equip works: the step on its way is the last one, nothing is drawn on a page that is gone, and Finish waits for nobody.</summary>
        [Test]
        public void LeavingStopsAutoEquip()
        {
            using var menu = Open();
            menu.Hold = true;
            menu.Tap("Auto");
            menu.Pass(100);
            Assert.AreEqual(State.Loading, menu.Part("Auto").State);
            menu.Tap("Slot/0/0");
            menu.Tap("Member/0");
            menu.Pass(1000);
            Assert.IsInstanceOf<ColumnsPage>(menu.Desk.Page, "nothing else opens while it works");
            Assert.IsTrue(menu.Tap("Finish"));
            menu.Pass(1000);
            Assert.IsInstanceOf<UnitsPage>(menu.Desk.Page);
            menu.Hold = false;
            menu.Pass(1000);
            Assert.AreEqual(0, Count(menu, "Equip"));
            Assert.IsNull(menu.Desk.PopUp);
            Assert.IsEmpty(menu.Faults);
        }

        /// <summary>The same while a step of it is with the server already: that one still counts, and there is no next one.</summary>
        [Test]
        public void LeavingStopsAutoEquipAtItsStep()
        {
            using var menu = Open();
            var slow = menu.Server.Slow!;
            menu.Server.Slow = () =>
            {
                if (menu.Server.Calls.Last() == "Equip") menu.Hold = true;
                return slow();
            };
            menu.Tap("Auto");
            menu.Pass(100);
            Assert.AreEqual(1, Count(menu, "Equip"));
            Assert.IsTrue(menu.Tap("Finish"));
            menu.Pass(300);
            Assert.IsInstanceOf<ColumnsPage>(menu.Desk.Page, "it goes with the answer: what he changes on the next page would be lost");
            Assert.AreEqual(State.Loading, menu.Part("Finish").State);
            menu.Server.Slow = slow;
            menu.Hold = false;
            menu.Pass(1000);
            Assert.AreEqual(1, Count(menu, "Equip"));
            Assert.AreEqual("101.0=301", Worn(menu));
            Assert.IsInstanceOf<UnitsPage>(menu.Desk.Page);
        }

        /// <summary>
        /// T-101, must hold 1: he steps on between two steps of Auto equip, at each of its questions. Another page lies over this one then, and that one
        /// is not gone. Nothing more is sent, no window opens over the page in front, and it stays there. Back again, everything can be tapped.
        /// </summary>
        [Test]
        public void AutoEquipEndsWithThePage([Values(false, true)] bool refused)
        {
            var met = 0;
            for (var at = 0; at < 30; at++)
            {
                using var menu = Open();
                menu.Hold = true;
                menu.Tap("Auto");
                menu.Pass(100);
                for (var i = 0; i < at; i++) menu.LetOneCome();
                // A step that is with the server is waited for: LeavingStopsAutoEquipAtItsStep.
                if (menu.Desk.Busy || menu.Part("Auto").State != State.Loading) continue;
                met++;
                var (sent, worn) = (Count(menu, "Equip"), Worn(menu));
                if (refused) menu.Player.Items.RemoveAll(i => i.WornBy == 0); // the next step cannot be done any more
                Assert.IsTrue(menu.Desk.Go(new UnitPage(101)));
                Assert.IsInstanceOf<UnitPage>(menu.Desk.Page);
                menu.Hold = false;
                menu.Pass(1500);
                Assert.AreEqual((sent, worn), (Count(menu, "Equip"), Worn(menu)), "call " + at);
                Assert.IsNull(menu.Desk.PopUp, "call " + at);
                Assert.IsInstanceOf<UnitPage>(menu.Desk.Page, "call " + at);
                Assert.IsEmpty(menu.Faults);
                Assert.IsTrue(menu.Desk.Back());
                menu.Pass(1000);
                Assert.IsInstanceOf<ColumnsPage>(menu.Desk.Page);
                Assert.AreEqual((State.Normal, State.Normal), (menu.Part("Auto").State, menu.Part("Finish").State), "call " + at);
                if (refused) continue;
                menu.Tap("Auto");
                menu.Pass(1000);
                Assert.AreEqual(7, Worn(menu).Split(' ').Length, "call " + at);
            }
            Assert.That(met, Is.GreaterThan(5));
        }

        /// <summary>
        /// He wanted to go while a step was with the server, so the page goes back by itself when that is through. Its answer was lost, and he went on
        /// another way before Retry brought it: that way back is not one of the page in front.
        /// </summary>
        [Test]
        public void ItsBackHitsNoOtherPage()
        {
            using var menu = Open();
            menu.Hold = true;
            menu.Tap("Auto");
            menu.Pass(100);
            while (menu.Server.Calls.Last() != "GetEquipPreview") menu.LetOneCome();
            for (var i = 0; i < 4; i++) menu.Server.Accidents.Enqueue(FakeServer.Accident.LostAnswer);
            menu.LetOneCome();
            Assert.IsTrue(menu.Desk.Busy);
            menu.Tap("Finish");
            Assert.AreEqual(State.Loading, menu.Part("Finish").State);
            menu.Hold = false;
            menu.Pass(1000);
            Assert.IsInstanceOf<MessagePopUp>(menu.Desk.PopUp);
            Assert.IsTrue(menu.Desk.Go(new UnitPage(101)));
            menu.Pass(1000);
            Assert.IsTrue(menu.Tap("Yes"));
            menu.Pass(1500);
            Assert.IsInstanceOf<UnitPage>(menu.Desk.Page);
            Assert.IsNull(menu.Desk.PopUp);
            Assert.AreEqual("101.0=301", Worn(menu), "that step counts, and there is no next one");
            menu.Desk.Back();
            menu.Pass(1000);
            Assert.IsInstanceOf<ColumnsPage>(menu.Desk.Page);
            Assert.AreEqual((State.Normal, State.Normal), (menu.Part("Auto").State, menu.Part("Finish").State));
        }

        /// <summary>The same for one slot: he has gone on before the answer is there.</summary>
        [Test]
        public void OneSlotLeavesNoOtherPage()
        {
            using var menu = Open();
            menu.Tap("Slot/0/0");
            menu.Pass(1000);
            TapCard(menu, "Lv 5", "blade");
            menu.Hold = true;
            menu.Tap("Main");
            menu.Pass(100);
            Assert.IsTrue(menu.Desk.Go(new UnitPage(101)));
            menu.Pass(1000);
            menu.Hold = false;
            menu.Pass(1000);
            Assert.AreEqual("101.0=301", Worn(menu));
            Assert.IsInstanceOf<UnitPage>(menu.Desk.Page);
        }

        /// <summary>He is back before the answer comes: the page stands there again, and it goes on where he sees it.</summary>
        [Test]
        public void AutoEquipGoesOnWhereItIsSeen()
        {
            using var menu = Open();
            menu.Hold = true;
            menu.Tap("Auto");
            menu.Pass(100);
            menu.Desk.Go(new UnitPage(101));
            menu.Pass(1000);
            menu.Desk.Back();
            menu.Pass(1000);
            Assert.AreEqual(State.Loading, menu.Part("Auto").State);
            menu.Hold = false;
            menu.Pass(1000);
            Assert.AreEqual(State.Normal, menu.Part("Auto").State);
            Assert.AreEqual(7, Worn(menu).Split(' ').Length);
            Assert.AreEqual(7, Count(menu, "Equip"), "once each");
        }

        /// <summary>What was asked to come off, as unit and slot.</summary>
        private static string[] Off(PaperMenu menu) => menu.Server.Arrived.Where(a => a.Call.EndsWith("/Equip", StringComparison.Ordinal))
            .Select(a => MessagePack.MessagePackSerializer.Deserialize<EquipRequest>(a.Bytes)).Where(r => r.ItemId == 0).Select(r => r.UnitId + "." + r.Slot).ToArray();

        private static PaperMenu OpenToReset()
        {
            var menu = Open(p =>
            {
                p.Wears(101, 0, 302);
                p.Wears(102, 1, 309);
            });
            menu.Tap("Auto");
            menu.Pass(500);
            Assert.AreEqual("101.0=301 101.2=307 102.0=304 102.1=305 102.2=311 104.0=303 104.2=309", Worn(menu));
            menu.Server.Arrived.Clear();
            menu.Tap("Reset");
            menu.Pass(300);
            return menu;
        }

        /// <summary>Between the columns one sees the dark ground and nothing of the stage: its red and gold foot looked out there (T-271).</summary>
        [Test]
        public void NothingLooksOutBetweenTheColumns([Values(0, 1, 2, 3)] int glass)
        {
            using var menu = new PaperMenu(PaperMenu.Glasses[glass].Glass, UnitPlaces.All().Concat(EquipPlaces.All()).ToArray());
            menu.Player.WithUnits().WithGear().WithItems();
            menu.Start();
            menu.Desk.Go(UnitPlaces.Columns);
            menu.Pass(1000);
            var pieces = menu.Pieces.ToList();
            var (under, column) = (menu.Place("Under"), menu.Place("Column/0"));
            Assert.That(under.Y, Is.LessThanOrEqualTo(column.Y));
            foreach (var strip in pieces.Where(p => p.Id.StartsWith("Strip", StringComparison.Ordinal) && p.Box.Bottom > under.Y))
                Assert.Less(pieces.IndexOf(strip), pieces.FindIndex(p => p.Id == "Under"), strip.Id + " lies over the dark ground");
        }

        private const string Before = "101.0=302 102.1=309";

        /// <summary>The old item goes straight into its slot. Only what must end empty is taken off, what another slot gets back leaves its own by that, and nobody stands there without anything meanwhile.</summary>
        [Test]
        public void ResetUndressesNobody()
        {
            using var menu = OpenToReset();
            menu.Tap("Yes");
            menu.Pass(500);
            Assert.AreEqual(Before, Worn(menu));
            CollectionAssert.AreEquivalent(new[] { "101.2", "102.0", "102.2", "104.0" }, Off(menu));
            Assert.AreEqual(6, Count(menu, "Equip"));
        }

        /// <summary>Finish in the middle of it waits until all is back.</summary>
        [Test]
        public void FinishWaitsForReset()
        {
            using var menu = OpenToReset();
            menu.Hold = true;
            menu.Tap("Yes");
            menu.Pass(300);
            menu.Tap("Finish");
            menu.Pass(1000);
            Assert.IsInstanceOf<ColumnsPage>(menu.Desk.Page);
            Assert.AreEqual(State.Loading, menu.Part("Finish").State);
            menu.Hold = false;
            menu.Pass(1000);
            Assert.AreEqual(Before, Worn(menu));
            Assert.IsInstanceOf<UnitsPage>(menu.Desk.Page);
        }

        /// <summary>
        /// The phone's own way back waits as Finish does, at each of its calls: nothing of Reset runs behind the next page. So what he changes there
        /// goes out at once, and Reset is whole.
        /// </summary>
        [Test]
        public void LeavingWaitsForReset()
        {
            for (var at = 0; at < 12; at++)
            {
                using var menu = OpenToReset();
                menu.Hold = true;
                menu.Tap("Yes");
                menu.Pass(300);
                for (var i = 0; i < at; i++) menu.LetOneCome();
                Assert.IsTrue(menu.Desk.BackPressed(), "or the app would close");
                Assert.IsFalse(menu.Desk.Go(UnitPlaces.List));
                menu.Pass(1000);
                Assert.IsInstanceOf<ColumnsPage>(menu.Desk.Page, "call " + at);
                Assert.AreEqual(State.Loading, menu.Part("Finish").State);
                while (menu.Desk.Page is ColumnsPage)
                {
                    Assert.IsTrue(menu.Desk.BackPressed(), "once more changes nothing");
                    menu.LetOneCome();
                }
                Assert.AreEqual(Before, Worn(menu), "call " + at);
                Assert.IsFalse(menu.Desk.Busy, "nothing of it is on its way any more");
                _ = menu.Desk.ChangeAsync(new LockItemRequest { RequestId = Guid.NewGuid(), ItemId = 302, Locked = true }, (s, r) => s.Service<IBoxService>().LockItem(r), _ => { });
                menu.Hold = false;
                menu.Pass(1000);
                Assert.IsInstanceOf<UnitsPage>(menu.Desk.Page);
                Assert.IsTrue(menu.Player.Items.Single(i => i.Id == 302).Locked, "call " + at);
                Assert.AreEqual(Before, Worn(menu));
            }
        }

        /// <summary>He taps Home, another tab or Finish at any moment of the work: he comes there, and not to the page before (review of 55118eaa). The last tap counts.</summary>
        [Test]
        public void HeComesToWhereHeTapped([Values("Auto", "Reset")] string work, [Values("Tabs/Home", "Tabs/Equip", "Finish")] string tap)
        {
            var held = 0;
            for (var at = 0; at < 12; at++)
            {
                using var menu = work == "Reset" ? OpenToReset() : Open();
                menu.Hold = true;
                menu.Tap(work == "Reset" ? "Yes" : "Auto");
                menu.Pass(300);
                for (var i = 0; i < at; i++) menu.LetOneCome();
                Assert.AreEqual(State.Loading, menu.Part(work).State, "call " + at);
                // First another place: the last one counts. Finish itself shows that it waits, so it is the first one there.
                if (tap != "Finish" && (work == "Reset" || menu.Desk.Busy)) menu.Tap(tap == "Tabs/Home" ? "Tabs/Equip" : "Tabs/Home");
                menu.Tap(tap);
                if (menu.Part("Finish").State == State.Loading)
                {
                    held++;
                }
                else Assert.AreEqual("Auto", work, "nothing of Reset runs behind another page");
                menu.Hold = false;
                menu.Pass(3000);
                if (tap == "Finish") Assert.IsInstanceOf<UnitsPage>(menu.Desk.Page, "call " + at);
                else Assert.AreEqual(tap.Substring(5), menu.Desk.Way.Place, "call " + at);
                if (work == "Reset") Assert.AreEqual(Before, Worn(menu), "call " + at);
            }
            Assert.That(held, Is.GreaterThan(2));
        }

        /// <summary>A step got no answer, he goes back, and a day later nobody can say any more what became of it: it is told, and the page leaves.</summary>
        [TestCase(25)]
        [TestCase(-2)]
        public void ResetThatStoppedKeepsNobody(int hours)
        {
            using var menu = OpenToReset();
            for (var i = 0; i < 1; i++) menu.Server.Accidents.Enqueue(FakeServer.Accident.None);
            for (var i = 0; i < 4; i++) menu.Server.Accidents.Enqueue(FakeServer.Accident.LostAnswer);
            menu.Hold = true;
            menu.Tap("Yes");
            menu.Pass(300);
            Assert.IsTrue(menu.Desk.BackPressed());
            menu.Hold = false;
            menu.Pass(300);
            Assert.AreEqual("No connection", menu.Part("Box").Text);
            Assert.IsInstanceOf<ColumnsPage>(menu.Desk.Page);
            menu.Server.TimeMs += hours * 3_600_000L;
            menu.Tap("Yes");
            menu.Pass(500);
            Assert.AreEqual("No answer came", menu.Part("Box").Text);
            menu.Tap("Close");
            menu.Pass(1000);
            Assert.IsNull(menu.Desk.PopUp);
            Assert.IsInstanceOf<UnitsPage>(menu.Desk.Page);
        }

        /// <summary>The net is gone at any one of its calls, on the way there or back: it is told, and after Retry it goes on to its end.</summary>
        [TestCase(FakeServer.Accident.LostOnTheWay)]
        [TestCase(FakeServer.Accident.LostAnswer)]
        public void ResetWithoutANet(FakeServer.Accident accident)
        {
            for (var at = 0; at < 12; at++)
            {
                using var menu = OpenToReset();
                for (var i = 0; i < at; i++) menu.Server.Accidents.Enqueue(FakeServer.Accident.None);
                for (var i = 0; i < 4; i++) menu.Server.Accidents.Enqueue(accident);
                menu.Tap("Yes");
                menu.Pass(500);
                Assert.AreEqual("No connection", menu.Part("Box").Text, "call " + at);
                Assert.IsTrue(menu.Player.Items.Any(i => i.WornBy == 101 && i.Slot == 0) && menu.Player.Items.Any(i => i.WornBy == 102 && i.Slot == 1), "nobody stands there naked");
                menu.Tap("Yes");
                menu.Pass(500);
                Assert.IsNull(menu.Desk.PopUp, "call " + at);
                Assert.AreEqual(Before, Worn(menu), "call " + at);
                Assert.AreEqual("off", menu.Part("Reset").Tint);
            }
        }

        /// <summary>
        /// He wants to go, and then the net is gone, at any one of its calls. While its message stands there Reset waits: the page stays and its button shows it.
        /// Retry brings all back, and then the page goes, as he wanted.
        /// </summary>
        [Test]
        public void HeStillGoesAfterRetry()
        {
            for (var at = 0; at < 12; at++)
            {
                using var menu = OpenToReset();
                for (var i = 0; i < at; i++) menu.Server.Accidents.Enqueue(FakeServer.Accident.None);
                for (var i = 0; i < 4; i++) menu.Server.Accidents.Enqueue(FakeServer.Accident.LostOnTheWay);
                menu.Hold = true;
                menu.Tap("Yes");
                menu.Pass(300);
                menu.Tap("Finish");
                menu.Hold = false;
                menu.Pass(1000);
                Assert.AreEqual("No connection", menu.Part("Box").Text, "call " + at);
                Assert.IsInstanceOf<ColumnsPage>(menu.Desk.Page, "call " + at);
                Assert.AreEqual(State.Loading, menu.Part("Finish").State, "call " + at);
                Assert.AreEqual(State.Loading, menu.Part("Reset").State, "call " + at);
                menu.Tap("Yes");
                menu.Pass(1000);
                Assert.IsNull(menu.Desk.PopUp, "call " + at);
                Assert.AreEqual(Before, Worn(menu), "call " + at);
                Assert.IsInstanceOf<UnitsPage>(menu.Desk.Page, "call " + at);
            }
        }

        /// <summary>An answer that is no refusal and no silence, at any of its calls: it is told, and Reset lets go of the page.</summary>
        [Test]
        public void AFaultLetsGo([Values(FakeServer.Accident.UpdateNeeded, FakeServer.Accident.BadRequest, FakeServer.Accident.Fault, null)] FakeServer.Accident? fault, [Values] bool leaves)
        {
            for (var at = 0; at < 12; at++)
            {
                using var menu = OpenToReset();
                var (slow, calls) = (menu.Server.Slow!, 0);
                static async System.Threading.Tasks.Task Broken(System.Threading.Tasks.Task answer)
                {
                    await answer;
                    throw new MessagePack.MessagePackSerializationException("cannot be read");
                }
                if (fault != null)
                {
                    for (var i = 0; i < at; i++) menu.Server.Accidents.Enqueue(FakeServer.Accident.None);
                    for (var i = 0; i < 3; i++) menu.Server.Accidents.Enqueue(fault.Value); // the load after it finds the same
                }
                // Something that cannot be read. gRPC gives it as it is, without a code.
                else menu.Server.Slow = () => calls++ == at ? Broken(slow()) : slow();
                menu.Hold = true;
                menu.Tap("Yes");
                menu.Pass(300);
                if (leaves) Assert.IsTrue(menu.Desk.BackPressed());
                menu.Hold = false;
                menu.Pass(1000);
                menu.Server.Accidents.Clear();
                Assert.IsInstanceOf<MessagePopUp>(menu.Desk.PopUp, "call " + at + ": it is told");
                while (menu.Desk.PopUp != null)
                {
                    menu.Tap(menu.Has("Close") ? "Close" : "Yes");
                    menu.Pass(300);
                }
                menu.Pass(1000);
                if (Worn(menu) != Before) Assert.IsInstanceOf<ColumnsPage>(menu.Desk.Page, "call " + at + ": something is not back, so he stays and sees it");
                if (menu.Desk.Page is ColumnsPage)
                {
                    Assert.AreEqual(State.Normal, menu.Part("Reset").State, "call " + at);
                    Assert.IsTrue(menu.Desk.BackPressed());
                    menu.Pass(1000);
                }
                Assert.IsInstanceOf<UnitsPage>(menu.Desk.Page, "call " + at);
                menu.Faults.Clear();
            }
        }

        /// <summary>The step is done, and what the page does with it goes wrong: that is told, and whoever waits for the step hears that it is over.</summary>
        [Test]
        public void AFaultAfterTheStepLetsGo()
        {
            using var menu = Open();
            var request = Wearing.Request(101, 0, 302, false);
            var preview = menu.Desk.Server.Service<IEquipmentService>().GetEquipPreview(request).ResponseAsync.Result;
            var worn = Wearing.SendAsync(menu.Desk, request, preview.Seen, _ => throw new InvalidOperationException("a fault of the page"));
            menu.Pass(300);
            Assert.IsTrue(worn.IsCompleted, "nobody waits for ever");
            Assert.IsFalse(worn.Result);
            Assert.IsInstanceOf<MessagePopUp>(menu.Desk.PopUp);
            menu.Faults.Clear();
        }

        /// <summary>Another scene comes in the middle of it, and the same page after that: the old Reset is over, also when its answer comes only then.</summary>
        [Test]
        public void TheEndOfTheSceneEndsReset()
        {
            for (var at = 0; at < 12; at++)
            {
                using var menu = OpenToReset();
                menu.Hold = true;
                menu.Tap("Yes");
                menu.Pass(300);
                for (var i = 0; i < at; i++) menu.LetOneCome();
                var sent = Count(menu, "Equip");
                menu.ComeBack();
                Assert.IsInstanceOf<ColumnsPage>(menu.Desk.Page);
                menu.Hold = false;
                menu.Pass(500);
                Assert.AreEqual(sent, Count(menu, "Equip"), "call " + at + ": nothing more of the old one");
                Assert.IsNull(menu.Desk.PopUp);
                Assert.AreEqual((State.Normal, State.Normal), (menu.Part("Reset").State, menu.Part("Finish").State), "call " + at);
                if (menu.Part("Reset").Tint == null)
                {
                    menu.Tap("Reset");
                    menu.Pass(300);
                    menu.Tap("Yes");
                    menu.Pass(500);
                }
                Assert.AreEqual(Before, Worn(menu), "call " + at);
                Assert.IsNull(menu.Desk.PopUp, "call " + at + ": " + (menu.Desk.PopUp as MessagePopUp)?.Says);
                Assert.IsTrue(menu.Desk.BackPressed());
                menu.Pass(1000);
                Assert.IsInstanceOf<UnitsPage>(menu.Desk.Page, "call " + at + menu.Desk.Busy);
            }
        }

        /// <summary>One old item is worn by somebody else since, or sold: that is told, and all the others come back.</summary>
        [TestCase(true)]
        [TestCase(false)]
        public void OneThatCannotComeBack(bool sold)
        {
            using var menu = OpenToReset();
            if (sold) menu.Player.Items.RemoveAll(i => i.Id == 302);
            else menu.Player.Wears(105, 0, 302);
            menu.Tap("Yes");
            menu.Pass(500);
            Assert.IsInstanceOf<MessagePopUp>(menu.Desk.PopUp);
            Assert.AreEqual("101.0=301 102.1=309" + (sold ? "" : " 105.0=302"), Worn(menu));
        }

        /// <summary>Something was put on from another phone since the menus started: how it was is what the server says when the page opens.</summary>
        [Test]
        public void ResetKnowsItFromTheServer()
        {
            using var menu = new PaperMenu(UnitPlaces.All().Concat(EquipPlaces.All()).ToArray());
            menu.Player.WithUnits().WithGear().WithItems();
            menu.Start();
            menu.Player.Wears(101, 0, 301);
            menu.Desk.Go(UnitPlaces.Tab);
            menu.Pass(1000);
            menu.Tap(UnitPlaces.Columns);
            menu.Pass(1000);
            Assert.AreEqual("off", menu.Part("Reset").Tint);
            menu.Tap("Auto");
            menu.Pass(500);
            menu.Tap("Reset");
            menu.Pass(300);
            menu.Tap("Yes");
            menu.Pass(500);
            Assert.AreEqual("101.0=301", Worn(menu));
            Assert.IsNull(menu.Desk.PopUp);
            Assert.AreEqual("off", menu.Part("Reset").Tint);
        }

        /// <summary>T-225, must hold 4: no item has fewer than 3 stars, so a place that takes 2 is locked. It says what opens it, and leads there.</summary>
        [Test]
        public void APlaceThatNothingFitsIsLocked()
        {
            using var menu = Open(p =>
            {
                (p.Units.Single(u => u.Id == 101).Tier, p.Units.Single(u => u.Id == 101).Breaks) = (2, 0);
                p.Wears(101, 0, 302);
            });
            Assert.AreEqual(("icon_lock", "Opens with 2 limit breaks"), (menu.Part("Slot/0/2/Lock").Art, menu.Part("Slot/0/2/Opens").Text));
            Assert.IsFalse(menu.Has("Slot/0/1/Lock"));
            Assert.AreEqual(("horn", "Up to 3 stars"), (menu.Part("Slot/0/1").Icon, menu.Part("Slot/0/1").Text), "an item with 3 stars fits there");
            menu.Tap("Slot/0/2");
            menu.Pass(300);
            Assert.IsInstanceOf<ColumnsPage>(menu.Desk.Page, "no empty list");
            StringAssert.Contains("2 limit breaks or with awakening", Says(menu));
            menu.Tap("Yes");
            menu.Pass(1000);
            Assert.IsInstanceOf<BreakPage>(menu.Desk.Page);
            menu.Player.Units.Single(u => u.Id == 101).Breaks = 2;
            menu.Tap("Back");
            menu.Pass(1000);
            Assert.AreEqual(("shield", "Up to 3 stars"), (menu.Part("Slot/0/2").Icon, menu.Part("Slot/0/2").Text));
            menu.Tap("Slot/0/2");
            menu.Pass(1000);
            Assert.IsInstanceOf<WearPage>(menu.Desk.Page);
        }

        /// <summary>T-225: the line drops between two steps of Auto equip. What is on stays on, the player reads that, and Retry does the rest.</summary>
        [Test]
        public void ALineThatDropsDuringAutoEquip()
        {
            using var menu = Open();
            var steps = 0;
            var slow = menu.Server.Slow;
            menu.Server.Slow = () =>
            {
                // After the third item the next question finds nobody.
                if (steps < 3 && (steps = Count(menu, "Equip")) == 3)
                    for (var i = 0; i < 12; i++) menu.Server.Accidents.Enqueue(FakeServer.Accident.LostOnTheWay);
                return slow?.Invoke() ?? System.Threading.Tasks.Task.CompletedTask;
            };
            menu.Tap("Auto");
            menu.Pass(1500);
            Assert.AreEqual(PaperMenu.Words.Text(TextIds.AutoStopped), Says(menu));
            Assert.AreEqual(3, Worn(menu).Split(' ').Length);
            Assert.AreEqual(State.Normal, menu.Part("Auto").State);
            menu.Server.Accidents.Clear();
            menu.Tap("Yes");
            menu.Pass(1000);
            Assert.AreEqual(7, Worn(menu).Split(' ').Length);
            Assert.IsNull(menu.Desk.PopUp);
        }

        /// <summary>The server is away while Auto equip asks: the button comes back, and the player is told why.</summary>
        [Test]
        public void NoAnswerForAutoEquip()
        {
            using var menu = Open();
            for (var i = 0; i < 40; i++) menu.Server.Accidents.Enqueue(FakeServer.Accident.LostOnTheWay);
            menu.Tap("Auto");
            menu.Pass(1000);
            Assert.IsInstanceOf<MessagePopUp>(menu.Desk.PopUp);
            Assert.AreEqual(State.Normal, menu.Part("Auto").State);
            Assert.AreEqual("", Worn(menu));
            menu.Server.Accidents.Clear();
            menu.Tap("Yes");
            menu.Pass(500);
            menu.Tap("Auto");
            menu.Pass(500);
            Assert.AreEqual(7, Worn(menu).Split(' ').Length);
        }

        /// <summary>The answer to one of the steps is lost. Retry sends the same one again, and no slot is filled twice.</summary>
        [Test]
        public void ALostAnswer()
        {
            using var menu = Open();
            menu.Tap("Slot/0/0");
            menu.Pass(1000);
            TapCard(menu, "Lv 5", "blade");
            for (var i = 0; i < 4; i++) menu.Server.Accidents.Enqueue(FakeServer.Accident.LostAnswer);
            menu.Tap("Main");
            menu.Pass(300);
            Assert.IsInstanceOf<MessagePopUp>(menu.Desk.PopUp);
            menu.Tap("Yes");
            menu.Pass(1000);
            Assert.AreEqual("101.0=301", Worn(menu));
            Assert.IsInstanceOf<ColumnsPage>(menu.Desk.Page);
            Assert.AreEqual("Breach Spear", menu.Part("Slot/0/0").Text);
        }

        /// <summary>The tab: where the units have theirs, and every way behind it opens.</summary>
        [Test]
        public void TheTab()
        {
            using var menu = Open();
            menu.Desk.Go(EquipPlaces.Tab);
            menu.Pass(1000);
            Assert.IsInstanceOf<EquipPage>(menu.Desk.Page);
            Assert.IsFalse(menu.Has("Back"));
            foreach (var (place, title) in new[] { (EquipPlaces.Enhance, "Enhance items"), (EquipPlaces.Break, "Break items"), (EquipPlaces.List, "Item list"), (EquipPlaces.Sell, "Sell"), (UnitPlaces.Columns, "Equipment") })
            {
                Assert.IsTrue(menu.Tap(place), place);
                menu.Pass(1000);
                Assert.AreEqual(title, menu.Part("Title").Text);
                menu.Desk.Back();
                menu.Pass(1000);
            }
        }

        /// <summary>T-242: the line goes while the page asks again. It says so as every page does, and with Retry the number stands there again, without leaving the page.</summary>
        [Test]
        public void ThePowerComesBackAfterRetry([Values(false, true)] bool isBack)
        {
            using var menu = Open(p => p.Wears(101, 0, 302));
            menu.Desk.Go(EquipPlaces.Tab);
            menu.Pass(1000);
            string? Said() => menu.Has("Power") ? menu.Part("Power").Text : null;
            var before = Said();
            Assert.IsNotNull(before);
            menu.Server.Offline = true;
            if (isBack) menu.Desk.Refresh(); // the app comes back to the front, and the player is asked for as well
            else menu.Desk.Load(menu.Desk.Page!);
            menu.Pass(3000);
            Assert.IsNull(Said());
            Assert.AreEqual(PaperMenu.Words.Text(Game.Menu.TextIds.OfflineBody), ((MessagePopUp)menu.Desk.PopUp!).Says);
            menu.Tap("Yes");
            menu.Pass(3000);
            Assert.IsNull(Said(), "still no line");
            menu.Server.Offline = false;
            menu.Tap("Yes");
            menu.Pass(3000);
            Assert.IsNull(menu.Desk.PopUp, "one message, and it is gone");
            Assert.AreEqual(before, Said());
        }

        /// <summary>T-218: the same team has the same number on the tab, on the columns and on the tab Units, and after Auto equip a higher one. Without a line the old one goes.</summary>
        [Test]
        public void ThePowerOfTheTeamIsOnBothPages()
        {
            using var menu = Open(p => p.Wears(101, 0, 302));
            string? Said() => menu.Has("Power") ? menu.Part("Power").Text : null;
            void Go(string place)
            {
                menu.Desk.Go(place);
                menu.Pass(1000);
            }
            string Power()
            {
                long One(long hp, long atk, long def) => hp + 2 * atk + def;
                return Written.Number(menu.Player.Units.Where(u => menu.Player.Teams.Single(t => t.Number == 1).Units.Contains(u.Id)).Sum(u =>
                    FakeGrowth.Stats(u, u.Tier) is var s ? One(s.Hp, s.Atk, s.Def) + menu.Player.Items.Where(i => i.WornBy == u.Id).Select(i => FakeGear.Look(i).Numbers).Sum(n => One(n.Hp, n.Atk, n.Def)) : 0));
            }
            var before = Power();
            Assert.AreEqual(before, Said());
            menu.Tap("Auto");
            menu.Pass(1500);
            Assert.AreNotEqual(before, Power());
            Assert.AreEqual(Power(), Said());
            foreach (var place in new[] { EquipPlaces.Tab, UnitPlaces.Tab, UnitPlaces.Columns })
            {
                Go(place);
                Assert.AreEqual(Power(), Said(), place);
            }
            menu.Server.Offline = true;
            menu.Desk.Load(menu.Desk.Page!);
            menu.Pass(3000);
            Assert.IsNull(Said(), "the columns");
        }

        /// <summary>Every text that a page can ask for is there.</summary>
        [Test]
        public void AllWords()
        {
            foreach (var field in typeof(TextIds).GetFields()) Assert.IsTrue(PaperMenu.Words.HasText((string)field.GetValue(null)!), field.Name);
            foreach (var codes in new[] { typeof(EquipmentErrorCodes), typeof(SellingErrorCodes) })
                foreach (var field in codes.GetFields())
                {
                    var code = (string)field.GetValue(null)!;
                    if (code != EquipmentErrorCodes.UnknownRecipe && code != EquipmentErrorCodes.ChapterNotWon) Assert.IsTrue(PaperMenu.Words.HasText("refused." + code), code);
                }
        }
    }
}
