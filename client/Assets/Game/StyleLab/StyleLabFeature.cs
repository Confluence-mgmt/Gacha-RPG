using Game.App;
using UnityEngine;

namespace Game.StyleLab
{
    /// <summary>
    /// Home and Battle in three looks, in the lab scene only, until the founder picks one. T-040 takes the winner over and
    /// deletes this folder's losers.
    /// </summary>
    public sealed class StyleLabFeature : IFeature
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register() => Features.Add(new StyleLabFeature());

        public string Id => "StyleLab";
        public int Order => 0;

        public void OnScene(SceneFrame frame)
        {
            if (frame.SceneName != SceneNames.ArtLab) return;
            var holder = new GameObject("StyleLab");
            holder.transform.SetParent(frame.transform, false);
            holder.AddComponent<StyleLabView>().Open(frame, "a", "home");
        }
    }
}
