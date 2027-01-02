using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Game.UiKit;
using KitMotion = Game.UiKit.Motion;

namespace Game.Menu
{
    /// <summary>
    /// What one page, the frame or a pop-up shows now. Give it the whole layout each time: when the parts are the same ones, only
    /// what is new about them changes. Otherwise a new screen takes the place of the old one: what both have stands still, or goes on with its way in, and the rest
    /// comes in. After a tab or a swipe (Turn) the old screen stays for a moment under the new one: what is gone leaves to the side there, and what both have is
    /// shown by the old one until then, so that nothing is seen twice and the picture behind it all does not cover what leaves.
    /// </summary>
    internal sealed class Layer
    {
        private static readonly FieldInfo[] Fields = typeof(Element).GetFields(BindingFlags.Public | BindingFlags.Instance);

        private readonly IMenuGlass _glass;
        private readonly int _number;
        private readonly Dictionary<string, Element> _parts = new Dictionary<string, Element>(StringComparer.Ordinal);

        /// <summary>When each part began to come: the age of its way in goes on when a new screen takes over.</summary>
        private readonly Haste _haste;

        /// <summary>When each button came to stand there, and when it began to say what it says now: another screen of the same page changes neither.</summary>
        private readonly Dictionary<string, (float Came, float Changed)> _since = new Dictionary<string, (float, float)>(StringComparer.Ordinal);
        private readonly Dictionary<string, float> _born = new Dictionary<string, float>(StringComparer.Ordinal);

        /// <summary>What the screen that is left behind shows for the new one, and what leaves there.</summary>
        private readonly HashSet<string> _below = new HashSet<string>(StringComparer.Ordinal), _leaves = new HashSet<string>(StringComparer.Ordinal);

        private IMenuScreen? _screen, _old, _behind;

        /// <summary>The one before, as long as the next one is not there yet: a finger that is down on it is still its own, and counts.</summary>
        private IMenuScreen? _from;
        private readonly Dictionary<string, Element> _fromParts = new Dictionary<string, Element>(StringComparer.Ordinal);
        private string _name = "";
        private string? _pressed;
        private float _time, _behindUntil;
        private bool _toTop;

        public Layer(IMenuGlass glass, int number, Haste haste)
        {
            _haste = haste;
            _glass = glass;
            _number = number;
        }

        public event Action<string>? Tapped;
        public event Action<string, float>? Slid;
        public event Action<string, int>? Swiped;
        public event Action? Closed;

        public bool IsOpen => _screen != null;
        public bool Leaving { get; private set; }

        /// <summary>It is on the glass, and not only on its way there.</summary>
        public bool IsDrawn => _screen?.Ready == true;

        /// <summary>The next list begins at its top. What leaves does not jump there first.</summary>
        public void ToTop() => _toTop = _screen != null;

        public float ListAt
        {
            get => _toTop ? 0 : _screen?.ListAt ?? 0;
            set
            {
                if (_screen != null) _screen.ListAt = value;
            }
        }

        /// <param name="turn">What the player did with his finger, when that is why it is shown anew.</param>
        public void Show(ScreenLayout layout, Way way, float listAt = 0, Turn turn = default)
        {
            if (Leaving) return; // it is shown again when it comes back
            HandOver();
            if (_screen != null && SameParts(layout))
            {
                foreach (var e in layout.Elements)
                    if (!Same(e, _parts[e.Id])) Alter(e, true);
                Top();
                return;
            }
            if (_screen == null)
            {
                foreach (var e in layout.Elements) Comes(e, null);
            }
            else
            {
                listAt = ListAt;
                _toTop = false;
                Follow(layout, turn);
                _screen.Closed -= Close;
                if (_screen != _behind && !_screen.Ready && _old != null)
                {
                    // Shown twice before there was a picture: nobody has seen this one, and the one before stays until the next is there.
                    Quiet(_screen);
                    _screen.Drop();
                }
                else
                {
                    _from = _screen;
                    _from.Tapped -= Tap;
                    _from.Tapped += TapBefore;
                    _fromParts.Clear();
                    foreach (var p in _parts) _fromParts.Add(p.Key, p.Value);
                    if (_screen != _behind)
                    {
                        _old?.Drop();
                        _old = _screen;
                    }
                }
            }
            if (_from != null && layout.Name != _name) Quiet(_from); // what was pressed on another page is no tap here
            // The button that was pressed last is not there any more: the finger lies on what was under it.
            var gone = _pressed != null && _parts.TryGetValue(_pressed, out var last) && layout.Elements.All(e => e.Id != _pressed) ? last : null;
            foreach (var e in layout.Elements)
                if (layout.Name != _name || !_parts.TryGetValue(e.Id, out var was) || !_since.TryGetValue(e.Id, out var since)) _since[e.Id] = (_haste.Now, float.NegativeInfinity);
                else if (!Haste.IsTheSame(e, was)) _since[e.Id] = (since.Came, _haste.Now);
                else if (Moved(e, was) || gone != null && Overlaps(e, gone)) _since[e.Id] = (_haste.Now, since.Changed); // the row above it is gone, and this one lies under the finger now
            _name = layout.Name;
            _born.Clear();
            foreach (var e in layout.Elements) _born.Add(e.Id, _time);
            _screen = _glass.Open(layout, way, _number);
            _screen.ListAt = listAt;
            _screen.MayPress = MayPress;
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
            Alter(e, false);
        }

