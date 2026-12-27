using Game.Menu;
using UnityEngine;

namespace Game.RoomScreens
{
    /// <summary>Makes the rooms known: the button "Together" of a stage and "Join a room" at home lead there from now on.</summary>
    internal static class RoomScreensFeature
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register()
        {
            foreach (var place in RoomPlaces.All()) MenuPlaces.Add(place);
            RoomPlaces.Copy = text => GUIUtility.systemCopyBuffer = text;
            RoomPlaces.Paste = () => GUIUtility.systemCopyBuffer;
            RoomPlaces.Report = Debug.LogException;
        }
    }
}
