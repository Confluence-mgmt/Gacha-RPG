using Game.App;
using UnityEngine;

namespace Game.BattleView
{
    /// <summary>The Battle scene.</summary>
    public sealed class BattleViewFeature : IFeature
    {
        public string Id => "BattleView";

        /// <summary>Before whoever builds on top of it.</summary>
        public int Order => 0;

        public void OnScene(SceneFrame frame)
        {
            if (frame.SceneName != SceneNames.Battle) BattleScreen.AnotherScene();
            else frame.gameObject.AddComponent<BattleScreen>().Begin(frame);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register() => Features.Add(new BattleViewFeature());
    }
}
