using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Linq;

namespace Game.UiKit
{
    /// <summary>What a part can be in (design add-on 4.4). Every part knows all of them.</summary>
    public enum State
    {
        Normal,
        Pressed,
        Disabled,
        Loading,
        Selected,
        New,
    }

    /// <summary>
    /// One part on a screen: which one, where, and what it says. Never how it looks: no color, no size of letters, no font.
    /// tint, role, icon and art are names that the look gives a meaning.
    /// </summary>
    [JsonObject(MemberSerialization.OptIn)]
    public sealed class Element
    {
        [JsonProperty("id")] public string Id = "";
        [JsonProperty("part")] public string Part = "";
        [JsonProperty("rect")] public float[] Numbers = Array.Empty<float>();

        /// <summary>How it moves on another glass: see Placing.</summary>
        [JsonProperty("at")] public string At = "top";
        [JsonProperty("wide")] public bool Wide;
        [JsonProperty("state")][JsonConverter(typeof(StringEnumConverter))] public State State;

        /// <summary>Some parts have more than one build: see Parts, and gallery.json for an example of each.</summary>
        [JsonProperty("form")] public string Form = "";
        [JsonProperty("text")] public string? Text;
        [JsonProperty("text2")] public string? Text2;
        [JsonProperty("text3")] public string? Text3;

        /// <summary>A word on a plate of its own: the kind of an event, alone or together.</summary>
        [JsonProperty("tag")] public string? Tag;
        [JsonProperty("role")] public string? Role;
        [JsonProperty("align")] public string? Align;
        [JsonProperty("icon")] public string? Icon;
        [JsonProperty("icons")] public string[] Icons = Array.Empty<string>();
        [JsonProperty("art")] public string? Art;
        [JsonProperty("tint")] public string? Tint;

        /// <summary>It is dull ("tint": "off"), but a tap leads to what is missing: that is heard as a tap and not as a refusal.</summary>
        [JsonProperty("leads")] public bool Leads;

        /// <summary>0 to 1: how full it is. value2 is the second bar of a card, lost what was just taken away.</summary>
        [JsonProperty("value")] public float Value;
        [JsonProperty("value2")] public float Value2;
        [JsonProperty("lost")] public float Lost;

        /// <summary>count of max: stars, rings, orbs.</summary>
        [JsonProperty("count")] public int Count;
        [JsonProperty("max")] public int Max;

        /// <summary>A red mark with a number: something can be claimed here, or ends today.</summary>
        [JsonProperty("mark")] public string? Mark;
        [JsonProperty("on")] public bool On;

        /// <summary>A word or two on a small flag over the upper edge: new, complete, sale, leader. flagTint is a name of the look.</summary>
        [JsonProperty("flag")] public string? Flag;
        [JsonProperty("flagTint")] public string? FlagTint;

        /// <summary>A flag that has to be read among many small cards: higher, and in this role. Null: the quiet one.</summary>
        [JsonProperty("flagRole")] public string? FlagRole;

        /// <summary>It is the frame of the menus, such as the top bar: it stands still while one page goes and the next one comes.</summary>
        [JsonProperty("still")] public bool Still;

        /// <summary>
        /// It stood here already, on the screen that this one takes the place of: however the others come in, it is simply there. It
        /// leaves with them. For code that shows the same page with other parts; a layout file has no use for it.
        /// </summary>
        [JsonIgnore] public bool Held;

        /// <summary>It comes, waits or goes otherwise than its screen does (Motion.cs). Null: as its screen. For Menu/Logic/Layer, as Held.</summary>
        [JsonIgnore] public Entry? Enters;

        /// <summary>Where a finger can press, drawn like rect. Only a picture (art) needs it: with it a figure can be tapped. Nothing else may lie there.</summary>
        [JsonProperty("hit")] public float[]? HitNumbers;

        /// <summary>Of the room at the end of a list that draws only the rows in sight: where the first one lies, how high it is, how far it is to the next, and how many there are.</summary>
        [JsonIgnore] public float[]? Rows;

        /// <summary>
        /// What a finger turns when it goes over this part to the left or right: KitScreen.Swiped says this name. All four cards of a
        /// team say the same one.
        /// </summary>
        [JsonProperty("swipe")] public string? Swipe;

