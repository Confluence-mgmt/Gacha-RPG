using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Game.App;

namespace Game.UiKit
{
    /// <summary>
    /// All that a screen does while it stands there, without Unity: what its parts show now, fingers, time, and when what is drawn
    /// again. KitScreen gives it a surface, a look and the size of the glass, and tells it the time.
    /// </summary>
    public sealed class LiveScreen : IDisposable
    {
        private readonly ScreenLayout _layout;
        private readonly Way _way;
        private readonly Dictionary<string, Element> _elements = new Dictionary<string, Element>(StringComparer.Ordinal);
        private readonly Dictionary<string, Piece[]> _drawn = new Dictionary<string, Piece[]>(StringComparer.Ordinal);
        private readonly Dictionary<string, Box> _at = new Dictionary<string, Box>(StringComparer.Ordinal);
        private readonly Dictionary<string, Pose> _shown = new Dictionary<string, Pose>(StringComparer.Ordinal);
        private readonly Dictionary<string, (long From, long To, float Since)> _rolling = new Dictionary<string, (long, long, float)>(StringComparer.Ordinal);
        private readonly Dictionary<string, Hand> _hands = new Dictionary<string, Hand>(StringComparer.Ordinal);

        /// <summary>What stood there when the finger came down. An element that changes is a new one, so this one stays as it was.</summary>
        private readonly Dictionary<string, Element> _pressed = new Dictionary<string, Element>(StringComparer.Ordinal);
        private readonly Dictionary<string, Box> _lights = new Dictionary<string, Box>(StringComparer.Ordinal);
        private readonly Dictionary<string, Box> _touched = new Dictionary<string, Box>(StringComparer.Ordinal);
        private readonly string[] _order;
        private readonly string? _jewel;
        private IKitSurface? _surface;
        private Look _look = null!;
        private Placing _placing = null!;
        private Motion _motion = null!;
        private Stage _stage = null!;
        private float _now;
        private float? _closedAt;
        private bool _told, _letsThrough;
        private float _listAt;

        public LiveScreen(ScreenLayout layout, Way way)
        {
            _layout = layout;
            _way = way;
            foreach (var e in layout.Elements) _elements.Add(e.Id, e.Copy());
            _order = Composer.Order(layout.Elements).Select(e => e.Id).ToArray();
            _jewel = Jewel.Of(layout.Elements);
        }

        /// <summary>It is on its way out, and takes no finger.</summary>
        public bool IsClosing => _closedAt != null;

        public event Action<string>? Tapped;
        public event Action<string, float>? Slid;
        public event Action<string, int>? Swiped;
        public event Action? Closed;

        public bool Built => _surface != null;

        /// <summary>Milliseconds on the clock of this screen.</summary>
        public float Now
        {
            get => _now;
            set
            {
                _now = value;
                Show();
            }
        }

        /// <summary>How far a finger has pushed the list up. A screen that is opened again starts where it was left. In units as drawn: with larger words the list is taller, and a page need not know.</summary>
        public float ListAt
        {
            get => _surface == null ? _listAt : _surface.ListAt / _placing.ListTaller;
            set
            {
                _listAt = value;
                if (_surface != null) _surface.ListAt = Math.Min(value * _placing.ListTaller, _placing.ListWay);
            }
        }

        /// <summary>Everything that is drawn now.</summary>
        public IEnumerable<Piece> Pieces => _order.SelectMany(id => _drawn[id]);

        /// <summary>Every part as it is now.</summary>
        public IEnumerable<Element> Elements => _layout.Elements.Select(e => Part(e.Id));

        public Element Part(string id) => _elements.TryGetValue(id, out var e) ? e.Copy() : throw new KeyNotFoundException(_layout.Name + " has no part " + id);

        public void Change(string id, Action<Element> change)
        {
            var before = _elements.TryGetValue(id, out var now) ? now.Text : null;
            Alter(id, change);
            if (_elements[id].Text != before) _rolling.Remove(id); // it says something else now, and not at the end of the way
        }

        private void Alter(string id, Action<Element> change)
        {
            var e = Part(id);
            change(e);
            _elements[id] = e;
            if (_surface == null) return;
            _stage.Change(e);
            Put(e);
        }

        public void Roll(string id, long from, long to) => _rolling[id] = (from, to, _now);

