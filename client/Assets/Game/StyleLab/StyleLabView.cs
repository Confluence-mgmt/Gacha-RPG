using Game.App;
using UnityEngine;

namespace Game.StyleLab
{
    /// <summary>
    /// Shows one of the six screens and changes it: the menu button of Home and the pause button of Battle open the choice.
    /// Home is made with UI Toolkit, Battle with uGUI (C5).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class StyleLabView : MonoBehaviour
    {
        private SceneFrame _frame = null!;
        private LabArt? _art;
        private LabStage? _stage;
        private LabStage? _chooser;
        private Placing _placing = null!;
        private (float Width, float Height, float Left, float Top) _glass;
        private float _now;
        private bool _stale;

        public string Direction { get; private set; } = "";
        public string Screen { get; private set; } = "";

        /// <summary>While this is on, no time passes here: picture.png and bare.png show the very same moment.</summary>
        public bool Frozen { get; set; }

        /// <summary>Milliseconds on the clock of this view. A capture puts it where it wants.</summary>
        public float Now
        {
            get => _now;
            set
            {
                _now = value;
                _stage?.Show(value);
                _chooser?.Show(value);
            }
        }

        public void Open(SceneFrame frame, string direction, string screen)
        {
            _frame = frame;
            Direction = direction;
            Screen = screen;
            _stale = true;
        }

        /// <summary>Builds what is asked for now, not at the end of the frame.</summary>
        public void Build()
        {
            _stale = false;
            _glass = Glass();
            Clear();
            _art = new LabArt(Direction);
            _placing = new Placing(Screen, _glass.Width, _glass.Height, _glass.Top);
            _stage = Stage(LabArt.Layout(Screen), _placing, Tapped);
            _stage.Show(_now);
        }

        /// <summary>A finger on this button, and off it again.</summary>
        public void Press(string id) => _stage!.Press(id);

        public void Release(string id) => _stage!.Release(id);

        internal void ShowWords(bool on) => _stage!.ShowWords(on);

        /// <summary>layout.json of what stands on the screen now. The two pictures are null when nothing could draw them.</summary>
        internal string Describe(byte[]? picture, byte[]? bare)
        {
            var bottom = _frame.Safe.rect.height;
            return CaptureFile.Write(_placing, _stage!.Layout, _art!.Tokens, _art.Roles, _glass.Width, _glass.Height,
                new Box(_glass.Left, _glass.Top, _frame.Safe.rect.width, bottom), _stage.InkOf, picture, bare);
        }

        private void LateUpdate()
        {
            if (_frame == null) return;
            var glass = Glass();
            if (glass.Width <= 0 || glass.Height <= 0) return; // the canvas has no size before its first frame
            if (_stale || glass != _glass) Build();
            if (!Frozen) Now = _now + Time.unscaledDeltaTime * 1000;
        }

        private void OnDestroy() => Clear();

        private void Clear()
        {
            _chooser?.Dispose();
            _chooser = null;
            _stage?.Dispose();
            _stage = null;
            _art?.Dispose();
            _art = null;
        }

        private LabStage Stage(ScreenLayout layout, Placing placing, System.Action<string> tapped)
        {
            ILabSurface surface = Screen == "home"
                ? new ToolkitSurface(_frame.Menu, _glass.Left, _glass.Top, _glass.Width, _glass.Height)
                : (ILabSurface)new CanvasSurface(_frame.Safe, (RectTransform)_frame.Safe.parent);
            return new LabStage(surface, layout, _art!, placing, _glass.Height, tapped);
        }

        private void Tapped(string id)
        {
            if (id != "Top/Menu" && id != "Pause") return;
            if (_chooser != null) return;
            _chooser = Stage(LabArt.Layout("chooser"), new Placing("chooser", _glass.Width, _glass.Height), Chosen);
        }

        private void Chosen(string id)
        {
            if (id.StartsWith("Look ", System.StringComparison.Ordinal)) Open(_frame, id.Substring(5), Screen);
            else if (id.StartsWith("Screen ", System.StringComparison.Ordinal)) Open(_frame, Direction, id.Substring(7));
            else
            {
                _chooser?.Dispose();
                _chooser = null;
            }
        }

        /// <summary>The size of the whole canvas, and how far the safe area starts from its left and its top.</summary>
        private (float Width, float Height, float Left, float Top) Glass()
        {
            var all = ((RectTransform)_frame.Safe.parent).rect;
            var safe = _frame.Safe;
            var corner = safe.localPosition + new Vector3(safe.rect.xMin, safe.rect.yMax);
            return (all.width, all.height, corner.x - all.xMin, all.yMax - corner.y);
        }
    }
}
