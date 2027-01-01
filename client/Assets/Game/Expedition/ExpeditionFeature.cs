using Game.App;
using Game.Comfort;
using Game.Menu;
using UnityEngine;

namespace Game.Expedition
{
    /// <summary>Brings the map of the expedition and its round button on Home.</summary>
    public sealed class ExpeditionFeature : IFeature
    {
        private static readonly ExpeditionWatch Watch = new ExpeditionWatch();

        public string Id => "Expedition";
        public int Order => 0;

        public void OnScene(SceneFrame frame)
        {
            if (frame.SceneName == SceneNames.Home) frame.gameObject.AddComponent<ExpeditionKeeper>().Watch = Watch;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register()
        {
            ExpeditionPage.Still = ChestPopUp.Still = () => GameComfort.Settings.ReducedShake;
            AccountPlaces.AddMemory("Expedition", Watch.Forget);
            MenuPlaces.Add(ExpeditionPlaces.Map(Watch));
            Features.Add(new ExpeditionFeature());
        }
    }

    [DisallowMultipleComponent]
    internal sealed class ExpeditionKeeper : MonoBehaviour
    {
        internal ExpeditionWatch? Watch { get; set; }

        private MenuRoot? _menu;

        private void Update()
        {
            if (_menu == null) _menu = GetComponent<MenuRoot>();
            if (_menu != null && _menu.Desk is { } desk) Watch?.Tick(Time.unscaledDeltaTime * 1000, desk);
        }
    }
}