        /// <param name="letsThrough">What lies behind it stands there already and is played: no finger is kept from it while this one fades.</param>
        public void Close(bool letsThrough = false)
        {
            if (_closedAt != null) return;
            (_closedAt, _letsThrough) = (_now, letsThrough);
            if (_surface == null) return;
            _stage.Close(_now);
            if (letsThrough) _surface.LetThrough();
        }

        /// <summary>
        /// To be asked once for every picture. When the screen has left it says so through Closed, and stands for one more picture, so
        /// that the next screen can be built. Then this is true, and it can be taken away.
        /// </summary>
        public bool Over()
        {
            if (_told) return true;
            if (_closedAt == null || _surface != null && !_stage.Gone(_now)) return false;
            _told = true;
            Closed?.Invoke();
            return false;
        }

        /// <summary>Puts all of it up: the first time, on another glass, in another look. What it was doing goes on, also when it was leaving.</summary>
        public void Build(IKitSurface surface, Look look, Glass glass)
        {
            var again = _surface != null;
            _listAt = ListAt;
            _surface?.Dispose();
            _surface = surface;
            _look = look.ForPage(_layout.Name);
            _drawn.Clear();
            _shown.Clear();
            _touched.Clear();
            _hands.Clear();
            _placing = new Placing(glass, _layout, look.LetterScale);
            _motion = new Motion(look);
            _stage = new Stage(_motion, _layout.Elements.Select(e => _elements[e.Id]).ToArray(), _now, _way, glass.Width);
            if (again) _stage.Settle(); // it opened once already
            if (_closedAt != null) _stage.Close(_closedAt.Value);
            var list = false;
            foreach (var id in Composer.Order(_layout.Elements).Select(e => e.Id))
            {
                var e = _elements[id];
                if (e.At == Placing.List && !list)
                {
                    list = true;
                    surface.List(_placing.Window, _placing.Window.Height + _placing.ListWay);
                }
                Put(e);
            }
            // It is not always the first piece that has the tap area: a platform lies behind the plate of a hero. What is pressed with all of the glass, as the dark behind a box, has none and does not grow.
            var touched = _order.Select(id => _elements[id]).Where(e => Parts.CanBeTouched(e) || e.Swipe != null).ToArray();
            var with = touched.Where(e => Touched(e.Id) != null).ToArray();
            var places = Touches.Spread(with.Select(e => (Touched(e.Id)!.Hit!.Value, e.At == Placing.List)).ToArray(), with.Any(e => e.At == Placing.List) ? _placing.Window : (Box?)null, _placing.Safe);
            for (var i = 0; i < with.Length; i++)
            {
                // From the corner of the part: a row takes it along.
                _touched[with[i].Id] = places[i].Moved(-_at[with[i].Id].X, -_at[with[i].Id].Y);
                Touched(with[i].Id)!.Hit = places[i];
            }
            if (!_letsThrough)
                foreach (var e in touched)
                {
                    _hands.Add(e.Id, HandFor(e));
                    surface.Touch(e.Id, Touched(e.Id)?.Hit ?? _placing.Rect(e), _hands[e.Id]);
                }
            if (list) surface.ListAt = Math.Min(_listAt * _placing.ListTaller, _placing.ListWay);
            if (_letsThrough) surface.LetThrough(); // the window of a list takes fingers too
            Show();
        }

        private Piece? Touched(string id) => _drawn[id].FirstOrDefault(p => p.Hit != null);

        /// <summary>Whoever shows this screen may know better: false, and the finger that comes down here has pressed nothing. It also hears when a finger lifts, whether that was a tap or not. Null: every one counts.</summary>
        public Func<string, Touching, bool>? MayPress { get; set; }

        public bool Press(string id)
        {
            if (MayPress?.Invoke(id, Touching.Down) == false) return false;
            _pressed[id] = _elements[id];
            return _stage.Press(id, _now);
        }