        /// <summary>
        /// A finger pulls it down, as a rope: KitScreen.Slid says how far below the place where it went down it is now, in units, and 0
        /// when it lets go. Not in a list, which would move instead.
        /// </summary>
        [JsonProperty("pull")] public bool Pull;

        /// <summary>
        /// A picture (art) turns by so many degrees around its middle, clockwise. 0: as it is painted. Only what is seen turns: its place, what
        /// a finger can press and what tools/ui reads stay. Whoever lets something turn keeps it still for a player who wants less movement.
        /// </summary>
        [JsonProperty("turn")] public float Turn;

        /// <summary>
        /// Whose button this is, where its id says only a place: the card of an item is "Card/3" and sells this very item, whoever lies there next. Never seen. A page sets it for everything that stands at a
        /// place and can be another one a moment later (SaysTheSame).
        /// </summary>
        [JsonIgnore] public string? Means;

        /// <summary>What its page is about now: the hero, the team, how many. The menu sets it for everything on the page (MenuPage.Target).</summary>
        [JsonIgnore] public string? Target;

        /// <summary>
        /// One thing can go from one of these places to the other by itself, as an offer of Home from the lower card to the upper one. The finger that is down on it follows what it Means, and presses it where
        /// it is by then. Null: it follows nothing.
        /// </summary>
        [JsonIgnore] public string? Follows;

        /// <summary>Its second line is a time that runs down: that changes by itself, and the button stays what it is.</summary>
        [JsonIgnore] public bool Runs;

        /// <summary>Its picture is one of several drawings of the same figure, which breathes. Means says who it is.</summary>
        [JsonIgnore] public bool Lives;

        /// <summary>
        /// A finger that came down on the one and lifts from the other has pressed what it saw (T-278): the same id, target, words, price and picture, and it was no more dull than now. "Ready" that became
        /// "Start" is another button.
        /// </summary>
        public bool SaysTheSame(Element other) => (Id == other.Id && (Means != null || !IsAPlace(Id)) || Means != null && Follows != null && Follows == other.Follows)
            && Target == other.Target && Part == other.Part && Means == other.Means && Text == other.Text && (Runs && other.Runs || Text2 == other.Text2) && Text3 == other.Text3 && Tag == other.Tag
            && (Lives && other.Lives || Art == other.Art) && Icon == other.Icon && Same(Icons, other.Icons) && On == other.On && Leads == other.Leads && Tint == "off" == (other.Tint == "off");

        /// <summary>"Card/3", "Rule/1/Drop": a number between two lines says a place and not who stands there.</summary>
        public static bool IsAPlace(string id)
        {
            var digits = 0;
            for (var i = 0; i < id.Length; i++)
            {
                if (id[i] >= '0' && id[i] <= '9') digits++;
                else if (id[i] == '/' || id[i] == ' ')
                {
                    if (digits > 0) return true;
                }
                else
                {
                    digits = 0;
                    while (i + 1 < id.Length && id[i + 1] != '/' && id[i + 1] != ' ') i++;
                }
            }
            return digits > 0;
        }

        private static bool Same(string[] a, string[] b)
        {
            if (a.Length != b.Length) return false;
            for (var i = 0; i < a.Length; i++)
                if (a[i] != b[i]) return false;
            return true;
        }

        public Box Rect => new Box(Numbers[0], Numbers[1], Numbers[2], Numbers[3]);

        public Element Copy() => (Element)MemberwiseClone();
    }

    /// <summary>Which parts a screen has and where, drawn for 1080 x 2340 with 140 free at the top and 100 at the bottom.</summary>
    public sealed class ScreenLayout
    {
        private static readonly Regex Pointer = new Regex(@"\{(\w+):([\w.]+)\}");

        public ScreenLayout(string name, IReadOnlyList<Element> elements)
        {
            Name = name;
            Elements = elements;
            var twice = elements.GroupBy(e => e.Id).FirstOrDefault(g => g.Count() > 1);
            if (twice != null) throw new FormatException("two parts are called " + twice.Key);
            foreach (var e in elements)
                if (e.Numbers.Length != 4) throw new FormatException(e.Id + " has no rectangle");
            foreach (var e in elements)
                if (e.HitNumbers != null && e.HitNumbers.Length != 4) throw new FormatException(e.Id + ": hit is no rectangle");
        }

