using Game.App;
using UnityEngine;

namespace Game.Audio
{
    /// <summary>The music of the start screen. The menus and the fights say theirs themselves.</summary>
    public sealed class SoundFeature : IFeature
    {
        public string Id => "Sound";
        public int Order => 0;

        public void OnScene(SceneFrame frame)
        {
            if (frame.SceneName == SceneNames.Boot) Cues.Play(Track.Title);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register() => Features.Add(new SoundFeature());
    }
}
