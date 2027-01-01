using Game.App;
using Game.BattleView;
using UnityEngine;

namespace Game.FramePlayer.InFight
{
    /// <summary>Whoever has an animation.json and no score sheets stands in the Battle scene with his own pictures (T-212).</summary>
    public sealed class FrameFeature : IFeature
    {
        public string Id => "FrameFight";

        public int Order => 5;

        public void OnScene(SceneFrame frame)
        {
            if (frame.SceneName != SceneNames.Battle) return;
            frame.gameObject.AddComponent<Leaving>();
            (BattleLooks.Second as FrameLooks)?.Follow(frame.GetComponent<BattleScreen>());
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register()
        {
            BattleLooks.Second = new FrameLooks();
            Features.Add(new FrameFeature());
        }

        /// <summary>Only the heroes of the running fight are in memory: they go with the scene.</summary>
        private sealed class Leaving : MonoBehaviour
        {
            private void OnDestroy()
            {
                UnitLibrary.Clear();
                (BattleLooks.Second as FrameLooks)?.Follow(null);
            }
        }
    }
}
