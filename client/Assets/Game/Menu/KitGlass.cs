using System;
using Game.App;
using Game.UiKit;
using UnityEngine;

namespace Game.Menu
{
    /// <summary>The menus on the real glass: each layer is a KitScreen.</summary>
    internal sealed class KitGlass : IMenuGlass
    {
        private readonly SceneFrame _frame;

        public KitGlass(SceneFrame frame)
        {
            _frame = frame;
            using var art = new KitArt();
            Look = art.Look;
        }

        public Look Look { get; }
        public float Width => ((RectTransform)_frame.Safe.parent).rect.width;
        public float High => _frame.Safe.rect.height;

        public IMenuScreen Open(ScreenLayout layout, Way way, int layer) => new KitLayer(KitScreen.Open(_frame, layout, KitSystem.Menu, way, layer: layer));

        private sealed class KitLayer : IMenuScreen
        {
            private readonly KitScreen _screen;

            public KitLayer(KitScreen screen)
            {
                _screen = screen;
                screen.Tapped += id => Tapped?.Invoke(id);
                screen.Slid += (id, value) => Slid?.Invoke(id, value);
                screen.Swiped += (name, way) => Swiped?.Invoke(name, way);
                screen.Closed += () => Closed?.Invoke();
            }

            public event Action<string>? Tapped;
            public event Action<string, float>? Slid;
            public event Action<string, int>? Swiped;
            public event Action? Closed;
            public Func<string, Touching, bool>? MayPress { set => _screen.MayPress = value; }
            public bool Ready => _screen.Ready;

            public float ListAt
            {
                get => _screen.ListAt;
                set => _screen.ListAt = value;
            }

            public void Change(string id, Action<Element> change) => _screen.Change(id, change);
            public void Roll(string id, long from, long to) => _screen.Roll(id, from, to);
            public void HandTo(IMenuScreen next) => _screen.HandTo(((KitLayer)next)._screen);
            public void Close() => _screen.Close();

            /// <summary>With the scene everything is gone already.</summary>
            public void Drop()
            {
                if (_screen != null) UnityEngine.Object.Destroy(_screen.gameObject);
            }
        }
    }
}
