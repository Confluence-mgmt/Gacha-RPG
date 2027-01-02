using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.App;
using Game.BattleView;
using Game.Comfort;
using Game.Effects;
using Game.Impact;
using Game.Motion;
using Game.UiKit;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UIElements;
using Element = Game.Sim.Element;

namespace Game.SummonScreens
{
    /// <summary>
    /// A hero with score sheets on the stage of a banner. <see cref="StageFight"/> decides everything, this only draws it: far beside the scene, where no other camera looks, before a camera of its
    /// own whose picture fills the ground of the stage. So it has the shaders of the battle, and its light adds up as there. What the menus show lies over it, as ever.
    /// Only one is kept, so at most one hero's pictures are in memory. They go with <see cref="Free"/>.
    /// </summary>
    internal sealed class StageGlass : IStageFigure
    {
        private static readonly Vector3 Far = new Vector3(5_000, -5_000, 0);

        /// <summary>Who could not be shown, for as long as the app runs. He has his painting.</summary>
        private static readonly HashSet<string> Broken = new HashSet<string>(StringComparer.Ordinal);
        private static readonly Dictionary<string, bool> Known = new Dictionary<string, bool>(StringComparer.Ordinal);
        private static Task<(byte[] Atlas, byte[][] Pieces)>? _painted;
        private static StageGlass? _kept;

        private readonly string _unit;
        private readonly VisualElement _picture = new VisualElement { name = "The fight on the stage", pickingMode = PickingMode.Ignore };
        private StageFight? _fight;
        private StagePainter? _painter;
        private Camera? _eye;
        private RenderTexture? _glass;
        private bool _gone;
        private float _wide; // what of the stage the glass shows

        private StageGlass(string unit)
        {
            _unit = unit;
            var s = _picture.style;
            (s.position, s.left, s.top, s.right, s.bottom) = (Position.Absolute, 0, 0, 0, 0);
            Load();
        }

