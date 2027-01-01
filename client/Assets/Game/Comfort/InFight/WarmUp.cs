using System;
using System.Collections;
using System.Collections.Generic;
using Game.App;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace Game.Comfort.InFight
{
    /// <summary>
    /// Draws everything of <see cref="WarmUpList"/> once, one thing in each picture, while the card with the name of the stage lies over it. So the phone makes its programs
    /// then and not at the first great attack.
    ///
    /// Drawn for real, and not with ShaderVariantCollection.WarmUp: on Vulkan and Metal that one leaves work behind, unless layout of the corners and target are the very same
    /// (https://docs.unity3d.com/6000.3/Documentation/ScriptReference/ShaderVariantCollection.WarmUpProgressively.html). Drawn by the same kind of renderer into the same
    /// camera they are. Nothing can be seen of it, also without the card: clear, and far smaller than a pixel.
    /// </summary>
    [DisallowMultipleComponent]
    internal sealed class WarmUp : MonoBehaviour
    {
        private const float Tiny = .001f; // of a unit of the camera, which is 100 of the canvas

        /// <summary>As in EffectPainter: WarmUpTests compares the two.</summary>
        private static readonly VertexAttributeDescriptor[] Corner =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.Float32, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.Float32, 2),
        };

        /// <summary>One corner in that layout.</summary>
        private struct Point
        {
            public Vector3 Place;
            public Vector4 Tint, Where;
            public Vector2 Painted;
        }

        private readonly List<UnityEngine.Object> _made = new List<UnityEngine.Object>();

        /// <summary>Held until the scene goes: what nobody holds could be thrown away before the fight asks for it.</summary>
        private readonly List<UnityEngine.Object> _held = new List<UnityEngine.Object>();

        private GameObject? _field, _canvas;

        /// <summary>How many are drawn already. For the test.</summary>
        internal int Drawn { get; private set; }

        internal bool IsDone { get; private set; }

        /// <param name="units">Who fights. Null: nobody knows, so everything is loaded.</param>
        public void Begin(SceneFrame frame, IReadOnlyList<string>? units)
        {
            StartCoroutine(Draw(frame));
            StartCoroutine(Load(units));
        }

        internal static Shader? ShaderOf(in WarmUpItem item) => item.IsUnitys ? Shader.Find(item.Shader) : Resources.Load<Shader>(item.Shader);

        private IEnumerator Draw(SceneFrame frame)
        {
            _field = new GameObject("Warm up");
            _field.transform.SetParent(frame.transform, false);
            _canvas = new GameObject("Warm up", typeof(RectTransform));
            _canvas.transform.SetParent(frame.Background, false);
            // As the canvases of the fight have it, or the layout of the corners would be another one.
            _canvas.AddComponent<Canvas>().additionalShaderChannels = AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.TexCoord2 | AdditionalCanvasShaderChannels.TexCoord3;
            foreach (var item in WarmUpList.All)
            {
                // One that fails costs a stutter later, and no fight.
                try { Put(item); }
                catch (Exception e) { Debug.LogException(e, this); }
                yield return null;
            }
            yield return null; // the last one is drawn now
            Clear();
            IsDone = true;
        }

        private void Put(in WarmUpItem item)
        {
            var shader = ShaderOf(item);
            if (shader == null) throw new InvalidOperationException("the shader is not in this build: " + item.Shader);
            var material = Keep(new Material(shader));
            foreach (var word in item.Words) material.EnableKeyword(word);
            switch (item.As)
            {
                case WarmUpAs.Sprite: PutSprite(material); break;
                case WarmUpAs.Effects: PutEffect(material); break;
                case WarmUpAs.Canvas:
                    PutImage(material, _canvas!.transform);
                    var window = new GameObject("Window", typeof(RectTransform), typeof(RectMask2D));
                    window.transform.SetParent(_canvas.transform, false);
                    PutImage(material, window.transform);
                    break;
                default: throw new InvalidOperationException("nobody draws " + item.As);
            }
            Drawn++;
        }

        private void PutSprite(Material material)
        {
            var drawn = Child("Sprite").AddComponent<SpriteRenderer>();
            drawn.sprite = White();
            drawn.sharedMaterial = material;
            drawn.color = Color.clear;
            drawn.sortingOrder = short.MinValue;
        }

        private Sprite White()
        {
            var white = Texture2D.whiteTexture;
            return Keep(Sprite.Create(white, new Rect(0, 0, white.width, white.height), new Vector2(.5f, .5f), white.width, 0, SpriteMeshType.FullRect));
        }

        private void PutEffect(Material material)
        {
            var mesh = Keep(new Mesh { name = "Warm up" });
            mesh.SetVertexBufferParams(3, Corner);
            var corners = new Point[3]; // no light and no cover
            (corners[1].Place, corners[2].Place) = (Vector3.right, Vector3.up);
            mesh.SetVertexBufferData(corners, 0, 0, corners.Length);
            mesh.SetIndexBufferParams(3, IndexFormat.UInt16);
            mesh.SetIndexBufferData(new ushort[] { 0, 1, 2 }, 0, 0, 3);
            mesh.subMeshCount = 1;
            mesh.SetSubMesh(0, new SubMeshDescriptor(0, 3));
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one);
            var holder = Child("Effect");
            holder.AddComponent<MeshFilter>().sharedMesh = mesh;
            var drawn = holder.AddComponent<MeshRenderer>();
            drawn.sharedMaterial = material;
            drawn.sortingOrder = short.MinValue;
            drawn.shadowCastingMode = ShadowCastingMode.Off;
            drawn.receiveShadows = false;
            drawn.lightProbeUsage = LightProbeUsage.Off;
            drawn.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        private void PutImage(Material material, Transform under)
        {
            var image = new GameObject("Image", typeof(RectTransform)).AddComponent<Image>();
            image.transform.SetParent(under, false);
            image.rectTransform.sizeDelta = Vector2.one * Tiny;
            image.sprite = White();
            image.material = material;
            image.color = Color.clear;
            image.raycastTarget = false;
            image.canvasRenderer.cullTransparentMesh = false; // else a clear one is not drawn at all
        }

        private GameObject Child(string of)
        {
            var child = new GameObject(of);
            child.transform.SetParent(_field!.transform, false);
            child.transform.localScale = Vector3.one * Tiny;
            return child;
        }

        /// <summary>One after the other and beside the game. The fight asks for them in its first moment and then has them at once.</summary>
        private IEnumerator Load(IReadOnlyList<string>? units)
        {
            var isAsked = units == null;
            for (var i = 0; units != null && i < units.Count && !isAsked; i++)
            {
                var sheet = Resources.LoadAsync<TextAsset>(WarmUpList.SheetOf(units[i]));
                yield return sheet;
                isAsked = sheet.asset != null;
            }
            if (!isAsked) yield break;
            foreach (var name in WarmUpList.Pictures)
            {
                var picture = Resources.LoadAsync<Texture2D>(name);
                yield return picture;
                if (picture.asset != null) _held.Add(picture.asset);
            }
        }

        private T Keep<T>(T made) where T : UnityEngine.Object
        {
            _made.Add(made);
            return made;
        }

        private void Clear()
        {
            if (_field != null) Destroy(_field);
            if (_canvas != null) Destroy(_canvas);
            foreach (var one in _made) Destroy(one);
            _made.Clear();
        }

        private void OnDestroy() => Clear();
    }
}
