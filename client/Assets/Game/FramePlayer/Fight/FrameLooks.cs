using System;
using Game.BattleView;
using Game.Comfort;
using Game.Sim;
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
        public void Follow(BattleScreen? screen) => _screen = screen;

        /// <summary>How far he is from whom he strikes and from the edges of the glass. target: Fight.Figures, below 0 nobody.</summary>
        public PlayRoom RoomOf(Fighter figure, int target) =>
            _screen != null && _screen.Fight is { } fight && _screen.Layout is { } layout ? FighterFrames.RoomOf(fight, layout, figure, target) : PlayRoom.Usual;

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

        // After-images in the color of his element: so much of it, so much of them, and so many ticks from one to the next.
        private const float GhostMix = .65f, GhostLight = .4f, GhostEach = .8f, GhostNear = 5, BoltEach = .5f, BoltFades = .3f;
        private const int MostGhosts = 4, BoltParts = 3; // what flies, and two behind it
        private static readonly int Glow = Shader.PropertyToID("_Glow");
        private static Material? _tinted;

        private readonly FrameLooks _looks;
        private readonly SpriteRenderer[] _ghosts = new SpriteRenderer[MostGhosts];
        private readonly SpriteRenderer[] _bolt = new SpriteRenderer[BoltParts];
        private readonly UnitPictures _pictures;
        private readonly FighterFrames _frames;
        private readonly Fighter _figure;
        private readonly Transform _holder;
        private readonly SpriteRenderer _body, _shadow;
        private readonly float _wide;
        private int _target = -1;

        public FrameLook(FrameLooks looks, UnitPictures pictures, Fighter figure, Transform holder)
        {
            (_looks, _pictures, _frames, _figure, _holder) = (looks, pictures, new FighterFrames(pictures.Figure, figure), figure, holder);
            _wide = figure.Body.Rows * .62f;
            _shadow = Put("Shadow");
            _shadow.sprite = Dot();
            _shadow.sortingOrder = UnderAll;
            var tint = PlainLooks.Of(figure.Unit.Config.Element);
            var glow = new MaterialPropertyBlock();
            for (var i = MostGhosts - 1; i >= 0; i--)
            {
                _ghosts[i] = Put("After-image " + (i + 1));
                _ghosts[i].enabled = false;
                _ghosts[i].GetPropertyBlock(glow);
                glow.SetVector(Glow, new Vector4(tint.R, tint.G, tint.B, GhostMix));
                _ghosts[i].SetPropertyBlock(glow);
            }
            for (var i = BoltParts - 1; i >= 0; i--)
            {
                _bolt[i] = Put("Bolt " + (i + 1));
                _bolt[i].enabled = false;
                _bolt[i].SetPropertyBlock(glow);
            }
            _body = Put("Body"); // the last one: StruckPainter takes it for him
        }

        public void Show(in FigureShot shot)
        {
            if (_shadow.sharedMaterial != Plain) _shadow.sharedMaterial = Plain; // BattleStage gives all under the holder the material of the figures
            var action = _figure.Unit.Action;
            if (action.Phase != ActionPhase.Performing) _target = -1;
            else if (_target < 0) _target = action.Target; // he goes on to where the first one stood
            var room = _looks.RoomOf(_figure, _target);
            var isCalm = GameComfort.Settings.ReducedShake;
            _frames.Show(shot.Pose, shot.Ticks, shot.IsHelpless, room, isCalm);
            var play = _frames.Play;
            var part = _pictures.Figure.Parts[0];
            _body.sprite = play is { } now ? _pictures.SpriteOf(part, FrameSet.PlayAction, now.Pose) : _pictures.SpriteOf(part, _frames.Action.Name, _frames.Frame);
            _body.sortingOrder = shot.Order;
            var color = _frames.IsDown ? Down : Usual;
            color.a = shot.Opacity;
            _body.color = color;
            Lay(_body.transform, _frames.Way, play, 0);
            var ghosts = play is { } seen && !GameComfort.Settings.ReducedFlashes ? seen.Ghosts : 0;
            for (var i = 0; i < MostGhosts; i++)
            {
                var ghost = _ghosts[i];
                var before = i < ghosts ? _frames.PlayBefore((i + 1) * GhostEach, room, isCalm) : default;
                ghost.enabled = i < ghosts && Math.Abs(before.X - play!.Value.X) + Math.Abs(before.Up - play.Value.Up) > GhostNear;
                if (!ghost.enabled) continue;
                if (ghost.sharedMaterial != Tinted) ghost.sharedMaterial = Tinted;
                ghost.sprite = _body.sprite;
                ghost.sortingOrder = shot.Order;
                var light = Usual;
                light.a = GhostLight * (1 - ((i + 1f) / (ghosts + 1))) * shot.Opacity;
                ghost.color = light;
                Lay(ghost.transform, new ArtPoint(before.X, before.Up), play, i + 1);
            }

            for (var i = 0; i < BoltParts; i++)
            {
                var flies = i > 0 && GameComfort.Settings.ReducedFlashes ? null : _frames.BoltBefore(i * BoltEach, room, isCalm);
                var one = _bolt[i];
                one.enabled = flies != null;
                if (flies is not { } bolt) continue;
                if (one.sharedMaterial != Tinted) one.sharedMaterial = Tinted;
                one.sprite = _pictures.SpriteOf(part, FrameSet.BoltAction, 1);
                one.sortingOrder = shot.Order;
                var light = Usual;
                light.a = shot.Opacity * (1 - (i * BoltFades));
                one.color = light;
                one.transform.localPosition = new Vector3(bolt.X / UnitPictures.PixelsPerUnit, bolt.Up / UnitPictures.PixelsPerUnit, i * .001f);
                one.transform.localRotation = Quaternion.Euler(0, 0, bolt.Turn);
            }

            float x = (float)_frames.Feet.X, up = (float)_frames.Feet.Y;
            // Numbers, bars and effects go with him.
            _figure.Drawn = x * _holder.localScale.x;
            _shadow.transform.localPosition = new Vector3(x + (float)_frames.Shade, 0, 0) / UnitPictures.PixelsPerUnit;
            var size = _wide * ShadowWide * (1 - Math.Min(.5f, up / HighUp)) / UnitPictures.PixelsPerUnit;
            _shadow.transform.localScale = new Vector3(size, size * ShadowFlat, 1);
            _shadow.color = KitArt.OfASheet(0, ShadowDark * shot.Opacity);
        }

        /// <summary>Half pixels of the art are whole ones of the glass. He leans about his soles while he stands and about his middle in the air.</summary>
        private void Lay(Transform part, ArtPoint way, in PlayShot? play, int behind)
        {
            float x = Mathf.Round((float)way.X * 2) / 2, up = Mathf.Round((float)way.Y * 2) / 2, turn = 0, wide = 1, high = 1;
            if (play is { } shot)
            {
                (turn, wide, high) = (shot.LooksBack ? -shot.Turn : shot.Turn, shot.LooksBack ? -shot.Wide : shot.Wide, shot.High);
                float middle = PlayShot.MiddleAt(shot.Up), radians = turn * Mathf.Deg2Rad;
                x += middle * Mathf.Sin(radians);
                up += middle * (1 - Mathf.Cos(radians));
            }
            part.localPosition = new Vector3(x / UnitPictures.PixelsPerUnit, up / UnitPictures.PixelsPerUnit, behind * .001f);
            part.localRotation = Quaternion.Euler(0, 0, turn);
            part.localScale = new Vector3(wide, high, 1);
        }

        /// <summary>The shader of Motion, which can give a picture a color. Without it there are no after-images, and nothing else changes.</summary>
        private static Material Tinted => _tinted != null ? _tinted : _tinted = new Material(Resources.Load<Shader>("MotionBody"));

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
