using System;
using System.Collections;
using System.Linq;
using Game.App;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game.UiKit.Tests
{
    /// <summary>
    /// Needs Unity: play mode. A scene on the glass of a certain phone, drawn into a picture and not into a window. First Phone, then
    /// load the scene, then this, and wait three pictures. In the end End, and SafeArea.Phone = null.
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
        private readonly RenderTexture _target;
        private readonly RenderTexture _menu;

        public TestGlass(SceneFrame frame, (string Name, int Width, int Height, int Below, int Above) glass)
        {
            _frame = frame;
            _glass = glass;
            _target = new RenderTexture(glass.Width, glass.Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            _target.Create();
            // An overlay canvas draws only to the window. In front of the camera it draws where the camera draws.
            frame.Camera.targetTexture = _target;
            var canvas = frame.Safe.GetComponentInParent<Canvas>().rootCanvas;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = frame.Camera;
            canvas.planeDistance = 5;
            _ = frame.Menu;
            var panel = UnityEngine.Object.FindObjectsByType<UIDocument>(FindObjectsSortMode.None).Single().panelSettings;
            // Its own picture: Unity draws such a panel before the camera, which would wipe it away again.
            _menu = new RenderTexture(_target.descriptor);
            _menu.Create();
            panel.clearColor = true;
            panel.colorClearValue = Color.black;
            panel.targetTexture = _menu;
        }

        public static void Phone((string Name, int Width, int Height, int Below, int Above) glass) =>
            SafeArea.Phone = () => (new Rect(0, glass.Below, glass.Width, glass.Height - glass.Below - glass.Above), new Vector2Int(glass.Width, glass.Height));

        public IEnumerator Picture(KitSystem system, Action<byte[]> done)
        {
            // One frame that lays out, one that draws what was laid out. Not WaitForEndOfFrame: it never comes with -batchmode.
            for (var i = 0; i < 3; i++) yield return null;
            if (system == KitSystem.Battle) _frame.Camera.Render();
            var before = RenderTexture.active;
            RenderTexture.active = system == KitSystem.Menu ? _menu : _target;
            var copy = new Texture2D(_glass.Width, _glass.Height, TextureFormat.RGB24, false);
            copy.ReadPixels(new Rect(0, 0, _glass.Width, _glass.Height), 0, 0);
            copy.Apply();
            RenderTexture.active = before;
            done(copy.EncodeToPNG());
            UnityEngine.Object.Destroy(copy);
        }

        public void End()
        {
            _frame.Camera.targetTexture = null;
            foreach (var document in UnityEngine.Object.FindObjectsByType<UIDocument>(FindObjectsSortMode.None)) document.panelSettings.targetTexture = null;
            UnityEngine.Object.Destroy(_menu);
            _target.Release();
            UnityEngine.Object.Destroy(_target);
        }
    }
}
