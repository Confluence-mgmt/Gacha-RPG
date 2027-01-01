using Game.App;
using Game.BattleView;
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
            // Read while the player answers the first questions: so Home does not wait for it. If it fails, Home asks again and says so.
            if (frame.SceneName == SceneNames.Boot) _ = GameConfigText.LoadAsync();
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
