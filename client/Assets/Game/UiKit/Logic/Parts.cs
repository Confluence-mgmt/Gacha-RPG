using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Game.UiKit
{
    /// <summary>
    /// Every part of the game's screens, once (design add-on 4.4). A part is built from few pictures of the look and from words.
    /// What a state adds is the same for all of them, so that a player learns it once, and it is never only a color:
    /// pressed sinks in, disabled is flat with a lock, loading shows the shapes of what will come, selected has a frame and a tick,
    /// new has a spark.
    /// </summary>
    public static class Parts
    {
        /// <summary>The smallest place for a finger, in both directions.</summary>
        public const string Tap = "tap";

        private static readonly Dictionary<string, Action<Pen>> Known = new Dictionary<string, Action<Pen>>(StringComparer.Ordinal)
        {
            ["main-button"] = p => Button(p, "main", "main"),
            ["second-button"] = p => Button(p, "button", "button"),
            ["danger-button"] = p => Button(p, "danger", "button"),
            ["icon-button"] = IconButton,
            ["tab"] = Tab,
            ["panel"] = Panel,
            ["pop-up"] = PopUp,
            ["bottom-bar"] = p => p.Picture("", p.Box, "bar_bottom", "bar", "art"),
            ["top-bar"] = p => p.Picture("", p.Box, "bar_top", "bar", "art"),
            ["title-plate"] = TitlePlate,
            ["unit-card"] = UnitCard,
            ["item-card"] = ItemCard,
            ["currency-chip"] = CurrencyChip,
            ["progress-ring"] = ProgressRing,
            ["progress-bar"] = ProgressBar,
            ["star-row"] = StarRow,
            ["element-badge"] = p => p.Badge("", p.Box, p.E.Icon ?? "fire", "box"),
            ["timer-flag"] = TimerFlag,
            ["banner-card"] = BannerCard,
            ["list-row"] = ListRow,
            ["slider"] = Slider,
            ["switch"] = Switch,
            ["toast"] = Toast,
            ["empty-state"] = EmptyState,
            ["speech-box"] = SpeechBox,
            ["sticker"] = Sticker,
            ["number-roller"] = NumberRoller,
            ["text"] = Text,
            ["art"] = p => p.Picture("", p.Box, p.E.Art ?? "place", p.E.Tint ?? "", "art", p.E.Form == "cover"),
        };

        // What a finger does something with. The others only show.
        private static readonly HashSet<string> Touched = new HashSet<string>(StringComparer.Ordinal)
        {
            "main-button", "second-button", "danger-button", "icon-button", "tab", "unit-card", "item-card", "currency-chip",
            "banner-card", "list-row", "slider", "switch", "sticker",
        };

        /// <summary>The parts of the add-on. text and art are what screens put between them.</summary>
        public static IEnumerable<string> Names => Known.Keys.Where(k => k != "text" && k != "art");

        public static bool CanBeTouched(Element e) => Touched.Contains(e.Part) && (e.Part != "currency-chip" || e.On);

        /// <summary>A finger does nothing on what is locked or not there yet.</summary>
        public static bool Answers(Element e) => CanBeTouched(e) && e.State != State.Disabled && e.State != State.Loading;

        /// <summary>What to draw for a part in this box, the first piece at the back.</summary>
        /// <param name="window">Where it can be seen, when it is a part of a list that moves.</param>
        public static IReadOnlyList<Piece> Build(Element element, Box box, Look look, Box? window = null)
        {
            if (!Known.TryGetValue(element.Part, out var build)) throw new FormatException(element.Id + ": there is no part '" + element.Part + "'");
            var pen = new Pen(element, box, look);
            build(pen);
            pen.Finish();
            foreach (var p in pen.Pieces) p.Window = window;
            return pen.Pieces;
        }

        private static void Button(Pen p, string tint, string role)
        {
            var e = p.E;
            var b = p.Box;
            if (e.Form == "round")
            {
                p.Plate("disc", tint);
                p.Icon("/Icon", b.Part(b.Width * .27f, b.Height * .12f, b.Width * .46f, b.Height * .46f), e.Icon ?? "map", role + "Icon");
                p.Word("/Label", b.Part(b.Width * .08f, b.Height * .55f, b.Width * .84f, b.Height * .22f), e.Text, "mainBig");
                if (e.Text2 != null) p.Word("/Cost", b.Part(b.Width * .3f, b.Height * .77f, b.Width * .4f, b.Height * .13f), e.Text2, "mainSmall");
                return;
            }
            var back = e.Form == "back";
            p.Plate(back ? "back" : "button", tint);
            var sink = p.State == State.Pressed ? 4 : 0;
            float left = back ? 44 : 16, right = 16;
            if (e.Icon != null)
            {
                var size = Math.Min(b.Height - 32, 84);
                p.Icon("/Icon", b.Part(left + 4, (b.Height - size) / 2 + sink, size, size), e.Icon, role + "Icon");
                left += size + 12;
            }
            var two = e.Text2 != null;
            p.Word("/Label", b.Part(left, (two ? 12 : 8) + sink, b.Width - left - right, two ? b.Height * .52f - 10 : b.Height - 16), e.Text, e.Role ?? role);
            if (two) p.Word("/Line", b.Part(left, b.Height * .54f + sink, b.Width - left - right, b.Height * .46f - 14), e.Text2, role + "Small");
        }

        private static void IconButton(Pen p)
        {
            var b = p.Box;
            p.Plate("button", p.E.Tint ?? "button");
            var label = p.E.Text != null;
            var size = Math.Min(b.Width, b.Height - (label ? 34 : 0)) - 28;
            p.Icon("/Icon", b.Part((b.Width - size) / 2, label ? 10 : (b.Height - size) / 2, size, size), p.E.Icon ?? "menu", "buttonIcon");
            if (label) p.Word("/Label", b.Part(4, b.Height - 46, b.Width - 8, 38), p.E.Text, "small");
        }

        private static void Tab(Pen p)
        {
            var b = p.Box;
            var on = p.State == State.Selected;
            p.Plate(on ? "tab_on" : "tab", on ? "chosen" : p.E.Tint ?? "tab");
            var size = Math.Min(b.Width - 40, b.Height - 74);
            if (p.E.Icon != null) p.Icon("/Icon", b.Part((b.Width - size) / 2, 12, size, size), p.E.Icon, on ? "onChosen" : "buttonIcon");
            p.Word("/Label", p.E.Icon != null ? b.Part(4, b.Height - 58, b.Width - 8, 44) : b.Part(8, 8, b.Width - 16, b.Height - 16), p.E.Text, on ? "tabOn" : "tab");
        }

        private static void Panel(Pen p)
        {
            p.Plate("panel", p.E.Tint ?? "panel");
            var top = 20f;
            if (p.E.Text != null)
            {
                p.Word("/Title", p.Box.Part(28, 16, p.Box.Width - 56, 60), p.E.Text, "section", "left");
                p.Picture("/Line", p.Box.Part(24, 80, p.Box.Width - 48, 4), "line", "edge", "art");
                top = 96;
            }
            if (p.E.Text2 != null) p.Word("/Words", p.Box.Part(28, top, p.Box.Width - 56, p.Box.Height - top - 20), p.E.Text2, "body", "left", lines: true);
        }

        private static void PopUp(Pen p)
        {
            var b = p.Box;
            p.Plate("popup", "raised");
            p.Word("/Title", b.Part(40, 28, b.Width - 80, 72), p.E.Text, "title");
            p.Picture("/Line", b.Part(40, 108, b.Width - 80, 4), "line", "edge", "art");
            p.Word("/Words", b.Part(48, 128, b.Width - 96, b.Height - 160), p.E.Text2, "body", "center", lines: true);
        }

        /// <summary>The name of a screen, on a plate cut at an angle, as every screen of the reference has it.</summary>
        private static void TitlePlate(Pen p)
        {
            p.Plate("title", "title");
            p.Word("/Title", p.Box.Part(32, 6, p.Box.Width * .62f, p.Box.Height - 12), p.E.Text, "section", "left");
            if (p.E.Text2 != null) p.Word("/Count", p.Box.Part(p.Box.Width * .62f, 6, p.Box.Width * .38f - 72, p.Box.Height - 12), p.E.Text2, "label", "right");
        }

        private static void UnitCard(Pen p)
        {
            var e = p.E;
            var b = p.Box;
            if (e.Form == "battle")
            {
                BattleCard(p);
                return;
            }
            p.Plate("card", ElementTint(e));
            var medium = e.Form == "medium";
            var art = medium ? b.Part(10, 10, b.Width - 20, b.Height - 118) : b.Grown(-10);
            p.Picture("/Face", art, e.Art ?? "face", "", "art");
            p.Badge("/Element", b.Part(4, 4, 52, 52), e.Icon ?? "fire", "mark");
            if (medium)
            {
                p.Word("/Name", b.Part(12, b.Height - 106, b.Width - 24, 48), e.Text, "label");
                Stars(p, b.Part(14, b.Height - 56, b.Width - 28, 42), Math.Max(e.Max, 5), e.Count);
            }
            else if (e.Text != null)
            {
                p.Picture("/Band", b.Part(10, b.Height - 54, b.Width - 20, 44), "band", "shade", "box");
                p.Word("/Level", b.Part(14, b.Height - 54, b.Width - 28, 44), e.Text, "small", "right");
            }
        }

        /// <summary>One fighter under the field: face, at most five signs, health, skill, three rings and how far the big attack is.</summary>
        private static void BattleCard(Pen p)
        {
            var e = p.E;
            var b = p.Box;
            var ready = e.Count > 0;
            var low = e.Value < .25f;
            p.Plate(ready ? "card_ready" : "card", low ? "danger" : ready ? "ready" : "edge");
            var face = b.Part(10, 10, b.Width - 20, b.Height - 128);
            p.Picture("/Face", face, e.Art ?? "face", "", "art");
            p.Badge("/Element", b.Part(b.Width - 62, 4, 56, 56), e.Icon ?? "fire", "mark");
            // What it can do now stands on a band over the shoulders. Its shape says it too: none, plain, pointed.
            if (e.Text != null)
            {
                var band = new Box(b.X + 8, face.Bottom - 56, b.Width - 16, 52);
                p.Picture("/Word", band, e.Count > 1 ? "band_points" : "band", ready ? "ready" : "shade", "box");
                p.Word("/Word/Text", band.Grown(-2), e.Text, ready ? "ready" : "label");
            }
            var y = face.Bottom - b.Y + 4;
            for (var i = 0; i < Math.Min(3, e.Icons.Length); i++)
                p.Icon("/Sign " + (i + 1), b.Part(12 + i * 38, y + 4, 36, 36), e.Icons[i], "sign_" + e.Icons[i]);
            p.Word("/Health", b.Part(b.Width - 116, y, 102, 44), e.Text2, low ? "low" : "number", "right");
            p.Bar("/HealthBar", b.Part(12, y + 46, b.Width - 24, 28), e.Value, low ? "danger" : "health", e.Lost);
            p.Bar("/SkillBar", b.Part(12, y + 76, b.Width * .6f, 24), e.Value2, "skill");
            for (var i = 0; i < 3; i++)
                p.Picture("/Ring " + (i + 1), b.Part(b.Width * .6f + 18 + i * 27, y + 77, 24, 24), i < e.Count ? "orb_on" : "orb", i < e.Count ? "ready" : "edge", "art");
        }

        private static void ItemCard(Pen p)
        {
            var e = p.E;
            var b = p.Box;
            var waiting = e.Form == "battle" && e.Value > 0;
            var kind = e.Tint ?? "physical";
            p.Plate(waiting ? "card" : "item", waiting ? "waiting" : kind);
            var size = Math.Min(b.Height - 58, b.Width * .56f);
            p.Icon("/Icon", b.Part(e.Form == "battle" ? 58 : (b.Width - size) / 2, 8, size, size), e.Icon ?? "blade", waiting ? "faded" : "buttonIcon");
            p.Word("/Name", b.Part(8, b.Height - 50, b.Width - 16, 42), e.Text, waiting ? "smallQuiet" : "small");
            if (e.Form == "battle")
            {
                p.Icon("/Target", b.Part(6, 6, 46, 46), "target_" + (e.Art ?? "foe"), "sign", "mark");
                if (!waiting) return;
                p.Word("/Seconds", b.Part(b.Width - 92, 14, 80, 62), e.Text2, "numberBig", "right");
                p.Bar("/Wait", b.Part(12, b.Height - 74, b.Width - 24, 22), 1 - e.Value, kind);
            }
            else if (e.Max > 0 || e.Count > 0)
            {
                p.Icon("/Star", b.Part(b.Width - 62, 4, 56, 56), "star", "star", "mark");
                p.Word("/Star/Count", b.Part(b.Width - 60, 8, 52, 52), Number(e.Count), "onStar");
            }
        }

        private static void CurrencyChip(Pen p)
        {
            var b = p.Box;
            p.Plate("pill", "well");
            p.Icon("/Icon", b.Part(6, (b.Height - 60) / 2, 60, 60), p.E.Icon ?? "gold", p.ColorOf(p.E.Icon ?? "gold"));
            var plus = p.E.On ? 48 : 0;
            p.Word("/Number", b.Part(68, 6, b.Width - 86 - plus, b.Height - 12), p.E.Text, "number", "right");
            if (p.E.On) p.Icon("/More", b.Part(b.Width - 56, (b.Height - 44) / 2, 44, 44), "plus", "chosen");
        }

        private static void ProgressRing(Pen p)
        {
            var b = p.Box;
            p.Ring("", b, 1, "well");
            p.Ring("/Fill", b, p.State == State.Loading ? 0 : p.E.Value, p.E.Tint ?? "progress");
            if (p.E.Icon != null) p.Icon("/Icon", b.Grown(-b.Width * .28f), p.E.Icon, "buttonIcon");
            else p.Word("/Number", b.Part(b.Width * .2f, b.Height * .34f, b.Width * .6f, b.Height * .32f), p.E.Text ?? Percent(p.E.Value), "number");
        }

        private static void ProgressBar(Pen p)
        {
            var b = p.Box;
            var words = p.E.Text != null;
            p.Bar("", words ? b.Part(0, b.Height - 30, b.Width, 30) : b, p.State == State.Loading ? 0 : p.E.Value, p.E.Tint ?? "progress", p.E.Lost, "box");
            for (var i = 1; i < p.E.Max; i++) p.Picture("/Step " + i, new Box(b.X + b.Width * i / p.E.Max - 3, b.Bottom - Math.Min(30, b.Height), 6, Math.Min(30, b.Height)), "line", "shade", "art");
            if (!words) return;
            p.Word("/Name", b.Part(0, 0, b.Width * .6f, b.Height - 32), p.E.Text, "label", "left");
            if (p.E.Text2 != null) p.Word("/Number", b.Part(b.Width * .6f, 0, b.Width * .4f, b.Height - 32), p.E.Text2, "label", "right");
        }

        private static void StarRow(Pen p) => Stars(p, p.Box, Math.Max(1, p.E.Max), p.E.Count);

        private static void Stars(Pen p, Box b, int max, int count)
        {
            var size = Math.Min(b.Height, b.Width / max);
            var left = (b.Width - size * max) / 2;
            for (var i = 0; i < max; i++)
                if (p.E.Form == "orbs") p.Picture("/Orb " + (i + 1), b.Part(left + i * size, (b.Height - size) / 2, size, size), i < count ? "orb_on" : "orb", i < count ? "ready" : "edge", "art");
                else p.Icon("/Star " + (i + 1), b.Part(left + i * size, (b.Height - size) / 2, size, size), i < count ? "star" : "star_empty", i < count ? "star" : "faded");
        }

        private static void TimerFlag(Pen p)
        {
            p.Plate("flag", p.E.Tint ?? "danger");
            var size = p.Box.Height - 14;
            p.Icon("/Icon", p.Box.Part(12, 7, size, size), p.E.Icon ?? "clock", "buttonIcon");
            p.Word("/Time", p.Box.Part(size + 18, 2, p.Box.Width - size - 46, p.Box.Height - 4), p.E.Text, "small", "left");
        }

        private static void BannerCard(Pen p)
        {
            var b = p.Box;
            p.Plate("card", p.E.Tint ?? "edge");
            p.Picture("/Art", b.Grown(-10), p.E.Art ?? "place", "", "art");
            p.Picture("/Band", b.Part(10, b.Height - 74, b.Width - 20, 64), "band", "shade", "box");
            p.Word("/Title", b.Part(24, b.Height - 74, b.Width - 48, 64), p.E.Text, "button", "left");
            if (p.E.Text2 == null) return;
            var flag = b.Part(-6, -14, Math.Min(b.Width * .7f, 250), 52);
            p.Picture("/Flag", flag, "flag", "danger", "mark");
            p.Word("/Flag/Text", flag.Part(18, 2, flag.Width - 46, 48), p.E.Text2, "small", "left");
        }

        private static void ListRow(Pen p)
        {
            var e = p.E;
            var b = p.Box;
            p.Plate("row", e.Tint ?? "panel");
            var left = 24f;
            if (e.Art != null || e.Icon != null)
            {
                var size = b.Height - 32;
                if (e.Art != null) p.Picture("/Face", b.Part(16, 16, size, size), e.Art, "", "art");
                else p.Icon("/Icon", b.Part(16, 16, size, size), e.Icon!, "buttonIcon");
                left = size + 36;
            }
            var right = 72f;
            p.Icon("/Go", b.Part(b.Width - 60, (b.Height - 48) / 2, 48, 48), "next", "faded");
            if (e.Text3 != null)
            {
                p.Word("/Value", b.Part(b.Width - right - 220, b.Height / 2 - 30, 220, 60), e.Text3, "number", "right");
                right += 236;
            }
            if (e.Max > 0)
            {
                for (var i = 0; i < e.Max; i++)
                    p.Icon("/Goal " + (i + 1), b.Part(b.Width - right - (e.Max - i) * 50, (b.Height - 46) / 2, 46, 46), i < e.Count ? "done" : "open", i < e.Count ? "star" : "faded");
                right += e.Max * 50 + 12;
            }
            var two = e.Text2 != null;
            p.Word("/Name", b.Part(left, two ? b.Height / 2 - 54 : b.Height / 2 - 30, b.Width - left - right, 60), e.Text, "body", "left");
            if (two) p.Word("/Line", b.Part(left, b.Height / 2 + 6, b.Width - left - right, 44), e.Text2, "quiet", "left");
        }

        private static void Slider(Pen p)
        {
            var b = p.Box;
            p.Bar("", new Box(b.X, b.MiddleY - 16, b.Width, 32), p.E.Value, "progress", 0, "box");
            p.Picture("/Knob", new Box(b.X + (b.Width - 68) * p.E.Value, b.MiddleY - 34, 68, 68), "knob", "knob", "art");
        }

        private static void Switch(Pen p)
        {
            var b = p.Box;
            p.Plate("pill", p.E.On ? "chosen" : "well");
            var size = b.Height - 16;
            p.Picture("/Knob", b.Part(p.E.On ? b.Width - size - 8 : 8, 8, size, size), "knob", "knob", "art");
            // On and off are told by the side of the knob and by a sign, not by the color alone.
            p.Icon("/Sign", b.Part(p.E.On ? 14 : b.Width - size - 2, 14, size - 12, size - 12), p.E.On ? "check" : "close", p.E.On ? "onChosen" : "faded");
        }

        private static void Toast(Pen p)
        {
            var b = p.Box;
            p.Plate("popup", "raised");
            var size = b.Height - 36;
            p.Icon("/Icon", b.Part(18, 18, size, size), p.E.Icon ?? "check", "progress");
            p.Word("/Words", b.Part(size + 34, 10, b.Width - size - 58, b.Height - 20), p.E.Text, "body", "left");
        }

        private static void EmptyState(Pen p)
        {
            var b = p.Box;
            p.Plate("well", "well");
            var size = Math.Min(180, b.Height * .4f);
            p.Icon("/Icon", b.Part((b.Width - size) / 2, b.Height * .08f, size, size), p.E.Icon ?? "chest", "faded");
            p.Word("/Title", b.Part(24, b.Height * .52f, b.Width - 48, 66), p.E.Text, "section");
            p.Word("/Words", b.Part(40, b.Height * .52f + 70, b.Width - 80, b.Height * .48f - 86), p.E.Text2, "body", "center", lines: true);
        }

        private static void SpeechBox(Pen p)
        {
            var b = p.Box;
            p.Plate("speech", "raised", b.Part(0, 24, b.Width, b.Height - 24));
            var plate = b.Part(28, 0, Math.Min(b.Width * .55f, 420), 60);
            p.Picture("/Who", plate, "flag", "title", "mark");
            p.Word("/Who/Name", plate.Part(22, 4, plate.Width - 56, 52), p.E.Text, "label", "left");
            p.Word("/Words", b.Part(36, 70, b.Width - 72, b.Height - 100), p.E.Text2, "body", "left", lines: true);
        }

        private static void Sticker(Pen p)
        {
            p.Plate("sticker", "paper");
            p.Icon("/Picture", p.Box.Grown(-p.Box.Width * .14f), p.E.Icon ?? "heart", p.E.Tint ?? "danger");
        }

        /// <summary>Any number that changes: old, new and the difference (add-on 5, rule 7).</summary>
        private static void NumberRoller(Pen p)
        {
            var b = p.Box;
            p.Plate("well", "well");
            var third = b.Width / 3;
            p.Word("/Old", b.Part(16, 8, third - 32, b.Height - 16), p.E.Text, "quiet", "left");
            p.Icon("/Arrow", b.Part(third - 34, b.Height / 2 - 24, 48, 48), "next", "faded");
            p.Word("/New", b.Part(third + 16, 8, third - 8, b.Height - 16), p.E.Text2, "numberBig");
            p.Word("/Change", b.Part(2 * third + 8, 8, third - 24, b.Height - 16), p.E.Text3, "gain", "right");
        }

        private static void Text(Pen p) => p.Word("", p.Box, p.E.Text, p.E.Role ?? "body", p.E.Align ?? "left", p.E.On);

        private static string ElementTint(Element e) => e.Tint ?? "element_" + (e.Icon ?? "fire");
        private static string Percent(float share) => Number((int)Math.Round(share * 100)) + "%";
        private static string Number(int n) => n.ToString(CultureInfo.InvariantCulture);

        /// <summary>Writes down the pieces of one part and knows what its state does to each of them.</summary>
        private sealed class Pen
        {
            private readonly Look _look;
            private readonly List<Piece> _pieces = new List<Piece>();

            public Pen(Element element, Box box, Look look)
            {
                E = element;
                Box = box;
                _look = look;
            }

            public Element E { get; }
            public Box Box { get; }
            public State State => E.State;
            public IReadOnlyList<Piece> Pieces => _pieces;

            /// <summary>Gold has a color of its own, a chest does not need one.</summary>
            public string ColorOf(string icon) => _look.HasColor(icon) ? icon : "sign";

            public void Plate(string picture, string tint, Box? at = null)
            {
                if (State == State.Disabled) tint = "off";
                // Sunk in and flat are other pictures, if the look has them: a shape, not only a color.
                var name = State == State.Pressed && _look.Slice(picture + "_down") > 0 ? picture + "_down"
                    : State == State.Disabled && _look.Slice(picture + "_flat") > 0 ? picture + "_flat" : picture;
                Picture("", at ?? Box, name, tint, "box");
            }

            public void Picture(string name, Box box, string picture, string tint, string counts, bool cover = false)
            {
                if (State == State.Loading && name != "" && picture != "line" && _look.Slice(picture) == 0) Bone(name, box);
                else _pieces.Add(new Piece(E.Id + name, PieceKind.Picture, box) { Picture = picture, Tint = tint, Counts = counts, Cover = cover });
            }

            public void Icon(string name, Box box, string icon, string tint, string counts = "box")
            {
                if (State == State.Loading) Bone(name, box.Grown(-box.Width * .12f));
                else _pieces.Add(new Piece(E.Id + name, PieceKind.Picture, box) { Picture = "icon_" + icon, Tint = State == State.Disabled ? "faded" : tint, Counts = counts });
            }

            public void Badge(string name, Box box, string element, string counts)
            {
                if (State == State.Loading && name != "") Bone(name, box);
                else _pieces.Add(new Piece(E.Id + name, PieceKind.Picture, box) { Picture = "element_" + element, Tint = State == State.Disabled ? "faded" : "element_" + element, Counts = counts });
            }

            public void Ring(string name, Box box, float share, string tint) =>
                _pieces.Add(new Piece(E.Id + name, PieceKind.Ring, box) { Picture = "ring", Share = share, Tint = State == State.Disabled && name != "" ? "off" : tint, Counts = name == "" ? "box" : "art" });

            public void Bar(string name, Box box, float share, string tint, float lost = 0, string counts = "box")
            {
                _pieces.Add(new Piece(E.Id + name, PieceKind.Picture, box) { Picture = "bar", Tint = "well", Counts = counts });
                if (State == State.Loading) return;
                var inside = box.Grown(-Math.Min(5, box.Height * .2f));
                var full = Math.Min(1, Math.Max(0, share));
                // What was just taken away stays visible for a moment, behind what is left.
                if (lost > 0) _pieces.Add(new Piece(E.Id + name + "/Lost", PieceKind.Picture, inside.Part(0, 0, inside.Width * Math.Min(1, full + lost), inside.Height)) { Picture = "bar_fill", Tint = "lost" });
                if (full > 0) _pieces.Add(new Piece(E.Id + name + "/Fill", PieceKind.Picture, inside.Part(0, 0, inside.Width * full, inside.Height)) { Picture = "bar_fill", Tint = State == State.Disabled ? "off" : tint });
            }

            public void Word(string name, Box box, string? text, string role, string align = "center", bool lines = false)
            {
                if (string.IsNullOrEmpty(text)) return;
                if (State == State.Loading)
                {
                    var high = Math.Min(30, box.Height * .6f);
                    var wide = box.Width * (lines ? .92f : .7f);
                    var x = align == "left" ? 0 : align == "right" ? box.Width - wide : (box.Width - wide) / 2;
                    if (!lines) Bone(name, box.Part(x, (box.Height - high) / 2, wide, high));
                    else for (var i = 0; i < 3 && (i + 1) * high * 1.9f <= box.Height; i++) Bone(name + " " + (i + 1), box.Part(x, i * high * 1.9f, i == 2 ? wide * .6f : wide, high));
                    return;
                }
                _pieces.Add(new Piece(E.Id + name, PieceKind.Word, box)
                {
                    Text = text!, Role = role, Align = align, Lines = lines, Counts = "text", WordColor = State == State.Disabled ? "offText" : "",
                });
            }

            /// <summary>What the state adds, on top of everything.</summary>
            public void Finish()
            {
                if (_pieces.Count == 0) return;
                var first = _pieces[0];
                if (CanBeTouched(E))
                {
                    var least = _look.Size(Tap);
                    first.Hit = Box.AtLeast(least, least);
                    first.Part = E.Part;
                }
                else if (E.Part != "text" && E.Part != "art") first.Part = E.Part;
                switch (State)
                {
                    case State.Pressed when _look.Slice(first.Picture) == 0 || !first.Picture.EndsWith("_down", StringComparison.Ordinal):
                        Add("/Pressed", Box.Grown(-4), "edge_down", "shade", "art");
                        break;
                    case State.Loading when _pieces.All(p => p.Picture != "bone"):
                        Bone("/Soon", Box.Part(Box.Width * .3f, Box.Height * .4f, Box.Width * .4f, Box.Height * .2f));
                        break;
                    case State.Selected:
                        Add("/Chosen", Box.Grown(8), "edge_chosen", "chosen", "art");
                        Corner("/Tick", "tick", "chosen", right: true);
                        break;
                    case State.Disabled:
                        Corner("/Lock", "lock", "offText", right: true);
                        break;
                    case State.New:
                        Corner("/New", "new", "new", right: false);
                        break;
                }
                if (E.Mark == null) return;
                var at = new Box(Box.Right - 42, Box.Y - 14, 56, 56);
                Add("/Mark", at, "mark", "danger", "mark");
                _pieces.Add(new Piece(E.Id + "/Mark/Count", PieceKind.Word, at) { Text = E.Mark, Role = "small", Counts = "text" });
            }

            private void Corner(string name, string icon, string tint, bool right) =>
                Add(name, new Box(right ? Box.Right - 40 : Box.X - 12, Box.Y - 12, 52, 52), "icon_" + icon, tint, "mark");

            private void Add(string name, Box box, string picture, string tint, string counts) =>
                _pieces.Add(new Piece(E.Id + name, PieceKind.Picture, box) { Picture = picture, Tint = tint, Counts = counts });

            private void Bone(string name, Box box) => Add(name, box, "bone", "bone", "art");
        }
    }
}
