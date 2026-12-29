using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace Game.BattleView
{
    /// <summary>The few textures of the stand-ins, made by code, so that no picture file is needed.</summary>
    internal sealed class PlainPictures : IDisposable
    {
        /// <summary>A unit of Unity is 100 units of the canvas, and 100 pixels of the art or of a stand-in's frame under a holder.</summary>
        public const float PixelsPerUnit = 100;

        private const int DotSize = 64, GiantSize = 512, WhiteSize = 4;

        private readonly Dictionary<PlainShape, Sprite> _shapes = new Dictionary<PlainShape, Sprite>();
        private readonly List<UnityEngine.Object> _made = new List<UnityEngine.Object>();
        private readonly Dictionary<string, Sprite[]?> _enemies = new Dictionary<string, Sprite[]?>(StringComparer.Ordinal);
        private readonly List<Texture2D> _textures = new List<Texture2D>();
        private readonly Material _material;
        private Sprite? _giant;

        public PlainPictures((PlainShape Shape, int Size, byte[] Bytes)[] painted)
        {
            // In the list of shaders that every build takes along (GraphicsSettings), and the 2D renderer draws it without a light.
            _material = new Material(Shader.Find("Sprites/Default"));
            _made.Add(_material);
            foreach (var (shape, size, bytes) in painted)
            {
                var frame = shape == PlainShape.Giant ? FieldLayout.BossFrame : FieldLayout.Frame;
                var feet = new Vector2(0.5f, 1 - ((float)FieldLayout.FeetFromTop / FieldLayout.Frame));
                _shapes[shape] = Make(bytes, size, feet, PixelsPerUnit * size / frame);
            }
            Dot = Make(PlainLooks.PaintDot(DotSize), DotSize, new Vector2(0.5f, 0.5f), DotSize);
            var white = new byte[WhiteSize * WhiteSize * 4];
            for (var i = 0; i < white.Length; i++) white[i] = 255;
            Bar = Make(white, WhiteSize, new Vector2(0, 0.5f), WhiteSize);
        }

        /// <summary>One unit wide and high, white, the pivot in the middle.</summary>
        public Sprite Dot { get; }

        /// <summary>A full square of one unit with its pivot in the middle of the left edge.</summary>
        public Sprite Bar { get; }

        public Sprite Of(PlainShape shape) => _shapes[shape];

        /// <summary>The pixels are worked out beside the main thread.</summary>
        public static Task<(PlainShape Shape, int Size, byte[] Bytes)[]> PaintAsync() => Task.Run(() => new[]
        {
            (PlainShape.Person, FieldLayout.Frame, PlainLooks.Paint(PlainShape.Person, FieldLayout.Frame)),
            (PlainShape.Beast, FieldLayout.Frame, PlainLooks.Paint(PlainShape.Beast, FieldLayout.Frame)),
            (PlainShape.Giant, GiantSize, PlainLooks.Paint(PlainShape.Giant, GiantSize)),
        });

        public SpriteRenderer Put(string name, Transform parent, Sprite sprite, int order)
        {
            var made = new GameObject(name);
            made.transform.SetParent(parent, false);
            var drawn = made.AddComponent<SpriteRenderer>();
            drawn.sharedMaterial = _material;
            drawn.sprite = sprite;
            drawn.sortingOrder = order;
            return drawn;
        }

        /// <summary>One sprite for every boss of the fight. The texture is one of the app: only the sprite goes with us.</summary>
        public Sprite Giant(Texture2D texture)
        {
            if (_giant != null) return _giant;
            _giant = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(PaintedGiant.SoleX, PaintedGiant.SoleY), PixelsPerUnit * texture.width / PaintedGiant.PictureWide, 0, SpriteMeshType.FullRect);
            _made.Add(_giant);
            return _giant;
        }

        /// <summary>The drawings of one body in the colors of one element, by EnemyPose. All of his kind in a fight share them. Null: there is no such picture.</summary>
        public Sprite[]? Enemy(string name)
        {
            if (_enemies.TryGetValue(name, out var known)) return known;
            var texture = Resources.Load<Texture2D>(name);
            if (texture != null && (texture.width, texture.height) != (EnemyFigures.CellWide * EnemyFigures.Across, EnemyFigures.CellHigh * EnemyFigures.Rows))
            {
                Debug.LogError($"{name} is {texture.width} x {texture.height}");
                texture = null;
            }
            if (texture == null) return _enemies[name] = null;
            var drawings = new Sprite[Enum.GetValues(typeof(EnemyPose)).Length];
            var feet = new Vector2((float)EnemyFigures.FeetX / EnemyFigures.CellWide, 1 - ((float)EnemyFigures.FeetY / EnemyFigures.CellHigh));
            for (var i = 0; i < drawings.Length; i++)
            {
                var (x, y) = EnemyFigures.CellOf((EnemyPose)i);
                // Textures begin at the bottom.
                var cell = new Rect(x, texture.height - y - EnemyFigures.CellHigh, EnemyFigures.CellWide, EnemyFigures.CellHigh);
                _made.Add(drawings[i] = Sprite.Create(texture, cell, feet, PixelsPerUnit, 0, SpriteMeshType.FullRect));
            }
            _textures.Add(texture);
            return _enemies[name] = drawings;
        }

        public void Dispose()
        {
            foreach (var one in _made) UnityEngine.Object.Destroy(one);
            _made.Clear();
            _enemies.Clear();
#if !UNITY_EDITOR
            // In the editor it is an asset of the project: Game/FramePlayer/README.md.
            foreach (var one in _textures) Resources.UnloadAsset(one);
#endif
            _textures.Clear();
        }

        private Sprite Make(byte[] bytes, int size, Vector2 pivot, float pixelsPerUnit)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            texture.SetPixelData(bytes, 0);
            texture.Apply(false, true);
            // A full rectangle: Unity need not look for the outline.
            var sprite = Sprite.Create(texture, new Rect(0, 0, size, size), pivot, pixelsPerUnit, 0, SpriteMeshType.FullRect);
            _made.Add(texture);
            _made.Add(sprite);
            return sprite;
        }
    }

    /// <summary>A shape in the color of its element that leans, jumps and flashes.</summary>
    internal sealed class PlainFigure : IFigureLook
    {
        private readonly SpriteRenderer _body;
        private readonly Figure _figure;
        private readonly Tint _tint;
        private readonly float _scale;

        public PlainFigure(PlainPictures pictures, Figure figure, Transform holder)
        {
            _body = pictures.Put("Plain", holder, pictures.Of(PlainLooks.ShapeOf(figure)), 0);
            _figure = figure;
            _tint = PlainLooks.Of(figure.Unit.Config.Element);
            // The holder has the size of the art. A stand-in is drawn in a finer frame.
            _scale = figure.Body.PlainScale;
            _body.transform.localScale = new Vector3(_scale, _scale, 1);
        }

        public void Show(in FigureShot shot)
        {
            var move = PlainLooks.MotionOf(shot.Pose, shot.Ticks, shot.IsHelpless);
            // Forward is to the left, as in every picture. The holder turns it.
            _body.transform.localPosition = new Vector3(-move.Forward, move.Up, 0) * _scale / PlainPictures.PixelsPerUnit;
            _body.transform.localEulerAngles = new Vector3(0, 0, move.Lean);
            var tint = PlainLooks.Flashed(_tint, _figure.IsDark ? 0 : move.Flash);
            _body.color = new Color(tint.R, tint.G, tint.B, shot.Opacity);
            _body.sortingOrder = shot.Order;
        }
    }
}
