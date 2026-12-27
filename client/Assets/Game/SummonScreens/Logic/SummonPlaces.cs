using System.IO;
using Game.Menu;

namespace Game.SummonScreens
{
    /// <summary>What the summon screens bring to the menus: the tab Summon.</summary>
    public static class SummonPlaces
    {
        public static MenuPlace[] All(PullMemory memory) => new[]
        {
            new MenuPlace("Summon", () => new SummonPage(memory))
            {
                Feature = "Summon",
                Missions = new[] { "summoned" },
                // Something was pulled and not seen yet: it waits at the portal.
                Mark = _ => memory.Any(PullsBefore.Player) ? "!" : null,
            },
        };

        /// <summary>In the folder of the app on the phone.</summary>
        public static string Folder(string data) => Path.Combine(data, "pulls");
    }
}
