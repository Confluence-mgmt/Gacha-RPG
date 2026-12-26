using System;
using System.Threading.Tasks;
using Game.App;
using Game.Net;
using Game.Strings;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Boot
{
    /// <summary>Between StartFlow and the two views. What is shown, and when, is decided in Boot/Logic.</summary>
    internal sealed class StartScreen : MonoBehaviour
    {
        private StartFlow _flow = null!;
        private StringTable _texts = null!;
        private StartView _start = null!;
        private HomeView? _home;
        private long _second = -1;
        private bool _away;
        private bool _leaving;

        public async void Begin(SceneFrame frame)
        {
            try
            {
                frame.Camera.backgroundColor = Looks.Night;
                _flow = BootFeature.Flow;
                _texts = await GameTexts.LoadAsync();
                if (this == null) return; // the scene is gone already
                _start = new StartView(() => Run(_flow.RunAsync), () => Run(_flow.StartAnewAsync), () => Application.OpenURL(GameNet.Settings.Store), _flow.GiveUp);
                frame.Menu.Add(_start.Root);
                if (frame.SceneName == SceneNames.Home) frame.Menu.Add((_home = new HomeView()).Root);
                _flow.Changed += Show;
                Show();
                if (_flow.Step != StartStep.Ready) Run(_flow.RunAsync);
            }
            catch (Exception e) { Debug.LogException(e, this); }
        }

        private void Show()
        {
            var ready = _flow.Step == StartStep.Ready;
            var atHome = ready && _home != null;
            Looks.Show(_start.Root, !atHome);
            if (_home != null) Looks.Show(_home.Root, atHome);
            _start.Show(_texts.Text(TextIds.Title), StartPage.For(_flow.Step, _texts, _flow.OldPlayer, GameNet.Settings.Store.Length > 0, _flow.CanGiveUp, _flow.GaveUp));
            _second = -1;
            if (atHome) ShowHome();
            if (!ready || _home != null || _leaving) return;
            _leaving = true;
            SceneManager.LoadSceneAsync(SceneNames.Home, LoadSceneMode.Single);
        }

        private void ShowHome()
        {
            var now = _flow.Clock!.Now;
            if (now.ToUnixTimeSeconds() == _second) return;
            _second = now.ToUnixTimeSeconds();
            _home!.Show(HomeWords.Rank(_texts, _flow.State!.PlayerRank), HomeWords.Time(_texts, now));
        }

        private void Update()
        {
            if (_home != null && _flow.Step == StartStep.Ready) ShowHome();
        }

        /// <summary>Unity also calls it with false at the start: that is no return.</summary>
        private void OnApplicationPause(bool paused)
        {
            if (_away && !paused && _home != null) Run(_flow.RefreshAsync);
            _away = paused;
        }

        private void OnDestroy()
        {
            if (_flow != null) _flow.Changed -= Show;
        }

        /// <summary>The flow belongs to the app, not to a scene, so it ends with the app.</summary>
        private static async void Run(Func<System.Threading.CancellationToken, Task> step)
        {
            try { await step(Application.exitCancellationToken); }
            catch (Exception e) { Debug.LogException(e); }
        }
    }
}
