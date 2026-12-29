using System.Linq;
using Game.Contracts;
using Game.Menu;
using Game.Menu.Tests;
using Game.Quests;
using Game.RaidScreens;
using Game.ShopScreens;
using Game.Units;
using Game.Units.Tests;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>T-225: "Go there" with the places as the features really bring them. The raid has no lock on its button on purpose, so that everybody can look at the ranking: the way to a material asks all the same.</summary>
    public sealed class SourcesInTheRealMenuTests
    {
        [TestCase(true)]
        [TestCase(false)]
        public void TheRaidIsAWayOnlyForWhoMayFightThere(bool open)
        {
            Assert.IsNull(RaidPlaces.Raid().Needs, "if it has a lock one day, this test is not needed any more");
            using var menu = new PaperMenu(UnitPlaces.All().Concat(QuestPlaces.All()).Append(ShopPlaces.Shop()).Append(RaidPlaces.Raid()).ToArray());
            menu.Player.WithUnits().WithGear();
            var unlock = menu.Player.Progress.Unlocks.Single(u => u.What == Unlock.WeeklyRaid);
            (unlock.Open, unlock.Chapter, unlock.Rank) = (open, 0, 20);
            menu.Start();
            Sources.Tell(menu.Desk, "raid_core", 0, 10);
            menu.Pass(300);
            Assert.AreEqual(open, menu.Has("Yes"));
            Assert.AreEqual(!open, ((MessagePopUp)menu.Desk.PopUp!).Says.Contains("It opens at rank 20."));
        }
    }
}
