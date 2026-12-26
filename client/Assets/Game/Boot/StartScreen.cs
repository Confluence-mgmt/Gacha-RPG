using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Game.App;
using Game.Net;
using Game.Strings;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Boot
{
    /// <summary>
    /// Between StartFlow and what is seen of it. What is shown, and when, is decided in Boot/Logic. In Home it stands in front of the
    /// menus until the player is signed in, and again when the server does not answer after the app came back.
    /// </summary>
    internal sealed class StartScreen : MonoBehaviour
    {
        private StartFlow _flow = null!;
        private StringTable _texts = null!;
        private StartView _start = null!;
        private bool _atHome;
        private bool _away;
        private bool _leaving;

        public async void Begin(SceneFrame frame)
        {
            try
            {
                _flow = BootFeature.Flow;
                _texts = await Words.LoadAsync();
                if (this == null) return; // the scene is gone already
                _atHome = frame.SceneName == SceneNames.Home;
                _start = new StartView(frame, new Dictionary<string, Action>
                {
                    ["retry"] = () => Run(_flow.RunAsync),
                    ["start-new"] = () => Run(_flow.StartAnewAsync),
                    ["update"] = () => Application.OpenURL(GameNet.Settings.Store),
                    ["give-up"] = _flow.GiveUp,
                });
                _flow.Changed += Show;
                Show();
                if (_flow.Step != StartStep.Ready) Run(_flow.RunAsync);
            }
            catch (Exception e) { Debug.LogException(e, this); }
        }

        private void Show()
        {
            var ready = _flow.Step == StartStep.Ready;
            if (ready && _atHome) _start.Hide();
            else _start.Show(_texts.Text(TextIds.Title), StartPage.For(_flow.Step, _texts, _flow.OldPlayer, GameNet.Settings.Store.Length > 0, _flow.CanGiveUp, _flow.GaveUp));
            if (!ready || _atHome || _leaving) return;
            _leaving = true;
            SceneManager.LoadSceneAsync(SceneNames.Home, LoadSceneMode.Single);
        }

        private void Update() => _start?.Tick();

        /// <summary>Unity also calls it with false at the start: that is no return.</summary>
        private void OnApplicationPause(bool paused)
        {
            if (_away && !paused && _atHome) Run(_flow.RefreshAsync);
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
