using System.IO;
using Game.App;
using Game.BattleOverlay;
using Game.Comfort;
using Game.Menu;
using Game.Net;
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
            var folder = Path.Combine(PhoneFolder.Path, "result");
            AfterTheFight.Keeper = new ResultKeeper(folder, text => Debug.LogWarning("Results: " + text));
            LostFights.Use(folder, text => Debug.LogWarning("Results: " + text));
            ByItself.Keeper = new ByItselfKeeper(folder, text => Debug.LogWarning("Results: " + text));
            ByItself.Awake = goesOn => Screen.sleepTimeout = goesOn ? SleepTimeout.NeverSleep : SleepTimeout.SystemSetting;
            AfterTheFight.AppVersion = Application.version;
            QuickAnswer.Server = () => GameNet.Server;
            SignIn.Changed -= ByItself.PlayerChanged; // the editor can start the game twice
            SignIn.Changed += ByItself.PlayerChanged;
            MenuPlaces.First = AfterTheFight.First;
            DropsPage.Canvas = () => new ChestCanvas();
            DropsPage.Calm = () => GameComfort.Settings.ReducedFlashes;
            DropsPage.Still = () => GameComfort.Settings.ReducedShake;
            QuestFight.Result = AfterTheFight.Waiting;
        }

        /// <summary>After BattleOverlayFeature has begun anew: nobody promises which Register comes first.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void Listen() => BattleOverlayFeature.Ended = AfterTheFight.Ended;
    }
}
