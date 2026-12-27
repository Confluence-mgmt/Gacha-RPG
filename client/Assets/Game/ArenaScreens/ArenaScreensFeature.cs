using System.IO;
using Game.App;
using Game.BattleOverlay;
using Game.BattleView;
using Game.Menu;
using Game.Resume;
using UnityEngine;

namespace Game.ArenaScreens
{
    /// <summary>Makes the Arena known: its button at home and its house in the town lead there from now on. And it keeps the taps of its fights, and what the player has not read yet.</summary>
    public sealed class ArenaScreensFeature : IFeature
    {
        /// <summary>It belongs to the account, and Boot takes it away with it (AccountPlaces). Not the folder of Resume: a battle and a fight of the Arena can be open at the same time.</summary>
        private static string Folder => Path.Combine(Application.persistentDataPath, "arena-taps");

        public string Id => "ArenaScreens";

        /// <summary>After the Battle scene itself, as Resume.</summary>
        public int Order => 5;

        public void OnScene(SceneFrame frame)
        {
            if (frame.SceneName == SceneNames.Battle) frame.gameObject.AddComponent<ArenaKeeper>().Begin(frame.GetComponent<BattleScreen>());
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register()
        {
            MenuPlaces.Add(ArenaPlaces.Arena());
            ArenaFights.Forget();
            ArenaFights.Files = new SavedFights(Folder, text => Debug.LogWarning("Arena: " + text));
            ArenaPlaces.Notes = new ArenaNotes(Folder, text => Debug.LogWarning("Arena: " + text));
            ArenaFights.AppVersion = Application.version;
            ArenaFights.Report = Debug.LogException;
            AccountPlaces.Add("ArenaScreens", () => Folder);
            Features.Add(new ArenaScreensFeature());
        }

        /// <summary>After Results and Resume have put theirs there (AfterAssembliesLoaded): each fight of the Arena is asked about here, every other one goes on to them.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSplashScreen)]
        private static void Listen()
        {
            var tally = BattleOverlayFeature.TallyOf;
            BattleOverlayFeature.Ended = ArenaFights.EndedBefore(BattleOverlayFeature.Ended);
            BattleOverlayFeature.TallyOf = fight => ArenaFights.TallyOf(fight) ?? tally?.Invoke(fight);
            MenuPlaces.First = ArenaFights.FirstAfter(MenuPlaces.First);
        }
    }
}
