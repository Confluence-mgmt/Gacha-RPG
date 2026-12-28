using System;
using Game.App;
using Game.Menu;
using Game.SummonScreens;
using UnityEngine;

namespace Game.MoneyShop
{
    /// <summary>Makes the shop for money known, and tells the player what came for money.</summary>
    public sealed class MoneyShopFeature : IFeature
    {
        public string Id => "MoneyShop";
        public int Order => 0;

        public void OnScene(SceneFrame frame)
        {
            if (frame.SceneName == SceneNames.Home) frame.gameObject.AddComponent<MoneyKeeper>();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register()
        {
            MenuPlaces.Add(MoneyShopPlaces.Place());
            BannerView.Beside = new DirectDoor();
            MoneyKeeper.Forget();
            Features.Add(new MoneyShopFeature());
        }
    }

    /// <summary>Lives with the Home scene. What it knows outlives the scene: the days of a card are not asked for after each fight.</summary>
    [DisallowMultipleComponent]
    public sealed class MoneyKeeper : MonoBehaviour
    {
        private static MoneyWatch? _watch;
        private static Guid _whose;

        public static void Forget()
        {
            _watch?.Drop();
            _watch = null;
            MoneyBook.Forget();
        }

        private void Update()
        {
            if (!SignIn.IsIn || !(GetComponent<MenuRoot>()?.Desk is { } desk)) return;
            if (_watch == null || _whose != SignIn.Player)
            {
                Forget();
                (_watch, _whose) = (new MoneyWatch(), SignIn.Player);
            }
            _watch.Tick(Time.unscaledDeltaTime * 1000, desk);
        }
    }
}
