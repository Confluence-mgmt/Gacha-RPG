using Game.Menu;
using UnityEngine;

namespace Game.PlayerNameScreen
{
    /// <summary>Makes the window for the own name known: the player page has its button from now on.</summary>
    internal static class PlayerNameScreenFeature
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register() => MenuPlaces.Add(NamePopUp.Place());
    }
}
