using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Game.App;
using Game.Contracts;
using Game.Net;
using Game.Strings;
using Game.UiKit;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Boot
{
    /// <summary>
    /// Between StartFlow and what is seen of it. What is shown, and when, is decided in Boot/Logic. In Home it stands in front of the
    /// menus until the player is signed in, and again when the server does not answer after the app came back. When the account is
    /// gone it comes in front of everything, in every scene.
    /// </summary>
    internal sealed class StartScreen : MonoBehaviour
    {
        private StartFlow _flow = null!;
        private StringTable _texts = null!;
        private StartView? _start;
        private bool _atHome, _waits;
        private bool _away;
        private bool _leaving;

        public async void Begin(SceneFrame frame)
        {
            try
            {
                _flow = BootFeature.Flow;
                // The words are read from files first. Until then the gate stands there, and no black glass.
                if (frame.SceneName == SceneNames.Boot) Bridge.Open(frame, () => _start != null && _start.IsThere);
                _texts = await Words.LoadAsync();
                if (this == null) return; // the scene is gone already
                _atHome = frame.SceneName == SceneNames.Home;
                _waits = !_atHome && frame.SceneName != SceneNames.Boot;
                var buttons = new Dictionary<string, Action>
                {
                    ["start"] = () => Run(_flow.StartAsync),
                    ["go-on"] = () => Run(_flow.GoOn),
                    ["keep"] = () => Run(_flow.KeepAsync),
                    ["retry"] = () => Run(_flow.RunAsync),
                    ["start-new"] = () => Run(_flow.StartAnewAsync),
                    ["update"] = () => Application.OpenURL(GameNet.Settings.Store),
                    ["give-up"] = _flow.GiveUp,
                    ["new-game"] = () => Run(_flow.NewGameAsync),
                    ["have-account"] = _flow.HaveAccount,
                    ["apple"] = () => Run(stop => _flow.SignInWithAsync(LoginProvider.Apple, stop)),
                    ["google"] = () => Run(stop => _flow.SignInWithAsync(LoginProvider.Google, stop)),
                };
                _start = new StartView(frame, id =>
                {
                    if (buttons.TryGetValue(id, out var act)) act();
                    else Run(stop => _flow.TapAgeAsync(id, stop));
                });
                _flow.Changed += Show;
                Show();
                if (_waits) return;
                if (_flow.Step != StartStep.Ready) Run(_flow.RunAsync);
            }
            catch (Exception e) { Debug.LogException(e, this); }
        }

        private void Show()
        {
            // A fight goes on until the account is gone. From then on this scene is only the way to a new start, and then Home.
            if (_waits && !_flow.IsCutOff) return;
            _waits = false;
            var ready = _flow.Step == StartStep.Ready;
            var title = _texts.Text(TextIds.Title);
            if (ready && _atHome) _start!.Hide();
            else _start!.Show(_flow.Step == StartStep.AgeQuestion ? StartLayout.For(title, _flow.Age, _texts) : StartLayout.For(title, StartPage.For(_flow, _texts, GameNet.Settings.Store.Length > 0)));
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
