using System;
using Game.BattleView;
using Game.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Effects
{
    /// <summary>
    /// The thin part that needs Unity: two meshes with one material and one texture, so two draw calls however much burns. Their corners are
    /// worked out in <see cref="EffectSheet"/>.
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
        };

        private readonly GameObject _holder;
        private readonly Texture2D _atlas;
        private readonly Material _material;
        private readonly Drawn _under, _over;
        private readonly float[] _colors;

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
            _under = new Drawn("Effects under", _holder.transform, _material, show.Under, Floor);
            _over = new Drawn("Effects over", _holder.transform, _material, show.Over, Air);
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
            _under.Paint(_colors, layout);
            _over.Paint(_colors, layout);
        }

        public void Dispose()
        {
            _under.Dispose();
            _over.Dispose();
            if (_holder != null) UnityEngine.Object.Destroy(_holder);
            UnityEngine.Object.Destroy(_material);
            UnityEngine.Object.Destroy(_atlas);
        }

        private sealed class Drawn : IDisposable
        {
            private const MeshUpdateFlags Quick = MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontResetBoneBounds | MeshUpdateFlags.DontNotifyMeshUsers;

            private readonly EffectSheet _sheet;
            private readonly EffectCorner[] _corners;
            private readonly Mesh _mesh;
            private readonly MeshRenderer _renderer;

            public Drawn(string name, Transform holder, Material material, EffectSheet sheet, int order)
            {
                _sheet = sheet;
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

            public void Paint(float[] colors, FieldLayout layout)
            {
                var count = _sheet.Count;
                if (_renderer.enabled != count > 0) _renderer.enabled = count > 0;
                if (count == 0) return;
                _sheet.Write(_corners, colors, layout);
                _mesh.SetVertexBufferData(_corners, 0, 0, count * 4, 0, Quick);
                _mesh.SetSubMesh(0, new SubMeshDescriptor(0, count * 6), Quick);
            }

            public void Dispose() => UnityEngine.Object.Destroy(_mesh);
        }
    }
}
