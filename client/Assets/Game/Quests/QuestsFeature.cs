using Game.BattleView;
using Game.Menu;
using UnityEngine;

namespace Game.Quests
{
    /// <summary>Makes the quest places known, and leads their fights to the Battle scene.</summary>
    internal static class QuestsFeature
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register()
        {
            foreach (var place in QuestPlaces.All()) MenuPlaces.Add(place);
            QuestFight.Open = BattleScreen.Open;
        }
    }
}
