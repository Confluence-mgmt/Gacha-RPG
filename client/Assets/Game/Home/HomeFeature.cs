using Game.BattleView;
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
            foreach (var place in HomePlaces.All()) MenuPlaces.Add(place);
            // Until the quests are there (T-078) their button leads to the one fight there is.
            MenuPlaces.StandIn(new MenuPlace("Quests", _ => BattleScreen.OpenTest()));
        }
    }
}
