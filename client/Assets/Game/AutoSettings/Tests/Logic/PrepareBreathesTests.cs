using System.Linq;
using Game.Menu.Tests;
using Game.Quests;
using Game.Quests.Tests;
using Game.Units.Tests;
using NUnit.Framework;

namespace Game.AutoSettings.Tests
{
    /// <summary>T-245, the page before a fight. It stands here because these tests know those of the units and of the quests already: the ones of the quests would bring the units to six others.</summary>
    public sealed class PrepareBreathesTests
    {
        [Test]
        public void NobodyStandsStill() => TeamStripTests.Breathes(glass =>
        {
            var menu = new PaperMenu(glass, QuestPlaces.All().ToArray());
            _ = new QuestCalls(menu.Player, PaperMenu.Config);
            menu.Player.Energy.Points = 100;
            menu.Start();
            menu.Desk.Go(new PreparePage("s2_4"));
            menu.Pass(1000);
            return menu;
        }, "Member/1/", "prepare");
    }
}
