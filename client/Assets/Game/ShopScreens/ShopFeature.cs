using Game.Menu;
using UnityEngine;

namespace Game.ShopScreens
{
    /// <summary>Makes the shop known to the tabs.</summary>
    internal static class ShopFeature
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register() => MenuPlaces.Add(ShopPlaces.Shop());
    }
}
