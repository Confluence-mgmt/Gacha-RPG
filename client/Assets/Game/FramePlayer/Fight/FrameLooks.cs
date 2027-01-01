using System;
using Game.BattleView;
using Game.Comfort;
using Game.UiKit;
using UnityEngine;
using Fighter = Game.BattleView.Figure;

namespace Game.FramePlayer.InFight
{
    /// <summary>Gives everybody who has an animation.json a body out of it.</summary>
    internal sealed class FrameLooks : IFigureLooks
    {
        private BattleScreen? _screen;

        /// <summary>The fight of this scene, or null: it goes.</summary>
        public void Follow(BattleScreen? screen) => (_screen, Light) = (screen, new GhostLight());

        /// <summary>Of all in this fight.</summary>
        public GhostLight Light { get; private set; } = new GhostLight();

        public Fight? Fight => _screen != null ? _screen.Fight : null;
        public FieldLayout? Layout => _screen != null ? _screen.Layout : null;

        public IFigureLook? Make(Fighter figure, Transform holder)
        {
            try { return UnitLibrary.Load(figure.Id) is { } pictures ? new FrameLook(this, pictures, figure, holder) : null; }
            catch (FormatException e)
            {
                Debug.LogException(e); // he stays a plain shape
                return null;
            }
        }
    }

    /// <summary>One hero: his picture and a shadow, under the holder that BattleStage puts at his place. What lies where is said by <see cref="FighterShow"/>.</summary>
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

        private static readonly int Glow = Shader.PropertyToID("_Glow"), Shape = Shader.PropertyToID("_Shape");
        private static Material? _tinted;
        private static bool _isMissing;

        private readonly FrameLooks _looks;
        private readonly SpriteRenderer[] _ghosts = new SpriteRenderer[FighterShow.MostGhosts];
        private readonly SpriteRenderer[] _bolt = new SpriteRenderer[FighterShow.BoltParts];
        private readonly UnitPictures _pictures;
        private readonly FighterShow _show;
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        private readonly Fighter _figure;
        private readonly Transform _holder;
        private readonly SpriteRenderer _body, _shadow;
        private readonly float _wide;
        private Material? _figures; // what BattleStage gave him

        public FrameLook(FrameLooks looks, UnitPictures pictures, Fighter figure, Transform holder)
        {
            (_looks, _pictures, _show, _figure, _holder) = (looks, pictures, new FighterShow(pictures.Figure, figure, looks.Light), figure, holder);
            _wide = figure.Body.Rows * .62f;
            _shadow = Put("Shadow");
            _shadow.sprite = Dot();
            _shadow.sortingOrder = UnderAll;
            var tint = PlainLooks.Of(figure.Unit.Config.Element);
            _block.SetVector(Glow, new Vector4(tint.R, tint.G, tint.B, FighterShow.GhostMix));
            for (var i = _ghosts.Length - 1; i >= 0; i--) _ghosts[i] = Colored("After-image " + (i + 1));
            for (var i = _bolt.Length - 1; i >= 0; i--) _bolt[i] = Colored("Bolt " + (i + 1));
            _block.Clear();
            _body = Put("Body"); // the last one: StruckPainter takes it for him
            _show.Darkened += Darken;

            SpriteRenderer Colored(string name)
            {
                var made = Put(name);
                made.enabled = false;
                made.SetPropertyBlock(_block);
                return made;
            }
        }

        public void Show(in FigureShot shot)
        {
            if (_shadow.sharedMaterial != Plain) _shadow.sharedMaterial = Plain; // BattleStage gives all under the holder the material of the figures
            if (_figures == null) _figures = _body.sharedMaterial;
            var comfort = GameComfort.Settings;
            _show.Show(_looks.Fight, _looks.Layout, shot.Pose, shot.Ticks, shot.IsHelpless, shot.Opacity, comfort.ReducedShake, comfort.ReducedFlashes);
            var frames = _show.Frames;
            Lay(_body, _show.Body, shot.Order, 0);
            var color = frames.IsDown ? Down : Usual;
            color.a = _show.Body.Alpha;
            _body.color = color;
            for (var i = 0; i < _ghosts.Length; i++) LayColored(_ghosts[i], Tinted != null ? _show.Ghosts[i] : default, shot.Order, i + 1);
            for (var i = 0; i < _bolt.Length; i++) LayColored(_bolt[i], _show.Bolts[i], shot.Order, i);

            float x = (float)frames.Feet.X, up = (float)frames.Feet.Y;
            // Numbers, bars and effects go with him.
            _figure.Drawn = x * _holder.localScale.x;
            _shadow.transform.localPosition = new Vector3(x + (float)frames.Shade, 0, 0) / UnitPictures.PixelsPerUnit;
            var size = _wide * ShadowWide * (1 - Math.Min(.5f, up / HighUp)) / UnitPictures.PixelsPerUnit;
            _shadow.transform.localScale = new Vector3(size, size * ShadowFlat, 1);
            _shadow.color = KitArt.OfASheet(0, ShadowDark * shot.Opacity);
        }

        /// <summary>The last gate of all light said no.</summary>
        private void Darken()
        {
            foreach (var ghost in _ghosts) ghost.enabled = false;
            foreach (var bolt in _bolt) bolt.enabled = false;
        }

        private void LayColored(SpriteRenderer part, in LaidPicture laid, int order, int behind)
        {
            part.enabled = laid.Action != null;
            if (!part.enabled) return;
            if (Tinted != null && part.sharedMaterial != Tinted) part.sharedMaterial = Tinted;
            Lay(part, laid, order, behind);
            var light = Usual;
            light.a = laid.Alpha;
            part.color = light;
        }

        private void Lay(SpriteRenderer part, in LaidPicture laid, int order, int behind)
        {
            var sprite = _pictures.SpriteOf(_pictures.Figure.Parts[0], laid.Action!, laid.Frame);
            part.sprite = sprite;
            part.sortingOrder = order;
            part.transform.localPosition = new Vector3(laid.X / UnitPictures.PixelsPerUnit, laid.Up / UnitPictures.PixelsPerUnit, behind * .001f);
            part.transform.localRotation = Quaternion.Euler(0, 0, laid.Turn);
            float wide = Mathf.Abs(laid.Wide), high = laid.High;
            var isPressed = (wide != 1 || high != 1) && Tinted != null && sprite != null;
            if (isPressed)
            {
                // Whole pixels are doubled or left out (R75): only this shader can do that.
                _block.SetVector(Shape, new Vector4(wide, high, sprite!.rect.x + sprite.pivot.x, sprite.rect.y + sprite.pivot.y));
                part.SetPropertyBlock(_block);
            }
            else (wide, high) = (1, 1);
            if (ReferenceEquals(part, _body))
            {
                var wanted = isPressed ? Tinted : _figures;
                if (part.sharedMaterial != wanted) part.sharedMaterial = wanted;
            }
            part.transform.localScale = new Vector3(laid.Wide < 0 ? -wide : wide, high, 1);
        }

        /// <summary>Of the shader of Motion, which can give a picture a color and press it in whole pixels. Null when it is not in the app: then he has no after-images, his bolts are as drawn, and nothing presses him.</summary>
        private static Material? Tinted
        {
            get
            {
                if (_tinted != null || _isMissing) return _tinted;
                var shader = Resources.Load<Shader>("MotionBody");
                _isMissing = shader == null;
                return _isMissing ? null : _tinted = new Material(shader);
            }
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
