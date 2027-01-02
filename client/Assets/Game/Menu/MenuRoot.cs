using System;
using Game.App;
using Game.BattleView;
using Game.Net;
using Game.Strings;
using Game.UiKit;
using UnityEngine;
using UnityEngine.InputSystem;
using GameConfig = Game.Config.GameConfig;

namespace Game.Menu
{
    /// <summary>
    /// Puts the menus up as soon as the player is signed in, and gives them the time. What the player has and where he was outlive
    /// the scene: after a fight he stands where he left.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MenuRoot : MonoBehaviour, ILooksAgain
    {
        private static PlayerStore? _player;
        private static MenuWay _way = new MenuWay();
        private static (Guid Player, GameConnection Server)? _whose;

        private SceneFrame _frame = null!;
        private StringTable? _words;
        private GameConfig? _config;

        /// <summary>Null until the player is signed in.</summary>
        public MenuDesk? Desk { get; private set; }

        internal static void Forget()
        {
            _player = null;
            _way = new MenuWay();
            _whose = null;
        }

        internal async void Begin(SceneFrame frame)
        {
            _frame = frame;
            try
            {
                var (words, config) = (Words.LoadAsync(), GameConfigText.LoadAsync());
                // With the first scene of the menus the config is still being read. Afterwards it is there, and no bridge is needed.
                Bridge? bridge = null;
                if (Reading.IsMissing(words, config)) bridge = Bridge.Open(frame, () => Desk?.IsDrawn == true);
                _words = await words; // never fails
                _config = await Reading.UntilItIsThere(GameConfigText.LoadAsync, why =>
                {
                    Debug.LogException(why);
                    return bridge!.AskAsync(_words.Text(TextIds.UnreadTitle), _words.Text(TextIds.UnreadBody), _words.Text(TextIds.UnreadRetry));
                }, () => this == null);
                if (this == null || _config == null) return; // the scene is gone already
                SignIn.Changed += Follow;
                Follow();
            }
            catch (Exception e) { Debug.LogException(e); }
        }

        private void Follow()
        {
            if (!SignIn.IsIn)
            {
                Desk?.End();
                Desk = null;
                return;
            }
            var whose = (SignIn.Player, GameNet.Server);
            if (_whose != whose)
            {
                // Another player, so nothing of the one before may show.
                Desk?.End();
                Desk = null;
                Forget();
                _whose = whose;
            }
            if (Desk != null)
            {
                Desk.Refresh();
                return;
            }
            _player ??= new PlayerStore(GameNet.Server);
            Desk = new MenuDesk(new KitGlass(_frame), _player, GameNet.Server, _words!, _config!, () => SignIn.Now, _way, Debug.LogException);
            Desk.Start();
        }

        void ILooksAgain.LookAgain() => Desk?.Tick(0);

        private void Update()
        {
            if (Desk == null) return;
            Desk.Tick(GameTime.Delta * 1000);
            // Android says its back gesture with this key.
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) Desk?.BackPressed();
        }

        private void OnDestroy()
        {
            SignIn.Changed -= Follow;
            Desk?.End();
        }
    }
}
