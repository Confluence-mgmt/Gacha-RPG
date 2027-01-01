using System;
using System.Threading.Tasks;
using Game.App;
using UnityEngine;

namespace Game.UiKit
{
    /// <summary>Shows BridgeLayout from the first picture of a scene on, until what the scene is for is drawn.</summary>
    [DisallowMultipleComponent]
    public sealed class Bridge : MonoBehaviour
    {
        private SceneFrame _frame = null!;
        private KitScreen? _screen;
        private Func<bool> _isThere = () => true;
        private float _since;

        /// <summary>This player wants less movement. Comfort cannot be asked from here: MenuPages says it.</summary>
        public static Func<bool> Still { get; set; } = () => false;

        /// <param name="isThere">Asked with each picture. Once it says yes the bridge goes.</param>
        public static Bridge Open(SceneFrame frame, Func<bool> isThere)
        {
            var bridge = frame.gameObject.AddComponent<Bridge>();
            (bridge._frame, bridge._isThere) = (frame, isThere);
            bridge._screen = KitScreen.Open(frame, BridgeLayout.Make(), KitSystem.Menu, Way.Fade, layer: BridgeLayout.Layer);
            return bridge;
        }

        /// <summary>What the scene waits for could not be read. Done when he taps the button.</summary>
        public Task AskAsync(string title, string body, string retry)
        {
            var tapped = new TaskCompletionSource<bool>();
            var asks = KitScreen.Open(_frame, BridgeLayout.Asks(title, body, retry), KitSystem.Menu, Way.PopUp, layer: BridgeLayout.Layer + 1);
            asks.Tapped += id =>
            {
                if (id != BridgeLayout.Retry || !tapped.TrySetResult(true)) return;
                asks.Close(); // it takes itself away
            };
            return tapped.Task;
        }

        private void Update()
        {
            if (_screen == null)
            {
                Destroy(this);
                return;
            }
            if (_isThere())
            {
                _screen.Close(); // it takes itself away
                Destroy(this);
                return;
            }
            if (!_screen.Ready) return;
            _since += GameTime.Delta * 1000;
            foreach (var e in BridgeLayout.Moving(_since, Still())) _screen.Change(e.Id, now => (now.Numbers, now.Turn) = (e.Numbers, e.Turn));
        }
    }
}
