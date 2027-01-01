#if GAME_ROBOT || UNITY_EDITOR || !UNITY_5_3_OR_NEWER
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Game.Robot
{
    public enum OrderKind
    {
        /// <summary>x y</summary>
        Tap,

        /// <summary>x y milliseconds</summary>
        Hold,

        /// <summary>x y x y milliseconds: from, to, how long</summary>
        Swipe,

        /// <summary>milliseconds of the game</summary>
        Wait,

        /// <summary>a file for the picture of now, and in the answer what is there</summary>
        Look,

        /// <summary>A white picture with a beep, for the proof that the film keeps sound and picture together.</summary>
        Clap,
        End,
    }

    public enum FingerStep
    {
        Down,
        Moves,
        Rests,
        Up,
    }

    /// <summary>One line that the robot is told (tools/robot), and what a finger does for it, picture by picture. Places are in points of the glass from its top left, as in the picture.</summary>
    public sealed class Order
    {
        /// <summary>A quick thumb rests so long on a button.</summary>
        public const float TapMs = 80;

        private const float LongestMs = 120_000;

        private Order(OrderKind kind, float[] numbers, string file) => (Kind, Numbers, File) = (kind, numbers, file);

        public OrderKind Kind { get; }
        public float[] Numbers { get; }
        public string File { get; }

        /// <exception cref="FormatException">With the reason.</exception>
        public static Order Read(string line, float width, float height)
        {
            var words = line.Trim().Split(new[] { ' ' }, 2);
            if (!Enum.TryParse<OrderKind>(words[0], true, out var kind) || !Enum.GetNames(typeof(OrderKind)).Contains(words[0], StringComparer.OrdinalIgnoreCase)) throw new FormatException("nobody knows the order '" + words[0] + "'");
            var rest = words.Length > 1 ? words[1].Trim() : "";
            if (kind == OrderKind.Look) return new Order(kind, Array.Empty<float>(), rest);
            var numbers = rest.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(w => float.TryParse(w, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) && !float.IsNaN(n) && !float.IsInfinity(n) ? n : throw new FormatException("'" + w + "' is no number")).ToArray();
            var wanted = kind switch { OrderKind.Tap => 2, OrderKind.Hold => 3, OrderKind.Swipe => 5, OrderKind.Wait => 1, _ => 0 };
            if (numbers.Length != wanted) throw new FormatException($"{kind} wants {wanted} numbers, and not {numbers.Length}");
            for (var i = 0; i + 1 < wanted && i < 4; i += 2)
                if (numbers[i] < 0 || numbers[i] >= width || numbers[i + 1] < 0 || numbers[i + 1] >= height) throw new FormatException($"{numbers[i]} {numbers[i + 1]} is beside the glass, which has {width} x {height}");
            if (wanted is 1 or 3 or 5 && !(numbers[wanted - 1] >= 0 && numbers[wanted - 1] <= LongestMs)) throw new FormatException("so many milliseconds are too many or too few");
            return new Order(kind, numbers, "");
        }

        /// <summary>What the finger does in each picture, one after the other. It is down for at least one whole picture, or the game could miss it. Empty: no finger.</summary>
        /// <param name="step">Seconds for each picture.</param>
        public IReadOnlyList<(FingerStep Step, float X, float Y)> Finger(float step)
        {
            var n = Numbers;
            if (Kind is not (OrderKind.Tap or OrderKind.Hold or OrderKind.Swipe)) return Array.Empty<(FingerStep, float, float)>();
            var pictures = Math.Max(2, Pictures(Kind == OrderKind.Tap ? TapMs : n[n.Length - 1], step));
            return Enumerable.Range(0, pictures + 1).Select(i =>
            {
                var way = Kind == OrderKind.Swipe ? Math.Min(1, i / (float)(pictures - 1)) : 0;
                var (x, y) = Kind == OrderKind.Swipe ? (n[0] + (n[2] - n[0]) * way, n[1] + (n[3] - n[1]) * way) : (n[0], n[1]);
                return (i == 0 ? FingerStep.Down : i == pictures ? FingerStep.Up : Kind == OrderKind.Swipe ? FingerStep.Moves : FingerStep.Rests, x, y);
            }).ToArray();
        }

        /// <summary>For how many pictures the order lasts.</summary>
        public int Lasts(float step) => Kind switch
        {
            OrderKind.Wait => Pictures(Numbers[0], step),
            OrderKind.Clap => 3,
            _ => Finger(step).Count,
        };

        private static int Pictures(float milliseconds, float step) => (int)Math.Ceiling(milliseconds / 1000 / step - .001f);
    }
}
#endif
