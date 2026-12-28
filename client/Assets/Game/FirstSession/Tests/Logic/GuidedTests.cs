using System.Linq;
using Game.Contracts;
using Game.Menu.Tests;
using Game.Quests;
using NUnit.Framework;

namespace Game.FirstSession.Tests
{
    /// <summary>The first battles, and between them a level and an item.</summary>
    public sealed class GuidedTests
    {
        [Test]
        public void ATeamByItself()
        {
            using var all = new SessionCalls(SessionStep.FirstStages);
            all.Menu.Start();
            var menu = all.Menu;
            var team = menu.Player.Teams.Single();
            Assert.AreEqual(1, team.Number);
            Assert.AreEqual(4, team.Units.Distinct().Count(u => u != 0));
            Assert.AreEqual(4, menu.Ids.Count(i => i.StartsWith("Member/")));
            Assert.AreEqual(PaperMenu.Words.Name("stage.s1_1"), menu.Part("Stage").Text);
            all.Tap("Go");
            var fight = all.Opened.Single();
            Assert.AreEqual("s1_1", fight.Stage);
            Assert.AreEqual(4, fight.Party.Count);
            Assert.AreEqual(1, menu.Server.Calls.Count(c => c == "SaveTeam"));
        }

        [Test]
        public void ALevelAndAnItem()
        {
            using var all = new SessionCalls(SessionStep.Grow);
            all.Menu.Start();
            var menu = all.Menu;
            var hero = menu.Player.Units.First(u => u.Unit == all.Info.Starter);
            Assert.AreEqual("Make Pell Quickwick stronger", menu.Part("Head").Text);
            Assert.AreEqual("1", menu.Part("Level/Now").Text);
            Assert.AreEqual("5", menu.Part("Level/Then").Text, "what the server says it will be");
            all.Tap("Go", 600);
            Assert.AreEqual(5, menu.Player.Units.Single(u => u.Id == hero.Id).Level);
            Assert.AreEqual(PaperMenu.Words.Text(TextIds.LevelDone), menu.Part("Head").Text);
            Assert.IsFalse(menu.Has("Go"), "a moment for it");
            menu.Pass(3000);
            Assert.AreEqual("A weapon for Pell Quickwick", menu.Part("Head").Text);
            Assert.AreEqual(PaperMenu.Words.Name("item.eq_worn_storm_glass"), menu.Part("Item/Name").Text, "the one that fits");
            all.Tap("Go", 600);
            Assert.AreEqual(hero.Id, menu.Player.Items.Single(i => i.WornBy != 0).WornBy);
            menu.Pass(3000);
            Assert.AreEqual(SessionStep.LaterStages, all.Step);
            Assert.AreEqual(PaperMenu.Words.Name("stage.s1_2"), menu.Part("Stage").Text);
        }

        /// <summary>He has given all of it away: then the first battle brings it once more, and nobody is stuck.</summary>
        [Test]
        public void NothingToGrowWith()
        {
            using var all = new SessionCalls(SessionStep.Grow);
            all.Menu.Player.Wallet.Remove("xp_small");
            all.Menu.Player.Items.Clear();
            all.Menu.Start();
            Assert.AreEqual(PaperMenu.Words.Text(TextIds.NoneTitle), all.Menu.Part("Head").Text);
            all.Tap("Go");
            Assert.AreEqual("s1_1", all.Opened.Single().Stage);
            all.PlayTheFight();
            all.ThroughTheResult();
            all.Menu.Pass(1000);
            Assert.AreEqual("1", all.Menu.Part("Level/Now").Text);
        }

