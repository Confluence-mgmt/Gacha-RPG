using System.IO;
using Game.App;
using UnityEngine;

namespace Game.Impact
{
    /// <summary>Hits and cut-ins in the Battle scene.</summary>
    public sealed class ImpactFeature : IFeature
    {
        private static SeenCutIns? _cutIns;

        /// <summary>How the player wants his cut-ins, for the page with the settings: Mode and HalfAfterTen. Save() when he is done.</summary>
        public static SeenCutIns CutIns => _cutIns ??= new SeenCutIns(Path.Combine(Application.persistentDataPath, "cut-ins.json"), text => Debug.LogWarning("Impact: " + text));

        public string Id => "Impact";

        /// <summary>After the overlay: the cut-in lies between it and its buttons.</summary>
        public int Order => 20;

        public void OnScene(SceneFrame frame)
        {
            if (frame.SceneName == SceneNames.Battle) frame.gameObject.AddComponent<ImpactScreen>().Begin(frame);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register()
        {
            _cutIns = null;
            Features.Add(new ImpactFeature());
        }
    }
}
