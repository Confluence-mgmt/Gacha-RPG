using Game.App;
using UnityEngine;

namespace Game.BuildInfo
{
    /// <summary>One small line over the top bar of the menus, only in a test build: which build this is, and which config the server runs with.</summary>
    public sealed class BuildInfoFeature : IFeature
    {
        public string Id => "BuildInfo";
        public int Order => 0;

        public void OnScene(SceneFrame frame)
        {
            if (frame.SceneName == SceneNames.Home) frame.gameObject.AddComponent<BuildInfoPanel>().Begin(frame);
        }

#if UNITY_EDITOR || GAME_TEST_BUILD
        // Players of the build for the stores never see it (T-216).
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register() => Features.Add(new BuildInfoFeature());
#endif
    }
}