        /// <summary>A slow line: a tap on Battle before the app knows the config is kept, the button says so, and the fight begins when the answer is there.</summary>
        [Test]
        public void ATapOnASlowLine()
        {
            using var all = new SessionCalls(SessionStep.LaterStages);
            all.Menu.Start();
            all.Menu.Hold = true;
            all.Kill();
            // The answers about the player come. The one about the config, which the page asks for then, does not.
            while (!all.Menu.Desk.Player.Loaded) all.Menu.LetOneCome();
            all.Menu.Pass(1500);
            Assert.AreEqual("GetConfigVersion", all.Menu.Server.Calls.Last());
            var opened = all.Opened.Count;
            all.Tap("Go", 100);
            Assert.AreEqual(UiKit.State.Loading, all.Menu.Part("Go").State);
            Assert.AreEqual(opened, all.Opened.Count);
            all.Menu.Hold = false;
            all.Menu.Pass(1000);
            Assert.AreEqual(opened + 1, all.Opened.Count, "one tap is enough");
        }

        /// <summary>Whoever comes back to the page, as from the result of a fight, never finds the battle there that is behind him.</summary>
        [Test]
        public void NothingOldAfterAFight()
        {
            using var all = new SessionCalls(SessionStep.FirstStages);
            all.Menu.Start();
            all.Menu.Desk.Go("Items");
            all.Menu.Pass(1000);
            Assert.IsNotInstanceOf<SessionPage>(all.Menu.Desk.Page);
            all.ElsewhereTo(SessionStep.Grow);
            all.Menu.Desk.Back();
            for (var i = 0; i < 30; i++)
            {
                Assert.IsFalse(all.Menu.Has("Stage"), "after " + 50 * i + " ms");
                all.Menu.Pass(50);
            }
            Assert.AreEqual("Make Pell Quickwick stronger", all.Menu.Part("Head").Text, all.Menu.Desk.Page + " " + string.Join(", ", all.Menu.Ids));
        }

        /// <summary>The level is done, and these items are there: his id for each that somebody has on.</summary>
        private static (SessionCalls All, long Hero, long Other) ToWear(params (long Id, string Item, bool ByHim, bool ByOther)[] items)
        {
            var all = new SessionCalls(SessionStep.Grow);
            var player = all.Menu.Player;
            var (hero, other) = (player.Units.First(u => u.Unit == all.Info.Starter), player.Units.First(u => u.Unit != all.Info.Starter));
            all.Info.LeveledUp = true;
            player.Items.Clear();
            foreach (var (id, item, byHim, byOther) in items)
            {
                player.Items.Add(new ItemInfo { Id = id, Item = item, Level = 1, WornBy = byHim ? hero.Id : byOther ? other.Id : 0, Slot = byHim ? PlaceFor(hero.Unit, item) : 0 });
                if (byHim || byOther) all.Server.WornBefore.Add(id);
            }
            all.Menu.Start();
            return (all, hero.Id, other.Id);
        }

        private static int PlaceFor(string unit, string item)
        {
            var tables = PaperMenu.Config.Tables;
            var type = tables.EquipmentTable.FindById(item).Type;
            return tables.UnitTable.FindById(unit).Slots.ToList().FindIndex(slot => slot.Type == type);
        }

        /// <summary>The better one is another hero's. It is not taken from him.</summary>
        [Test]
        public void WhatIsWornStaysThere()
        {
            var (all, hero, other) = ToWear((401, "eq_storm_glass", false, true), (402, "eq_worn_storm_glass", false, false));
            using var _ = all;
            Assert.AreEqual(PaperMenu.Words.Name("item.eq_worn_storm_glass"), all.Menu.Part("Item/Name").Text);
            all.Tap("Go", 600);
            Assert.AreEqual(hero, all.Menu.Player.Items.Single(i => i.Id == 402).WornBy);
            Assert.AreEqual(other, all.Menu.Player.Items.Single(i => i.Id == 401).WornBy);
        }

