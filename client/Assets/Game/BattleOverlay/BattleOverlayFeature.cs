using System;
using System.Threading.Tasks;
using Game.App;
using Game.BattleView;
using UnityEngine;

namespace Game.BattleOverlay
{
    /// <summary>The controls and all that lies over a fight, in the Battle scene.</summary>
    public sealed class BattleOverlayFeature : IFeature
    {
        /// <summary>
        /// Asks the server to let a lost fight go on, for crystals. True: it is paid, and the fight goes on. Whoever starts fights at the server
        /// sets it. Without it only the test fight can go on, which costs nothing.
        /// </summary>
        public static Func<FightOrder, Task<bool>>? AskToContinue { get; set; }

        public string Id => "BattleOverlay";

        /// <summary>After the Battle scene itself.</summary>
        public int Order => 10;

        public void OnScene(SceneFrame frame)
        {
            if (frame.SceneName == SceneNames.Battle) frame.gameObject.AddComponent<OverlayScreen>().Begin(frame);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register()
        {
            AskToContinue = null;
            Features.Add(new BattleOverlayFeature());
        }
    }
}
