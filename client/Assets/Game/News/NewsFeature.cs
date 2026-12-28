using System.IO;
using Game.App;
using Game.Menu;
using UnityEngine;

namespace Game.News
{
    /// <summary>Brings the page News, and to Home what runs just now and what has opened.</summary>
    public sealed class NewsFeature : IFeature
    {
        private static NewsWatch _watch = null!;

        public string Id => "News";
        public int Order => 0;

        /// <summary>It belongs to the account, and Boot takes it away with it (AccountPlaces).</summary>
        private static string Folder => Path.Combine(PhoneFolder.Path, "news");

        public void OnScene(SceneFrame frame)
        {
            if (frame.SceneName == SceneNames.Home) frame.gameObject.AddComponent<NewsKeeper>().Watch = _watch;
        }

        /// <summary>A test brings a folder of its own.</summary>
        public static NewsWatch Use(string folder)
        {
            _watch = new NewsWatch(new SeenNotes(folder, problem => Debug.LogWarning("News: " + problem)), () => Random.value);
            AccountPlaces.AddMemory("News", _watch.Forget);
            NewsPlaces.Bring(_watch);
            return _watch;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register()
        {
            AccountPlaces.Add("News", () => Folder);
            Use(Folder);
            Features.Add(new NewsFeature());
        }
    }

    [DisallowMultipleComponent]
    internal sealed class NewsKeeper : MonoBehaviour
    {
        internal NewsWatch? Watch { get; set; }

        private MenuRoot? _menu;

        private void Update()
        {
            if (_menu == null) _menu = GetComponent<MenuRoot>();
            if (_menu != null && _menu.Desk is { } desk) Watch?.Tick(Time.unscaledDeltaTime * 1000, desk);
        }
    }
}
