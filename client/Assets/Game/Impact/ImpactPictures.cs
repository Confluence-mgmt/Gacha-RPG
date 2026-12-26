using System;
using System.Linq;
using UnityEngine;

namespace Game.Impact
{
    /// <summary>The textures that <see cref="Painter"/> works out. Each sprite is one unit wide, with its middle in the middle.</summary>
    internal sealed class ImpactPictures : IDisposable
    {
        private readonly Sprite[] _sprites;
        private readonly Texture2D[] _textures;

        public ImpactPictures(byte[][] painted)
        {
            _sprites = new Sprite[painted.Length];
            _textures = new Texture2D[painted.Length];
            for (var i = 0; i < painted.Length; i++)
            {
                var (width, height) = Painter.SizeOf((ImpactPicture)i);
                var texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                texture.SetPixelData(painted[i], 0);
                texture.Apply(false, true);
                _textures[i] = texture;
                _sprites[i] = Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(.5f, .5f), width, 0, SpriteMeshType.FullRect);
            }
            // In the list of shaders that every build takes along (GraphicsSettings), and the 2D renderer draws it without a light.
            Material = new Material(Shader.Find("Sprites/Default"));
        }

        public Material Material { get; }

        public Sprite Of(ImpactPicture picture) => _sprites[(int)picture];

        /// <summary>Beside the main thread.</summary>
        public static byte[][] PaintAll() => ((ImpactPicture[])Enum.GetValues(typeof(ImpactPicture))).Select(Painter.Paint).ToArray();

        public void Dispose()
        {
            foreach (var sprite in _sprites) UnityEngine.Object.Destroy(sprite);
            foreach (var texture in _textures) UnityEngine.Object.Destroy(texture);
            UnityEngine.Object.Destroy(Material);
        }
    }
}
