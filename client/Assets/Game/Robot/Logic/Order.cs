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

        /// <summary>x y x y milliseconds milliseconds: from, to, how long it rests first, how long the way takes. As somebody with a mouse pulls, or who is not sure yet.</summary>
        Drag,

        /// <summary>x y x y milliseconds: one finger, another one, how much later that one comes. Both stay until the second has been there as long as a tap, and go together.</summary>
        Two,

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
            var wanted = kind switch { OrderKind.Tap => 2, OrderKind.Hold => 3, OrderKind.Swipe or OrderKind.Two => 5, OrderKind.Drag => 6, OrderKind.Wait => 1, _ => 0 };
            if (numbers.Length != wanted) throw new FormatException($"{kind} wants {wanted} numbers, and not {numbers.Length}");
            for (var i = 0; i + 1 < wanted && i < 4; i += 2)
                if (numbers[i] < 0 || numbers[i] >= width || numbers[i + 1] < 0 || numbers[i + 1] >= height) throw new FormatException($"{numbers[i]} {numbers[i + 1]} is beside the glass, which has {width} x {height}");
            var times = kind switch { OrderKind.Drag => 2, OrderKind.Hold or OrderKind.Swipe or OrderKind.Two or OrderKind.Wait => 1, _ => 0 };
            if (numbers.Skip(wanted - times).Any(ms => !(ms >= 0 && ms <= LongestMs))) throw new FormatException("so many milliseconds are too many or too few");
            return new Order(kind, numbers, "");
        }

        /// <summary>Each finger with its way, after how many pictures it comes, and its number, by which the game tells one from another. Empty: no finger.</summary>
        /// <param name="step">Seconds for each picture.</param>
        /// <param name="before">How many fingers there were until now: no number comes twice.</param>
        public IReadOnlyList<(int Number, int From, IReadOnlyList<(FingerStep Step, float X, float Y)> Way)> Fingers(float step, int before)
        {
            if (Kind != OrderKind.Two) return Finger(step) is { Count: > 0 } one ? new[] { (before + 1, 0, one) } : Array.Empty<(int, int, IReadOnlyList<(FingerStep, float, float)>)>();
            var later = Pictures(Numbers[4], step);
            return new[] { (before + 1, 0, Finger(step)), (before + 2, later, Stays(Numbers[2], Numbers[3], Math.Max(2, Pictures(TapMs, step)))) };
        }

        private static IReadOnlyList<(FingerStep Step, float X, float Y)> Stays(float x, float y, int pictures) =>
            Enumerable.Range(0, pictures + 1).Select(i => (i == 0 ? FingerStep.Down : i == pictures ? FingerStep.Up : FingerStep.Rests, x, y)).ToArray();

        /// <summary>What the first finger does in each picture, one after the other. It is down for at least one whole picture, or the game could miss it. Empty: no finger.</summary>
        /// <param name="step">Seconds for each picture.</param>
        public IReadOnlyList<(FingerStep Step, float X, float Y)> Finger(float step)
        {
            var n = Numbers;
            if (Kind == OrderKind.Two) return Stays(n[0], n[1], Pictures(n[4], step) + Math.Max(2, Pictures(TapMs, step)));
            if (Kind is not (OrderKind.Tap or OrderKind.Hold or OrderKind.Swipe or OrderKind.Drag)) return Array.Empty<(FingerStep, float, float)>();
            var pictures = Math.Max(2, Pictures(Kind == OrderKind.Tap ? TapMs : n[n.Length - 1], step));
            var goes = Kind is OrderKind.Swipe or OrderKind.Drag;
            var rests = Kind == OrderKind.Drag ? Pictures(n[4], step) : 0;
            return Enumerable.Range(0, rests + pictures + 1).Select(i =>
            {
                var way = goes ? Math.Max(0, Math.Min(1, (i - rests) / (float)(pictures - 1))) : 0;
                var (x, y) = goes ? (n[0] + (n[2] - n[0]) * way, n[1] + (n[3] - n[1]) * way) : (n[0], n[1]);
                return (i == 0 ? FingerStep.Down : i == rests + pictures ? FingerStep.Up : goes && i > rests ? FingerStep.Moves : FingerStep.Rests, x, y);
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
