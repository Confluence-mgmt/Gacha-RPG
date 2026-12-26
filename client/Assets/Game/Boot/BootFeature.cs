using Game.App;
using Game.Net;
using UnityEngine;

namespace Game.Boot
{
    /// <summary>
    /// The start of the app in the Boot scene, and a stand-in for Home until T-039. There is one StartFlow for the whole run of
    /// the app, so Home finds the player signed in, and also works when somebody starts right there.
    /// </summary>
    public sealed class BootFeature : IFeature
    {
        private static StartFlow? _flow;

        public static StartFlow Flow => _flow ??= new StartFlow(GameNet.Account, GameNet.Server, Debug.LogException);

        public string Id => "Boot";
        public int Order => 0;

        public void OnScene(SceneFrame frame)
        {
            if (frame.SceneName != SceneNames.Boot && frame.SceneName != SceneNames.Home) return;
            frame.gameObject.AddComponent<StartScreen>().Begin(frame);
        }

        /// <summary>For tests, after GameNet.Use: the next scene starts from the beginning.</summary>
        public static void Forget() => _flow = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register()
        {
            Forget();
            Features.Add(new BootFeature());
        }
    }
}