        /// <summary>His one place for it is taken: it stays as it is, and the item goes to somebody who has room.</summary>
        [Test]
        public void AFullSlotIsLeftAlone()
        {
            var (all, hero, _) = ToWear((403, "eq_storm_glass", true, false), (402, "eq_worn_storm_glass", false, false));
            using var __ = all;
            all.Tap("Go", 600);
            Assert.AreEqual(hero, all.Menu.Player.Items.Single(i => i.Id == 403).WornBy);
            Assert.AreNotEqual(hero, all.Menu.Player.Items.Single(i => i.Id == 402).WornBy);
            Assert.AreNotEqual(0, all.Menu.Player.Items.Single(i => i.Id == 402).WornBy);
        }

        /// <summary>The books are gone between the two questions, as on another phone: then it is as if there were none.</summary>
        [Test]
        public void ARefusedLook()
        {
            using var all = new SessionCalls(SessionStep.Grow);
            all.Menu.Start();
            int Asked() => all.Menu.Server.Calls.Count(c => c == "GetGrowth");
            var before = Asked();
            all.Menu.Hold = true;
            all.Kill();
            while (!all.Menu.Desk.Player.Loaded) all.Menu.LetOneCome();
            all.Menu.Pass(1500);
            Assert.AreEqual(1, Asked() - before);
            all.Menu.Player.Wallet.Remove("xp_small");
            all.Menu.Hold = false;
            all.Menu.Pass(1000);
            CollectionAssert.IsEmpty(all.Menu.Faults);
            CollectionAssert.Contains(all.Menu.Server.Calls, "GetLevelUpPreview");
            Assert.AreEqual(PaperMenu.Words.Text(TextIds.NoneTitle), all.Menu.Part("Head").Text);
        }

        /// <summary>The server says no to the level: he reads why, and the page shows what there is by now.</summary>
        [Test]
        public void ARefusedLevelIsSaid()
        {
            using var all = new SessionCalls(SessionStep.Grow);
            all.Menu.Start();
            all.Menu.Player.Units.First(u => u.Unit == all.Info.Starter).Xp = 50; // meanwhile, on another phone
            all.Tap("Go", 1000);
            Assert.IsInstanceOf<Menu.MessagePopUp>(all.Menu.Desk.PopUp);
            Assert.AreEqual(PaperMenu.Words.Text("refused." + GrowthErrorCodes.Changed), all.Menu.Part("Box").Text2);
            all.Tap("Close");
            Assert.AreEqual(SessionStep.Grow, all.Step);
            all.Tap("Go", 600);
            Assert.AreEqual(PaperMenu.Words.Text(TextIds.LevelDone), all.Menu.Part("Head").Text);
        }

        private sealed class WaitingResult : Menu.MenuPage
        {
            public override System.Collections.Generic.IEnumerable<UiKit.Element> Parts() => System.Array.Empty<UiKit.Element>();
        }

        /// <summary>A result that he has not seen comes before the next battle: else the win is lost.</summary>
        [Test]
        public void AnUnseenResultComesFirst()
        {
            using var all = new SessionCalls(SessionStep.FirstStages);
            all.Menu.Start();
            QuestFight.Result = _ => new WaitingResult();
            all.Tap("Go");
            Assert.IsInstanceOf<WaitingResult>(all.Menu.Desk.Page);
            CollectionAssert.IsEmpty(all.Opened);
        }

        /// <summary>Two questions are on their way, and the older answer comes first: it says nothing any more.</summary>
        [Test]
        public void ALateOldAnswer()
        {
            using var all = new SessionCalls(SessionStep.FirstStages);
            all.Menu.Start();
            all.Menu.Desk.Go("Items");
            all.Menu.Pass(1000);
            all.Menu.Hold = true;
            all.Menu.Desk.Back();
            all.Menu.Pass(1000);
            all.Menu.Desk.Go("Items");
            all.Menu.Pass(1000);
            all.ElsewhereTo(SessionStep.Grow);
            all.Menu.Desk.Back();
            all.Menu.Pass(1000);
            all.Menu.LetOneCome();
            all.Menu.Pass(200);
            Assert.IsFalse(all.Menu.Has("Stage"), "the answer of before");
            all.Menu.Hold = false;
            all.Menu.Pass(1000);
            Assert.AreEqual("Make Pell Quickwick stronger", all.Menu.Part("Head").Text);
        }