        public void Change(Element part)
        {
            if (Leaving || !_parts.TryGetValue(part.Id, out var now)) return;
            part.Target = now.Target;
            if (!Same(part, now)) Alter(part, false);
        }

        public void Roll(string id, long from, long to)
        {
            _parts[id].Text = Written.Number(to); // what it says in the end
            _screen?.Roll(id, from, to);
        }

        public void Tick(float milliseconds = 0)
        {
            _time += milliseconds;
            Top();
            if (_screen?.Ready != true) return;
            HandOver();
            _old?.Drop();
            _old = null;
            if (_time >= _behindUntil) Finish();
        }

        /// <summary>The next screen stands there: every finger goes along to it, and the one before says nothing any more.</summary>
        private void HandOver()
        {
            if (_from == null || _screen?.Ready != true) return;
            _from.HandTo(_screen);
            Quiet(_from);
            _from = null;
        }

        private void Top()
        {
            if (_toTop && _screen != null) _screen.ListAt = 0;
            _toTop = false;
        }

        /// <summary>How each part of the next screen comes, now that another one stands there.</summary>
        private void Follow(ScreenLayout layout, Turn turn)
        {
            var next = layout.Elements.ToDictionary(e => e.Id, StringComparer.Ordinal);
            var turns = turn.Is && Turns(next, turn);
            var still = turns && turn.Still;
            if (turns)
            {
                Finish();
                if (!still) Leave(next, turn);
            }
            else if (_behind != null)
                // Gone by now, or there again.
                foreach (var id in _below.Where(id => !next.ContainsKey(id)).Concat(_leaves.Where(next.ContainsKey)).ToArray())
                {
                    _below.Remove(id);
                    _leaves.Remove(id);
                    _behind.Change(id, now => now.Enters = Entry.Hide(now.Enters, true));
                }
            // Grey rows that one has seen give their place to the real ones. Those do not come a second time.
            var waited = !turns && _parts.Values.Any(p => IsGrey(p) && !next.ContainsKey(p.Id) && KitMotion.Waiting(Age(p)) > 0);
            var wait = _behind != null && !turn.IsSwipe ? Math.Max(0, _behindUntil - _time) : 0;
            foreach (var e in layout.Elements)
            {
                if (_parts.TryGetValue(e.Id, out var before)) GoesOn(e, before);
                else if (still || waited && !IsGrey(e)) (e.Held, e.Enters) = (true, null);
                else Comes(e, _behind == null ? null : turns && turn.IsSwipe ? Entry.Slide(turn.Side) : Entry.Slide(0, wait));
                if (_below.Contains(e.Id)) e.Enters = Entry.Hide(e.Enters, true);
            }
        }

        private static void Comes(Element e, Entry? how) => e.Enters = IsGrey(e) ? Entry.Grey : how;

        /// <summary>It was there already. When it had not come all the way yet, it goes on from there.</summary>
        private void GoesOn(Element e, Element before)
        {
            var age = Age(before);
            e.Held = before.Held || age >= KitMotion.AllCame || IsGrey(before) && !IsGrey(e);
            e.Enters = e.Held ? null : Entry.Hide(Entry.Older(before.Enters, _time - _born[e.Id]), false);
        }

        /// <summary>So long it is on its way in, or there.</summary>
        private float Age(Element part) => part.Held ? KitMotion.AllCame : _time - _born[part.Id] + (part.Enters?.Age ?? 0) - (part.Enters?.Wait ?? 0);

