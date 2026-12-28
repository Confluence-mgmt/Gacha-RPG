using System;
using System.Collections.Generic;
using Game.BattleView;
using Game.Comfort;
using UnityEngine;

namespace Game.Motion
{
    /// <summary>Gives everybody who has drawings a body that follows <see cref="BodyShow"/>. Who has none stays a plain shape.</summary>
    internal sealed class MotionLooks : IFigureLooks
    {
        private readonly Dictionary<string, MotionPictures?> _pictures = new Dictionary<string, MotionPictures?>(StringComparer.Ordinal);
        private readonly List<UnityEngine.Object> _made = new List<UnityEngine.Object>();
        private Material? _figures, _plain;
        private Sprite? _shadow;
        private readonly EnemyLooks _enemies = new EnemyLooks();
        private BodyShow? _bodies;
        private BattleScreen? _screen;
        private Camera? _camera;

        /// <summary>Pixels of the glass for one unit of the canvas.</summary>
        public float PerUnit { get; private set; }

        public MotionSheets? SheetsOf(string unit) => _pictures.TryGetValue(unit, out var known) ? known?.Sheets : null;

        public IFigureLook? Make(Figure figure, Transform holder)
        {
            if (!_pictures.TryGetValue(figure.Id, out var pictures))
            {
                try { pictures = MotionPictures.Load(figure.Id, figure.Body); }
                catch (Exception e) { Debug.LogException(e); } // he stays a plain shape
                _pictures.Add(figure.Id, pictures);
            }
            var enemy = pictures == null && figure.IsEnemy ? _enemies.Of(figure.Id) : null;
            if (pictures == null && enemy == null) return null;
            if (_figures == null)
            {
                _made.Add(_figures = new Material(Resources.Load<Shader>("MotionBody")));
                _made.Add(_plain = new Material(Shader.Find("Sprites/Default")));
                _shadow = Shadow();
            }
            if (pictures == null) return new EnemyLook(_enemies, enemy!, figure, holder, _plain!, _shadow!);
            return new MotionLook(this, pictures, figure, holder, _figures, _plain!, _shadow!);
        }

        public EnemyParts? PartsOf(string enemy) => _enemies.PartsOf(enemy);

        public void Follow(BodyShow bodies, EnemyShow enemies, BattleScreen screen, Camera camera)
        {
            (_bodies, _screen, _camera) = (bodies, screen, camera);
            _enemies.Follow(enemies, screen);
        }

        /// <summary>Null: the fight is not there yet.</summary>
        public BodyShot? ShotOf(int figure)
        {
            if (_bodies == null || _screen == null || _screen.Layout is not { } layout) return null;
            _bodies.ReducedFlashes = GameComfort.Settings.ReducedFlashes;
            PerUnit = _camera!.pixelHeight / layout.Height;
            _bodies.Fit(layout, PerUnit);
            return _bodies.Of(figure);
        }

        /// <summary>The scene goes.</summary>
        public void Free()
        {
            _enemies.Free();
            foreach (var one in _pictures.Values) one?.Free();
            foreach (var one in _made) UnityEngine.Object.Destroy(one);
            _pictures.Clear();
            _made.Clear();
            (_figures, _plain, _shadow, _bodies, _screen, _camera) = (null, null, null, null, null, null);
        }

