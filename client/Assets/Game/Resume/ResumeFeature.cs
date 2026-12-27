using System.IO;
using Game.App;
using Game.BattleOverlay;
using Game.BattleView;
using Game.Quests;
using UnityEngine;

namespace Game.Resume
{
    /// <summary>Keeps the taps of each fight of the server, and lets the quests bring an open one back to where it stood.</summary>
    public sealed class ResumeFeature : IFeature
    {
        /// <summary>A test sets its own, with a folder that it takes away.</summary>
        public static OpenFights Fights { get; set; } = null!;

        /// <summary>It belongs to the account, and Boot takes it away with it (AccountPlaces).</summary>
        private static string Folder => Path.Combine(Application.persistentDataPath, "taps");

        public string Id => "Resume";

        /// <summary>After the Battle scene itself.</summary>
        public int Order => 5;

        public void OnScene(SceneFrame frame)
        {
            if (frame.SceneName == SceneNames.Battle) frame.gameObject.AddComponent<FightKeeper>().Begin(frame.GetComponent<BattleScreen>());
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register()
        {
            Fights = new OpenFights(new SavedFights(Folder, text => Debug.LogWarning("Resume: " + text)), Application.version);
            AccountPlaces.Add("Resume", () => Folder);
            QuestFight.GoOn = (desk, battle, order) => Fights.GoOnAsync(desk, battle, order);
            QuestFight.Over = token => Fights.Over(token);
            Features.Add(new ResumeFeature());
        }

        /// <summary>After BattleOverlayFeature has begun anew: nobody promises which Register comes first.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void Listen() => BattleOverlayFeature.TallyOf = fight => Fights.TallyOf(fight);
    }
}
