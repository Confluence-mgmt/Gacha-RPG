using System;
using System.Collections.Generic;
using System.Globalization;
using Newtonsoft.Json.Linq;

namespace Game.StyleLab
{
    /// <summary>One color, 0 to 1. Plain C#, so that dotnet can test it.</summary>
    public readonly struct Paint
    {
        public Paint(float r, float g, float b, float a = 1)
        {
            R = r;
            G = g;
            B = b;
            A = a;
        }

        public float R { get; }
        public float G { get; }
        public float B { get; }
        public float A { get; }

        public string Hex => string.Format(CultureInfo.InvariantCulture, "#{0:X2}{1:X2}{2:X2}", Byte(R), Byte(G), Byte(B));

        private static int Byte(float value) => (int)Math.Round(Math.Min(1f, Math.Max(0f, value)) * 255);
    }

    /// <summary>
    /// The token file of one direction (W3C design tokens, design add-on 4.8). The same file is read by tools/ui and by our drawings:
    /// no screen holds a color or a size of its own.
    /// </summary>
    public sealed class StyleTokens
    {
        private readonly Dictionary<string, JToken> _values = new Dictionary<string, JToken>();

        private StyleTokens()
        {
        }

        public static StyleTokens Parse(string json)
        {
            var tokens = new StyleTokens();
            tokens.Collect(JObject.Parse(json), "");
            return tokens;
        }

        public IReadOnlyCollection<string> Names => _values.Keys;

        public Paint Color(string name)
        {
            var value = Value("color." + name);
            var parts = value["components"] as JArray ?? throw new FormatException("color." + name + " has no components");
            return new Paint((float)parts[0], (float)parts[1], (float)parts[2], (float?)value["alpha"] ?? 1f);
        }

        /// <summary>In units of the 1080 wide canvas.</summary>
        public float Size(string name) => Number("size." + name);

        public string Font(string name)
        {
            var value = Value("font." + name);
            return value is JArray many ? (string)many[0]! : (string)value!;
        }

        /// <summary>In milliseconds.</summary>
        public float Time(string name)
        {
            var value = Value("time." + name);
            var number = Number("time." + name);
            return value is JObject o && (string?)o["unit"] == "s" ? number * 1000 : number;
        }

        private float Number(string name)
        {
            var value = Value(name);
            return value is JObject o ? (float)o["value"]! : (float)value;
        }

        private JToken Value(string name)
        {
            for (var step = 0; step < 8; step++)
            {
                if (!_values.TryGetValue(name, out var value)) throw new KeyNotFoundException("no token " + name);
                if (value.Type != JTokenType.String) return value;
                var text = (string)value!;
                if (text.Length < 3 || text[0] != '{') return value;
                name = text.Substring(1, text.Length - 2);
            }
            throw new FormatException("tokens point at each other in a circle: " + name);
        }

        private void Collect(JObject group, string path)
        {
            foreach (var pair in group)
            {
                if (pair.Key.StartsWith("$", StringComparison.Ordinal) || !(pair.Value is JObject child)) continue;
                var name = path + pair.Key;
                if (child.TryGetValue("$value", out var value)) _values[name] = value;
                else Collect(child, name + ".");
            }
        }
    }
}