        public string Name { get; }
        public IReadOnlyList<Element> Elements { get; }

        /// <summary>A list that ends long before its room does gets higher rows, up to so many times as high as drawn, so that no page ends in nothing (T-273). 1: as drawn. A list that goes on is never touched.</summary>
        [JsonIgnore] public float MostStretch { get; set; } = 1;

        /// <summary>words: what {name:arts} and {text:boot.title} stand for. The words themselves live in strings/ only.</summary>
        public static ScreenLayout Parse(string json, Func<string, string, string> words)
        {
            var root = JObject.Parse(json);
            var elements = root["elements"]!.ToObject<Element[]>()!;
            foreach (var e in elements)
            {
                e.Text = Said(e.Text, words);
                e.Text2 = Said(e.Text2, words);
                e.Text3 = Said(e.Text3, words);
                e.Flag = Said(e.Flag, words);
                e.Tag = Said(e.Tag, words);
                e.Mark = Said(e.Mark, words);
            }
            return new ScreenLayout((string)root["screen"]!, elements);
        }

        private static string? Said(string? text, Func<string, string, string> words) =>
            text == null ? null : Pointer.Replace(text, m => words(m.Groups[1].Value, m.Groups[2].Value));
    }

    /// <summary>The glass of a phone in units of the canvas: its size, and how much of the top and the bottom is not ours.</summary>
    public readonly struct Glass
    {
        public Glass(float width, float height, float above, float below)
        {
            Width = width;
            Height = height;
            Above = above;
            Below = below;
        }

        public float Width { get; }
        public float Height { get; }
        public float Above { get; }
        public float Below { get; }
        public Box Safe => new Box(0, Above, Width, Height - Above - Below);
    }

    /// <summary>
    /// Puts the drawn layout on every other glass. top and bottom stay at their end, so that a thumb finds things where they were.
    /// field is what lies between: it gives way. A tablet gets more room, not bigger buttons. What runs to the edge of the glass, also
    /// where nothing can be pressed: fill all of it, roof from its top, floor to its bottom, sky from its top to the floor.
    /// between reaches from the top to the bottom and keeps its shape: a large figure, which other things may cover.
    /// amid goes halfway with the bottom and keeps its size: a group in the middle of a page whose parts must not drift apart. So a tall phone has no hole at one end.
    /// tall hangs at the top and ends at the bottom: the frame of a pop-up. over stands at the bottom like Back, over a list that goes on under it.
    /// lid hangs at the top like top, over a list that begins under it: it takes no room from it.
    /// sill stands at the foot of that window, wherever it ends: y counts from there.
    /// list is a list that a finger can move: its rows start where the top ends, and show only in the window above the bottom.
    /// </summary>
    public sealed class Placing
    {
        public const float DrawnWidth = 1080, DrawnHeight = 2340, DrawnAbove = 140, DrawnBelow = 100;
        public const string List = "list", Sill = "sill";

        /// <summary>The form of a picture in the field that belongs to a card, as a ring round it: it keeps its size and its side as the card does.</summary>
        public const string Drawn = "drawn";

        /// <summary>Between the window of a list and what hangs above and stands below it.</summary>
        public const float Air = 10;
        private readonly Glass _glass;
        private readonly ScreenLayout _layout;
        private readonly float _letters;
        private readonly float _fieldTop, _fieldEnd, _floor, _listEnd;

