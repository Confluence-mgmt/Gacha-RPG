using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Game.App;
using UnityEngine;

namespace Game.UiKit
{
    /// <summary>
    /// One screen made of parts. A feature gives it a layout, listens to Tapped and changes parts by their id. How it looks, how it
    /// moves, where things go on another glass and which of Unity's UI systems draws it is not the feature's business.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class KitScreen : MonoBehaviour
    {
        private readonly Dictionary<string, Element> _elements = new Dictionary<string, Element>();
        private readonly Dictionary<string, Pose> _shown = new Dictionary<string, Pose>();
        private readonly Dictionary<string, (long From, long To, float Since)> _rolling = new Dictionary<string, (long, long, float)>();
        private SceneFrame _frame = null!;
        private ScreenLayout _layout = null!;
        private KitSystem _system;
        private string _look = Look.Plain;
        private Way _way;
        private bool _opened, _left;
        private KitArt? _art;
        private IKitSurface? _surface;
        private Placing _placing = null!;
        private Motion _motion = null!;
        private Stage _stage = null!;
        private (float Width, float Height, float Left, float Top, float SafeWidth, float SafeHeight) _glass;
        private float _now;

        /// <summary>The id of the part that was tapped.</summary>
        public event Action<string>? Tapped;

        /// <summary>A slider was moved: its id and its new value, 0 to 1.</summary>
        public event Action<string, float>? Slid;

        /// <summary>It has left. Open the next screen here.</summary>
        public event Action? Closed;

        /// <summary>While this is on, no time passes here: picture.png and bare.png of a capture show the very same moment.</summary>
        internal bool Frozen { get; set; }

        /// <summary>Milliseconds on the clock of this screen.</summary>
        internal float Now
        {
            get => _now;
            set
            {
                _now = value;
                Show();
            }
        }

        /// <summary>way: how it comes and goes. To go to the next screen, Close this one and Open the other in Closed: this one stands for one more picture, so nothing flickers.</summary>
        public static KitScreen Open(SceneFrame frame, ScreenLayout layout, KitSystem system, Way way = Way.Page, string look = Look.Plain)
        {
            var holder = new GameObject("KitScreen " + layout.Name);
            holder.transform.SetParent(frame.transform, false);
            var screen = holder.AddComponent<KitScreen>();
            screen._frame = frame;
            screen._layout = layout;
            screen._system = system;
            screen._way = way;
            screen._look = look;
            foreach (var e in layout.Elements) screen._elements.Add(e.Id, e.Copy());
            return screen;
        }

        /// <summary>What a part shows now. Change it with Change, so that it is drawn again.</summary>
        public Element Part(string id) => _elements.TryGetValue(id, out var e) ? e.Copy() : throw new KeyNotFoundException(_layout.Name + " has no part " + id);

        /// <summary>Another state, text or value for one part: Change("Start", e => e.State = State.Loading).</summary>
        public void Change(string id, Action<Element> change)
        {
            var e = Part(id);
            change(e);
            _elements[id] = e;
            if (_surface == null) return;
            _stage.Change(e);
            Put(e);
        }

        /// <summary>Counts the words of a part from one number to another (add-on 7.1). It can be tapped all the while.</summary>
        public void Roll(string id, long from, long to) => _rolling[id] = (from, to, _now);

        /// <summary>Another look for the same screen, at once.</summary>
        public void Wear(string look)
        {
            _look = look;
            if (_surface != null) Build();
        }

        /// <summary>It goes within 0.2 s and takes no more taps.</summary>
        public void Close()
        {
            if (_surface != null) _stage.Close(_now);
            else Destroy(gameObject);
        }

        internal void ShowWords(bool on) => _surface!.ShowWords(on);

        /// <summary>For tests: a finger goes down on this part, and comes up again. True when the part answers.</summary>
        internal bool Press(string id) => _stage.Press(id, _now);

        internal void Release(string id) => LetGo(id, true);

        internal bool Ready => _surface != null;

        /// <summary>layout.json of what stands on the screen now. The two pictures are null when nothing could draw them.</summary>
        internal string Describe(byte[]? picture, byte[]? bare) =>
            CaptureFile.Write(_elements.Values.SelectMany(Pieces), _art!.Look, Glass(), _surface!.InkOf, picture, bare);

        private void LateUpdate()
        {
            if (_frame == null) return;
            var glass = Measure();
            if (glass.Width <= 0 || glass.Height <= 0) return; // the canvas has no size before its first frame
            if (_surface == null || glass != _glass)
            {
                _glass = glass;
                Build();
            }
            if (!Frozen) Now = _now + Time.unscaledDeltaTime * 1000;
            if (!_stage.Gone(_now)) return;
            if (_left) Destroy(gameObject);
            else Closed?.Invoke();
            _left = true;
        }

        private void OnDestroy()
        {
            _surface?.Dispose();
            _art?.Dispose();
        }

        private void Build()
        {
            _surface?.Dispose();
            _art?.Dispose();
            _shown.Clear();
            _art = new KitArt(_look);
            _placing = new Placing(Glass(), _layout);
            _motion = new Motion(_art.Look);
            var order = _layout.Elements.Select(e => _elements[e.Id]).ToArray();
            _stage = new Stage(_motion, order, _now, _way, _glass.Width);
            // Only the first time does it open: a turned tablet or another look must not play it again.
            if (_opened) _stage.Settle();
            _opened = true;
            _surface = _system == KitSystem.Menu
                ? new ToolkitSurface(_frame.Menu, _glass.Left, _glass.Top, _glass.Width, _glass.Height, _art)
                : (IKitSurface)new CanvasSurface(_frame.Safe, (RectTransform)_frame.Safe.parent, _art);
            if (order.Any(e => e.At == Placing.List)) _surface.List(_placing.Window, _placing.Window.Height + _placing.ListWay);
            foreach (var e in order)
            {
                Put(e);
                var id = e.Id;
                if (!Parts.CanBeTouched(e)) continue;
                var tap = _art.Look.Size(Parts.Tap);
                _surface.Touch(id, _placing.Rect(e).AtLeast(tap, tap), new Touch(
                    x =>
                    {
                        if (_stage.Press(id, _now)) Slide(id, x);
                    },
                    x => Slide(id, x), inside => LetGo(id, inside)));
            }
            Show();
        }

        private void Put(Element e)
        {
            _surface!.Put(e.Id, _placing.Rect(e), Pieces(e).ToArray(), e.At == Placing.List);
            _shown.Remove(e.Id);
        }

        private IEnumerable<Piece> Pieces(Element e) =>
            Parts.Build(e, _placing.Rect(e), _art!.Look, e.At == Placing.List ? _placing.Window : (Box?)null);

        private void Slide(string id, float x)
        {
            var e = _elements[id];
            if (e.Part != "slider" || !Parts.Answers(e)) return;
            var value = Parts.SliderValue(_placing.Rect(e), x);
            Change(id, c => c.Value = value);
            Slid?.Invoke(id, value);
        }

        private void LetGo(string id, bool inside)
        {
            if (_stage.Release(id, _now, inside)) Tapped?.Invoke(id);
        }

        private void Show()
        {
            if (_surface == null) return;
            foreach (var roll in _rolling.ToArray())
            {
                var (from, to, since) = roll.Value;
                Change(roll.Key, e => e.Text = _motion.Rolled(from, to, _now - since).ToString("N0", CultureInfo.InvariantCulture));
                if (_now - since >= _motion.RollTime(from, to)) _rolling.Remove(roll.Key);
            }
            foreach (var id in _elements.Keys)
            {
                var pose = _stage.PoseOf(id, _now);
                if (_shown.TryGetValue(id, out var before) && before.Equals(pose)) continue;
                _shown[id] = pose;
                _surface.Pose(id, pose);
            }
        }

        private Glass Glass() => new Glass(_glass.Width, _glass.Height, _glass.Top, _glass.Height - _glass.Top - _glass.SafeHeight);

        /// <summary>The size of the whole canvas, and where the safe area lies in it.</summary>
        private (float Width, float Height, float Left, float Top, float SafeWidth, float SafeHeight) Measure()
        {
            var all = ((RectTransform)_frame.Safe.parent).rect;
            var safe = _frame.Safe;
            var corner = safe.localPosition + new Vector3(safe.rect.xMin, safe.rect.yMax);
            return (all.width, all.height, corner.x - all.xMin, all.yMax - corner.y, safe.rect.width, safe.rect.height);
        }
    }
}
