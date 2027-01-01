using System;
using System.Linq;
using Game.App;
using Game.UiKit;
using UnityEngine.UIElements;

namespace Game.Boot
{
    /// <summary>Draws what StartLayout says, with the parts of the kit, over everything else in the scene.</summary>
    internal sealed class StartView
    {
        /// <summary>Over the menus: when the app comes back and finds no server, it stands in front of Home.</summary>
        private const int Layer = 100;

        private readonly SceneFrame _frame;
        private readonly Action<string> _tapped;
        private KitScreen? _screen, _old;
        private ScreenLayout? _layout;

        /// <param name="tapped">Gets the id in the layout.</param>
        public StartView(SceneFrame frame, Action<string> tapped)
        {
            _frame = frame;
            _tapped = tapped;
        }

        public void Show(ScreenLayout layout)
        {
            if (_screen != null && _layout!.Elements.Select(e => e.Id).SequenceEqual(layout.Elements.Select(e => e.Id)))
            {
                foreach (var e in layout.Elements.Where(e => _screen.Part(e.Id) is var now && (e.Text != now.Text || e.Tint != now.Tint || e.State != now.State)))
                    _screen.Change(e.Id, now => (now.Text, now.Tint, now.State) = (e.Text, e.Tint, e.State));
                return;
            }
            Drop(_old);
            _old = _screen;
            _layout = layout;
            // Every one of them after the first is simply there: the player waits for the words, not for a picture.
            if (_old != null)
                foreach (var e in layout.Elements) e.Held = true;
            _screen = KitScreen.Open(_frame, layout, KitSystem.Menu, Way.Fade, layer: Layer);
            _screen.Tapped += _tapped;
            Over(1);
        }

        /// <summary>Drawn, and not only asked for.</summary>
        public bool IsThere => _screen != null && _screen.Ready;

        public void Hide()
        {
            Drop(_old);
            if (_screen != null) _screen.Close(); // it takes itself away
            _old = _screen = null;
            Over(0);
        }

        /// <summary>
        /// The buttons of a fight are drawn on the canvas, which has 0. With the same number Unity promises neither what is seen in
        /// front nor what gets the finger: https://discussions.unity.com/t/how-to-make-ui-toolkit-overlay-ugui-raycast/905048
        /// </summary>
        private void Over(int order)
        {
            if (_frame.Menu.panel is IRuntimePanel panel) panel.panelSettings.sortingOrder = order;
        }

        /// <summary>With every picture: the one before stands until the new one is drawn.</summary>
        public void Tick()
        {
            if (_old == null || _screen == null || !_screen.Ready) return;
            Drop(_old);
            _old = null;
        }

        private static void Drop(KitScreen? screen)
        {
            if (screen != null) UnityEngine.Object.Destroy(screen.gameObject);
        }
    }
}