        /// <param name="letters">Look.LetterScale. Where there is room to grow, a list that moves and a pop-up, rows get as much taller, so that their words fit.</param>
        public Placing(Glass glass, ScreenLayout layout, float letters = 1)
        {
            (_glass, _layout, _letters) = (glass, layout, letters);
            // The field reaches from the lowest thing that hangs at the top to the highest one that stands at the bottom.
            // A picture that covers (art, form cover) is a ground behind them and ends nothing.
            _fieldTop = layout.Elements.Where(e => (e.At == "top" || e.At == "roof") && !(e.Part == "art" && e.Form == "cover")).Select(e => e.Rect.Bottom).DefaultIfEmpty(DrawnAbove).Max();
            _fieldEnd = layout.Elements.Where(e => e.At == "bottom" || e.At == "floor").Select(e => e.Rect.Y).DefaultIfEmpty(DrawnHeight - DrawnBelow).Min();
            _listEnd = layout.Elements.Where(e => e.At == List).Select(e => e.Rect.Bottom).DefaultIfEmpty(0).Max();
            _floor = layout.Elements.Where(e => e.At == "floor").Select(e => e.Rect.Y).DefaultIfEmpty(DrawnHeight).Min();
            var rows = layout.Elements.Where(e => e.At == List && e.Rect.Width > 1).ToArray();
            _firstRow = rows.Select(e => e.Rect.Y).DefaultIfEmpty(_fieldTop).Min();
            _rowsTaller = letters > 1 && Larger.ListGrows(layout) ? letters : 1;
            if (layout.MostStretch > 1 && rows.Length > 0 && Larger.ListGrows(layout))
            {
                float first = _fieldTop + (_firstRow - _fieldTop) * _rowsTaller, room = _fieldEnd + Down - Up - Air - first;
                _stretch = Math.Max(1, Math.Min(layout.MostStretch, room / Math.Max(1, (_listEnd - _firstRow) * _rowsTaller)));
            }
            if (letters <= 1) return;
            _middleTaller = MiddleRoom(layout, letters);
            _rooms = Larger.Rooms(layout);
        }

        /// <summary>The same for words of another size.</summary>
        public Placing With(float letters) => letters == _letters ? this : new Placing(_glass, _layout, letters);

        /// <summary>The part of the glass without camera and edge.</summary>
        public Box Safe => new Box(0, _glass.Above, _glass.Width, _glass.Height - _glass.Above - _glass.Below);

        private float Up => _glass.Above - DrawnAbove;
        private float Down => _glass.Height - _glass.Below - (DrawnHeight - DrawnBelow);

        /// <summary>
        /// Between what hangs at the top and what stands at the bottom. A list that goes on ends with a whole row: then it ends a little before the room there is, and under it stands an arrow. Where no row ends in the last third of the room it takes all of it: a page with so much free at its foot would end in nothing (T-273).
        /// </summary>
        public Box Window
        {
            get
            {
                if (_window is { } known) return known;
                float top = _fieldTop + Up + Air, end = _fieldEnd + Down - Air;
                var rows = _layout.Elements.Where(e => e.At == List).SelectMany(Rows).ToArray();
                if (rows.Length > 0 && Listed(_listEnd) + Up + Air > end)
                {
                    var whole = rows.Select(r => r.Bottom).Where(y => y <= end && y >= top + (end - top) * .65f && !rows.Any(r => r.Y < y - 1 && r.Bottom > y + 1)).DefaultIfEmpty(0).Max();
                    if (whole > 0) end = whole + 2;
                }
                _window = new Box(0, top, _glass.Width, end - top);
                return _window.Value;
            }
        }

        private Box? _window;

        /// <summary>What a list shows here: the part itself, or all the rows that an empty room stands for. Empty rooms say nothing else about rows.</summary>
        private IEnumerable<Box> Rows(Element e)
        {
            if (e.Rect.Width > 1) return new[] { Rect(e) };
            if (!(e.Rows is { } r)) return Array.Empty<Box>();
            return Enumerable.Range(0, (int)Math.Min(r[3], _glass.Height / r[2] + 1)).Select(i => Rect(new Element { Part = "list-row", At = List, Numbers = new[] { 0, r[0] + r[2] * i, 100, r[1] } }));
        }

        /// <summary>How far a finger can push the list up.</summary>
        public float ListWay => Math.Max(0, Listed(_listEnd) + Up + Air - Window.Bottom);

        /// <summary>How many times as high as drawn a list is: for larger words, and while it is short.</summary>
        public float ListTaller => _rowsTaller * _stretch;
        private readonly float _rowsTaller = 1, _stretch = 1, _firstRow;
        private readonly float _middleTaller = 1;
        private readonly Dictionary<string, Box>? _rooms;

        /// <summary>Where the words of this part may grow, when that is less than its box, because the places of two words lie on each other.</summary>
        public Box? RoomFor(Element e)
        {
            if (_rooms == null || !_rooms.TryGetValue(e.Id, out var room)) return null;
            Box box = Rect(e), drawn = e.Rect;
            float down = box.Height / drawn.Height;
            return box.Part(room.X - drawn.X, (room.Y - drawn.Y) * down, room.Width, room.Height * down);
        }