        public void LetGo(string id, bool inside)
        {
            MayPress?.Invoke(id, Touching.Up);
            if (!_stage.Release(id, _now, inside)) return;
            var e = _elements[id];
            if (_pressed.TryGetValue(id, out var pressed) && !ReferenceEquals(pressed, e) && !pressed.SaysTheSame(e))
            {
                // It became another button under the finger. What was pressed may stand at the other place now.
                if (pressed.Follows == null || !(_elements.Values.FirstOrDefault(pressed.SaysTheSame) is { } there)) return;
                (id, e) = (there.Id, there);
            }
            // What is dull says why it does not go. The dark behind a box is no button, and what is pulled has a sound of its own.
            if (e.Part != "scrim" && !e.Pull) Cues.Say(e.Tint == "off" && !e.Leads ? Cue.Refused : Cue.Tap);
            Tapped?.Invoke(id);
        }

        /// <summary>
        /// This screen goes, and the same page stands there anew. Each finger that is down goes along to the same part, with where it began and how long it presses: so no tap gets lost because a page changed
        /// by itself (T-278). Where the next one has no such part, or is another page, the finger has pressed nothing; and when it says something else there, LetGo does nothing. Both are built.
        /// </summary>
        public void HandTo(LiveScreen next)
        {
            if (_surface == null) return;
            foreach (var hand in _hands)
            {
                if (!hand.Value.IsDown) continue;
                var id = hand.Key;
                if (next._surface == null || next._closedAt != null || next.Name != Name || !next._hands.TryGetValue(id, out var there))
                {
                    hand.Value.Cancel();
                    continue;
                }
                there.Take(hand.Value);
                next._stage.Hold(id, _stage);
                next._surface.Hold(id, _surface);
                if (_pressed.TryGetValue(id, out var pressed)) next._pressed[id] = pressed;
                if (_lights.TryGetValue(hand.Key, out var light)) next._surface.Light(id, next._lights[id] = light);
                next.Show();
            }
        }

        public string Name => _layout.Name;

        public void Dispose() => _surface?.Dispose();

#if GAME_ROBOT || UNITY_EDITOR || !UNITY_5_3_OR_NEWER
        /// <summary>
        /// For the robot (T-254): each part that answers a finger, and where that finger has to go down now. A row that is pushed out of the window of its list is not there.
        /// IsDull: it only says why it does not go. Nothing while the screen leaves.
        /// </summary>
        public IEnumerable<(string Id, Box At, bool IsDull)> Ways()
        {
            if (_surface == null || _closedAt != null) yield break;
            foreach (var id in Composer.Order(_layout.Elements).Select(e => e.Id))
            {
                var e = _elements[id];
                if (!Parts.Answers(e) || MayPress?.Invoke(id, Touching.None) == false) continue;
                var at = Touched(id)?.Hit ?? _placing.Rect(e);
                if (e.At == Placing.List)
                {
                    var window = _placing.Window;
                    var top = Math.Max(window.Y, at.Y - _surface.ListAt);
                    at = new Box(at.X, top, at.Width, Math.Min(window.Bottom, at.Bottom - _surface.ListAt) - top);
                }
                if (at.Width > 0 && at.Height > 0) yield return (id, at, e.Tint == "off" && !e.Leads);
            }
        }
#endif

        private Hand HandFor(Element e)
        {
            var id = e.Id;
            var swipe = e.Swipe;
            return new Hand(
                e.At == Placing.List,
                (x, y) =>
                {
                    if (Press(id)) _surface!.Light(id, _lights[id] = Ring(_placing.Rect(_elements[id]), x, y));
                },
                inside => LetGo(id, inside),
                e.Part == "slider" ? x => Slide(id, x) : (Action<float>?)null,
                swipe == null ? null : (Action<int>)(way =>
                {
                    if (_closedAt == null) Swiped?.Invoke(swipe, way);
                }),
                e.Pull ? down =>
                {
                    if (_closedAt == null) Slid?.Invoke(id, down);
                }
            : (Action<float>?)null);
        }

        /// <summary>The light of a tap is at the finger, and goes only a little over the edge of a small part.</summary>
        private static Box Ring(Box part, float x, float y)
        {
            var size = Math.Min(260, Math.Min(part.Width, part.Height) * 1.25f + 40);
            return new Box(x - size / 2, y - size / 2, size, size);
        }

        private void Slide(string id, float x)
        {
            var e = _elements[id];
            if (!Parts.Answers(e) || _closedAt != null) return;
            var value = Parts.SliderValue(_placing.Rect(e), x);
            Change(id, c => c.Value = value);
            Slid?.Invoke(id, value);
        }