        /// <summary>The hero he chose stands in it, also beside a luckier one who does the same: the other three do not sit where he belongs.</summary>
        [Test]
        public void TheChosenOneIsInTheTeam([Values("u07", "u08", "u10")] string chosen)
        {
            using var all = new SessionCalls(SessionStep.FirstStages);
            var player = all.Menu.Player;
            all.Info.Starter = chosen;
            foreach (var u in player.Units) u.Luck = u.Unit == chosen ? 0 : 50;
            // One more of some kinds: u09 is nobody that this app knows.
            foreach (var like in new[] { "u07", "u08", "u09", "u10" }) player.Units.Add(new UnitInfo { Id = 900 + player.Units.Count, Unit = like, Level = 1, Luck = 60, Tier = player.Units[0].Tier });
            all.Menu.Start();
            var team = player.Teams.Single().Units.Select(id => player.Units.Single(u => u.Id == id).Unit).ToArray();
            CollectionAssert.Contains(team, chosen);
            Assert.AreEqual(4, team.Distinct().Count());
            var roles = team.Select(u => PaperMenu.Config.Tables.UnitTable.FindById(u).Role).ToArray();
            Assert.AreEqual(1, roles.Count(r => r is Config.Role.Attacker or Config.Role.SubAttacker), string.Join(", ", roles));
            Assert.AreEqual(1, roles.Count(r => r is Config.Role.Healer), string.Join(", ", roles));
        }

        /// <summary>He asks how it stands once and not with each picture: late answers of before would undo the step that came after them.</summary>
        [Test]
        public void AsksOnceAfterAFight()
        {
            using var all = new SessionCalls(SessionStep.FirstStages);
            all.Menu.Start();
            all.Menu.Desk.Go("Items");
            all.Menu.Pass(1000);
            int Asked() => all.Menu.Server.Calls.Count(c => c == "GetProgress");
            var before = Asked();
            all.Menu.Hold = true;
            all.Menu.Desk.Back();
            all.Menu.Pass(2000);
            Assert.AreEqual(1, Asked() - before, "on a slow line");
            all.Menu.Hold = false;
            all.Menu.Pass(1000);
            Assert.AreEqual(1, Asked() - before);
            Assert.IsTrue(all.Menu.Has("Stage"));
        }

        /// <summary>No energy is a wait and never an offer.</summary>
        [Test]
        public void NoEnergy()
        {
            using var all = new SessionCalls(SessionStep.FirstStages);
            all.Menu.Player.Energy.Points = 0;
            all.Menu.Player.Energy.StoryFreeUntilMs = 0;
            all.Menu.Start();
            StringAssert.StartsWith("Not enough energy", all.Menu.Part("Line").Text);
            all.Tap("Go");
            Assert.IsNull(all.Menu.Desk.PopUp);
            CollectionAssert.IsEmpty(all.Opened);
        }

        /// <summary>A lost fight costs nothing but time: he stands before the same one again.</summary>
        [Test]
        public void LostOnce()
        {
            using var all = new SessionCalls(SessionStep.FirstStages);
            all.Results.Says = BattleResult.Lost;
            all.Menu.Start();
            all.Tap("Go");
            all.PlayTheFight();
            all.ThroughTheResult();
            all.Menu.Pass(1000);
            Assert.AreEqual(SessionStep.FirstStages, all.Step);
            Assert.AreEqual(PaperMenu.Words.Name("stage.s1_1"), all.Menu.Part("Stage").Text);
            all.Results.Says = null;
            all.Tap("Go");
            all.PlayTheFight();
            all.ThroughTheResult();
            Assert.AreEqual(SessionStep.Grow, all.Step);
        }
    }
}
