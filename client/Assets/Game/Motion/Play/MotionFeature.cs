using Game.App;
using Game.BattleView;
using UnityEngine;

namespace Game.Motion
{
    /// <summary>Heroes with drawings and score sheets move in the Battle scene as in the film.</summary>
    public sealed class MotionFeature : IFeature
    {
        public string Id => "Motion";

        /// <summary>After BattleView, before whoever paints on these bodies.</summary>
        public int Order => 5;

        public void OnScene(SceneFrame frame)
        {
            if (frame.SceneName == SceneNames.Battle && BattleLooks.Art is MotionLooks looks) frame.gameObject.AddComponent<MotionScreen>().Begin(frame, looks);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register()
        {
            BattleLooks.Art = new MotionLooks();
            Features.Add(new MotionFeature());
        }
    }
}