        /// <summary>One unit wide and high, black, darkest in its middle and evenly less to its edge, as in the film.</summary>
        private Sprite Shadow()
        {
            const int size = 64;
            var pixels = new Color32[size * size];
            for (var i = 0; i < pixels.Length; i++)
            {
                var far = new Vector2((((i % size) + .5f) / size * 2) - 1, (((i / size) + .5f) / size * 2) - 1).magnitude;
                pixels[i].a = (byte)Mathf.RoundToInt(255 * BodyLight.ShadowAt(far)); // the rest stays black
            }
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            var sprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(.5f, .5f), size, 0, SpriteMeshType.FullRect);
            _made.Add(texture);
            _made.Add(sprite);
            return sprite;
        }
    }

    /// <summary>One hero: his body, four after-images and a shadow, under the holder that BattleStage puts at his place in the fight.</summary>
    internal sealed class MotionLook : IFigureLook, IOwnShadow
    {
        /// <summary>Of the shadows in BattleStage: over the ground, under every figure.</summary>
        private const int UnderAll = 0;
        private const int MostGhosts = 4;

        private static readonly int Shape = Shader.PropertyToID("_Shape"), Sway = Shader.PropertyToID("_Sway"), Glow = Shader.PropertyToID("_Glow"), Adds = Shader.PropertyToID("_Adds");
        // As they are written in a picture: the shader makes light of them (BodyLight).
        private static readonly Vector4 GhostGlow = new Vector4(BodyShot.GhostRed, BodyShot.GhostGreen, BodyShot.GhostBlue, BodyShot.GhostMix);
        private static readonly Vector4 FireGlow = new Vector4(BodyShot.FireRed, BodyShot.FireGreen, BodyShot.FireBlue, BodyShot.FireMix);

        private readonly MotionLooks _looks;
        private readonly MotionPictures _pictures;
        private readonly Figure _figure;
        private readonly Transform _holder;
        private readonly Material _figures, _plain;
        private readonly SpriteRenderer _body, _shadow;
        private readonly SpriteRenderer[] _ghosts = new SpriteRenderer[MostGhosts];
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        private bool _isDressed;

        public MotionLook(MotionLooks looks, MotionPictures pictures, Figure figure, Transform holder, Material figures, Material plain, Sprite shadow)
        {
            (_looks, _pictures, _figure, _holder, _figures, _plain) = (looks, pictures, figure, holder, figures, plain);
            _shadow = Put("Shadow");
            _shadow.sprite = shadow;
            for (var i = 0; i < MostGhosts; i++) _ghosts[i] = Put("After-image " + (i + 1));
            _body = Put("Body");
        }

        public void Show(in FigureShot shot)
        {
            Dress();
            var body = _looks.ShotOf(_figure.Unit.Index);
            var place = body ?? default;
            var picture = body == null ? "idle0" : place.Picture;
            _body.enabled = _shadow.enabled = picture != null;
            for (var i = 0; i < MostGhosts; i++) _ghosts[i].enabled = body != null && picture != null && i < place.Ghosts;
            if (picture == null) return;

            var (sprite, feet) = _pictures.Of(picture);
            var order = shot.Order + place.Order;
            var isTurned = _holder.localScale.x < 0;
            var (wideOf, highOf, turn) = body == null ? (1, 1, 0) : place.Under(isTurned, _figure.Body.Frame);
            var stretch = new Vector2(Mathf.Abs(wideOf), highOf);
            var size = new Vector3(wideOf, highOf, 1);
            var glow = place.IsFire ? FireGlow : Vector4.zero;
            Paint(_body, sprite, body == null ? Vector2.zero : new Vector2(place.X - place.HomeX, place.Ground - place.Y), 0, glow, 0, shot.Opacity);
            for (var i = 0; i < MostGhosts; i++)
            {
                if (!_ghosts[i].enabled) continue;
                var (x, y, alpha) = place.Ghost(i + 1, _looks.PerUnit);
                Paint(_ghosts[i], sprite, new Vector2(x - place.HomeX, place.Ground - y), i + 1, GhostGlow, 1, alpha * shot.Opacity);
            }

            var wide = body == null ? BodyShot.ShadowWide : place.ShadowWidth;
            _shadow.transform.localPosition = Under(new Vector2(body == null ? 0 : place.X - place.HomeX, 0), 0);
            _shadow.transform.localScale = new Vector3(wide, BodyShot.ShadowHigh, 1) / (_holder.localScale.y * 100);
            Fade(_shadow, BodyLight.Shadow(body == null ? BodyShot.ShadowStrong : place.ShadowAlpha) * shot.Opacity);
            _shadow.sortingOrder = UnderAll;

            void Paint(SpriteRenderer drawn, Sprite what, Vector2 from, int behind, Vector4 color, float adds, float alpha)
            {
                drawn.sprite = what;
                drawn.transform.localPosition = Under(from, behind);
                drawn.transform.localScale = size;
                drawn.transform.localEulerAngles = new Vector3(0, 0, turn);
                Fade(drawn, alpha);
                drawn.sortingOrder = order;
                drawn.GetPropertyBlock(_block);
                _block.SetVector(Shape, new Vector4(stretch.x, stretch.y, feet.x, feet.y));
                _block.SetFloat(Sway, place.Sway);
                _block.SetVector(Glow, color);
                _block.SetFloat(Adds, adds);
                drawn.SetPropertyBlock(_block);
            }
        }

        /// <summary>The colors are those of the drawing.</summary>
        private static void Fade(SpriteRenderer drawn, float alpha)
        {
            var color = drawn.color;
            color.a = alpha;
            drawn.color = color;
        }

        /// <summary>Units of the canvas from the holder, up is more. Of two with one order the later unit lies in front, and an after-image behind its body.</summary>
        private Vector3 Under(Vector2 from, int behind) =>
            new Vector3(from.x / (_holder.localScale.x * 100), from.y / (_holder.localScale.y * 100), (behind * .001f) - (_figure.Unit.Index * .01f));

        /// <summary>BattleStage gives everything under the holder the material of the figures, after it was made. These here can do more.</summary>
        private void Dress()
        {
            if (_isDressed) return;
            _isDressed = true;
            _body.sharedMaterial = _figures;
            foreach (var ghost in _ghosts) ghost.sharedMaterial = _figures;
            _shadow.sharedMaterial = _plain;
        }

        private SpriteRenderer Put(string name)
        {
            var made = new GameObject(name);
            made.transform.SetParent(_holder, false);
            return made.AddComponent<SpriteRenderer>();
        }
    }
}
