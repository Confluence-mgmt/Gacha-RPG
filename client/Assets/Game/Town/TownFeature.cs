using Game.Comfort;
using Game.Menu;
using UnityEngine;

namespace Game.Town
{
    /// <summary>Makes the town and its houses known to the menus.</summary>
    public static class TownFeature
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register()
        {
            TownPage.Still = () => GameComfort.Settings.ReducedShake;
            foreach (var place in TownPlaces.All()) MenuPlaces.Add(place);
        }
    }
}
