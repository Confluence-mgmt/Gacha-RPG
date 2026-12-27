using Game.BattleOverlay;
using Game.BattleView;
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
            RoomPlaces.ShowFight = RoomFights.Show;
            RoomFights.Forget();
            RoomFights.Report = Debug.LogException;
            RoomFights.Leave = () =>
            {
                var screen = Object.FindFirstObjectByType<BattleScreen>();
                if (screen != null) screen.Leave();
            };
        }

        /// <summary>After Results and Resume have put theirs there (AfterAssembliesLoaded): a fight of a room is asked about here first, every other one goes on to them.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSplashScreen)]
        private static void Listen()
        {
            var tally = BattleOverlayFeature.TallyOf;
            BattleOverlayFeature.Ended = RoomFights.EndedBefore(BattleOverlayFeature.Ended);
            BattleOverlayFeature.TallyOf = fight => RoomFights.TallyOf(fight) ?? tally?.Invoke(fight);
        }
    }
}