        /// <summary>
        /// Whether something has to leave. After a swipe: the part under the finger is another one now. After a tab, one that was not chosen before: nothing of the
        /// old list is there any more. A filter over a list of cards, where a few cards less are left, is no tab.
        /// </summary>
        private bool Turns(Dictionary<string, Element> next, Turn turn)
        {
            var gone = _parts.Values.Where(p => !next.ContainsKey(p.Id) && Moves(p)).ToArray();
            if (turn.IsSwipe) return gone.Any(p => p.Swipe != null && next.Values.Any(e => e.Swipe == p.Swipe && Moves(e) && !_parts.ContainsKey(e.Id)));
            return gone.Length > 0 && next.TryGetValue(turn.Tab!, out var tab) && tab.State == State.Selected && _parts.TryGetValue(turn.Tab!, out var before) && before.State != State.Selected
                && !_parts.Values.Any(p => p.At == Placing.List && next.ContainsKey(p.Id) && p.Rect.Width > 1);
        }

        /// <summary>The frame, a picture behind it all and what a page moves itself do not go to the side.</summary>
        private static bool Moves(Element e) => !e.Still && e.At != "fill" && e.Part != "scrim" && e.Rect.Width > 1;

        /// <summary>The screen that stood there stays behind the new one for so long as its old parts need to leave. What both have it shows as it is now.</summary>
        private void Leave(Dictionary<string, Element> next, Turn turn)
        {
            _behind = _screen;
            _behindUntil = _time + (turn.IsSwipe ? KitMotion.SwipeMs : KitMotion.TabMs);
            foreach (var before in _parts.Values)
            {
                if (next.TryGetValue(before.Id, out var now))
                {
                    _below.Add(now.Id);
                    Below(now);
                }
                else
                {
                    var goes = Moves(before) && !(IsGrey(before) && KitMotion.Waiting(Age(before)) <= 0);
                    if (goes) _leaves.Add(before.Id);
                    _behind!.Change(before.Id, e => e.Enters = goes ? Entry.Leave(e.Enters, turn.IsSwipe ? -turn.Side : 1, turn.IsSwipe) : Entry.Hide(e.Enters, true));
                }
            }
        }

        /// <summary>The part that the screen behind shows has other words now, or another light. One that became something else waits for the new screen: a moment.</summary>
        private void Below(Element now)
        {
            if (!_parts.TryGetValue(now.Id, out var before) || before.Part != now.Part || before.At != now.At || !before.Numbers.SequenceEqual(now.Numbers)) return;
            _behind!.Change(now.Id, e => Fill(e, now, e.Held, e.Enters));
        }

        /// <summary>What left is out of sight: the new screen shows everything by itself.</summary>
        private void Finish()
        {
            if (_behind == null) return;
            foreach (var id in _below)
                if (_parts.TryGetValue(id, out var part))
                {
                    part.Enters = Entry.Hide(part.Enters, false);
                    var enters = part.Enters;
                    _screen!.Change(id, e => e.Enters = enters);
                }
            _below.Clear();
            _leaves.Clear();
            _behind.Drop();
            _behind = null;
        }

        /// <summary>A row that says nothing but that one is on its way. Pages call them "Coming ...".</summary>
        private static bool IsGrey(Element e) => e.State == State.Loading && !e.Still && e.Id.StartsWith("Coming", StringComparison.Ordinal);

        /// <summary>In its own way. Closed comes when it is gone.</summary>
        public void Leave()
        {
            if (_screen == null || Leaving) return;
            Finish();
            // It may have been shown anew in this very picture: what leaves does nothing any more, neither the one before.
            if (_from != null) Quiet(_from);
            _from = null;
            _toTop = false;
            Leaving = true;
            _screen.Close();
        }

        /// <summary>At once.</summary>
        public void Drop()
        {
            if (_from != null) Quiet(_from);
            _old?.Drop();
            _behind?.Drop();
            if (_screen != null) Quiet(_screen);
            _screen?.Drop();
            Forget();
        }

        private void Forget()
        {
            _old = _screen = _behind = _from = null;
            Leaving = _toTop = false;
            _parts.Clear();
            _since.Clear();
            _born.Clear();
            _below.Clear();
            _leaves.Clear();
        }

        /// <param name="isShown">The page was asked for all of its parts once more, so a row that is another one now has other data. Else the rows of a long list become others while it goes on under the finger.</param>
        private void Alter(Element e, bool isShown)
        {
            e = e.Copy();
            (e.Held, e.Enters) = (_parts[e.Id].Held, _parts[e.Id].Enters);
            if (_below.Contains(e.Id)) Below(e);
            if ((isShown || e.At != Placing.List || !Element.IsAPlace(e.Id)) && !Haste.IsTheSame(e, _parts[e.Id])) _since[e.Id] = (_since[e.Id].Came, _haste.Now);
            _parts[e.Id] = e;
            var given = e;
            _screen?.Change(e.Id, now => Fill(now, given, given.Held, given.Enters));
        }

