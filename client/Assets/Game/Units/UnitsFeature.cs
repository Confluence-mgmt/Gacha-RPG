using Game.Comfort;
using Game.Menu;
using UnityEngine;

namespace Game.Units
{
    /// <summary>Makes the pages of the units known, gives their search a keyboard, tells the growing pages and the strip of the team who wants less movement, and reads how far each figure reaches.</summary>
    internal static class UnitsFeature
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register()
        {
            foreach (var place in UnitPlaces.All()) MenuPlaces.Add(place);
            Typing.Start = Keys.Open;
            TeamStrip.Read(Resources.Load<TextAsset>(TeamStrip.Figures).text);
            GrowPage.Calm = () => GameComfort.Settings.ReducedFlashes;
            GrowPage.Still = TeamLife.Still = () => GameComfort.Settings.ReducedShake;
        }
    }
}
