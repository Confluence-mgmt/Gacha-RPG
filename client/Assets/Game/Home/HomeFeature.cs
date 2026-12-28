using Game.Comfort;
using Game.Menu;
using UnityEngine;

namespace Game.Home
{
    /// <summary>Makes the places of Home known. The scene itself belongs to Menu.</summary>
    internal static class HomeFeature
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register()
        {
            HomePage.Still = () => GameComfort.Settings.ReducedShake;
            foreach (var place in HomePlaces.All()) MenuPlaces.Add(place);
        }
    }
}
