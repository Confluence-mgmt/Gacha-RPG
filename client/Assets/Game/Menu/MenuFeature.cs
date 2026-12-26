using Game.App;
using UnityEngine;

namespace Game.Menu
{
    /// <summary>The menus in the Home scene. Which pages there are, the features say themselves: MenuPlaces.</summary>
    public sealed class MenuFeature : IFeature
    {
        public string Id => "Menu";
        public int Order => 0;

        public void OnScene(SceneFrame frame)
        {
            if (frame.SceneName == SceneNames.Home) frame.gameObject.AddComponent<MenuRoot>().Begin(frame);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register()
        {
            MenuRoot.Forget();
            Features.Add(new MenuFeature());
        }
    }
}