        private static void Fill(Element now, Element given, bool held, Entry? enters)
        {
            foreach (var f in Fields) f.SetValue(now, f.GetValue(given));
            (now.Held, now.Enters) = (held, enters);
        }

        private bool SameParts(ScreenLayout layout) => layout.Elements.Count == _parts.Count && layout.Elements.All(e =>
            _parts.TryGetValue(e.Id, out var p) && e.Part == p.Part && e.At == p.At && e.Wide == p.Wide && e.Swipe == p.Swipe
            && Parts.CanBeTouched(e) == Parts.CanBeTouched(p)
            // A picture may walk, and the rows of a list that stays as long as it is.
            && (e.Numbers.SequenceEqual(p.Numbers) || (e.At == Placing.List ? e.Numbers[2].Equals(p.Numbers[2]) && e.Numbers[3].Equals(p.Numbers[3]) : e.Part == "art" || Walks(e, p))))
            && End(layout.Elements).Equals(End(_parts.Values));

        /// <summary>A banner that slides, as large as before: the finger that is on it stays on it, and nothing is opened anew.</summary>
        private static bool Walks(Element e, Element before) => e.Part == "banner-card" && before.Numbers.Length == e.Numbers.Length && e.Numbers[2].Equals(before.Numbers[2]) && e.Numbers[3].Equals(before.Numbers[3]);

        /// <summary>Two that hang at different ends of the glass may lie on each other: where, only the glass knows.</summary>
        private static bool Overlaps(Element e, Element gone) => e.At != gone.At || e.Rect.X < gone.Rect.Right && gone.Rect.X < e.Rect.Right && e.Rect.Y < gone.Rect.Bottom && gone.Rect.Y < e.Rect.Bottom;

        private static bool Moved(Element e, Element before) => Math.Abs(e.Rect.Y - before.Rect.Y) > before.Rect.Height / 2 || Math.Abs(e.Rect.X - before.Rect.X) > before.Rect.Width / 2;

        private static float End(IEnumerable<Element> parts) => parts.Where(e => e.At == Placing.List).Select(e => e.Rect.Bottom).DefaultIfEmpty(0).Max();

        private static bool Same(Element a, Element b) => Fields.All(f => f.GetValue(a) is Array x && f.GetValue(b) is Array y
            ? x.Cast<object>().SequenceEqual(y.Cast<object>())
            : f.Name == nameof(Element.Held) || f.Name == nameof(Element.Enters) || Equals(f.GetValue(a), f.GetValue(b)));

        private void Quiet(IMenuScreen screen)
        {
            screen.Tapped -= Tap;
            screen.Tapped -= TapBefore;
            screen.Slid -= Slide;
            screen.Swiped -= Swipe;
            screen.Closed -= Close;
        }

        /// <summary>
        /// On the screen before, as long as the next one is not there yet. What the page does not have any more, what does not go now and what says something else by now was not tapped.
        /// </summary>
        private void TapBefore(string id)
        {
            if (_fromParts.TryGetValue(id, out var was) && _parts.TryGetValue(id, out var part) && was.SaysTheSame(part)) Tap(id);
        }

        /// <summary>Back is pressed again and again on purpose, and it says the same on each page.</summary>
        private bool MayPress(string id, Touching what)
        {
            // What is on its way out is seen for a moment more, and a finger on it is no work.
            var may = !Leaving && _since.TryGetValue(id, out var since) && (id == MenuFrame.Back || !_haste.IsTooSoon(since.Came, since.Changed));
            if (what == Touching.Down && may) _pressed = id;
            if (what != Touching.None) _haste.Tapped(what, may);
            return may;
        }

        private void Tap(string id)
        {
            if (_parts.TryGetValue(id, out var part) && Parts.Answers(part)) Tapped?.Invoke(id);
        }
        private void Slide(string id, float value) => Slid?.Invoke(id, value);
        private void Swipe(string name, int way) => Swiped?.Invoke(name, way);

        private void Close()
        {
            Quiet(_screen!);
            if (_from != null) Quiet(_from);
            _old?.Drop();
            _behind?.Drop();
            Forget(); // the screen ends by itself after one more picture
            Closed?.Invoke();
        }
    }

    /// <summary>What a finger did that shows a page anew: a tab, or a swipe to the next (1) or to the one before (-1). Still: this player wants no movement.</summary>
    internal readonly struct Turn
    {
        public Turn(int side, string? tab, bool still) => (Side, Tab, Still) = (side, tab, still);

        public int Side { get; }
        public string? Tab { get; }
        public bool Still { get; }
        public bool IsSwipe => Side != 0;
        public bool Is => IsSwipe || Tab != null;
    }
}
