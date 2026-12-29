using Game.Comfort;
using Game.Menu;
using UnityEngine;

namespace Game.Units
{
    /// <summary>Makes the pages of the units known, gives their search a keyboard, and tells the growing pages who wants less movement.</summary>
    internal static class UnitsFeature
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register()
        {
            foreach (var place in UnitPlaces.All()) MenuPlaces.Add(place);
            Typing.Start = Keys.Open;
            GrowPage.Still = () => GameComfort.Settings.ReducedShake;
        }
    }
}
