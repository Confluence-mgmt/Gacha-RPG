using System;
using System.Collections.Generic;
using System.Linq;

namespace Game.Motion
{
    /// <summary>The enemy_parts.json of an enemy, as tools/art/post writes it: where his seven drawings lie. They are as large as the film shows him.</summary>
    public sealed class EnemyParts
    {
        public const string FileName = "enemy_parts.json", AtlasName = "motion_enemy_";
        public static readonly int Count = Enum.GetValues(typeof(EnemyDrawing)).Length;

        private readonly EnemyPart[] _drawings;

        private EnemyParts(IReadOnlyList<(string, int, int)> atlases, EnemyPart[] drawings, float soles, float pixel) => 
            (Atlases, _drawings, Soles, Pixel, Tallest) = (atlases, drawings, soles, pixel, drawings.Max(d => d.WholeHeight) * soles * pixel);

        /// <summary>Their names without ".png", their widths and heights.</summary>
        public IReadOnlyList<(string Name, int Width, int Height)> Atlases { get; }

        /// <summary>He stands at this share of the height of a drawing, from its top, in its middle.</summary>
        public float Soles { get; }

        /// <summary>Units of the canvas for one pixel of his.</summary>
        public float Pixel { get; }

        /// <summary>From his soles to the top of his tallest drawing, in units of the canvas.</summary>
        public float Tallest { get; }

        public EnemyPart Of(EnemyDrawing drawing) => _drawings[(int)drawing];

        /// <summary>
        /// The folders in Resources in which his files may lie, the best first: that of his row in the config, and that of the row without its last word, for
        /// "en_bell_warden_l15" and "en_bell_warden_l35" are one figure.
        /// </summary>
        public static string[] FoldersOf(string id)
        {
            var last = id.LastIndexOf('_');
            return last <= 0 ? new[] { "Motion/" + id + "/" } : new[] { "Motion/" + id + "/", "Motion/" + id.Substring(0, last) + "/" };
        }

        /// <summary>Throws FormatException with the place and the reason.</summary>
        public static EnemyParts Read(string json, string name)
        {
            var file = Row.Of(json, $"{name}/{FileName}");
            Row sizes = file.Object("atlases"), rows = file.Object("drawings");
            var atlases = new List<(string, int, int)>();
            for (var i = 0; sizes.Has($"{AtlasName}{i}.png"); i++)
            {
                var size = Wholes(sizes, $"{AtlasName}{i}.png", 2);
                atlases.Add((AtlasName + i, size[0], size[1]));
            }
            if (atlases.Count == 0) throw sizes.Fault($"there is no {AtlasName}0.png");
            double soles = file.Number("soles"), field = file.Number("field");
            if (!(soles > 0 && soles <= 1)) throw file.Fault("'soles' must be a share of his height");
            if (!(field > 0)) throw file.Fault("'field' must be above 0");
            var drawings = new EnemyPart[Count];
            for (var i = 0; i < Count; i++)
            {
                var word = ((EnemyDrawing)i).ToString().ToLowerInvariant();
                var list = rows.List(word);
                if (list.Length == 0) throw rows.Fault($"there is no picture '{word}'");
                var atlas = list[0].Whole("atlas", 0, atlases.Count - 1);
                int[] rect = Wholes(list[0], "rect", 4), offset = Wholes(list[0], "offset", 2), size = Wholes(list[0], "size", 2);
                if (rect[0] < 0 || rect[1] < 0 || rect[2] < 1 || rect[3] < 1 || rect[0] + rect[2] > atlases[atlas].Item2 || rect[1] + rect[3] > atlases[atlas].Item3) throw list[0].Fault("'rect' does not lie in its atlas");
                if (size[0] < 1 || size[1] < 1) throw list[0].Fault("'size' must be above 0");
                drawings[i] = new EnemyPart(atlas, rect, offset, size);
            }
            return new EnemyParts(atlases, drawings, (float)soles, (float)(BodyShow.Width / field));
        }

        private static int[] Wholes(Row row, string name, int count)
        {
            var numbers = row.Numbers(name);
            if (numbers.Length != count || Array.Exists(numbers, n => n != Math.Floor(n))) throw row.Fault($"'{name}' must be {count} whole numbers");
            return Array.ConvertAll(numbers, n => (int)n);
        }
    }

    /// <summary>One drawing: its piece of the atlas, and where that lies in the whole of it. Pixels from the top left.</summary>
    public readonly struct EnemyPart
    {
        internal EnemyPart(int atlas, int[] rect, int[] offset, int[] size) =>
            (Atlas, X, Y, Width, Height, OffsetX, OffsetY, WholeWidth, WholeHeight) = (atlas, rect[0], rect[1], rect[2], rect[3], offset[0], offset[1], size[0], size[1]);

        public int Atlas { get; }
        public int X { get; }
        public int Y { get; }
        public int Width { get; }
        public int Height { get; }
        public int OffsetX { get; }
        public int OffsetY { get; }
        public int WholeWidth { get; }
        public int WholeHeight { get; }

        /// <summary>His soles for a sprite of this piece, as Unity counts: shares of it from its lower left.</summary>
        public (float X, float Y) Pivot(float soles) => (((WholeWidth / 2f) - OffsetX) / Width, 1 - (((WholeHeight * soles) - OffsetY) / Height));
    }
}
