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
        /// Asks the server to let a lost fight go on, for crystals. True: it is paid, and the fight goes on. The text is the id of the request:
        /// each defeat has its own, and every new try for the same defeat has the same one. Send it along, so that an answer that was lost can
        /// never pay twice. After 10 seconds the player may try again, and a late yes still counts. Whoever starts fights at the server sets it. Without it only the test fight can go on, which costs nothing.
        /// </summary>
        public static Func<FightOrder, string, Task<bool>>? AskToContinue { get; set; }

        /// <summary>
        /// Hears of every phase after the last blow of a fight that was asked for, not of the test fight. True: the results stand somewhere else (T-078),
        /// so the overlay opens no page of its own for them and leaves the scene.
        /// </summary>
        public static Func<FightOrder, Overlay, EndPhase, bool>? Ended { get; set; }

        /// <summary>What was counted in a fight before it came to this scene, because it goes on in the middle. Resume sets it.</summary>
        public static Func<Fight, Tally?>? TallyOf { get; set; }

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
            Ended = null;
            TallyOf = null;
            Features.Add(new BattleOverlayFeature());
        }
    }
}