        /// <summary>Without a graphics device (-nographics, in the tests) nobody plays: Unity itself breaks off when a camera draws into a picture that does not exist.</summary>
        public static bool Has(string unit)
        {
            if (Broken.Contains(unit) || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return false;
            if (!Known.TryGetValue(unit, out var has)) Known[unit] = has = Resources.Load<TextAsset>("Motion/" + unit + "/motion") != null;
            return has;
        }

        public static IStageFigure? Of(string unit)
        {
            if (!Has(unit)) return null;
            if (_kept?._unit == unit) return _kept;
            Free();
            return _kept = new StageGlass(unit);
        }

        /// <summary>The menus are left, or somebody else comes.</summary>
        public static void Free()
        {
            _kept?.Drop();
            _kept = null;
        }

        public bool IsReady => _painter != null;
        public bool IsSeen { get; private set; }

        public bool Play(string action, bool atOnce)
        {
            if (_fight == null || !_fight.Play(action, atOnce)) return false; // Draw may have dropped it
            _fight.Prepare();
            return true;
        }

        public bool Advance(double seconds)
        {
            (_fight!.Show.ReducedFlashes, _fight.Show.ReducedShake) = (GameComfort.Settings.ReducedFlashes, GameComfort.Settings.ReducedShake);
            _fight.Bodies.ReducedFlashes = GameComfort.Settings.ReducedFlashes;
            return _fight.Advance((float)seconds);
        }

        public void Draw(string ground)
        {
            if (_picture.panel == null || _picture.parent?.name != ground)
            {
                // The page was built anew, or this is its first frame.
                var frame = UnityEngine.Object.FindFirstObjectByType<SceneFrame>();
                var on = frame == null ? null : frame.Menu.Q(ground);
                if (on == null) return;
                on.Add(_picture);
            }
            var size = _picture.parent!.layout.size;
            if (!(size.x >= 1) || !(size.y >= 1)) return; // not laid out yet, and then it is no number
            if (!Fit(Mathf.RoundToInt(size.x), Mathf.RoundToInt(size.y)))
            {
                Break(new InvalidOperationException("no room for the picture of the stage"));
                return;
            }
            _painter!.Paint();
            _eye!.Render();
            IsSeen = _fight!.Bodies.Of(0)?.Picture != null;
        }

        public void Hide()
        {
            _picture.RemoveFromHierarchy();
            IsSeen = false;
        }

        private async void Load()
        {
            try
            {
                // The shapes are the same for everybody and take a second of a processor: once, beside the main thread.
                if (_painted == null || _painted.IsFaulted) _painted = Task.Run(() => (EffectAtlas.Paint(), ((ImpactPicture[])Enum.GetValues(typeof(ImpactPicture))).Select(Painter.Paint).ToArray()));
                var config = await GameConfigText.LoadAsync();
                var painted = await _painted;
                if (_gone) return;
                var place = "Motion/" + _unit + "/";
                var sheets = MotionSheets.Read(Text(place + "motion"), _unit);
                var parts = MotionParts.Read(Text(place + "motion_parts"), sheets, _unit);
                var book = PaintedBook.Read(Text(PaintedBook.Folder + PaintedBook.FileName));
                // Only the main thread may ask Unity for a file, and the next stage is set up beside it.
                var standIns = ((Element[])Enum.GetValues(typeof(Element))).ToDictionary(e => e, EffectPainter.StandIn);
                _fight = StageFight.Of(config, _unit, sheets, book, e => standIns[e], text => Debug.LogWarning("Stage: " + text)) ?? throw new InvalidOperationException("this config has no fight for the stage");
                var root = new GameObject("Stage of a banner").transform;
                root.position = Far;
                UnityEngine.Object.DontDestroyOnLoad(root.gameObject);
                _eye = new GameObject("Eye of the stage").AddComponent<Camera>();
                _eye.transform.SetParent(root, false);
                _eye.orthographic = true;
                _eye.clearFlags = CameraClearFlags.SolidColor;
                _eye.backgroundColor = KitArt.OfASheet(0, 1);
                _eye.enabled = false; // it draws when it is asked, and not with every picture of the phone
                _painter = new StagePainter(root, _fight, parts, place, book, painted.Atlas, painted.Pieces);
            }
            catch (Exception e)
            {
                Break(e);
            }

            static string Text(string name) => Resources.Load<TextAsset>(name) is { } file && file != null ? file.text : throw new FormatException(name + " is missing");
        }

        /// <summary>The page looks at Has with every picture, so the painting comes instead.</summary>
        private void Break(Exception why)
        {
            Debug.LogException(why);
            Broken.Add(_unit);
            Drop();
        }

        /// <summary>
        /// A unit of the canvas is one pixel: the art has two for each of its own. A taller phone sees more sky, a tablet more to both sides.
        /// Asked before each picture: a phone can lose it while the app is in the background. False: it is not there and cannot be made, and no camera may draw into it.
        /// </summary>
        private bool Fit(int width, int height)
        {
            // On a phone the ground reaches past both sides of the glass. He has to stand where one sees him.
            var all = _picture.panel.visualTree.layout.width;
            var wide = all >= StageFight.Wide ? Mathf.Min(all, width) : StageFight.Wide;
            if (_glass == null || _glass.width != width || _glass.height != height || _wide != wide)
            {
                _wide = wide;
                if (_fight!.Fit(wide, height)) _painter!.Fit();
                DropGlass();
                _glass = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "Stage of a banner", antiAliasing = 1 };
                var layout = _fight.Layout;
                _eye!.targetTexture = _glass;
                _eye.orthographicSize = height / 2f / StagePainter.PixelsPerUnit;
                _eye.transform.localPosition = new Vector3(0, ((layout.Height / 2) - layout.FieldHeight - StageFight.BehindTheButtons + (height / 2f)) / StagePainter.PixelsPerUnit, -10);
                _picture.style.backgroundImage = Background.FromRenderTexture(_glass);
            }
            return _glass.IsCreated() || _glass.Create();
        }

        private void DropGlass()
        {
            _picture.style.backgroundImage = StyleKeyword.None;
            if (_eye != null) _eye.targetTexture = null;
            if (_glass == null) return;
            _glass.Release();
            UnityEngine.Object.Destroy(_glass);
            _glass = null;
        }

        private void Drop()
        {
            _gone = true;
            Hide();
            DropGlass();
            _painter?.Dispose();
            _painter = null;
            _fight?.Stop();
            _fight = null;
            if (_eye != null) UnityEngine.Object.Destroy(_eye.transform.parent.gameObject);
            _eye = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Forget()
        {
            (_kept, _painted) = (null, null);
            Broken.Clear();
            Known.Clear();
        }
    }
}
