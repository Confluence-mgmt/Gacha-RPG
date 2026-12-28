using System.IO;
using Game.App;
using Game.BattleOverlay;
using Game.Menu;
using Game.Quests;
using UnityEngine;

namespace Game.Results
{
    /// <summary>Hears of the end of each fight, and has its result shown before anything else in the menus.</summary>
    internal static class ResultsFeature
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register()
        {
            AfterTheFight.Keeper = new ResultKeeper(Path.Combine(PhoneFolder.Path, "result"), text => Debug.LogWarning("Results: " + text));
            AfterTheFight.AppVersion = Application.version;
            MenuPlaces.First = AfterTheFight.First;
            QuestFight.Result = AfterTheFight.Waiting;
        }

        /// <summary>After BattleOverlayFeature has begun anew: nobody promises which Register comes first.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void Listen() => BattleOverlayFeature.Ended = (order, overlay, phase) => AfterTheFight.Ended(order, overlay.Fight, overlay.Tally, phase);
    }
}
