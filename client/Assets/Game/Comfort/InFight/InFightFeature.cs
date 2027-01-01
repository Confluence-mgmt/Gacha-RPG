using System.Linq;
using Game.App;
using Game.BattleView;
using UnityEngine;

namespace Game.Comfort.InFight
{
    /// <summary>What a fight needs to run smoothly, and how smoothly it ran. An assembly of its own: with it in Comfort, everybody who asks for a setting would have to name all of the fight.</summary>
    public sealed class InFightFeature : IFeature
    {
        public string Id => "ComfortInFight";

        /// <summary>After BattleView, which brings the BattleScreen.</summary>
        public int Order => 5;

        public void OnScene(SceneFrame frame)
        {
            if (frame.SceneName != SceneNames.Battle) return;
            var screen = frame.GetComponent<BattleScreen>();
            if (screen == null) return;
            // Without an order it is the test fight, and Kaeda is in it.
            var units = screen.Order?.Party.Select(unit => unit.UnitId).ToArray();
            frame.gameObject.AddComponent<WarmUp>().Begin(frame, units);
#if UNITY_EDITOR || GAME_TEST_BUILD
            if (FrameWatch.IsOn) frame.gameObject.AddComponent<FrameWatch>().Begin(screen);
#endif
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register() => Features.Add(new InFightFeature());
    }
}