        /// <summary>
        /// Only what is new is touched: a number that counts and a knob under a finger come here with every picture. A row that left the
        /// window of its list walks to the other end and becomes another one: so a list of a thousand has a few rows.
        /// </summary>
        private void Put(Element e)
        {
            var box = _placing.Rect(e);
            var pieces = Parts.Build(e, box, _look, e.At == Placing.List ? _placing.Window : (Box?)null, _placing.Taller(e), _placing.RoomFor(e), Below(e.Id), e.Id == _jewel).ToArray();
            float x = 0, y = 0;
            if (_drawn.TryGetValue(e.Id, out var old) && (e.At == Placing.List || e.Part == "banner-card") && !_at[e.Id].Equals(box))
            {
                (x, y) = (box.X - _at[e.Id].X, box.Y - _at[e.Id].Y);
                _surface!.Move(e.Id, box);
                if (_hands.TryGetValue(e.Id, out var hand)) hand.Moved();
            }
            var known = old != null && old.Length == pieces.Length;
            for (var i = 0; known && i < pieces.Length; i++) known = pieces[i].SameBuild(old![i], x, y);
            _drawn[e.Id] = pieces;
            _at[e.Id] = box;
            if (_touched.TryGetValue(e.Id, out var touch) && Touched(e.Id) is { } pressed) pressed.Hit = touch.Moved(box.X, box.Y);
            if (!known)
            {
                _surface!.Put(e.Id, box, pieces, e.At == Placing.List);
                _shown.Remove(e.Id);
                return;
            }
            for (var i = 0; i < pieces.Length; i++)
            {
                var paint = pieces[i].SamePaint(old![i]);
                if (paint && pieces[i].SameContent(old[i], x, y)) continue;
                _surface!.Alter(e.Id, pieces[i]);
                if (!paint) _shown.Remove(e.Id); // how dark it is under a finger belongs to the new color too
            }
        }

        /// <summary>At the foot of a list: the dark and its line only while they close a row that is cut, and the arrow only while more follows.</summary>
        private bool IsNeeded(Element sill)
        {
            var at = _surface!.ListAt;
            var end = _placing.Window.Bottom + at;
            // The air under the last row is nothing that follows.
            if (sill.Art != "edge_out" && sill.Art != "line") return _placing.ListWay - at > 4 && _layout.Elements.Any(e => e.At == Placing.List && _at.TryGetValue(e.Id, out var row) && row.Width > 1 && row.Bottom > end + 3);
            foreach (var e in _layout.Elements)
                if (e.At == Placing.List && _at.TryGetValue(e.Id, out var row) && row.Width > 1 && row.Y < end - 3 && row.Bottom > end + 3) return true;
            return false;
        }

        /// <summary>What lies under a part, the nearest first. Asked only for words that have no ground of their own.</summary>
        private IEnumerable<IReadOnlyList<Piece>> Below(string id)
        {
            for (var i = Array.IndexOf(_order, id) - 1; i >= 0; i--)
                if (_drawn.TryGetValue(_order[i], out var pieces)) yield return pieces;
        }

        private void Show()
        {
            if (_surface == null) return;
            foreach (var roll in _rolling.ToArray())
            {
                var (from, to, since) = roll.Value;
                var text = _motion.Rolled(from, to, _now - since).ToString("N0", CultureInfo.InvariantCulture);
                if (_elements[roll.Key].Text != text)
                {
                    Alter(roll.Key, e => e.Text = text);
                    Cues.Say(Cue.Count);
                }
                if (_now - since >= _motion.RollTime(from, to)) _rolling.Remove(roll.Key);
            }
            foreach (var id in _elements.Keys)
            {
                var pose = _stage.PoseOf(id, _now);
                if (_elements[id].At == Placing.Sill && !IsNeeded(_elements[id])) pose = new Pose(pose.Scale, pose.Side, pose.Move, 0, pose.Dark, 0, 0);
                if (_shown.TryGetValue(id, out var before) && before.Equals(pose)) continue;
                _shown[id] = pose;
                _surface.Pose(id, pose);
            }
            // Said again with each picture until it is taken away, for whatever is put up or posed in between would be seen. A page that goes aside is still there.
            if (_closedAt != null && _stage.Gone(_now) && _shown.Values.All(p => p.Alpha <= 0)) _surface.Vanish();
        }
    }
}
