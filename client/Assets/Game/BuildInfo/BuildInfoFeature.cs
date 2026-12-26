using Game.App;
using UnityEngine;

namespace Game.BuildInfo
{
    /// <summary>One small line at the foot of Home: which build this is, and which config the server runs with.</summary>
    public sealed class BuildInfoFeature : IFeature
    {
        public string Id => "BuildInfo";
        public int Order => 0;

        public void OnScene(SceneFrame frame)
        {
            if (frame.SceneName == SceneNames.Home) frame.gameObject.AddComponent<BuildInfoPanel>().Begin(frame);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register() => Features.Add(new BuildInfoFeature());
    }
}
