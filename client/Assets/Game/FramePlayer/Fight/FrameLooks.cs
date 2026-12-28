using System;
using Game.BattleView;
using Game.UiKit;
using UnityEngine;
using Fighter = Game.BattleView.Figure;

namespace Game.FramePlayer.InFight
{
    /// <summary>Gives everybody who has an animation.json a body out of it.</summary>
    internal sealed class FrameLooks : IFigureLooks
    {
        public IFigureLook? Make(Fighter figure, Transform holder)
        {
            try { return UnitLibrary.Load(figure.Id) is { } pictures ? new FrameLook(pictures, figure, holder) : null; }
            catch (FormatException e)
            {
                Debug.LogException(e); // he stays a plain shape
                return null;
            }
        }
    }

    /// <summary>One hero: his picture and a shadow, under the holder that BattleStage puts at his place. What he shows when is said by <see cref="FighterFrames"/>.</summary>
    internal sealed class FrameLook : IFigureLook, IOwnShadow
    {
        private const int DotSize = 64, UnderAll = 0;

        /// <summary>He who is down is darker than all who stand.</summary>
        private static readonly Color Down = KitArt.OfASheet(0x9E99B3, 1);

        // Of the canvas, as wide as the stage draws those of the others.
        private const float ShadowWide = 1.1f, ShadowFlat = .3f, ShadowDark = .35f, HighUp = 120;

        private static readonly Color Usual = KitArt.OfASheet(0xFFFFFF, 1);
        private static Sprite? _dot;
        private static Material? _plain;

        private readonly UnitPictures _pictures;
        private readonly FighterFrames _frames;
        private readonly Fighter _figure;
        private readonly Transform _holder;
        private readonly SpriteRenderer _body, _shadow;
        private readonly float _wide;

        public FrameLook(UnitPictures pictures, Fighter figure, Transform holder)
        {
            (_pictures, _frames, _figure, _holder) = (pictures, new FighterFrames(pictures.Figure, figure), figure, holder);
            _wide = figure.Body.Rows * .62f;
            _shadow = Put("Shadow");
            _shadow.sprite = Dot();
            _shadow.sortingOrder = UnderAll;
            _body = Put("Body"); // the last one: StruckPainter takes it for him
        }

        public void Show(in FigureShot shot)
        {
            if (_shadow.sharedMaterial != Plain) _shadow.sharedMaterial = Plain; // BattleStage gives all under the holder the material of the figures
            _frames.Show(shot.Pose, shot.Ticks, shot.IsHelpless);
            _body.sprite = _pictures.SpriteOf(_pictures.Figure.Parts[0], _frames.Action.Name, _frames.Frame);
            _body.sortingOrder = shot.Order;
            var color = _frames.IsDown ? Down : Usual;
            color.a = shot.Opacity;
            _body.color = color;

            float x = (float)_frames.Feet.X, up = (float)_frames.Feet.Y;
            // Numbers, bars and effects go with him.
            _figure.Drawn = x * _holder.localScale.x;
            _shadow.transform.localPosition = new Vector3(x + (float)_frames.Shade, 0, 0) / UnitPictures.PixelsPerUnit;
            var size = _wide * ShadowWide * (1 - Math.Min(.5f, up / HighUp)) / UnitPictures.PixelsPerUnit;
            _shadow.transform.localScale = new Vector3(size, size * ShadowFlat, 1);
            _shadow.color = KitArt.OfASheet(0, ShadowDark * shot.Opacity);
        }

        private static Material Plain => _plain != null ? _plain : _plain = new Material(Shader.Find("Sprites/Default"));

        private SpriteRenderer Put(string name)
        {
            var made = new GameObject(name);
            made.transform.SetParent(_holder, false);
            return made.AddComponent<SpriteRenderer>();
        }

        /// <summary>One unit wide and high, as the shadows of BattleStage. One for all fights: 16 KB.</summary>
        private static Sprite Dot()
        {
            if (_dot != null) return _dot;
            var texture = new Texture2D(DotSize, DotSize, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            texture.SetPixelData(PlainLooks.PaintDot(DotSize), 0);
            texture.Apply(false, true);
            return _dot = Sprite.Create(texture, new Rect(0, 0, DotSize, DotSize), new Vector2(.5f, .5f), DotSize, 0, SpriteMeshType.FullRect);
        }
    }
}
