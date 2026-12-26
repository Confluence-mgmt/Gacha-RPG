using Game.Menu;
using UnityEngine;

namespace Game.Units
{
    /// <summary>Makes the pages of the units known, and gives their search a keyboard.</summary>
    internal static class UnitsFeature
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register()
        {
            foreach (var place in UnitPlaces.All()) MenuPlaces.Add(place);
            Typing.Start = Keys.Open;
        }
    }
}
