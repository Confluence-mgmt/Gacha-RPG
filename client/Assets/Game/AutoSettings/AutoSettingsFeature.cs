using Game.Menu;
using Game.Quests;
using UnityEngine;

namespace Game.AutoSettings
{
    /// <summary>Makes the page known on which a player says what Auto does with a hero, and hands it to the fights.</summary>
    internal static class AutoSettingsFeature
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register()
        {
            MenuPlaces.Add(UnitAutos.Place());
            QuestFight.Settings = new KeptAutos();
        }
    }
}
