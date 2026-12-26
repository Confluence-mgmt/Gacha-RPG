using Game.Menu;
using UnityEngine;

namespace Game.Equip
{
    /// <summary>Makes the pages of the equipment known.</summary>
    internal static class EquipFeature
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register()
        {
            foreach (var place in EquipPlaces.All()) MenuPlaces.Add(place);
        }
    }
}
