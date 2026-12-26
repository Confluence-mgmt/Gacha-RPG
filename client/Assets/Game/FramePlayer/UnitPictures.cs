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
        private readonly List<FigureView> _views = new List<FigureView>();
        private bool _gone;

        /// <summary>Throws FormatException when an atlas is not the one that animation.json talks about.</summary>
        public UnitPictures(string unit, UnitArt art)
        {
            Figure = art.ReadFigure(unit);
            foreach (var part in Figure.Parts)
            {
                var atlases = art.Parts.Single(p => p.Set == part.Set.Name).Atlases;
                for (var i = 0; i < part.Set.Atlases.Count; i++)
                    if (part.Set.Atlases[i].Fault(atlases[i].width, atlases[i].height) is { } fault) throw new FormatException($"{unit}, {part.Set.Name}: {fault}");
                foreach (var picture in part.Set.Actions.Values.SelectMany(a => a.Pictures).Distinct())
                    _sprites[picture] = Sprite.Create(atlases[picture.Atlas], new Rect(picture.X, picture.Y, picture.Width, picture.Height),
                        new Vector2((float)picture.PivotX, (float)picture.PivotY), PixelsPerUnit, 0, SpriteMeshType.FullRect, Vector4.zero, false);
            }
        }

        public Figure Figure { get; }

        /// <summary>
        /// What a part shows on a frame. Frames count from 1. Null after Dispose, so that a figure that still lives shows nothing and
        /// goes on. An action or a frame that is not there throws, before and after.
        /// </summary>
        public Sprite? SpriteOf(FigurePart part, string action, int frame)
        {
            var picture = part.Set.Actions[action].Pictures[frame - 1];
            return _gone ? null : _sprites[picture];
        }

        /// <summary>Every figure that shows these pictures says so, and says when it goes.</summary>
        internal void Add(FigureView view) => _views.Add(view);

        internal void Remove(FigureView view) => _views.Remove(view);

        /// <summary>
        /// Nobody holds a sprite when it goes: first the figures are emptied, then the sprites are destroyed, at once, and only then
        /// may the atlases go (UnitLibrary.Clear).
        /// </summary>
        public void Dispose()
        {
            _gone = true;
            foreach (var view in _views) view.Empty();
            _views.Clear();
            foreach (var sprite in _sprites.Values) UnityEngine.Object.DestroyImmediate(sprite);
            _sprites.Clear();
        }
    }
}
