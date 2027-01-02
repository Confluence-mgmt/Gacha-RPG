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
using Game.MenuPages.Tests;
using Game.Net.Tests;
using Game.Quests;
using Game.SummonScreens;
using Game.SummonScreens.Tests;
using Game.Units;
using Game.Units.Tests;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>T-234: what the robot of T-213 found in the first days, where it takes the places of more than one feature.</summary>
    [NonParallelizable]
    public sealed class FirstFindsTests
    {
        /// <summary>The places that the features really bring, and not stand-ins: each mission of config/missions.json has a GO, and a tap on it leads to a page of its own.</summary>
        [Test]
        public void EveryMissionLeadsSomewhere()
        {
            var shipped = PaperMenu.Config.Daily!.Missions.Where(m => !m.Retired && m.Counts != null).ToArray();
            Assert.Greater(shipped.Count(m => m.Counts == MissionCount.Login), 4, "a day, 2, 14 and 28 days, 5 in a week");
            foreach (var m in shipped)
            {
                using var menu = new PaperMenu(HomePlaces.All().Concat(MenuPagesPlaces.All()).Concat(QuestPlaces.All()).Concat(UnitPlaces.All()).Concat(EquipPlaces.All()).Concat(SummonPlaces.All(new PullMemory(Path.Combine(Path.GetTempPath(), "first-finds-" + Guid.NewGuid().ToString("N")), _ => { }))).ToArray());
                // Two of the stand-ins bring the same call for selling, so each mission gets the one of the place it leads to.
                if (m.Counts == MissionCount.Login) menu.Player.WithMenuPages();
                else menu.Player.WithUnits().WithGear();
                _ = new FakeSummon(menu.Player, false);
                menu.Player.Missions.Clear();
                menu.Player.Missions.Add(FakePlayer.Mission(m.Id, (MissionRepeat)Enum.Parse(typeof(MissionRepeat), m.Period!.Value.ToString()), 0, m.Goal!.Value, ("gold", 500)));
                menu.Start();
                if (m.Counts == MissionCount.Login)
                {
                    Assert.IsInstanceOf<LoginPopUp>(menu.Desk.PopUp, "the reward of the day comes up by itself, and he takes it later");
                    Assert.IsTrue(menu.Tap("Close"));
                    menu.Pass(1000);
                }
                Assert.IsTrue(menu.Tap(menu.Has("Starter") ? "Starter" : "Missions"), m.Id); // the first steps have a page of their own
                menu.Pass(1000);
                Assert.IsTrue(menu.Tap("Go/" + m.Id), m.Id + " has no GO");
                menu.Pass(1000);
                Assert.IsNotInstanceOf<MissionsPage>(menu.Desk.Page, m.Id);
                if (m.Counts != MissionCount.Login) continue;
                Assert.IsInstanceOf<LoginRewardsPage>(menu.Desk.Page, m.Id);
                Assert.IsTrue(menu.Has("Main"), "the day is claimed here");
            }
        }
    }
}
