using System;
using System.IO;
using System.Linq;
using Game.Config;
using Game.Contracts;
using Game.Equip;
using Game.Home;
using Game.Menu;
using Game.Menu.Tests;
using Game.MenuPages;
using Game.Net.Tests;
using Game.Quests;
using Game.SummonScreens;
using Game.SummonScreens.Tests;
using Game.Units;
using Game.Units.Tests;
using Unlock = Game.Contracts.Unlock;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>T-267: "Starter missions" are steps that a new player can take, with the places that the features really bring.</summary>
    [NonParallelizable]
    public sealed class StarterStepsTests
    {
        private static readonly PlayerMission[] Once = PaperMenu.Config.Daily!.Missions.Where(m => !m.Retired && m.Period == MissionTime.Once && m.Counts != null).ToArray();

        /// <param name="enhancing">Whether stage 1-5 is won.</param>
        internal static PaperMenu Menu(bool enhancing, UiKit.Glass? glass = null)
        {
            var menu = new PaperMenu(glass ?? PaperMenu.Glasses[0].Glass, HomePlaces.All().Concat(MenuPagesPlaces.All()).Concat(QuestPlaces.All()).Concat(UnitPlaces.All()).Concat(EquipPlaces.All())
                .Concat(SummonPlaces.All(new PullMemory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")), _ => { }))).ToArray());
            menu.Player.WithUnits().WithGear();
            _ = new FakeSummon(menu.Player, false);
            menu.Player.Missions.Clear();
            foreach (var m in Once) menu.Player.Missions.Add(FakePlayer.Mission(m.Id, MissionRepeat.Once, 0, m.Goal!.Value, m.Rewards.Select(r => (r.Id!, (long)r.Count)).ToArray()));
            menu.Player.Progress.Unlocks = menu.Player.Progress.Unlocks.Where(u => u.What != Unlock.EquipmentUpgrade).Append(new UnlockInfo { What = Unlock.EquipmentUpgrade, Open = enhancing, Stage = "s1_5" }).ToArray();
            menu.Start();
            menu.Tap("Close"); // the reward of the day
            menu.Pass(1000);
            Assert.IsTrue(menu.Tap("Starter"));
            menu.Pass(1000);
            return menu;
        }

        private static string[] Rows(PaperMenu menu) => menu.Ids.Where(i => i.StartsWith("Mission/", StringComparison.Ordinal)).Distinct().Select(i => i.Substring(8)).ToArray();

        [Test]
        public void StepsAndNoDays()
        {
            CollectionAssert.AreEquivalent(Once.Where(m => m.Counts == MissionCount.Login).Select(m => m.Id), MissionsPage.DaysOfPlay, "the app has to know which ones are days of play");
            using var menu = Menu(true);
            CollectionAssert.AreEquivalent(Once.Where(m => m.Counts != MissionCount.Login).Select(m => m.Id), Rows(menu));
            foreach (var what in new[] { MissionCount.StageWon, MissionCount.UnitGrown, MissionCount.ItemWorn, MissionCount.ItemGrown, MissionCount.Summoned }) Assert.IsTrue(Once.Any(m => m.Counts == what), what.ToString());
            foreach (var m in Once) Assert.IsTrue(m.Counts == MissionCount.Login || m.Rewards.All(r => r.Id != "crystals"), m.Id + ": the crystals of the first month are counted out");
        }

        /// <summary>Each step has a GO, and it leads to the page where it is done.</summary>
        [TestCase("first_road", typeof(StoryListPage), null)]
        [TestCase("first_gear", typeof(ColumnsPage), null)]
        [TestCase("first_enhance", typeof(ItemListPage), null)]
        [TestCase("first_strength", typeof(UnitsPage), null)]
        [TestCase("first_second_summon", typeof(SummonPage), null)]
        public void GoLeadsThere(string id, Type page, Type? or)
        {
            using var menu = Menu(true);
            Assert.IsTrue(menu.Tap("Go/" + id), id);
            menu.Pass(1000);
            Assert.IsTrue(menu.Desk.Page!.GetType() == page || menu.Desk.Page.GetType() == or, menu.Desk.Page.GetType().Name);
        }

        /// <summary>What is not open yet stands last, its GO is dull, and a tap says when it opens.</summary>
        [Test]
        public void WhatIsShutStandsLast()
        {
            using var menu = Menu(false);
            Assert.AreEqual("first_enhance", Rows(menu).Last());
            Assert.AreEqual("off", menu.Desk.Page!.Parts().Single(e => e.Id == "Go/first_enhance").Tint);
            Assert.AreEqual("support", menu.Desk.Page!.Parts().Single(e => e.Id == "Go/first_road").Tint);
        }
    }
}
