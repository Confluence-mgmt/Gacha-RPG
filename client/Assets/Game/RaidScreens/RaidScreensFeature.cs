using Game.Menu;
using UnityEngine;

namespace Game.RaidScreens
{
    /// <summary>Makes the raid of the week known: its button at home leads there from now on.</summary>
    internal static class RaidScreensFeature
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register() => MenuPlaces.Add(RaidPlaces.Raid());
    }
}