        /// <summary>How many times as high as drawn this part is to be pulled. A banner of a place is not pulled when its list is short: it is built for its height, so that who stands on its edge still does.</summary>
        public float Taller(Element e) => e.At == List ? (Larger.Grows(e) ? _rowsTaller : 1) * (Larger.IsPulled(e) ? _stretch : 1) : e.At == "middle" && Larger.Grows(e) ? _middleTaller : 1;

        /// <summary>A height of the list, as drawn, to where it is in a taller one.</summary>
        private float Listed(float y) => _fieldTop + (_firstRow - _fieldTop) * _rowsTaller + (y - _firstRow) * ListTaller;

        /// <summary>What stands in the middle grows to both sides, up to what hangs at the top and stands at the bottom.</summary>
        private float MiddleRoom(ScreenLayout layout, float letters)
        {
            var parts = layout.Elements.Where(e => e.At == "middle").Select(e => e.Rect).ToArray();
            if (parts.Length == 0 || layout.Elements.Any(e => e.At == "field" || e.At == "between" || e.At == List)) return 1;
            float middle = _glass.Safe.MiddleY, above = middle - (_fieldTop + Up + Air), below = _fieldEnd + Down - Air - middle;
            float up = DrawnMiddle - parts.Min(r => r.Y), down = parts.Max(r => r.Bottom) - DrawnMiddle;
            var most = Math.Min(up > 0 ? above / up : letters, down > 0 ? below / down : letters);
            return Math.Max(1, Math.Min(letters, most));
        }

        private const float DrawnMiddle = (DrawnAbove + DrawnHeight - DrawnBelow) / 2;

        public Box Rect(Element e)
        {
            var r = e.Rect;
            var side = (_glass.Width - DrawnWidth) / 2;
            float x = e.Wide ? 0 : r.X + side, width = e.Wide ? _glass.Width : r.Width;
            switch (e.At)
            {
                case "fill": return new Box(0, 0, _glass.Width, _glass.Height);
                case "roof": return new Box(x, 0, width, r.Bottom + Up);
                case "sky": return new Box(0, 0, _glass.Width, Math.Min(_glass.Height, _floor + Down + 8)); // a little under the edge of the floor
                case "lid":
                case "top": return new Box(x, r.Y + Up, width, r.Height);
                case "amid": return new Box(x, r.Y + (Up + Down) / 2, width, r.Height);
                case List: return Grown(e, x, Listed(r.MiddleY) + Up, width, _rowsTaller, Larger.Fills(e) ? _stretch : 1);
                case Sill: return new Box(x, Math.Min(Window.Bottom + r.Y, _fieldEnd + Down - r.Height), width, r.Height);
                case "over":
                case "bottom": return new Box(x, r.Y + Down, width, r.Height);
                case "tall": return new Box(x, r.Y + Up, width, r.Height + Down - Up);
                case "floor": return new Box(x, r.Y + Down, width, _glass.Height - (r.Y + Down)); // down to the edge of the glass
                case "middle": return Grown(e, x, _glass.Safe.MiddleY + (r.MiddleY - DrawnMiddle) * _middleTaller, width, _middleTaller);
                case "between":
                    var tall = r.Height + Down - Up;
                    return new Box(_glass.Width / 2 + r.MiddleX - DrawnWidth / 2 - r.Width * tall / r.Height / 2, r.Y + Up, r.Width * tall / r.Height, tall);
                case "field":
                    float top = _fieldTop + Up, share = (_fieldEnd + Down - top) / (_fieldEnd - _fieldTop), small = e.Part == "art" && e.Form != Drawn ? Math.Min(1, share) : 1; // words stay as large as they are
                    float w = r.Width * small, h = r.Height * small;
                    return new Box(_glass.Width / 2 + (r.MiddleX - DrawnWidth / 2) * small - w / 2, top + (r.MiddleY - _fieldTop) * share - h / 2, w, h);
                default: throw new FormatException(e.Id + ": nobody knows the place '" + e.At + "'");
            }
        }

        /// <summary>Around its middle: as high as drawn, or taller if it has words that grow.</summary>
        private static Box Grown(Element e, float x, float middle, float width, float taller, float stretch = 1)
        {
            var high = e.Rect.Height * (Larger.Grows(e) ? taller : 1) * stretch;
            return new Box(x, middle - high / 2, width, high);
        }
    }
}
