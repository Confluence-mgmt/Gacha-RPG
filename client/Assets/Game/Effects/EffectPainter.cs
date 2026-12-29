using System;
using System.Collections.Generic;
using Game.BattleView;
using Game.Motion;
using Game.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Effects
{
    /// <summary>
    /// The thin part that needs Unity: three meshes with one material, so three draw calls however much burns. Their corners are worked out in
    /// <see cref="EffectSheet"/>. The painted pictures come when somebody in the fight has a score sheet.
    /// </summary>
    public sealed class EffectPainter : IDisposable
    {
        // Between the pieces of the impact on the floor (2) and the figures (10), and under its light on a hit (15,000).
        private const int Floor = 3, Air = 14_900;

        private static readonly VertexAttributeDescriptor[] Corner =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.Float32, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.Float32, 2),
        };

        private readonly GameObject _holder;
        private readonly Texture2D _atlas;
        private readonly Material _material;
        private readonly Drawn _under, _between, _over;
        private readonly float[] _colors;
        private readonly EffectShow _show;
        private readonly List<Texture2D> _pages = new List<Texture2D>();
        private MotionScreen? _motion;
        private Texture2D? _lights;
        private bool _hasLooked;

        /// <param name="root">The field: it shakes, and all of this with it.</param>
        /// <param name="atlas">What EffectAtlas.Paint made, beside the main thread.</param>
        public EffectPainter(Transform root, byte[] atlas, Func<Element, Color> colorOf, EffectShow show)
        {
            // First what can be missing: nothing is made yet that would stay behind.
            var shader = Resources.Load<Shader>("Effects");
            if (shader == null) throw new InvalidOperationException("the shader of the effects is not in this build");
            if (atlas.Length != EffectAtlas.Bytes) throw new ArgumentException($"the atlas of the effects has {atlas.Length} bytes instead of {EffectAtlas.Bytes}", nameof(atlas));
            _holder = new GameObject("Effects");
            _holder.transform.SetParent(root, false);
            // Smaller copies of itself, for a shape on somebody small. They are linear numbers and not colors.
            _atlas = new Texture2D(EffectAtlas.Width, EffectAtlas.Height, TextureFormat.RG16, true, true) { name = "Effects", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            _atlas.SetPixelData(atlas, 0);
            _atlas.Apply(true, true);
            _material = new Material(shader) { mainTexture = _atlas };
            var elements = (Element[])Enum.GetValues(typeof(Element));
            _colors = new float[elements.Length * 3];
            foreach (var element in elements)
            {
                var color = colorOf(element).linear;
                (_colors[(int)element * 3], _colors[((int)element * 3) + 1], _colors[((int)element * 3) + 2]) = (color.r, color.g, color.b);
            }
            _show = show;
            _under = new Drawn("Effects under", _holder.transform, _material, show.Under, null, Floor);
            _between = new Drawn("Effects between", _holder.transform, _material, show.Over, true, Floor);
            _over = new Drawn("Effects over", _holder.transform, _material, show.Over, false, Air);
        }

        /// <summary>The effects of somebody without art. Null: none.</summary>
        public static string? StandIn(Element element)
        {
            var file = Resources.Load<TextAsset>("StandInEffects/" + element.ToString().ToLowerInvariant() + "/animation");
            return file == null ? null : file.text;
        }

        /// <summary>Once for each picture, after EffectShow.Draw.</summary>
        public void Paint(FieldLayout layout)
        {
            if (!_hasLooked) LookForPainted();
            _under.Paint(_colors, layout);
            if (_show.Painted is { } painted) _between.Order = Mathf.Clamp(painted.Between, Floor, Air);
            _between.Paint(_colors, layout);
            _over.Paint(_colors, layout);
        }

        /// <summary>
        /// The sheets and the bodies come with the fight, but not from here. As long as nobody has a sheet nothing is loaded. If the pictures are not in this
        /// build, or not as they should be, everybody has the small shapes as before.
        /// </summary>
        private void LookForPainted()
        {
            if (_motion == null) _motion = _holder.GetComponentInParent<MotionScreen>();
            if (_motion == null) { _hasLooked = true; return; }
            if (_motion.Show is not { } show || _motion.Bodies is not { } bodies) return;
            var isAny = false;
            for (var i = 0; i < _show.Fight.Figures.Count && !isAny; i++) isAny = bodies.Of(i) != null;
            if (!isAny) return;
            _hasLooked = true;
            try
            {
                var file = Resources.Load<TextAsset>(PaintedBook.Folder + PaintedBook.FileName);
                if (file == null) throw new InvalidOperationException("the painted effects are not in this build");
                var book = PaintedBook.Read(file.text);
#if !UNITY_EDITOR
                Resources.UnloadAsset(file);
#endif
                for (var i = 0; i < book.PageSizes.Count; i++)
                {
                    var page = Resources.Load<Texture2D>($"{PaintedBook.Folder}{PaintedBook.FileName}_{i}");
                    if (page == null) throw new InvalidOperationException($"atlas {i} of the painted effects is not in this build");
                    _pages.Add(page);
                    _material.SetTexture(Pages[i], page);
                }
                _lights = new Texture2D(PaintedBook.LightSteps, PaintedBook.Lights, TextureFormat.RGBA32, false, false) { name = "Effect lights", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                _lights.SetPixelData(book.PaintLights(), 0);
                _lights.Apply(false, true);
                _material.SetTexture(Lights, _lights);
                _show.Painted = new PaintedShow(_show.Fight, show, bodies, book, _show.Player);
            }
            catch (Exception e) { Debug.LogException(e, _holder); }
        }

        private static readonly int[] Pages = { Shader.PropertyToID("_Page1"), Shader.PropertyToID("_Page2"), Shader.PropertyToID("_Page3"), Shader.PropertyToID("_Page4") };
        private static readonly int Lights = Shader.PropertyToID("_Lights");

        public void Dispose()
        {
            _show.Painted = null;
            _under.Dispose();
            _between.Dispose();
            _over.Dispose();
            if (_holder != null) UnityEngine.Object.Destroy(_holder);
            UnityEngine.Object.Destroy(_material);
            UnityEngine.Object.Destroy(_atlas);
            if (_lights != null) UnityEngine.Object.Destroy(_lights);
#if !UNITY_EDITOR
            // In the editor it is an asset of the project: Game/FramePlayer/README.md.
            foreach (var page in _pages) Resources.UnloadAsset(page);
#endif
            _pages.Clear();
        }

        private sealed class Drawn : IDisposable
        {
            private const MeshUpdateFlags Quick = MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontResetBoneBounds | MeshUpdateFlags.DontNotifyMeshUsers;

            private readonly EffectSheet _sheet;
            private readonly bool? _isBetween;
            private readonly EffectCorner[] _corners;
            private readonly Mesh _mesh;
            private readonly MeshRenderer _renderer;

            /// <param name="isBetween">Only what lies between the figures, or only the rest. Null: all of the sheet.</param>
            public Drawn(string name, Transform holder, Material material, EffectSheet sheet, bool? isBetween, int order)
            {
                (_sheet, _isBetween) = (sheet, isBetween);
                _corners = new EffectCorner[sheet.Most * 4];
                _mesh = new Mesh { name = name };
                _mesh.MarkDynamic();
                _mesh.SetVertexBufferParams(_corners.Length, Corner);
                var indices = new ushort[sheet.Most * 6];
                for (var i = 0; i < sheet.Most; i++)
                {
                    var first = i * 4;
                    (indices[i * 6], indices[(i * 6) + 1], indices[(i * 6) + 2]) = ((ushort)first, (ushort)(first + 1), (ushort)(first + 2));
                    (indices[(i * 6) + 3], indices[(i * 6) + 4], indices[(i * 6) + 5]) = ((ushort)first, (ushort)(first + 2), (ushort)(first + 3));
                }
                _mesh.SetIndexBufferParams(indices.Length, IndexFormat.UInt16);
                _mesh.SetIndexBufferData(indices, 0, 0, indices.Length);
                _mesh.subMeshCount = 1;
                _mesh.SetSubMesh(0, new SubMeshDescriptor(0, 0), Quick);
                // Never worked out anew: it is always in the picture while it is on.
                _mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100);
                var made = new GameObject(name);
                made.transform.SetParent(holder, false);
                made.AddComponent<MeshFilter>().sharedMesh = _mesh;
                _renderer = made.AddComponent<MeshRenderer>();
                _renderer.sharedMaterial = material;
                _renderer.sortingOrder = order;
                _renderer.shadowCastingMode = ShadowCastingMode.Off;
                _renderer.receiveShadows = false;
                _renderer.lightProbeUsage = LightProbeUsage.Off;
                _renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                _renderer.enabled = false;
            }

            public int Order { set { if (_renderer.sortingOrder != value) _renderer.sortingOrder = value; } }

            public void Paint(float[] colors, FieldLayout layout)
            {
                var count = _sheet.Count == 0 ? 0 : _sheet.Write(_corners, colors, layout, _isBetween);
                if (_renderer.enabled != count > 0) _renderer.enabled = count > 0;
                if (count == 0) return;
                _mesh.SetVertexBufferData(_corners, 0, 0, count * 4, 0, Quick);
                _mesh.SetSubMesh(0, new SubMeshDescriptor(0, count * 6), Quick);
            }

            public void Dispose() => UnityEngine.Object.Destroy(_mesh);
        }
    }
}
