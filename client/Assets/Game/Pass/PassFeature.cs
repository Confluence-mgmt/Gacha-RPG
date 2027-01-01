using Game.App;
using Game.Menu;
using UnityEngine;

namespace Game.Pass
{
    /// <summary>Brings the page of the pass and its round button on Home.</summary>
    public sealed class PassFeature : IFeature
    {
        private static readonly PassWatch Watch = new PassWatch(() => Random.value);

        public string Id => "Pass";
        public int Order => 0;

        public void OnScene(SceneFrame frame)
        {
            if (frame.SceneName == SceneNames.Home) frame.gameObject.AddComponent<PassKeeper>().Watch = Watch;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register()
        {
            AccountPlaces.AddMemory("Pass", Watch.Forget);
            MenuPlaces.Add(PassPlaces.Pass(Watch));
            Features.Add(new PassFeature());
        }
    }

    [DisallowMultipleComponent]
    internal sealed class PassKeeper : MonoBehaviour
    {
        internal PassWatch? Watch { get; set; }

        private MenuRoot? _menu;

        private void Update()
        {
            if (_menu == null) _menu = GetComponent<MenuRoot>();
            if (_menu != null && _menu.Desk is { } desk) Watch?.Tick(Time.unscaledDeltaTime * 1000, desk);
        }
    }
}
