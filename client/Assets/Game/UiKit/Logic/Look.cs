using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace Game.UiKit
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

    /// <summary>How the words of one kind look. Color and Outline are names of tokens, "" is no outline.</summary>
    public sealed class Role
    {
        public Role(string size, float points, string family, int weight, string color, string outline, float width, float shadow, bool slant = false, string fall = "", bool firm = false, string mark = "")
        {
            SizeName = size;
            Size = points;
            Family = family;
            Weight = weight;
            Color = color;
            Outline = outline;
            OutlineWidth = width;
            ShadowDown = shadow;
            Slant = slant;
            Fall = fall;
            Firm = firm;
            Mark = mark;
        }

        /// <summary>The token of the size, such as "size.body", and its value.</summary>
        public string SizeName { get; }
        public float Size { get; }
        public string Family { get; }
        public int Weight { get; }
        public string Color { get; }
        public string Outline { get; }
        public float OutlineWidth { get; }
        public float ShadowDown { get; }

        /// <summary>In italics. No font of ours has them: the letters lean.</summary>
        public bool Slant { get; }

        /// <summary>The color at the foot of the letters, which begin in Color at their top. "": one color. A word with a color of its own has none.</summary>
        public string Fall { get; }

        /// <summary>It keeps its outline in a box too: what is to be seen first, such as a title, a button and a value.</summary>
        public bool Firm { get; }

        /// <summary>The picture that lies behind such a word, mark-hp for "hp", or "": none. Only a word that stands by itself has it (Parts.Text).</summary>
        public string Mark { get; }

        /// <summary>The same letters, so many times as large, and their outline with them.</summary>
        public Role Sized(float scale) => scale == 1 ? this : new Role(SizeName, Size * scale, Family, Weight, Color, Outline, OutlineWidth * scale, ShadowDown * scale, Slant, Fall, Firm, Mark);

        /// <summary>The same letters without outline and shadow: for words in a box (Piece.Bare).</summary>
        public Role Plain() => Outline == "" || Firm ? this : new Role(SizeName, Size, Family, Weight, Color, "", 0, 0, Slant, Fall, Firm, Mark);

        /// <summary>The same letters, not leaning: a number leans, a name in the same letters stands.</summary>
        public Role Upright() => new Role(SizeName, Size, Family, Weight, Color, Outline, OutlineWidth, ShadowDown, false, Fall, Firm, Mark);

        /// <summary>The file beside the token file, without its ending: "Barlow Semi Condensed", 700 is BarlowSemiCondensed-700.</summary>
        public string FontFile => Family.Replace(" ", "") + "-" + Weight.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// One look of the whole game: the token file (W3C design tokens) and the names of its pictures. Screens know only names, so
    /// another look is another folder and nothing else. A look may bring just a few values: the rest comes from the one below it.
    /// </summary>
    public sealed class Look
    {
        /// <summary>The first look, and the ground of every other one.</summary>
        public const string Plain = "Plain";

        private const string Own = "game.uikit";
        private readonly Dictionary<string, JObject> _tokens = new Dictionary<string, JObject>();
        private readonly Dictionary<string, Role> _roles = new Dictionary<string, Role>();

        private Look(string name) => Name = name;

        public string Name { get; }

        /// <summary>How large the player wants the words: 1 is as drawn. A word is that large where it fits, see Larger.</summary>
        public float LetterScale { get; private set; } = 1;

        /// <summary>How wide words are in the letters of a role. Null as long as nobody asked for larger ones.</summary>
        internal Func<string, Role, float>? Measure { get; private set; }

        /// <summary>The shape of an element stands beside its color wherever a part tells the element by the color alone.</summary>
        public bool ElementShapes { get; private set; }

        /// <summary>The same look for a player who wants those shapes.</summary>
        public Look WithShapes()
        {
            var other = (Look)MemberwiseClone();
            other.ElementShapes = true;
            return other;
        }

        /// <summary>The same look for a player who wants its words larger.</summary>
        public Look WithLetters(float scale, Func<string, Role, float> width)
        {
            var other = (Look)MemberwiseClone();
            (other.LetterScale, other.Measure) = (scale, width);
            return other;
        }

        /// <summary>The color of the rows and boxes of this page: each kind of page has one. What no page says anything about is calm.</summary>
        public string Hue { get; private set; } = Calm;

        private const string Calm = "panel";

        /// <summary>The same look on the page of this name (ScreenLayout.Name). Its color stands under "page" in the token file.</summary>
        public Look ForPage(string name)
        {
            var hue = HueOf(name) is { Length: > 0 } own ? own : Calm;
            if (hue == Hue) return this;
            var other = (Look)MemberwiseClone();
            other.Hue = hue;
            return other;
        }

        /// <summary>The name of the color of a page, or "": nobody has given it one.</summary>
        public string HueOf(string page) => _tokens.TryGetValue("page." + page, out var token) ? Target((string)token["$value"]!).Substring("color.".Length) : "";

        // What is painted as one even plate that words can stand on. Not band: it is clear at its ends, and a face shines through it.
        private static readonly HashSet<string> Plates = new HashSet<string>(StringComparer.Ordinal)
        {
            "button", "button_down", "button_flat", "main", "main_down", "main_flat", "back", "back_down", "back_flat", "tab", "tab_on", "title", "title_down", "flag", "flag_down",
            "pill", "pill_down", "band_points", "speech", "speech_down", "ribbon", "item", "call", "mark",
        };

        /// <summary>The color that words on a plate of this color stand against: the one nearest to the words, for a painted plate has more than one.</summary>
        public Paint Plate(string color) => Color(HasColor("plate_" + color) ? "plate_" + color : color);

        /// <summary>The color behind words that lie on this picture, or null: it is a painting, or nobody knows.</summary>
        public Paint? PlateOf(Piece piece)
        {
            if (piece.Cover) return null;
            if (piece.Picture == "ground") return piece.Tint != "" && Color(piece.Tint).A >= 1 ? Color(piece.Tint) : (Paint?)null;
            var cut = piece.Picture.IndexOf('-');
            var plate = cut < 0 ? piece.Picture : piece.Picture.Substring(0, cut);
            // These are dark inside whatever the color that they are named after: it is only their edge.
            if (Dark.TryGetValue(plate, out var dark) && piece.Tint == "") return Plate(dark);
            if (!Plates.Contains(plate)) return null;
            if (piece.Tint != "") return Color(piece.Tint);
            if (cut < 0) return null;
            var color = piece.Picture.Substring(cut + 1);
            if (color.EndsWith("_down", StringComparison.Ordinal))
            {
                if (HasColor("plate_" + color)) return Color("plate_" + color); // pressed gold is darker, and its letters are dark
                color = color.Substring(0, color.Length - 5);
            }
            return HasColor(color) ? Plate(color) : (Paint?)null;
        }

        private static readonly Dictionary<string, string> Dark = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["card"] = "card",
            ["row"] = "row",
            ["head"] = "row",
            ["single"] = "row",
            ["field"] = "panel_",
            ["panel"] = "panel_",
            ["window"] = "window",
            ["popup"] = "raised",
            ["bar_top"] = "bar",
            ["bar_bottom"] = "bar",
        };

        public IReadOnlyCollection<string> Names => _tokens.Keys;

        public static Look Parse(string name, string json, Look? below = null)
        {
            var look = new Look(name);
            if (below != null)
                foreach (var token in below._tokens) look._tokens[token.Key] = token.Value;
            look.Collect(JObject.Parse(json), "");
            return look;
        }

        public Paint Color(string name)
        {
            var value = Value("color." + name);
            var parts = value["components"] as JArray ?? throw new FormatException("color." + name + " has no components");
            return new Paint((float)parts[0], (float)parts[1], (float)parts[2], (float?)value["alpha"] ?? 1f);
        }

        public bool HasColor(string name) => _tokens.ContainsKey("color." + name);

        /// <summary>In units of the 1080 wide canvas.</summary>
        public float Size(string name) => Number("size." + name);
        public float Space(string name) => Number("space." + name);

        /// <summary>Whether the look has this picture for a state, such as button_down. Every picture that can have one stands under slice.</summary>
        public bool Has(string picture) => _tokens.ContainsKey("slice." + picture);

        /// <summary>How many pixels at the left and the right of a picture keep their shape when it stretches. 0: it has one shape.</summary>
        public int Slice(string picture) => _tokens.ContainsKey("slice." + picture) ? (int)Number("slice." + picture) : 0;

        /// <summary>The same at its top and bottom. As much as at the sides, if the token file does not say otherwise.</summary>
        public int SliceDown(string picture) => _tokens.ContainsKey("sliceDown." + picture) ? (int)Number("sliceDown." + picture) : Slice(picture);

        public string Font(string name) => Family(Value("font." + name));

        /// <summary>In milliseconds.</summary>
        public float Time(string name)
        {
            var value = Value("time." + name);
            var number = Number("time." + name);
            return value is JObject o && (string?)o["unit"] == "s" ? number * 1000 : number;
        }

        public Curve Ease(string name)
        {
            var p = (JArray)Value("ease." + name);
            return new Curve((float)p[0], (float)p[1], (float)p[2], (float)p[3]);
        }

        public Role Role(string name)
        {
            if (_roles.TryGetValue(name, out var known)) return known;
            var path = "role." + name;
            var value = (JObject)Value(path);
            var own = (_tokens[path]["$extensions"] as JObject)?[Own] as JObject ?? throw new FormatException(path + " says no color");
            var size = Target((string)value["fontSize"]!);
            var outline = (string?)own["outline"] ?? "";
            var role = new Role(size, Number(size), Family(Value(Target((string)value["fontFamily"]!))), (int)value["fontWeight"]!, (string)own["color"]!,
                outline, outline == "" ? 0 : Number("outline." + ((string?)own["width"] ?? "text")), outline == "" || (bool?)own["flat"] == true ? 0 : Number("outline.shadow"), (bool?)own["slant"] ?? false,
                (string?)own["fall"] ?? "", (bool?)own["firm"] ?? false, (string?)own["mark"] ?? "");
            _ = Color(role.Color);
            if (outline != "") _ = Color(outline);
            if (role.Fall != "") _ = Color(role.Fall);
            return _roles[name] = role;
        }

        /// <summary>The letters of a piece, as large as it draws them.</summary>
        public Role Role(Piece piece)
        {
            var role = piece.Bare ? Role(piece.Role).Plain() : Role(piece.Role);
            return (role.Slant && piece.Text.Any(char.IsLetter) ? role.Upright() : role).Sized(piece.Scale);
        }

        public IEnumerable<string> Roles => _tokens.Keys.Where(k => k.StartsWith("role.", StringComparison.Ordinal)).Select(k => k.Substring(5));

        private static string Target(string pointer) => pointer.Trim('{', '}');
        private static string Family(JToken value) => value is JArray many ? (string)many[0]! : (string)value!;

        private float Number(string name)
        {
            var value = Value(name);
            return value is JObject o ? (float)o["value"]! : (float)value;
        }

        private JToken Value(string name)
        {
            for (var step = 0; step < 8; step++)
            {
                if (!_tokens.TryGetValue(name, out var token)) throw new KeyNotFoundException("the look '" + Name + "' has no token " + name);
                var value = token["$value"]!;
                if (value.Type != JTokenType.String) return value;
                var text = (string)value!;
                if (text.Length < 3 || text[0] != '{') return value;
                name = Target(text);
            }
            throw new FormatException("tokens point at each other in a circle: " + name);
        }

        private void Collect(JObject group, string path)
        {
            foreach (var pair in group)
            {
                if (pair.Key.StartsWith("$", StringComparison.Ordinal) || !(pair.Value is JObject child)) continue;
                var name = path + pair.Key;
                if (child.ContainsKey("$value")) _tokens[name] = child;
                else Collect(child, name + ".");
            }
        }
    }

    /// <summary>The curve of a movement: the four numbers of a cubic Bezier, as in the token file.</summary>
    public readonly struct Curve
    {
        private readonly float _x1, _y1, _x2, _y2;

        public Curve(float x1, float y1, float x2, float y2)
        {
            _x1 = x1;
            _y1 = y1;
            _x2 = x2;
            _y2 = y2;
        }

        /// <summary>Which share of the way is done after this share of the time.</summary>
        public float At(float time)
        {
            if (time <= 0) return 0;
            if (time >= 1) return 1;
            float low = 0, high = 1, t = time;
            for (var i = 0; i < 20; i++)
            {
                t = (low + high) / 2;
                if (Along(_x1, _x2, t) < time) low = t;
                else high = t;
            }
            return Along(_y1, _y2, t);
        }

        private static float Along(float a, float b, float t) => 3 * a * t * (1 - t) * (1 - t) + 3 * b * t * t * (1 - t) + t * t * t;
    }

    /// <summary>
    /// What TextMeshPro's shader wants for an outline of so many units. It counts in shares of the space around a letter in its
    /// texture, not in pixels: half the range of the distance field is "padding + 1" pixels of a letter drawn "sampled" pixels high.
    /// </summary>
    public readonly struct Lettering
    {
        /// <summary>How the letters are drawn into the texture. The space is wide, because small letters have strong outlines too.</summary>
        public const int Sampled = 90, Padding = 16;

        private Lettering(float width, float shadow)
        {
            OutlineWidth = width;
            ShadowDown = shadow;
        }

        /// <summary>_OutlineWidth and _FaceDilate, 0 to 1. Both the same: then the letter keeps its shape and the outline grows only outwards.</summary>
        public float OutlineWidth { get; }

        /// <summary>_UnderlayOffsetY, -1 to 0.</summary>
        public float ShadowDown { get; }

        public static Lettering For(Role role)
        {
            var half = (Padding + 1) * role.Size / Sampled; // units on screen from the edge of a letter to the end of the field
            var share = Padding / (Padding + 1f); // the shader holds this much back (its "scale ratio")
            return new Lettering(Math.Min(.5f, role.OutlineWidth / (2 * half * share)), -Math.Min(1f, role.ShadowDown / (half * share)));
        }
    }

    /// <summary>
    /// The same outline in UI Toolkit. Its own one grows half outwards and half into the letter (UITKTextHandle.GetVertexPadding in Unity's C#
    /// reference of 6000.3, and seen in run 51919935511: small words were nearly black), and no style makes the letters thicker first, as
    /// Lettering does for TextMeshPro. So a word is drawn in layers: behind it the same word, all in the color of the outline and with one
    /// twice as wide, and in front the bare letters, which hide the half that grew inwards.
    /// </summary>
    public readonly struct MenuLettering
    {
        /// <summary>For the font of the menus, drawn as high as that of TextMeshPro: Lettering.Sampled. Twice the outline needs more space.</summary>
        public const int Padding = 26;

        /// <summary>The name of the layers behind the letters. They are no words of their own.</summary>
        public const string Behind = "Behind";

        private MenuLettering(float outline, float down)
        {
            Outline = outline;
            Down = down;
        }

        /// <summary>unityTextOutlineWidth. 0: the letters themselves.</summary>
        public float Outline { get; }

        /// <summary>How far below its place this layer lies.</summary>
        public float Down { get; }

        /// <summary>From the back to the front: the shadow, which is the outline once more, the outline, the letters.</summary>
        public static IReadOnlyList<MenuLettering> For(Role role)
        {
            if (role.Outline == "") return new[] { default(MenuLettering) };
            var edge = 2 * role.OutlineWidth;
            return role.ShadowDown > 0
                ? new[] { new MenuLettering(edge, role.ShadowDown), new MenuLettering(edge, 0), default }
                : new[] { new MenuLettering(edge, 0), default };
        }

        /// <summary>Which share of its widest outline UI Toolkit then takes. It cuts off at 1: TextUtilities.GetTextCoreSettingsForElement.</summary>
        public float ShareFor(Role role) => Outline * Lettering.Sampled / (Padding * role.Size);
    }
}
