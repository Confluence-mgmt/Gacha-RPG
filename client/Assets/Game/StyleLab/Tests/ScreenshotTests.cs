using System.Collections;
using System.IO;
using System.Linq;
using Game.App;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Game.StyleLab.Tests
{
    /// <summary>
    /// Needs Unity: play mode. Puts up both screens in all three looks on three kinds of glass and writes them down for tools/ui,
    /// into client/Build/captures. On a machine that cannot draw (-nographics) it still proves that they are built and where
    /// everything is, and writes layout.json alone.
    /// </summary>
    public sealed class ScreenshotTests
    {
        internal static readonly (string Name, int Width, int Height, int Below, int Above)[] Glasses =
        {
            ("tall", 1080, 2340, 100, 140),
            ("small", 1080, 1920, 24, 48),
            ("tablet", 1440, 1920, 24, 48),
        };

        internal static readonly string[] Directions = { "a", "b", "c" };
        internal static readonly string[] Screens = { "home", "battle" };

        internal static bool CanDraw => SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null;

        [TearDown]
        public void RealPhoneAgain() => SafeArea.Phone = null;

        [UnityTest]
        public IEnumerator StyleLab([ValueSource(nameof(Directions))] string direction, [ValueSource(nameof(Screens))] string screen)
        {
            foreach (var glass in Glasses)
            {
                var lab = new Lab(glass);
                yield return lab.Start(direction, screen);
                var layout = JObject.Parse(lab.View.Describe(null, null));
                Assert.AreEqual(glass.Width, (float)layout["canvas"]![0]!, 1f, glass.Name);
                Assert.AreEqual(glass.Height, (float)layout["canvas"]![1]!, 1f, glass.Name);
                Assert.That(layout["elements"]!.Count(), Is.GreaterThan(50));
                foreach (var word in layout["elements"]!.Where(e => (string)e["kind"]! == "text"))
                    Assert.IsNotEmpty(word["lines"]!, "no ink: " + word["id"]);

                var folder = Path.Combine("Build", "captures", direction + "-" + screen, glass.Name + "-normal");
                Directory.CreateDirectory(folder);
                byte[]? picture = null, bare = null;
                if (CanDraw)
                {
                    lab.View.Frozen = true;
                    lab.View.Now = 750;
                    yield return lab.Picture(p => picture = p);
                    lab.View.ShowWords(false);
                    yield return lab.Picture(p => bare = p);
                    lab.View.ShowWords(true);
                    CollectionAssert.AreNotEqual(picture, bare, "the words did not go");
                    File.WriteAllBytes(Path.Combine(folder, "picture.png"), picture!);
                    File.WriteAllBytes(Path.Combine(folder, "bare.png"), bare!);
                }
                File.WriteAllText(Path.Combine(folder, "layout.json"), lab.View.Describe(picture, bare));
                lab.Close();
            }
        }

        [UnityTest]
        public IEnumerator EveryButtonAnswers()
        {
            var lab = new Lab(Glasses[0]);
            yield return lab.Start("a", "home");
            lab.View.Frozen = true;
            lab.View.Now = 1000;
            lab.View.Press("Play");
            lab.View.Now = 1100;
            lab.View.Release("Play");
            lab.View.Now = 1250;
            var play = lab.Frame.Menu.Q<VisualElement>("Play");
            Assert.That(Mathf.Abs(play.style.rotate.value.angle.value), Is.GreaterThan(.5f), "the bell does not swing");
            lab.View.Now = 3000;
            Assert.AreEqual(0f, play.style.rotate.value.angle.value, .001f, "the bell never comes to rest");
            lab.Close();
        }

        /// <summary>The lab scene, drawn into a picture of the size of a phone and not into a window.</summary>
        internal sealed class Lab
        {
            private readonly (string Name, int Width, int Height, int Below, int Above) _glass;
            private RenderTexture _target = null!;
            private RenderTexture? _menu;

            public Lab((string, int, int, int, int) glass) => _glass = glass;

            public StyleLabView View { get; private set; } = null!;
            public SceneFrame Frame { get; private set; } = null!;

            public IEnumerator Start(string direction, string screen)
            {
                SafeArea.Phone = () => (new Rect(0, _glass.Below, _glass.Width, _glass.Height - _glass.Below - _glass.Above), new Vector2Int(_glass.Width, _glass.Height));
                yield return SceneManager.LoadSceneAsync(SceneNames.ArtLab, LoadSceneMode.Single);
                yield return null;
                Frame = Object.FindObjectsByType<SceneFrame>(FindObjectsSortMode.None).Single();
                View = Object.FindObjectsByType<StyleLabView>(FindObjectsSortMode.None).Single();
                _target = new RenderTexture(_glass.Width, _glass.Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                _target.Create();
                // An overlay canvas draws only to the window. In front of the camera it draws where the camera draws.
                Frame.Camera.targetTexture = _target;
                var canvas = Frame.Safe.GetComponentInParent<Canvas>().rootCanvas;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = Frame.Camera;
                canvas.planeDistance = 5;
                if (screen == "home")
                {
                    _ = Frame.Menu;
                    var panel = Object.FindObjectsByType<UIDocument>(FindObjectsSortMode.None).Single().panelSettings;
                    // Its own picture: Unity draws such a panel before the camera, which would wipe it away again.
                    _menu = new RenderTexture(_target.descriptor);
                    _menu.Create();
                    panel.clearColor = true;
                    panel.colorClearValue = Color.black;
                    panel.targetTexture = _menu;
                }
                View.Open(Frame, direction, screen);
                for (var i = 0; i < 4; i++) yield return null;
            }

            public IEnumerator Picture(System.Action<byte[]> done)
            {
                // Two frames: one that lays out, one that draws what was laid out.
                yield return null;
                yield return null;
                yield return new WaitForEndOfFrame();
                var before = RenderTexture.active;
                RenderTexture.active = _menu != null ? _menu : _target;
                var copy = new Texture2D(_glass.Width, _glass.Height, TextureFormat.RGB24, false);
                copy.ReadPixels(new Rect(0, 0, _glass.Width, _glass.Height), 0, 0);
                copy.Apply();
                RenderTexture.active = before;
                done(copy.EncodeToPNG());
                Object.Destroy(copy);
            }

            public void Close()
            {
                Frame.Camera.targetTexture = null;
                foreach (var document in Object.FindObjectsByType<UIDocument>(FindObjectsSortMode.None)) document.panelSettings.targetTexture = null;
                if (_menu != null) Object.Destroy(_menu);
                _target.Release();
                Object.Destroy(_target);
            }
        }
    }
}
