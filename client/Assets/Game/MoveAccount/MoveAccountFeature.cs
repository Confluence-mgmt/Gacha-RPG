using System.IO;
using Game.App;
using Game.Menu;
using Game.Net;
using UnityEngine;

namespace Game.MoveAccount
{
    /// <summary>Brings the page "Move the account" and the one after a deletion, and looks after each start what is linked.</summary>
    public sealed class MoveAccountFeature : IFeature
    {
        private static LinkWatch _watch = null!;

        public string Id => "MoveAccount";
        public int Order => 0;

        /// <summary>It belongs to the account, and Boot takes it away with it (AccountPlaces).</summary>
        private static string Folder => Path.Combine(PhoneFolder.Path, "move-account");

        public void OnScene(SceneFrame frame)
        {
            if (frame.SceneName == SceneNames.Home) frame.gameObject.AddComponent<LinkKeeper>().Watch = _watch;
        }

        /// <summary>A test brings a folder of its own.</summary>
        public static LinkWatch Use(string folder)
        {
            _watch = new LinkWatch(() => GameNet.Account, new PlayDays(folder, problem => Debug.LogWarning("MoveAccount: " + problem)));
            AccountPlaces.AddMemory("MoveAccount", _watch.Forget);
            foreach (var place in MoveAccountPage.Places(_watch)) MenuPlaces.Add(place);
            return _watch;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register()
        {
            AccountPlaces.Add("MoveAccount", () => Folder);
            Use(Folder);
            LoginWindows.Use(new RealWindows());
            Features.Add(new MoveAccountFeature());
        }
    }

    [DisallowMultipleComponent]
    internal sealed class LinkKeeper : MonoBehaviour
    {
        internal LinkWatch? Watch { get; set; }

        private MenuRoot? _menu;

        private void Update()
        {
            if (_menu == null) _menu = GetComponent<MenuRoot>();
            if (_menu != null && _menu.Desk is { } desk) Watch?.Tick(Time.unscaledDeltaTime * 1000, desk);
        }
    }
}
