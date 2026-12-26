using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Game.StyleLab
{
    /// <summary>x and y are the top left corner, y grows downwards, one unit is one unit of the 1080 wide canvas.</summary>
    public readonly struct Box
    {
        public Box(float x, float y, float width, float height)
        {
            X = x;
            Y = y;
            Width = width;
            Height = height;
        }

        public float X { get; }
        public float Y { get; }
        public float Width { get; }
        public float Height { get; }
        public float Right => X + Width;
        public float Bottom => Y + Height;

        public override string ToString() => FormattableString.Invariant($"[{X}, {Y}, {Width}, {Height}]");
    }

    /// <summary>One thing on a screen, as docs/style/draw/layout.mjs writes it.</summary>
    public sealed class Element
    {
        [JsonProperty("id")] public string Id = "";
        [JsonProperty("kind")] public string Kind = "";
        [JsonProperty("rect")] public float[] Numbers = Array.Empty<float>();
        [JsonProperty("hit")] public float[]? HitNumbers;
        [JsonProperty("part")] public string? Part;
        [JsonProperty("plate")] public string? Plate;
        [JsonProperty("fill")] public string? Fill;
        [JsonProperty("pic")] public string? Picture;
        [JsonProperty("fit")] public string? Fit;
        [JsonProperty("bar")] public string? Bar;
        [JsonProperty("cool")] public bool Cooling;
        [JsonProperty("on")] public bool On;
        [JsonProperty("dim")] public bool Dim;
        [JsonProperty("low")] public bool Low;
        [JsonProperty("swing")] public bool Swings;
        [JsonProperty("text")] public string? Text;
        [JsonProperty("role")] public string? Role;
        [JsonProperty("at")] public string At = "";

        public Box Rect => new Box(Numbers[0], Numbers[1], Numbers[2], Numbers[3]);

        /// <summary>The file in the folder of the direction. The same rule as in bake.js.</summary>
        public string? PlateName => string.IsNullOrEmpty(Plate) || Plate == "none" ? null
            : "plate_" + Plate + "_" + Math.Round(Numbers[2]) + "x" + Math.Round(Numbers[3]) + (Fill == null ? "" : "_" + Fill)
              + (On ? "_on" : "") + (Dim ? "_dim" : "") + (Low ? "_low" : "");
    }

    /// <summary>How the words of one kind look: names of tokens, never values.</summary>
    public sealed class Role
    {
        [JsonProperty("size")] public string Size = "";
        [JsonProperty("font")] public string Font = "";
        [JsonProperty("color")] public string Color = "";
        [JsonProperty("align")] public string Align = "center";
        [JsonProperty("outline")] public string Outline = "";
        [JsonProperty("weight")] public int Weight;
    }

    public sealed class ScreenLayout
    {
        private static readonly Regex Name = new Regex(@"\{name:(\w+)\}");

        private ScreenLayout(string screen, Element[] elements)
        {
            Screen = screen;
            Elements = elements;
        }

        public string Screen { get; }
        public IReadOnlyList<Element> Elements { get; }

        /// <summary>The thing that answers a tap, for each of its parts: "Raid/Label" belongs to "Raid". Null for what never answers.</summary>
        public Element? OwnerOf(Element part)
        {
            Element? owner = null;
            foreach (var e in Elements)
                if (e.HitNumbers != null && e.Kind != "art" && (part.Id == e.Id || part.Id.StartsWith(e.Id + "/", StringComparison.Ordinal))
                    && (owner == null || e.Id.Length > owner.Id.Length)) owner = e;
            return owner;
        }

        /// <summary>names: strings/names.en.json. The words of the big attacks stand only there (law 7).</summary>
        public static ScreenLayout Parse(string json, IReadOnlyDictionary<string, string> names)
        {
            var root = JObject.Parse(json);
            var elements = root["elements"]!.ToObject<Element[]>()!;
            var twice = elements.GroupBy(e => e.Id).FirstOrDefault(g => g.Count() > 1);
            if (twice != null) throw new FormatException("two elements are called " + twice.Key);
            foreach (var e in elements)
            {
                if (e.Numbers.Length != 4) throw new FormatException(e.Id + " has no rectangle");
                if (e.Text != null) e.Text = Name.Replace(e.Text, m => names[m.Groups[1].Value]);
            }
            return new ScreenLayout((string)root["screen"]!, elements);
        }

        public static Dictionary<string, string> ParseNames(string json) => JsonConvert.DeserializeObject<Dictionary<string, string>>(json)!;

        public static Dictionary<string, Role> ParseRoles(string json) => JsonConvert.DeserializeObject<Dictionary<string, Role>>(json)!;
    }
}
