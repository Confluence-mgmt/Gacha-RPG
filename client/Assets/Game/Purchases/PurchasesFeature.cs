using System;
using System.IO;
using Game.App;
using Game.BattleView;
using Game.Net;
using UnityEngine;

namespace Game.Purchases
{
    /// <summary>Has the one PurchaseFlow of the app and gives it the time in every scene, also in a fight: what is paid arrives wherever the player is.</summary>
    public sealed class PurchasesFeature : IFeature
    {
        private static PurchaseFlow? _flow;
        private static Func<IPhoneStore?>? _store;

        /// <summary>For the screens. Null: before the first scene.</summary>
        public static PurchaseFlow? Flow => _flow;

        /// <summary>It belongs to the account, and Boot takes it away with it (AccountPlaces).</summary>
        private static string Folder => Path.Combine(Application.persistentDataPath, "purchases");

        public string Id => "Purchases";
        public int Order => 0;

        /// <summary>
        /// The real store says itself here, in a method with RuntimeInitializeLoadType.AfterAssembliesLoaded. Without one this phone has no store.
        /// It is made with the first scene. Tests: a new one is as after a new start of the app.
        /// </summary>
        public static void UseStore(Func<IPhoneStore?>? store) => (_store, _flow) = (store, null);

        public void OnScene(SceneFrame frame)
        {
            _flow ??= new PurchaseFlow(GameNet.Server, _store?.Invoke(), GameConfigText.LoadAsync, new WaitNotes(Folder, Report), Report, () => TimeSpan.FromSeconds(Time.realtimeSinceStartupAsDouble));
            frame.gameObject.AddComponent<PurchaseKeeper>();
        }

        private static void Report(string problem) => Debug.LogWarning(problem);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register()
        {
            UseStore(null);
            AccountPlaces.Add("Purchases", () => Folder);
            Features.Add(new PurchasesFeature());
        }
    }

    [DisallowMultipleComponent]
    internal sealed class PurchaseKeeper : MonoBehaviour
    {
        private void Update() => PurchasesFeature.Flow?.Tick(SignIn.IsIn ? SignIn.Player : (Guid?)null);

        /// <summary>A parent may have said yes meanwhile, or the player paid in a shop. Google asks for this look each time.</summary>
        private void OnApplicationPause(bool paused)
        {
            if (!paused) PurchasesFeature.Flow?.LookAgain();
        }
    }
}
