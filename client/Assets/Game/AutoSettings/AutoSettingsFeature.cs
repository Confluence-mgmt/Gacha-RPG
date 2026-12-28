using Game.Menu;
using UnityEngine;

namespace Game.AutoSettings
{
    /// <summary>Makes the page known on which a player says what Auto does with a hero.</summary>
    internal static class AutoSettingsFeature
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register() => MenuPlaces.Add(UnitAutos.Place());
    }
}
