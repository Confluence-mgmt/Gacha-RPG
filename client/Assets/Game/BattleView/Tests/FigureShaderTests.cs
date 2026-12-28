using System.Collections.Generic;
using System.Linq;
using Game.UiKit.Tests;
using NUnit.Framework;
using UnityEngine;

namespace Game.BattleView.Tests
{
    /// <summary>Needs Unity: the shader itself, drawn by the camera. What it should do is worked out in FieldTests, without Unity.</summary>
    public sealed class FigureShaderTests
    {
        private const int Glass = 64, Art = 16;

        private readonly List<Object> _made = new List<Object>();

        [TearDown]
        public void Gone()
        {
            foreach (var one in _made) Object.Destroy(one);
            _made.Clear();
        }

        /// <summary>Stripes of one pixel, red and green, in a texture that Unity would smear.</summary>
        [TestCase(1f)]
        [TestCase(2f)]
        [TestCase(3f)]
        [TestCase(4f / 3)]
        [TestCase(1290f / 540)]
        public void EveryPixelIsEquallyLarge(float size)
        {
            var shader = Resources.Load<Shader>("Figures");
            Assert.IsNotNull(shader, "it lies in Resources, so every build has it");
            Assert.IsTrue(shader.isSupported || !TestGlass.CanDraw, "this device can run it");
            if (!TestGlass.CanDraw) return; // the pictures job draws, it runs these tests with a graphics device

            var row = Draw(shader, size);
            var (first, last) = ((Glass / 2) - (int)(Art / 2 * size), (Glass / 2) + (int)(Art / 2 * size) - 1);
            var pure = 0;
            var widths = new Dictionary<int, int>();
            for (var x = first; x <= last; x++)
            {
                Assert.AreEqual(255, row[x].a, 3f, "{0} at {1}: solid", size, x);
                if (Mathf.Max(row[x].r, row[x].g) > 250 && Mathf.Min(row[x].r, row[x].g) < 5) pure++;
                var stripe = Mathf.FloorToInt((x + .5f - (Glass / 2)) / size);
                widths[stripe] = widths.TryGetValue(stripe, out var before) ? before + 1 : 1;
                if (Mathf.Abs(row[x].r - row[x].g) > 60) Assert.AreEqual((stripe & 1) == 0, row[x].r > row[x].g, "{0} at {1}: the right stripe", size, x);
            }
            Assert.LessOrEqual(widths.Values.Max() - widths.Values.Min(), 1);
            if (size == Mathf.Round(size)) Assert.AreEqual(last - first + 1, pure, "{0}: whole numbers mix nothing", size);
            else Assert.GreaterOrEqual(pure, last - first + 1 - Art, "{0}: only edges are mixed", size);
        }

        private Color32[] Draw(Shader shader, float size)
        {
            var texture = Keep(new Texture2D(Art, Art, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp });
            texture.SetPixels32(Enumerable.Range(0, Art * Art).Select(i => (i & 1) == 0 ? new Color32(255, 0, 0, 255) : new Color32(0, 255, 0, 255)).ToArray());
            texture.Apply(false);
            var far = new Vector3(5_000, 5_000, 0);
            var holder = Keep(new GameObject("Stripes"));
            holder.transform.position = far;
            holder.transform.localScale = new Vector3(size, size, 1);
            var drawn = holder.AddComponent<SpriteRenderer>();
            drawn.sprite = Keep(Sprite.Create(texture, new Rect(0, 0, Art, Art), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect));
            drawn.sharedMaterial = Keep(new Material(shader));

            var target = Keep(new RenderTexture(Glass, Glass, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 1 });
            var eye = Keep(new GameObject("Eye")).AddComponent<Camera>();
            eye.transform.position = far + new Vector3(0, 0, -10);
            eye.orthographic = true;
            eye.orthographicSize = Glass / 2 / 100f; // one pixel of the glass is a hundredth
            eye.clearFlags = CameraClearFlags.SolidColor;
            eye.backgroundColor = Color.clear;
            eye.targetTexture = target;
            eye.Render();

            var before = RenderTexture.active;
            RenderTexture.active = target;
            var copy = Keep(new Texture2D(Glass, Glass, TextureFormat.RGBA32, false));
            copy.ReadPixels(new Rect(0, 0, Glass, Glass), 0, 0);
            RenderTexture.active = before;
            eye.targetTexture = null;
            return copy.GetPixels32().Skip(Glass * Glass / 2).Take(Glass).ToArray();
        }

        private T Keep<T>(T made) where T : Object
        {
            _made.Add(made);
            return made;
        }
    }
}
