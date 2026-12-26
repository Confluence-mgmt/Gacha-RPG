using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Game.UiKit;

namespace Game.Menu
{
    /// <summary>
    /// What one page, the frame or a pop-up shows now. Give it the whole layout each time: when the parts are the same ones, only
    /// what is new about them changes. Otherwise a new screen takes the place of the old one: what both have stands still, the rest
    /// comes in.
    /// </summary>
    internal sealed class Layer
    {
        private static readonly FieldInfo[] Fields = typeof(Element).GetFields(BindingFlags.Public | BindingFlags.Instance);

        private readonly IMenuGlass _glass;
        private readonly int _number;
        private readonly Dictionary<string, Element> _parts = new Dictionary<string, Element>(StringComparer.Ordinal);

        private IMenuScreen? _screen, _old;

        public Layer(IMenuGlass glass, int number)
        {
            _glass = glass;
            _number = number;
        }

        public event Action<string>? Tapped;
        public event Action<string, float>? Slid;
        public event Action<string, int>? Swiped;
        public event Action? Closed;

        public bool IsOpen => _screen != null;
        public bool Leaving { get; private set; }

        public float ListAt
        {
            get => _screen?.ListAt ?? 0;
            set
            {
                if (_screen != null) _screen.ListAt = value;
            }
        }

        public void Show(ScreenLayout layout, Way way, float listAt = 0)
        {
            if (Leaving) return; // it is shown again when it comes back
            if (_screen != null && SameParts(layout))
            {
                foreach (var e in layout.Elements)
                    if (!Same(e, _parts[e.Id])) Alter(e);
                return;
            }
            if (_screen != null)
            {
                listAt = _screen.ListAt;
                foreach (var e in layout.Elements) e.Held = _parts.ContainsKey(e.Id);
                Quiet(_screen);
                _old?.Drop();
                _old = _screen;
            }
            _screen = _glass.Open(layout, way, _number);
            _screen.ListAt = listAt;
            _screen.Tapped += Tap;
            _screen.Slid += Slide;
            _screen.Swiped += Swipe;
            _screen.Closed += Close;
            _parts.Clear();
            foreach (var e in layout.Elements) _parts.Add(e.Id, e.Copy());
        }

        public bool Has(string id) => _parts.ContainsKey(id);

        public Element Part(string id) => _parts[id].Copy();

        public void Change(string id, Action<Element> change)
        {
            var e = _parts[id].Copy();
            change(e);
            Alter(e);
        }

        public void Change(Element part)
        {
            if (!Leaving && _parts.TryGetValue(part.Id, out var now) && !Same(part, now)) Alter(part);
        }

        public void Roll(string id, long from, long to)
        {
            _parts[id].Text = Written.Number(to); // what it says in the end
            _screen?.Roll(id, from, to);
        }

        public void Tick()
        {
            if (_old == null || !_screen!.Ready) return;
            _old.Drop();
            _old = null;
        }

        /// <summary>In its own way. Closed comes when it is gone.</summary>
        public void Leave()
        {
            if (_screen == null || Leaving) return;
            Leaving = true;
            _screen.Close();
        }

        /// <summary>At once.</summary>
        public void Drop()
        {
            _old?.Drop();
            if (_screen != null) Quiet(_screen);
            _screen?.Drop();
            _old = _screen = null;
            Leaving = false;
            _parts.Clear();
        }

        private void Alter(Element e)
        {
            e = e.Copy();
            e.Held = _parts[e.Id].Held;
            _parts[e.Id] = e;
            var given = e;
            _screen?.Change(e.Id, now =>
            {
                foreach (var f in Fields) f.SetValue(now, f.GetValue(given));
            });
        }

        private bool SameParts(ScreenLayout layout) => layout.Elements.Count == _parts.Count && layout.Elements.All(e =>
            _parts.TryGetValue(e.Id, out var p) && e.Part == p.Part && e.At == p.At && e.Wide == p.Wide && e.Swipe == p.Swipe
            && Parts.CanBeTouched(e) == Parts.CanBeTouched(p)
            // A picture may walk, and the rows of a list that stays as long as it is.
            && (e.Numbers.SequenceEqual(p.Numbers) || (e.At == Placing.List ? e.Numbers[2].Equals(p.Numbers[2]) && e.Numbers[3].Equals(p.Numbers[3]) : e.Part == "art")))
            && End(layout.Elements).Equals(End(_parts.Values));

        private static float End(IEnumerable<Element> parts) => parts.Where(e => e.At == Placing.List).Select(e => e.Rect.Bottom).DefaultIfEmpty(0).Max();

        private static bool Same(Element a, Element b) => Fields.All(f => f.GetValue(a) is Array x && f.GetValue(b) is Array y
            ? x.Cast<object>().SequenceEqual(y.Cast<object>())
            : f.Name == nameof(Element.Held) || Equals(f.GetValue(a), f.GetValue(b)));

        private void Quiet(IMenuScreen screen)
        {
            screen.Tapped -= Tap;
            screen.Slid -= Slide;
            screen.Swiped -= Swipe;
            screen.Closed -= Close;
        }

        private void Tap(string id) => Tapped?.Invoke(id);
        private void Slide(string id, float value) => Slid?.Invoke(id, value);
        private void Swipe(string name, int way) => Swiped?.Invoke(name, way);

        private void Close()
        {
            Quiet(_screen!);
            _old?.Drop();
            _screen = _old = null; // it ends by itself after one more picture
            Leaving = false;
            _parts.Clear();
            Closed?.Invoke();
        }
    }
}
