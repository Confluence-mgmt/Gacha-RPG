using System;
using Game.App;
using Game.BattleView;
using Game.Net;
using Game.Strings;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using GameConfig = Game.Config.GameConfig;

namespace Game.Menu
{
    /// <summary>
    /// Puts the menus up as soon as the player is signed in, and gives them the time. What the player has and where he was outlive
    /// the scene: after a fight he stands where he left.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MenuRoot : MonoBehaviour
    {
        private static PlayerStore? _player;
        private static MenuWay _way = new MenuWay();
        private static (Guid Player, GameConnection Server)? _whose;

        private SceneFrame _frame = null!;
        private StringTable? _words;
        private GameConfig? _config;
        private VisualElement? _testFight;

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
                var words = Words.LoadAsync();
                _config = await GameConfigText.LoadAsync();
                _words = await words;
                if (this == null) return; // the scene is gone already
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

        private void Update()
        {
            if (Desk == null) return;
            Desk.Tick(Time.unscaledDeltaTime * 1000);
            // Android says its back gesture with this key.
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) Desk?.BackPressed();
            // The button for the test fight would lie over the tabs. Quests leads there now. It goes with T-078.
            if (_testFight == null && (_testFight = _frame.Menu.Q("test-fight")) != null) _testFight.style.display = DisplayStyle.None;
        }

        private void OnDestroy()
        {
            SignIn.Changed -= Follow;
            Desk?.End();
        }
    }
}
