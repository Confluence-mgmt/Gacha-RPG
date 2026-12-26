using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Game.FramePlayer
{
    /// <summary>The sprites of one unit, one for each different frame. Every sprite has its pivot on the ground between the feet.</summary>
    public sealed class UnitPictures : IDisposable
    {
        /// <summary>One pixel of the art is a hundredth of a unit of the scene.</summary>
        public const float PixelsPerUnit = 100;

        private readonly Dictionary<FramePicture, Sprite> _sprites = new Dictionary<FramePicture, Sprite>();

        /// <summary>Throws FormatException when an atlas is not the one that animation.json talks about.</summary>
        public UnitPictures(string unit, UnitArt art)
        {
            Figure = art.ReadFigure(unit);
            foreach (var part in Figure.Parts)
            {
                var atlases = art.Parts.Single(p => p.Set == part.Set.Name).Atlases;
                for (var i = 0; i < part.Set.Atlases.Count; i++)
                {
                    var (file, texture) = (part.Set.Atlases[i], atlases[i]);
                    if (texture.width != file.Width || texture.height != file.Height)
                        throw new FormatException($"{unit}: {file.File} of {part.Set.Name} is {texture.width} x {texture.height}, animation.json says {file.Width} x {file.Height}. A picture of another pack, or Unity made it smaller");
                }
                foreach (var picture in part.Set.Actions.Values.SelectMany(a => a.Pictures).Distinct())
                    _sprites[picture] = Sprite.Create(atlases[picture.Atlas], new Rect(picture.X, picture.Y, picture.Width, picture.Height),
                        new Vector2((float)picture.PivotX, (float)picture.PivotY), PixelsPerUnit, 0, SpriteMeshType.FullRect, Vector4.zero, false);
            }
        }

        public Figure Figure { get; }

        /// <summary>What a part shows on a frame. Frames count from 1.</summary>
        public Sprite SpriteOf(FigurePart part, string action, int frame) => _sprites[part.Set.Actions[action].Pictures[frame - 1]];

        public void Dispose()
        {
            foreach (var sprite in _sprites.Values)
                if (Application.isPlaying) UnityEngine.Object.Destroy(sprite);
                else UnityEngine.Object.DestroyImmediate(sprite);
            _sprites.Clear();
        }
    }
}
