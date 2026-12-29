using System.Linq;
using Game.Contracts;
using Game.Menu;

namespace Game.Home
{
    /// <summary>What Home brings to the menus: itself, and the three pages right behind it.</summary>
    public static class HomePlaces
    {
        public static MenuPlace[] All() => new[]
        {
            new MenuPlace(MenuFrame.Home, () => new HomePage()),
            new MenuPlace("Gifts", desk => desk.Open(new GiftsPopUp()))
            {
                Feature = "Box",
                Mark = player => player.Box.MailWaiting is var n && n > 99 ? "99+" : n > 0 ? n.ToString(System.Globalization.CultureInfo.InvariantCulture) : null,
            },
            new MenuPlace("Items", () => new ItemsPage()),
            // Those that are there once for each account. When all are claimed the button is gone.
            new MenuPlace("Starter", () => new MissionsPage(starter: true))
            {
                Feature = "Daily",
                For = player => player.Daily.Missions.Any(MissionsPage.IsStarter),
                Mark = player => player.Daily.Missions.Any(m => MissionsPage.IsStarter(m) && m.State == MissionProgress.Ready) ? "!" : null,
            },
            new MenuPlace("Missions", () => new MissionsPage())
            {
                Feature = "Daily",
                Mark = player => player.Daily.Missions.Any(m => m.State == MissionProgress.Ready) ? "!" : null,
            },
        };
    }
}
