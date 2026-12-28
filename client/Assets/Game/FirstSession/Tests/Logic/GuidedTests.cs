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
            Assert.AreEqual(4, menu.Ids.Count(i => i.StartsWith("Member/") && !i.EndsWith("/Light")));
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
            Assert.AreEqual("Make Maren Sol stronger", menu.Part("Head").Text);
            Assert.AreEqual("1", menu.Part("Level/Now").Text);
            Assert.AreEqual("5", menu.Part("Level/Then").Text, "what the server says it will be");
            all.Tap("Go", 600);
            Assert.AreEqual(5, menu.Player.Units.Single(u => u.Id == hero.Id).Level);
            Assert.AreEqual(PaperMenu.Words.Text(TextIds.LevelDone), menu.Part("Head").Text);
            Assert.IsFalse(menu.Has("Go"), "a moment for it");
            menu.Pass(3000);
            Assert.AreEqual("A weapon for Maren Sol", menu.Part("Head").Text);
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
            Assert.AreEqual("Make Maren Sol stronger", all.Menu.Part("Head").Text, all.Menu.Desk.Page + " " + string.Join(", ", all.Menu.Ids));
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
