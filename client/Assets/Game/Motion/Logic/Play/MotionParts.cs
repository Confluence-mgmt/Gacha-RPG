using System;
using System.Collections.Generic;
using System.Linq;
using Game.BattleView;

namespace Game.Motion
{
    /// <summary>Where a picture lies in its atlas, pixels from the top left, and where that piece was in its own frame.</summary>
    public readonly struct MotionPart
    {
        internal MotionPart(int atlas, int[] rect, int[] offset, int frame) =>
            (Atlas, X, Y, Width, Height, OffsetX, OffsetY, Frame) = (atlas, rect[0], rect[1], rect[2], rect[3], offset[0], offset[1], frame);

        public int Atlas { get; }
        public int X { get; }
        public int Y { get; }
        public int Width { get; }
        public int Height { get; }
        public int OffsetX { get; }
        public int OffsetY { get; }
        public int Frame { get; }

        /// <summary>Where the soles are in the atlas, pixels from its top left. They may lie beside the piece.</summary>
        public (int X, int Y) FeetOf(in Body body) => (X + body.FeetX - OffsetX, Y + body.FeetY - OffsetY);
    }

    /// <summary>The motion_parts.json beside a motion.json: the drawings of the hero. What else it holds belongs to whoever paints that.</summary>
    public sealed class MotionParts
    {
        public const string FileName = "motion_parts.json";

        /// <summary>So many clear pixels the packer leaves around each picture.</summary>
        public const int Border = 3;

        private readonly Dictionary<string, MotionPart> _drawings;
        private readonly string _name;

        private MotionParts(string name, IReadOnlyList<(string, int, int)> atlases, Dictionary<string, MotionPart> drawings) => (_name, Atlases, _drawings) = (name, atlases, drawings);

        /// <summary>Their names without ".png", their widths and heights. The number in MotionPart.Atlas is the place here.</summary>
        public IReadOnlyList<(string Name, int Width, int Height)> Atlases { get; }
        public IReadOnlyDictionary<string, MotionPart> Drawings => _drawings;

        public MotionPart Of(string picture) => _drawings.TryGetValue(picture, out var part) ? part : throw new FormatException($"{_name}/{FileName}: there is no picture '{picture}'");

        /// <summary>Everything that these sheets can ask for. Throws FormatException with the place and the reason.</summary>
        public static MotionParts Read(string json, MotionSheets sheets, string name)
        {
            var file = Row.Of(json, $"{name}/{FileName}");
            Row sizes = file.Object("atlases"), rows = file.Object("drawings");
            var atlases = new List<(string, int, int)>();
            for (var i = 0; sizes.Has($"motion_drawings_{i}.png"); i++)
            {
                var size = Wholes(sizes, $"motion_drawings_{i}.png", 2);
                atlases.Add(($"motion_drawings_{i}", size[0], size[1]));
            }
            var drawings = new Dictionary<string, MotionPart>(StringComparer.Ordinal);
            foreach (var drawing in sheets.Drawings.Values)
                foreach (var state in new[] { WeaponState.Whole, WeaponState.Breaking, WeaponState.Freed })
                    foreach (var picture in drawing.Of(state)?.Pictures ?? Array.Empty<string>())
                    {
                        if (drawings.ContainsKey(picture)) continue;
                        var row = rows.List(picture).Select(r => (Row?)r).FirstOrDefault() ?? throw rows.Fault($"there is no picture '{picture}'");
                        var atlas = row.Whole("atlas", 0, Math.Max(0, atlases.Count - 1));
                        var (rect, frame) = (Wholes(row, "rect", 4), Wholes(row, "size", 2));
                        if (atlases.Count == 0 || rect[0] < 0 || rect[1] < 0 || rect[2] < 1 || rect[3] < 1 || rect[0] + rect[2] > atlases[atlas].Item2 || rect[1] + rect[3] > atlases[atlas].Item3) throw row.Fault("'rect' does not lie in its atlas");
                        if (frame[0] != frame[1]) throw row.Fault("'size' must be a square");
                        drawings.Add(picture, new MotionPart(atlas, rect, Wholes(row, "offset", 2), frame[0]));
                    }
            return new MotionParts(name, atlases, drawings);
        }

        private static int[] Wholes(Row row, string name, int count)
        {
            var numbers = row.Numbers(name);
            if (numbers.Length != count || numbers.Any(n => n != Math.Floor(n))) throw row.Fault($"'{name}' must be {count} whole numbers");
            return numbers.Select(n => (int)n).ToArray();
        }
    }
}
