using System;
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
        private SceneFrame _frame = null!;
        private LiveScreen _live = null!;
        private KitSystem _system;
        private int _layer;
        private string _look = Look.Plain;
        private string? _worn;
        private (float Letters, bool Shapes) _comfort = (1, false);
        private KitArt _art = null!;
        private IKitSurface _surface = null!;
        private (float Width, float Height, float Left, float Top, float SafeWidth, float SafeHeight) _glass;

        /// <summary>
        /// How large this player wants all words (Look.LetterScale), and whether the shape of an element stands beside its color. Asked with every
        /// picture, so a screen changes while it stands there. MenuPages says where it is set: the kit knows no settings.
        /// </summary>
        public static Func<float> LetterScale { get; set; } = () => 1;
        public static Func<bool> ElementShapes { get; set; } = () => false;

        /// <summary>The id of the part that was tapped.</summary>
        public event Action<string>? Tapped;

        /// <summary>A slider was moved: its id and its new value, 0 to 1.</summary>
        public event Action<string, float>? Slid;

        /// <summary>A finger went to the side over parts with a swipe: its name, and 1 for the next page or -1 for the one before.</summary>
        public event Action<string, int>? Swiped;

        /// <summary>It has left. Open the next screen here.</summary>
        public event Action? Closed;

        /// <summary>While this is on, no time passes here: picture.png and bare.png of a capture show the very same moment.</summary>
        internal bool Frozen { get; set; }

        /// <summary>For captures: the menus lie over the battle.</summary>
        internal KitSystem DrawnBy => _system;

        /// <summary>Milliseconds on the clock of this screen.</summary>
        internal float Now
        {
            get => _live.Now;
            set => _live.Now = value;
        }

        /// <summary>layer: of the menus, a later one lies over an earlier one whenever it was opened. way: how it comes and goes. To go to the next screen, Close this one and Open the other in Closed: this one stands for one more picture, so nothing flickers.</summary>
        public static KitScreen Open(SceneFrame frame, ScreenLayout layout, KitSystem system, Way way = Way.Page, string look = Look.Plain, int layer = 0)
        {
            if (system == KitSystem.Menu) ToolkitSurface.WithoutGraphics(frame.Menu);
            var holder = new GameObject("KitScreen " + layout.Name);
            holder.transform.SetParent(frame.transform, false);
            var screen = holder.AddComponent<KitScreen>();
            screen._frame = frame;
            screen._system = system;
            screen._look = look;
            screen._layer = layer;
            screen._live = new LiveScreen(layout, way);
            screen._live.Tapped += id => screen.Tapped?.Invoke(id);
            screen._live.Slid += (id, value) => screen.Slid?.Invoke(id, value);
            screen._live.Swiped += (name, step) => screen.Swiped?.Invoke(name, step);
            screen._live.Closed += () => screen.Closed?.Invoke();
            return screen;
        }

        /// <summary>What a part shows now. Change it with Change, so that it is drawn again.</summary>
        public Element Part(string id) => _live.Part(id);

        /// <summary>Another state, text or value for one part: Change("Start", e => e.State = State.Loading).</summary>
        public void Change(string id, Action<Element> change) => _live.Change(id, change);

        /// <summary>How far a finger has pushed the list up. Give it to the same screen when it is opened again.</summary>
        public float ListAt
        {
            get => _live.ListAt;
            set => _live.ListAt = value;
        }

        /// <summary>Counts the words of a part from one number to another (add-on 7.1). It can be tapped all the while.</summary>
        public void Roll(string id, long from, long to) => _live.Roll(id, from, to);

        /// <summary>Another look for the same screen, at once.</summary>
        public void Wear(string look)
        {
            _look = look;
            if (_live.Built) Build();
        }

        /// <summary>It goes within 0.2 s and takes no more taps. In the end it always says Closed.</summary>
        /// <param name="letsThrough">Fingers go to what lies behind it from now on. Not where a second tap would do harm there: a page over buttons swallows it.</param>
        public void Close(bool letsThrough = false) => _live.Close(letsThrough);

        /// <summary>The same page stands there anew, and every finger that is down goes along. LiveScreen says how.</summary>
        public void HandTo(KitScreen next) => _live.HandTo(next._live);

        internal void ShowWords(bool on) => _surface.ShowWords(on);

        /// <summary>For tests: a finger goes down on this part, and comes up again. True when the part answers.</summary>
        internal bool Press(string id) => _live.Press(id);

        /// <summary>For tests: what stands on it, and which layer it is.</summary>
        internal System.Collections.Generic.IEnumerable<Element> Parts => _live.Elements;
        internal int Layer => _layer;

        internal void Release(string id) => _live.LetGo(id, true);

        /// <summary>LiveScreen says what it is.</summary>
        public System.Func<string, Touching, bool>? MayPress { set => _live.MayPress = value; }

        public bool Ready => _live.Built;

        /// <summary>layout.json of what stands on the screen now. Only the sums of its two pictures are missing: CaptureFile.Sums.</summary>
        internal string Describe() => CaptureFile.Write(_live.Pieces, _art.Look, Glass(), _surface.InkOf, null, null);

#if GAME_ROBOT || UNITY_EDITOR
        internal System.Collections.Generic.IEnumerable<(string Id, Box At, bool IsDull)> Ways() => _live.Ways();

        internal string Name => _live.Name;
#endif

        private void LateUpdate()
        {
            if (_frame == null) return;
            if (_live.Over())
            {
                Destroy(gameObject);
                return;
            }
            var glass = Measure();
            if (glass.Width <= 0 || glass.Height <= 0) return; // the canvas has no size before its first frame
            // The player can change these while this screen stands there.
            var comfort = (LetterScale(), ElementShapes());
            if (!_live.Built || glass != _glass || comfort != _comfort)
            {
                (_glass, _comfort) = (glass, comfort);
                Build();
            }
            if (!Frozen) Now += GameTime.Delta * 1000;
        }

        private void OnDestroy()
        {
            _live?.Dispose();
            if (_worn != null) KitArt.All.Return(_worn);
        }

        private void Build()
        {
            var before = _worn;
            _art = KitArt.All.Rent(_look);
            _worn = _look;
            _surface = _system == KitSystem.Menu
                ? new ToolkitSurface(_frame.Menu, _glass.Left, _glass.Top, _glass.Width, _glass.Height, _art, _layer)
                : (IKitSurface)new CanvasSurface(_frame.Safe, (RectTransform)_frame.Safe.parent, _art);
            var look = _comfort.Letters > 1 ? _art.Look.WithLetters(_comfort.Letters, _art.Width) : _art.Look;
            _live.Build(_surface, _comfort.Shapes ? look.WithShapes() : look, Glass());
            if (before != null) KitArt.All.Return(before); // after the new one is there: the same look is not made again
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
