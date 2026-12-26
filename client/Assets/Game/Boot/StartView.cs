using System;
using System.Collections.Generic;
using System.Linq;
using Game.App;
using Game.UiKit;

namespace Game.Boot
{
    /// <summary>Draws a StartPage with the parts of the kit, over everything else in the scene.</summary>
    internal sealed class StartView
    {
        /// <summary>Over the menus: when the app comes back and finds no server, it stands in front of Home.</summary>
        private const int Layer = 100;

        private readonly SceneFrame _frame;
        private readonly IReadOnlyDictionary<string, Action> _buttons;
        private KitScreen? _screen, _old;
        private ScreenLayout? _layout;

        /// <param name="buttons">What a tap does, by the id in StartLayout.</param>
        public StartView(SceneFrame frame, IReadOnlyDictionary<string, Action> buttons)
        {
            _frame = frame;
            _buttons = buttons;
        }

        public void Show(string title, StartPage page)
        {
            var layout = StartLayout.For(title, page);
            if (_screen != null && _layout!.Elements.Select(e => e.Id).SequenceEqual(layout.Elements.Select(e => e.Id)))
            {
                foreach (var e in layout.Elements.Where(e => e.Text != _screen.Part(e.Id).Text)) _screen.Change(e.Id, now => now.Text = e.Text);
                return;
            }
            Drop(_old);
            _old = _screen;
            _layout = layout;
            // Every one of them after the first is simply there: the player waits for the words, not for a picture.
            if (_old != null)
                foreach (var e in layout.Elements) e.Held = true;
            _screen = KitScreen.Open(_frame, layout, KitSystem.Menu, Way.Fade, layer: Layer);
            _screen.Tapped += id =>
            {
                if (_buttons.TryGetValue(id, out var act)) act();
            };
        }

        public void Hide()
        {
            Drop(_old);
            if (_screen != null) _screen.Close(); // it takes itself away
            _old = _screen = null;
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
