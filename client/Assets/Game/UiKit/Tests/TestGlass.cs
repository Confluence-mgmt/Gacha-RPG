using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Game.App;
using TMPro;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.UIElements;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace Game.UiKit.Tests
{
    /// <summary>
    /// Needs Unity: play mode. A scene on the glass of a certain phone, drawn into a picture and not into a window. First Phone, then
    /// load the scene, then this, and wait three pictures. In the end End, and SafeArea.Phone = null. For the picture of a screen all
    /// this is done by Captures.Of.
    /// </summary>
    public sealed class TestGlass
    {
        public static readonly (string Name, int Width, int Height, int Below, int Above)[] All =
        {
            ("tall", 1080, 2340, 100, 140),
            ("small", 1080, 1920, 24, 48),
            ("tablet", 1440, 1920, 24, 48),
        };

        private readonly (string Name, int Width, int Height, int Below, int Above) _glass;
        private readonly SceneFrame _frame;
        private readonly RenderTexture? _target;
        private readonly RenderTexture? _menu;

        public TestGlass(SceneFrame frame, (string Name, int Width, int Height, int Below, int Above) glass)
        {
#if UNITY_EDITOR
            // Else the editor shows plain cyan for as long as a shader is being made.
            UnityEditor.ShaderUtil.allowAsyncCompilation = false;
#endif
            _frame = frame;
            _glass = glass;
            var canvas = frame.Safe.GetComponentInParent<Canvas>().rootCanvas;
            if (!CanDraw)
            {
                // No picture of any kind can be made then, and Unity says so as an error. A canvas in the world has the size it is given, so
                // everything is laid out as on that phone. The menus get their size from there too: KitScreen.Measure.
                var scale = Mathf.Min(glass.Width / SceneFrame.CanvasSize.x, glass.Height / SceneFrame.CanvasSize.y);
                canvas.renderMode = RenderMode.WorldSpace;
                ((RectTransform)canvas.transform).sizeDelta = new Vector2(glass.Width, glass.Height) / scale;
                _ = frame.Menu;
                return;
            }
            // One sample for each pixel, as in Assets/Settings/Pipeline.asset: Mesa refuses a mix.
            _target = new RenderTexture(glass.Width, glass.Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 1 };
            _target.Create();
            // An overlay canvas draws only to the window. In front of the camera it draws where the camera draws, and over all sprites,
            // whose sorting orders count there too.
            frame.Camera.targetTexture = _target;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = frame.Camera;
            canvas.planeDistance = 5;
            canvas.sortingOrder = short.MaxValue;
            _ = frame.Menu;
            var panel = UnityEngine.Object.FindObjectsByType<UIDocument>(FindObjectsSortMode.None).Single().panelSettings;
            // Its own picture: Unity draws such a panel before the camera, which would wipe it away again. Picture lays it over.
            _menu = new RenderTexture(_target.descriptor);
            _menu.Create();
            panel.clearColor = true;
            panel.colorClearValue = Color.clear;
            panel.targetTexture = _menu;
        }

        /// <summary>False with -nographics.</summary>
        public static bool CanDraw => SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null;

        public static void Phone((string Name, int Width, int Height, int Below, int Above) glass) =>
            SafeArea.Phone = () => (new Rect(0, glass.Below, glass.Width, glass.Height - glass.Below - glass.Above), new Vector2Int(glass.Width, glass.Height));

        // How long these took in this call of Unity. client/ci/unity-tests.sh shows the last line that says so. What no line names is the time between two tests.
        private static double _opening, _settling, _drawing, _packing, _writing;

        /// <summary>Which part of the work the seconds since the last call were, for the line "pictures time".</summary>
        internal static void Count(Stopwatch clock, Part part)
        {
            var seconds = clock.Elapsed.TotalSeconds;
            clock.Restart();
            if (part == Part.Opening) _opening += seconds;
            else if (part == Part.Settling) _settling += seconds;
            else _writing += seconds;
        }

        internal enum Part { Opening, Settling, Writing }

        private byte[]? _field; // what the camera saw last, without the menus

        /// <summary>
        /// The whole screen: figures, uGUI and the menus over them, so the system does not matter. As a PNG file, and only when CanDraw. Laying
        /// the two over each other and packing them needs nothing of Unity's own thread, so it goes on beside the next picture: that is done
        /// when the task is. The caller has waited until everything stands: Captures.Save.
        /// </summary>
        /// <param name="sameField">Since the last picture only words of the menus came or went, and all else stands still. Then the camera would see the very same once more, and is not asked.</param>
        public IEnumerator Picture(Action<Task<byte[]>> done, bool sameField = false)
        {
            if (_target == null || _menu == null) throw new InvalidOperationException("nothing can draw here: ask CanDraw first");
            var clock = Stopwatch.StartNew();
            // One frame that lays out what was changed just now. Not WaitForEndOfFrame: it never comes with -batchmode.
            yield return null;
            var copy = new Texture2D(_glass.Width, _glass.Height, TextureFormat.RGBA32, false);
            if (_field == null || !sameField)
            {
                _frame.Camera.Render();
                _field = Pixels(_target, copy);
            }
            DrawMenus();
            byte[] below = _field, above = Pixels(_menu, copy);
            UnityEngine.Object.Destroy(copy);
            uint width = (uint)_glass.Width, height = (uint)_glass.Height;
            done(Task.Run(() =>
            {
                var all = (byte[])below.Clone(); // the next picture may need it as it is
                CapturePixels.Over(all, above);
                // Safe on any thread, as its page in the script reference says. Texture2D.EncodeToPNG is not.
                return ImageConversion.EncodeArrayToPNG(CapturePixels.WithoutAlpha(all), GraphicsFormat.R8G8B8_SRGB, width, height);
            }));
            _drawing += clock.Elapsed.TotalSeconds;
        }

        /// <summary>The file of a picture. It is a computation without an end of its own to wait for, so two minutes are as good as never.</summary>
        public static byte[] Packed(Task<byte[]> picture)
        {
            var clock = Stopwatch.StartNew();
            if (!picture.Wait(TimeSpan.FromMinutes(2))) throw new TimeoutException("a picture was not packed in two minutes");
            _packing += clock.Elapsed.TotalSeconds;
            return picture.Result;
        }

        /// <summary>Every word that stands in the scene, one in a line, whatever drew it: what a picture says can be looked through.</summary>
        public string Words()
        {
            var menus = _frame.Menu.Query<TextElement>().ToList().Where(t => t.name != MenuLettering.Behind).Select(t => t.text);
            var canvas = UnityEngine.Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.InstanceID).Select(t => t.text)
                .Concat(UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Text>(FindObjectsSortMode.InstanceID).Select(t => t.text));
            return string.Concat(canvas.Concat(menus).Where(t => !string.IsNullOrWhiteSpace(t)).Select(t => t.Replace('\n', ' ') + "\n"));
        }

        public void End()
        {
            if (_target == null || _menu == null) return;
            Debug.Log(FormattableString.Invariant($"pictures time: {_drawing:0} s drawing, {_packing:0} s waiting for the files to be packed, {_opening:0} s opening pages, {_settling:0} s until they stand, {_writing:0} s writing"));
            _frame.Camera.targetTexture = null;
            foreach (var document in UnityEngine.Object.FindObjectsByType<UIDocument>(FindObjectsSortMode.None)) document.panelSettings.targetTexture = null;
            _menu.Release();
            UnityEngine.Object.Destroy(_menu);
            _target.Release();
            UnityEngine.Object.Destroy(_target);
        }

        private static byte[] Pixels(RenderTexture from, Texture2D copy)
        {
            var before = RenderTexture.active;
            RenderTexture.active = from;
            copy.ReadPixels(new Rect(0, 0, from.width, from.height), 0, 0);
            RenderTexture.active = before;
            return copy.GetRawTextureData();
        }

        /// <summary>
        /// In batch mode there is no game view, and what makes Unity draw a panel into a picture is only told to work with one. These two are
        /// what the engine itself calls for that. They have no public name: UIElementsRuntimeUtility.cs in Unity's C# reference of 6000.3.
        /// </summary>
        private static void DrawMenus()
        {
            const BindingFlags Any = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            var engine = typeof(UIDocument).Assembly.GetType("UnityEngine.UIElements.UIElementsRuntimeUtility");
            var repaint = engine?.GetMethod("RepaintPanels", Any, null, new[] { typeof(bool) }, null);
            var render = engine?.GetMethod("RenderOffscreenPanels", Any, null, Type.EmptyTypes, null);
            if (repaint == null || render == null)
            {
                Debug.LogWarning("captures: this Unity has no RepaintPanels or RenderOffscreenPanels any more. The menus may be missing in the pictures: TestGlass.DrawMenus");
                return;
            }
            repaint.Invoke(null, new object[] { true });
            render.Invoke(null, null);
        }
    }
}
