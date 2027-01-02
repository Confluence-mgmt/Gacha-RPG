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
            ["main-button"] = p => Button(p, "main", "main", "main"),
            ["second-button"] = p => Button(p, "button", p.E.Tint ?? "button", "button"),
            ["danger-button"] = p => Button(p, "button", "danger", "button"),
            ["icon-button"] = IconButton,
            ["tick-box"] = TickBox,
            ["tab"] = Tab,
            ["panel"] = Panel,
            ["pop-up"] = PopUp,
            ["bottom-bar"] = p => p.Picture("", p.Box, "bar_bottom", "bar", "art"),
            ["top-bar"] = p => p.Picture("", p.Box, "bar_top", "bar", "art"),
            ["title-plate"] = TitlePlate,
            ["name-plate"] = NamePlate,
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
            ["stage-row"] = StageRow,
            ["slider"] = Slider,
            ["switch"] = Switch,
            ["toast"] = Toast,
            ["empty-state"] = EmptyState,
            ["speech-box"] = SpeechBox,
            ["sticker"] = Sticker,
            ["number-roller"] = NumberRoller,
            ["text"] = Text,
            ["scrim"] = p => p.Picture("", p.Box, "ground", "scrim", "scrim"),
            ["art"] = Art,
        };

        private const string ElementColor = "element_", NameColor = "name_";

        /// <summary>
        /// The element that this part would tell by its color alone: a thing in a place for things, or the sign of one that stands by itself.
        /// Cards of units have their badge anyway. Null: it tells none, or the color means something else, as that of a player in a room.
        /// </summary>
        public static string? ElementByColor(Element e) =>
            (e.Part == "item-card" || e.Part == "art" && e.Art?.StartsWith("icon_", StringComparison.Ordinal) == true)
            && e.Tint?.StartsWith(ElementColor, StringComparison.Ordinal) == true ? e.Tint.Substring(ElementColor.Length) : null;

        private static void Art(Pen p)
        {
            var b = p.Box;
            // form lit, icon: the light of this element lies behind it, wider than it is.
            if (p.E.Form == "lit" && p.E.Icon != null) p.Picture("/Light", new Box(b.MiddleX - b.Height * .62f, b.Y - b.Height * .10f, b.Height * 1.24f, b.Height * 1.24f), "shine", "element_" + p.E.Icon, "art");
            p.Picture("", b, p.E.Art ?? "place", p.E.Tint ?? "", "art", p.E.Form == "cover");
            if (p.Shape is { } element) p.Badge("/Shape", b.Part(b.Width * .54f, b.Height * .54f, b.Width * .46f, b.Height * .46f), element, "mark");
        }

        // What a finger does something with. The others only show. The scrim takes every tap beside a pop-up.
        private static readonly HashSet<string> Touched = new HashSet<string>(StringComparer.Ordinal)
        {
            "main-button", "second-button", "danger-button", "icon-button", "tick-box", "tab", "unit-card", "item-card", "currency-chip",
            "banner-card", "list-row", "stage-row", "slider", "switch", "sticker", "scrim",
        };

        /// <summary>The parts of the add-on. text, art and scrim are what screens put between and behind them.</summary>
        public static IEnumerable<string> Names => Known.Keys.Where(k => k != "text" && k != "art" && k != "scrim");

        public static bool CanBeTouched(Element e) => e.Part == "art" ? e.HitNumbers != null : Touched.Contains(e.Part) && (e.Part != "currency-chip" || e.On) && (e.Part != "list-row" || e.Form != "button" && e.Form != "still") && (e.Part != "unit-card" || e.Form != "still");

        /// <summary>A finger does nothing on what is locked or not there yet.</summary>
        public static bool Answers(Element e) => CanBeTouched(e) && e.State != State.Disabled && e.State != State.Loading;

        /// <summary>What to draw for a part in this box, the first piece at the back.</summary>
        /// <param name="window">Where it can be seen, when it is a part of a list that moves.</param>
        /// <param name="taller">How many times as high as drawn the box is, for larger words: Placing.Taller.</param>
        /// <param name="room">Where its words may grow, if not in all of their place: Placing.RoomFor.</param>
        /// <param name="below">What the page has drawn before, the nearest part first: words without a plate of their own lie on it.</param>
        /// <param name="jewel">It is the one main call of its page: Jewel.</param>
        public static IReadOnlyList<Piece> Build(Element element, Box box, Look look, Box? window = null, float taller = 1, Box? room = null, IEnumerable<IReadOnlyList<Piece>>? below = null, bool jewel = false)
        {
            if (!Known.TryGetValue(element.Part, out var build)) throw new FormatException(element.Id + ": there is no part '" + element.Part + "'");
            var pen = new Pen(element, new Box(box.X, box.Y, box.Width, box.Height / taller), look) { Calls = jewel };
            build(pen);
            pen.Finish();
            if (element.Part == "art" && pen.Pieces.Count > 0) pen.Pieces[0].Turn = element.Turn;
            if (taller != 1) Larger.Stretch(pen.Pieces, box.Y, taller, look);
            foreach (var p in pen.Pieces) p.Window = window;
            Under.Mark(pen.Pieces, look, below);
            if (look.LetterScale > 1) Larger.Fit(pen.Pieces, look, room);
            return pen.Pieces;
        }

        /// <summary>A button less wide than this has a smaller sign, or "Menu" has no room beside it.</summary>
        private const float Narrow = 210;

        private static void Button(Pen p, string plate, string tint, string role)
        {
            var e = p.E;
            var b = p.Box;
            if (p.Dull) (tint, role) = ("off", "button");
            if (tint == "chosen") tint = "button"; // only what is chosen has the rim of gold, and a button is no choice
            if (e.Form == "round")
            {
                if (!p.Plate("disc", tint)) p.Icon("/Icon", b.Part(b.Width * .27f, b.Height * .12f, b.Width * .46f, b.Height * .46f), e.Icon ?? "map", role + "Icon");
                if (p.Calls) p.Ornament("/Wing", b, Jewel.Round, 1); // under the words: it cut the first and the last letter, and the cost (T-272)
                p.Word("/Label", b.Part(b.Width * .08f, b.Height * .565f, b.Width * .84f, b.Height * .22f), e.Text, role == "main" ? "mainBig" : "section");
                if (e.Text2 != null) p.Word("/Cost", b.Part(b.Width * .3f, b.Height * .81f, b.Width * .4f, b.Height * .13f), e.Text2, "small");
                return;
            }
            if (e.Form == "arch")
            {
                // It stands on the big round button, as wide as it.
                p.Plate("arch", tint);
                p.Word("/Label", b.Part(b.Width * .2f, b.Height * .2f, b.Width * .6f, b.Height * .4f), e.Text, "title");
                p.Word("/Line", b.Part(b.Width * .12f, b.Height * .62f, b.Width * .76f, b.Height * .28f), e.Text2, "label");
                return;
            }
            var back = e.Form == "back";
            // The one main call has end pieces of the same metal. They are in its plate, so it never reaches over its place.
            var calls = p.Calls && p.Ready;
            var painted = p.Plate(back ? "back" : calls ? Jewel.Call : plate, tint);
            var ink = !painted && tint == "main" ? p.InkOf(role) : ""; // dark letters on gold
            var sink = p.State == State.Pressed ? 4 : 0;
            float left = back ? 44 : calls ? p.Ends : 14, right = calls ? p.Ends : e.Text2 != null && (e.Icon == null || p.State == State.Disabled) ? 28 : 14; // a lock sits at that corner
            if (e.Icon != null && !painted)
            {
                // form big: the sign fills the left end.
                var big = e.Form == "big";
                if (big) left = 4;
                var size = big ? Math.Min(b.Height - 26, 128) : Math.Min(84, Math.Min(b.Height - 32, calls ? (b.Width - 2 * left) * .19f : b.Width * (b.Width < Narrow ? .21f : .27f))); // between the end pieces and on a narrow one the words need the room
                p.Icon("/Icon", b.Part(left + 4, (b.Height - size) / 2 + sink, size, size), e.Icon, role + "Icon");
                left += size + (big ? 4 : 12);
            }
            var two = e.Text2 != null;
            // A line under the label may be two, when the page breaks it: then both stand closer.
            if (two && e.Text2!.Contains('\n'))
            {
                p.Word("/Label", b.Part(left, 6 + sink, b.Width - left - right, b.Height * .38f), e.Text, e.Role ?? (painted ? "title" : role), color: ink);
                p.Word("/Line", b.Part(left, b.Height * .42f + sink, b.Width - left - right, b.Height * .58f - 4), e.Text2, role + "Small", lines: true, color: ink);
                return;
            }
            p.Word("/Label", b.Part(left, (two ? 12 : 8) + sink, b.Width - left - right, two ? b.Height * .52f - 10 : b.Height - 16), e.Text, e.Role ?? (painted ? "title" : role), color: ink);
            if (two) p.Word("/Line", b.Part(left, b.Height * .54f + sink, b.Width - left - right, b.Height * .46f - 14), e.Text2, role + "Small", color: ink);
        }

        private static void IconButton(Pen p)
        {
            var b = p.Box;
            if (p.E.Form == "picture")
            {
                // Nothing but a picture: a house of the town. Gray while it is not open. value: so much of its height hangs out below, as the rock behind the name.
                p.Picture("", new Box(b.X, b.Y, b.Width, b.Height * (1 + p.E.Value)), p.E.Art ?? "place", p.E.Tint ?? "", "art");
                return;
            }
            if (p.E.Form == "round")
            {
                // The word lies over the foot of the picture, as wide as the button.
                if (!p.Plate("disc", p.E.Tint ?? "button")) p.Icon("/Icon", b.Part(b.Width * .22f, b.Height * (p.E.Text == null ? .22f : .12f), b.Width * .56f, b.Height * .56f), p.E.Icon ?? "menu", "buttonIcon");
                p.Word("/Label", b.Part(0, b.Height - 52, b.Width, 50), p.E.Text, "number");
                return;
            }
            var painted = p.Plate("button", p.E.Tint ?? "button");
            var label = p.E.Text != null;
            var size = Math.Min(b.Width, b.Height - (label ? 34 : 0)) - 28;
            if (!painted) p.Icon("/Icon", b.Part((b.Width - size) / 2, label ? 10 : (b.Height - size) / 2, size, size), p.E.Icon ?? "menu", "buttonIcon");
            if (label) p.Word("/Label", b.Part(4, b.Height - 53, b.Width - 8, 38), p.E.Text, "small");
        }

        /// <summary>A box to tick, with its word below.</summary>
        private static void TickBox(Pen p)
        {
            var b = p.Box;
            var size = Math.Min(b.Width, b.Height - (p.E.Text == null ? 0 : 48));
            var box = b.Part((b.Width - size) / 2, 0, size, size);
            p.Plate("button", p.E.On ? "chosen" : "tab", box);
            if (p.E.On) p.Icon("/Sign", box.Grown(-size * .16f), "check", "onChosen");
            p.Word("/Label", b.Part(0, size + 4, b.Width, 44), p.E.Text, "label");
        }

        private static void Tab(Pen p)
        {
            var b = p.Box;
            var on = p.State == State.Selected;
            var painted = p.Plate(on ? "tab_on" : "tab", on ? "chosen" : p.E.Tint ?? "tab");
            var size = Math.Min(b.Width - 40, b.Height - 74);
            if (p.E.Icon != null && !painted) p.Icon("/Icon", b.Part((b.Width - size) / 2, 12, size, size), p.E.Icon, on ? "onChosen" : "buttonIcon");
            p.Word("/Label", p.E.Icon != null ? b.Part(4, b.Height - 58 - p.Raised, b.Width - 8, 44) : b.Part(8, 8, b.Width - 16, b.Height - 16), p.E.Text, p.E.Role ?? (on ? "tabOn" : "tab"));
        }

        private static void Panel(Pen p)
        {
            // A large one is the frame of its page, one in it or beside it is plain.
            if (p.E.Rect.Width >= 900 && p.E.Rect.Height >= 640 && p.E.At != Placing.List) p.Plate("window", "");
            else if (p.E.Form == "head")
            {
                // As a row of a list: what it is called stands on a band in the strong color.
                p.Plate("field", p.Hue);
                p.Picture("/Band", p.Box.Part(6, 6, p.Box.Width - 12, 44), "head", p.Hue, "art");
            }
            else p.Plate("panel", p.Hue);
            var top = 20f;
            if (p.E.Text != null)
            {
                p.Picture("/Band", p.Box.Part(6, 6, p.Box.Width - 12, 82), "head", p.Hue, "art"); // what it is about stands on the band, as in a row
                p.Word("/Title", p.Box.Part(28, 24, p.Box.Width - 56, 60), p.E.Text, "section", "left");
                top = 104;
            }
            if (p.E.Text2 != null) p.Word("/Words", p.Box.Part(28, top, p.Box.Width - 56, p.Box.Height - top - 20), p.E.Text2, "body", "left", lines: true);
        }

        private static void PopUp(Pen p)
        {
            var b = p.Box;
            p.Plate("popup", "raised");
            if (p.State != State.Loading) p.Picture("/Stone", b.Part(b.Width / 2 - 30, -38, 60, 80), Jewel.Stone, "", "art");
            p.Picture("/Pill", b.Part(b.Width * .05f, 36, b.Width * .9f, 84), "band_points", "title", "box");
            p.Word("/Pill/Title", b.Part(b.Width * .05f + 28, 40, b.Width * .9f - 56, 76), p.E.Text, p.E.Role ?? "section");
            p.Word("/Words", b.Part(48, 148, b.Width - 96, b.Height - 180), p.E.Text2, "body", "center", lines: true);
        }

        /// <summary>The name of a screen, on a plate cut at an angle, as every screen of the reference has it.</summary>
        private static void TitlePlate(Pen p)
        {
            p.Plate("title", p.E.Tint ?? "title");
            p.Word("/Title", p.Box.Part(48, 6, p.Box.Width * (p.E.Text2 == null ? 1 : .62f) - (p.E.Text2 == null ? 110 : 48), p.Box.Height - 12), p.E.Text, "section", "left");
            if (p.E.Text2 != null) p.Word("/Count", p.Box.Part(p.Box.Width * .62f, 6, p.Box.Width * .38f - 72, p.Box.Height - 12), p.E.Text2, "label", "right");
        }

        /// <summary>A name in the middle of a plate: the place where one is, a player, the group of an offer.</summary>
        private static void NamePlate(Pen p)
        {
            p.Plate("pill", p.E.Tint ?? "well");
            p.Word("/Name", p.Box.Grown(-6), p.E.Text, p.E.Role ?? "body");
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
            if (e.Form == "team" || e.Form == "still") // "still": it only shows, and no finger does anything with it
            {
                TeamCard(p);
                return;
            }
            if (e.Form == "stand")
            {
                StandingCard(p);
                return;
            }
            if (e.Form == "list")
            {
                ListCard(p);
                return;
            }
            p.Plate("card", ElementTint(e));
            var medium = e.Form == "medium";
            var art = medium ? b.Part(10, 10, b.Width - 20, b.Height - 118) : b.Grown(-10);
            p.Picture("/Face", art, e.Art ?? "face", "", "art", true);
            if (medium)
            {
                p.Word("/Name", b.Part(12, b.Height - 106, b.Width - 24, 48), e.Text, "label");
                Stars(p, b.Part(14, b.Height - 56, b.Width - 28, 42), Math.Max(e.Max, 5), e.Count);
            }
            else if (e.Text != null)
            {
                p.Picture("/Band", b.Part(10, b.Height - 54, b.Width - 20, 44), "band", "shade", "box");
                p.Word("/Level", b.Part(56, b.Height - 54, b.Width - 70, 44), e.Text, "small", "right");
            }
            p.Badge("/Element", medium ? b.Part(4, b.Height - 160, 52, 52) : b.Part(4, b.Height - 58, 52, 52), e.Icon ?? "fire", "mark");
        }

        /// <summary>So high is the dark foot of a card in a list, with the edge of the card under it.</summary>
        private const float ListFoot = 45;

        /// <summary>
        /// One of five beside each other in a list. The face is free, down to the chin (UnitListTests.NoPlateLiesOnAChin): element and level stand on the dark foot, and how far it is awakened and the lock (on) in the corners above. A sign of its state sits over
        /// the foot. Tint "off": it cannot be chosen, and a tap says why.
        /// </summary>
        private static void ListCard(Pen p)
        {
            var e = p.E;
            var b = p.Box;
            var dull = e.Tint == "off";
            p.MarksFrom = b.Height - 98;
            p.Plate("card", dull ? "off" : ElementTint(e));
            p.Picture("/Face", b.Part(16, 10, b.Width - 32, b.Width - 32), e.Art ?? "face", dull ? "off" : "", "art"); // square like the card: one that covers would be built again when the row walks
            p.Picture("/Band", b.Part(8, b.Height - ListFoot, b.Width - 16, ListFoot - 7), "band", "shade", "box");
            p.Word("/Level", b.Part(50, b.Height - ListFoot - 1, b.Width - 64, 40), e.Text, "small", "right");
            p.Badge("/Element", b.Part(4, b.Height - 53, 48, 48), e.Icon ?? "fire", "mark");
            for (var i = 0; i < Math.Max(e.Max, p.Walks ? 2 : 0); i++) p.Picture("/Orb " + (i + 1), i < e.Max ? b.Part(12 + i * 23, 26, 24, 24) : p.NoRoom, i < e.Count ? "orb_on" : "orb", i < e.Count ? "ready" : "edge", "art");
            if (e.On || p.Walks) p.Icon("/Locked", e.On ? b.Part(b.Width - 48, 24, 40, 40) : p.NoRoom, "lock", "sign", "mark");
        }

        /// <summary>So many letters have room on a TeamCard, large and small.</summary>
        private const int Large = 11, Small = 16;

        /// <summary>One of the four in the head of the team screens: the figure on its lit platform, level and luck.</summary>
        private static void TeamCard(Pen p)
        {
            var e = p.E;
            var b = p.Box;
            p.Plate("card", ElementTint(e));
            var inside = b.Grown(-10);
            p.Picture("/Place", inside, "place", "", "art", true);
            var wide = Math.Min(inside.Width, (b.Height - 130) * 200 / 240);
            p.Picture("/Figure", new Box(b.MiddleX - wide / 2, b.Bottom - 112 - wide * 1.2f, wide, wide * 1.2f), e.Art ?? "fighter", "", "art");
            p.Badge("/Element", b.Part(14, 40, 56, 56), e.Icon ?? "fire", "mark");
            p.Picture("/Band", b.Part(10, b.Height - 106, b.Width - 20, 96), "band", "shade", "box");
            // A name can be longer than the card is wide: then it is smaller, and a very long one only its first word.
            var text = e.Text is { Length: > Small } full && full.IndexOf(' ') is var first && first > 0 ? full.Substring(0, first) : e.Text;
            p.Word("/Band/Level", b.Part(20, b.Height - 104, b.Width - 40, 46), text, text?.Length > Large ? "small" : "number");
            p.Word("/Band/Luck", b.Part(20, b.Height - 58, b.Width - 40, 44), e.Text2, "label");
        }

        /// <summary>Under the feet of a StandingCard there is so much of it (of a low one, up to LowCard high, less: its plate lies on the front of the platform), and in the picture of a platform they stand so far from the top.</summary>
        public const float UnderFeet = 124, UnderFeetLow = 90, PlatformFeet = 336, LowCard = 380;

        /// <summary>
        /// One of the four on the strip of the team pages, without any box: a platform lit in the color of the element, the figure on it in whole pixels, below it level and luck. Without art it is a free
        /// place, a dim platform. value: so many pixels he stands beside the middle, to have room for a long weapon. The strip itself is a picture of the page (Units/Logic/TeamStrip.cs); which file is what: Units/pictures.json.
        /// </summary>
        private static void StandingCard(Pen p)
        {
            var e = p.E;
            var b = p.Box;
            var low = p.E.Rect.Height <= LowCard;
            var (middle, feet) = (b.Width / 2, b.Height - (low ? UnderFeetLow : UnderFeet));
            p.MarksFrom = 0;
            p.FlagAt = b.Part(middle - 74, low ? 0 : feet + 4, 148, 36);
            // Platform and figure are wider than the place: pictures that take no tap. What counts as he is his plate, and it takes the taps of the whole place, no more.
            p.Picture("/Platform", b.Part(middle - 150, feet - PlatformFeet, 300, 400), "platform_" + (e.Art == null || e.Icon == null ? "free" : e.Icon), "", "art");
            // One group in the middle: the sign of the element, and beside it level over luck.
            var plate = b.Part(middle - 106, feet + (low ? 6 : 40), 212, 84);
            p.Picture("", plate, "platform_plate", "", "box");
            if (e.Art == null)
            {
                p.Word("/Free", plate.Part(20, 18, 172, 48), e.Text, "label");
                return;
            }
            if (p.State != State.Loading) p.Picture("/Figure", b.Part(middle - 240 + e.Value, feet - 416 + (p.State == State.Pressed ? 4 : 0), 480, 416), e.Art, "", "art");
            if (e.Icon != null) p.Badge("/Element", plate.Part(20, 19, 46, 46), e.Icon, "mark");
            p.Word("/Level", plate.Part(68, 4, 126, 42), e.Text, "number");
            p.Word("/Luck", plate.Part(68, 42, 126, 36), e.Text2, "small");
        }

        /// <summary>One fighter under the field: face, at most five signs, health, skill, three rings and how far the big attack is.</summary>
        private static void BattleCard(Pen p)
        {
            var e = p.E;
            var b = p.Box;
            var ready = e.Count > 0;
            var low = e.Value < .25f;
            p.Plate(ready ? "card_ready" : "card", low ? "danger" : ready ? "ready" : "edge");
            var face = b.Part(10, 10, b.Width - 20, b.Height - 122);
            p.Picture("/Face", face, e.Art ?? "face", "", "art", true);
            p.Badge("/Element", b.Part(6, 90, 56, 56), e.Icon ?? "fire", "mark");
            p.MarksFrom = 40;
            if (e.Text != null) p.Above = 12;
            // What it can do now breaks out at the top. Its shape says it too: none, plain, pointed.
            if (e.Text != null)
            {
                var band = b.Part(6, -14, b.Width - 12, 52);
                p.Picture("/Word", band, e.Count > 1 ? "band_points" : "band", ready ? "ready" : "shade", "mark");
                p.Word("/Word/Text", band.Grown(-2), e.Text, "ready");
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
            var size = waiting ? 54 : Math.Min(b.Height - 58, b.Width * .56f);
            // art: the thing itself, larger, and the sign of its kind small: beside the level, or over a name, which needs the whole width. In the fight art is who it is for.
            var itself = e.Form != "battle" && e.Art != null;
            if (itself)
            {
                size = Math.Min(b.Height - (e.Icons.Length > 0 ? 60 : 44), b.Width * .74f);
                p.Picture("/Icon", b.Part((b.Width - size) / 2, 6, size, size), e.Art!, p.Dull ? "off" : "", "art");
            }
            else p.Icon("/Icon", b.Part(e.Form == "battle" ? 58 : (b.Width - size) / 2 - (e.Count > 0 ? 16 : 0), 8, size, size), e.Icon ?? "blade", waiting ? "faded" : "buttonIcon");
            if (itself || p.Walks) p.Icon("/Kind", itself ? b.Part(12, b.Height - (b.Width > b.Height * 1.3f ? 90 : 46), 34, 34) : p.NoRoom, e.Icon ?? "blade", "buttonIcon", "mark");
            // icons: small signs in a row over the last line, such as how many stars it has.
            for (var i = 0; i < Math.Max(e.Icons.Length, p.Walks ? 5 : 0); i++)
                p.Icon("/Sign " + (i + 1), i < e.Icons.Length ? b.Part(b.Width / 2 - 11 * e.Icons.Length + 22 * i, b.Height - 68, 24, 24) : p.NoRoom, i < e.Icons.Length ? e.Icons[i] : "star", "star", "mark");
            p.Word("/Name", b.Part(8, b.Height - 50, b.Width - 16, 42), e.Text, waiting ? "smallQuiet" : "small");
            if (e.Form == "battle")
            {
                p.Icon("/Target", b.Part(8, waiting ? 14 : 32, 42, 42), "target_" + (e.Art ?? "foe"), "sign", "mark");
                if (!waiting) return;
                p.MarksFrom = -30; // over the edge, clear of the target sign
                p.Word("/Seconds", b.Part(b.Width - 126, 8, 80, 54), e.Text2, "numberBig", "right");
                p.Bar("/Wait", b.Part(12, b.Height - 66, b.Width - 24, 18), 1 - e.Value, kind);
            }
            else if (e.Max > 0 || e.Count > 0 || p.Walks)
            {
                var star = e.Max > 0 || e.Count > 0;
                p.Icon("/Star", star ? b.Part(b.Width - 54, 46, 50, 50) : p.NoRoom, "star", "star", "mark");
                p.Word("/Star/Count", star ? b.Part(b.Width - 54, 49, 50, 46) : p.NoRoom, star ? Number(e.Count) : "", "onStar", keep: p.Walks);
            }
            if ((e.On || p.Walks) && e.Form != "battle") p.Icon("/Locked", e.On ? b.Part(4, 8, 40, 40) : p.NoRoom, "lock", "sign", "mark");
            if (p.Shape != null || p.Walks && p.HasShapes) p.Badge("/Shape", p.Shape != null ? b.Part(4, b.Height - 104, 52, 52) : p.NoRoom, p.Shape ?? "fire", "mark");
        }

        private static void CurrencyChip(Pen p)
        {
            var b = p.Box;
            p.Plate("pill", "well");
            p.Icon("/Icon", b.Part(6, (b.Height - 60) / 2, 60, 60), p.E.Icon ?? "gold", p.ColorOf(p.E.Icon ?? "gold"));
            var plus = p.E.On ? 48 : 0;
            p.Word("/Number", b.Part(66, 6, b.Width - 80 - plus, b.Height - 12), p.E.Text, "number", "right");
            if (p.E.On) p.Icon("/More", b.Part(b.Width - 56, (b.Height - 44) / 2, 44, 44), p.E.Form == "info" ? "info" : "plus", "chosen");
        }

        private static void ProgressRing(Pen p)
        {
            var b = p.Box;
            p.Ring("", b, 1, "well");
            p.Ring("/Fill", b, p.State == State.Loading ? 0 : p.E.Value, p.E.Tint ?? "progress");
            if (p.E.Icon != null) p.Icon("/Icon", b.Grown(-b.Width * .28f), p.E.Icon, "buttonIcon");
            else p.Word("/Number", b.Part(b.Width * .2f, b.Height * .34f, b.Width * .6f, b.Height * .32f), p.E.Text ?? Percent(p.E.Value), "number");
        }

        /// <summary>12 points of a phone 375 wide.</summary>
        private const float Edge = 35;

        private static void ProgressBar(Pen p)
        {
            var b = p.Box;
            var words = p.E.Text != null;
            if (words && p.State != State.Loading)
            {
                // Nothing to read within 12 points of the edge of the glass. Its place, which the top bar measures, stays.
                float left = Math.Max(0, Edge - p.E.Rect.X), right = Math.Max(0, p.E.Rect.Right - (Placing.DrawnWidth - Edge));
                b = b.Part(left, 0, b.Width - left - right, b.Height);
            }
            p.Bar("", words ? b.Part(0, b.Height - 30, b.Width, 30) : b, p.State == State.Loading ? 0 : p.E.Value, p.E.Tint ?? "progress", p.E.Lost, "box");
            for (var i = 1; i < p.E.Max; i++) p.Picture("/Step " + i, new Box(b.X + b.Width * i / p.E.Max - 3, b.Bottom - Math.Min(30, b.Height), 6, Math.Min(30, b.Height)), "line", "shade", "art");
            if (!words) return;
            p.MarksFrom = b.Height - 24;
            p.Word("/Name", b.Part(0, 0, p.E.Text2 == null ? b.Width : b.Width * .6f, b.Height - 32), p.E.Text, "body", "left");
            if (p.E.Text2 != null) p.Word("/Number", b.Part(b.Width * .6f, 0, b.Width * .4f, b.Height - 32), p.E.Text2, "body", "right");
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
            if (p.E.Form == "waits") return; // beside the glass, until it is its turn: nothing is drawn of it
            if (p.E.Form == "place")
            {
                PlaceBanner(p);
                return;
            }
            p.Plate("card", p.E.Tint ?? "edge");
            p.Picture("/Art", b.Grown(-10), p.ForBanner(p.E.Art ?? "place"), "", "art", true);
            p.Picture("/Band", b.Part(10, b.Height - 74, b.Width - 20, 64), "band", "shade", "box");
            p.Word("/Title", b.Part(24, b.Height - 74, b.Width - 48, 64), p.E.Text, p.E.Role ?? "button", "left");
            // What kind it is stands at the left, how long it stays at the right.
            if (p.E.Tag != null)
            {
                p.Picture("/Kind", b.Part(24, 46, Math.Min(b.Width * .36f, 260), 48), "band_points", "support", "box");
                p.Word("/Kind/Word", b.Part(48, 46, Math.Min(b.Width * .36f, 260) - 48, 48), p.E.Tag, "small");
            }
            if (p.E.Text2 == null) return;
            var left = b.Part(b.Width - 274, 14, 260, 56);
            p.Picture("/Left", left, "band_points", "danger", "box");
            p.Word("/Left/Time", left.Grown(-4), p.E.Text2, "small");
        }

        /// <summary>
        /// A place to go to: its picture is dark at the left, and there its name stands large, in the color of its element (role). icon: the picture of a hero cut
        /// out, who stands before it, a little higher than the frame.
        /// </summary>
        private static void PlaceBanner(Pen p)
        {
            var b = p.Box;
            p.Plate("card", p.E.Tint ?? "edge");
            p.Picture("/Art", b.Grown(-10), p.E.Art ?? "place", "", "art", true);
            if (p.E.Tint == "off") p.Picture("/Dull", b.Grown(-10), "ground", "scrim", "art"); // not open yet
            var room = b.Width * (b.Width < 700 ? .94f : .70f);
            if (p.E.Icon != null && p.State != State.Loading)
            {
                // In one that a short list has made higher there is room under the flag for all of him, and he leaves the name its place.
                var flagged = p.E.Text2 != null;
                var grown = b.Height > p.E.Rect.Height * 1.25f;
                var high = Math.Min(b.Height + (grown && flagged ? -70 : 8), grown ? Math.Max(p.E.Rect.Height + 8, b.Width * .38f) : p.E.Rect.Height + 8);
                var hero = b.Part(b.Width - high * 1.1f - (flagged && !grown ? 200 : 40), b.Height - 10 - high, high * 1.1f, high);
                p.Picture("/Hero", hero, p.E.Icon, "", "art");
                room = hero.X - b.X + 40; // the hair and the sleeve reach less far than the picture
            }
            // From below: a line that says what is there, over it the name, and before the name the sign of its element. The color alone would say it to nobody.
            var line = b.Height < 200 ? 74 : 92;
            var from = 32f;
            var foot = b.Height - 14 - (p.E.Text3 == null ? 0 : 42);
            if (p.E.Role?.StartsWith(NameColor, StringComparison.Ordinal) == true)
            {
                p.Icon("/Element", b.Part(26, foot - line + 14, 64, 64), ElementColor + p.E.Role.Substring(NameColor.Length), "", "mark");
                from = 98;
            }
            p.Word("/Title", b.Part(from, foot - line, room - from, line), p.E.Text, p.E.Role ?? "title", "left");
            p.Word("/Line", b.Part(34, b.Height - 60, room - 34, 44), p.E.Text3, "label", "left");
            if (p.E.Tag != null)
            {
                p.Picture("/Kind", b.Part(24, 28, 220, 48), "band_points", p.E.Tint == "off" ? "off" : "support", "box");
                p.Word("/Kind/Word", b.Part(48, 28, 172, 48), p.E.Tag, "small");
            }
            if (p.E.Text2 == null) return;
            var left = b.Part(b.Width - 274, 14, 260, 56);
            p.Picture("/Left", left, "band_points", "danger", "box");
            p.Word("/Left/Time", left.Grown(-4), p.E.Text2, "small");
        }

        /// <summary>What kind of equipment has this sign (Things.Kind): its cell has the color of the kind.</summary>
        private static readonly Dictionary<string, string> KindOfSign = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["blade"] = "physical",
            ["staff"] = "magic",
            ["shield"] = "defense",
            ["heal"] = "heal",
            ["horn"] = "support",
        };

        private static void ListRow(Pen p)
        {
            var e = p.E;
            var b = p.Box;
            // With a line of its own under it the name stands on the head of the row. One line alone has the row in one color: nothing runs behind its letters.
            p.Plate(e.Text2 != null || e.Text == "" && b.Height >= 100 ? "row" : "single", p.Hue);
            var left = 24f;
            if (e.Art != null || e.Icon != null)
            {
                var size = b.Height - 32;
                // Everything lies in the same cell, in the color of its kind. A face fills it to the rim, a thing has air around it.
                if (p.State != State.Loading) p.Picture("/Cell", b.Part(18, 16, size, size), "cell", e.Art != null && e.Icon != null && KindOfSign.TryGetValue(e.Icon, out var kind) ? kind : "", "art");
                if (e.Art != null) p.Picture("/Face", b.Part(18, 16, size, size).Grown(e.Art.StartsWith("head_", StringComparison.Ordinal) || e.Art.StartsWith("face_", StringComparison.Ordinal) ? -size * .05f : -size * .09f), e.Art, "", "art");
                else p.Icon("/Icon", b.Part(18, 16, size, size).Grown(-size * .09f), e.Icon!, "buttonIcon");
                left = size + 36;
            }
            // form words: at the right end stands a sentence, in up to two lines.
            // form button: the right end is free for a button of its own, such as Use, and the row itself takes no taps.
            // form still: it takes no taps either, and has the measures of a row that does, for a list with both.
            var right = e.Form == "button" ? 240f : 72f;
            if (e.Form != "button" && e.Form != "still") p.Icon("/Go", b.Part(b.Width - 60, (b.Height - 48) / 2, 48, 48), "next", "faded");
            if (e.Text3 != null)
            {
                if (e.Form == "button") p.Word("/Value", b.Part(b.Width - 270, 14, 220, 46), e.Text3, "label", "right");
                else if (e.Form == "words") p.Word("/Value", b.Part(b.Width - right - 220, b.Height / 2 - 45, 220, 90), e.Text3, "label", "right", lines: true);
                else p.Word("/Value", b.Part(b.Width - right - 220, b.Height / 2 - 30, 220, 60), e.Text3, "number", "right");
                right += e.Form == "button" ? 0 : 236;
            }
            if (e.Max > 0)
            {
                for (var i = 0; i < e.Max; i++)
                    p.Icon("/Goal " + (i + 1), b.Part(b.Width - right - (e.Max - i) * 50, (b.Height - 46) / 2, 46, 46), i < e.Count ? "done" : "open", i < e.Count ? "star" : "faded");
                right += e.Max * 50 + 12;
            }
            var two = e.Text2 != null;
            p.Word("/Name", b.Part(left, two ? b.Height / 2 - 54 : b.Height / 2 - 30, b.Width - left - right, 60), e.Text, "body", "left");
            if (two) p.Word("/Line", b.Part(left, b.Height / 2 + 6, b.Width - left - right, e.Role == null ? 44 : 60), e.Text2, e.Role ?? "quiet", "left"); // role: it is what the row is for, such as a reward
        }

        /// <summary>
        /// A stage: name, goals, how it is played, how hard, one sentence, battles and energy. The last 150 at the right stay free
        /// for the button with the magnifier: it is a part of its own.
        /// </summary>
        private static void StageRow(Pen p)
        {
            var e = p.E;
            var b = p.Box;
            // The name stands on a head in the strong color, all that is small on the dark field under it.
            p.Plate("field", p.Hue);
            p.Picture("/Head", b.Part(6, 6, b.Width - 12, 84), "head", p.Hue, "art");
            if (!string.IsNullOrEmpty(e.Text2)) p.Picture("/Inset", b.Part(16, 144, b.Width - 334, b.Height - 156), "inset", "", "art");
            p.Free = 150;
            p.Word("/Name", b.Part(28, 26, b.Width - 360, 58), e.Text, "body", "left");
            // form no-goals: a stage that never has any, such as a daily one. Three empty ones would say that it does.
            for (var i = 0; i < (e.Form == "no-goals" ? 0 : Math.Max(3, e.Icons.Length)); i++)
                p.Icon("/Goal " + (i + 1), b.Part(b.Width - 322 + i * 56, 30, 50, 50), i < e.Count ? "done" : "open", i < e.Count ? "star" : "faded");
            p.Mark("/Players", b.Part(28, 101, 168, 42), e.Tag, "players");
            for (var i = 0; i < Math.Min(10, e.Max); i++) p.Icon("/Hard " + (i + 1), b.Part(212 + i * 44, 102, 40, 40), "star", "star");
            p.Word("/Words", b.Part(28, 150, b.Width - 350, b.Height - 160), e.Text2, "quiet", "left", lines: true);
            p.Word("/Cost", b.Part(b.Width - 310, 150, 284, b.Height - 160), e.Text3, "label", "right", lines: true);
        }

        /// <summary>The value under a finger. The knob ends inside the bar, so its middle does not reach the very ends.</summary>
        public static float SliderValue(Box box, float x) => Math.Min(1, Math.Max(0, (x - box.X - Knob / 2) / (box.Width - Knob)));

        private const float Knob = 68;

        private static void Slider(Pen p)
        {
            var b = p.Box;
            p.Bar("", new Box(b.X, b.MiddleY - 16, b.Width, 32), p.E.Value, "progress", 0, "box");
            p.Picture("/Knob", new Box(b.X + (b.Width - Knob) * p.E.Value, b.MiddleY - Knob / 2, Knob, Knob), "knob", "gold", "art");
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
            p.Plate("panel", "bar");
            var size = Math.Min(180, b.Height * .4f);
            p.Icon("/Icon", b.Part((b.Width - size) / 2, b.Height * .08f, size, size), p.E.Icon ?? "chest", "faded");
            p.Word("/Title", b.Part(24, b.Height * .52f, b.Width - 48, 66), p.E.Text, "section");
            p.Word("/Words", b.Part(40, b.Height * .52f + 70, b.Width - 80, b.Height * .48f - 86), p.E.Text2, "body", "center", lines: true);
        }

        private static void SpeechBox(Pen p)
        {
            var b = p.Box;
            p.Plate("speech", "raised", b.Part(0, 24, b.Width, b.Height - 24));
            var plate = b.Part(48, 0, Math.Min(b.Width * .55f, 420), 60);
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
            p.Plate("row", "bar");
            var third = b.Width / 3;
            p.Word("/Old", b.Part(16, 8, third - 32, b.Height - 16), p.E.Text, "quiet", "left");
            p.Icon("/Arrow", b.Part(third - 34, b.Height / 2 - 24, 48, 48), "next", "faded");
            p.Word("/Now", b.Part(third + 16, 8, third - 8, b.Height - 16), p.E.Text2, "numberBig");
            p.Word("/Change", b.Part(2 * third + 8, 8, third - 24, b.Height - 16), p.E.Text3, "gain", "right");
        }

        /// <summary>
        /// Words of the page. The role of a label can have a colored mark behind it. "count" is a label and its number, such as "Battles 3": the mark lies behind the label, and the number stands beside it, large.
        /// </summary>
        private static void Text(Pen p)
        {
            var (e, b, role) = (p.E, p.Box, p.E.Role ?? "body");
            var mark = p.MarkOf(role);
            if (mark == "" || string.IsNullOrEmpty(e.Text) || p.State != State.Normal)
            {
                p.Word("", b, e.Text, role, e.Align ?? "left", e.On);
                return;
            }
            var cut = role == "count" ? e.Text!.LastIndexOf(' ') : -1;
            if (role == "count" && cut < 0)
            {
                p.Word("", b, e.Text, "number", e.Align ?? "left");
                return;
            }
            var word = cut < 0 ? e.Text! : e.Text!.Substring(0, cut);
            float high = Math.Min(b.Height, 44), wide = cut < 0 ? Math.Min(b.Width + 10, 88) : 34 + word.Length * 15.5f, number = cut < 0 ? 0 : 14 + (e.Text!.Length - cut - 1) * 24;
            var x = e.Align == "right" ? b.Width - wide - number : cut < 0 ? -8 : 0;
            var plate = b.Part(x, (b.Height - high) / 2, wide, high);
            p.Picture("/Under", plate, mark, "", "art");
            p.Word(cut < 0 ? "" : "/Label", plate, word, role);
            if (cut >= 0) p.Word("", b.Part(x + wide, 0, number, b.Height), e.Text!.Substring(cut + 1), "number", "right");
        }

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

            /// <summary>How far under the top of the part the signs of its state sit.</summary>
            public float MarksFrom { get; set; } = -14;

            /// <summary>Where the flag of this part hangs, if not at its top.</summary>
            public Box? FlagAt { get; set; }

            /// <summary>How far something breaks out over the top, so that the frame of a selected part goes round it.</summary>
            public float Above { get; set; }

            /// <summary>How much of the right end takes no tap, because another part lies there.</summary>
            public float Free { get; set; }

            /// <summary>It is the one main call of its page.</summary>
            public bool Calls { get; set; }

            /// <summary>It can be used now.</summary>
            public bool Ready => State != State.Disabled && State != State.Loading && !Dull;

            /// <summary>The color of a row or a box: that of its page, if it says none of its own.</summary>
            public string Hue => E.Tint is null or "panel" ? _look.Hue : E.Tint;
            public Element E { get; }
            public Box Box { get; }
            public State State => E.State;

            /// <summary>It cannot be done now, but a tap still says why.</summary>
            public bool Dull => E.Tint == "off" && E.Part.EndsWith("-button", StringComparison.Ordinal);
            public IReadOnlyList<Piece> Pieces => _pieces;

            /// <summary>How much higher a word over the foot of a picture stands when it is larger, so that it does not lie on the frame.</summary>
            public float Raised => 40 * (_look.LetterScale - 1);

            public bool HasShapes => _look.ElementShapes;

            /// <summary>The element whose shape this part has to show, or null.</summary>
            public string? Shape => HasShapes ? ElementByColor(E) : null;

            /// <summary>Gold has a color of its own, a chest does not need one.</summary>
            public string ColorOf(string icon) => _look.HasColor(icon) ? icon : "sign";

            /// <summary>The color of the words of a plate that is painted in one color for all looks.</summary>
            public string InkOf(string role) => _look.Role(role).Color;

            /// <summary>The picture behind a word of this role, or "".</summary>
            public string MarkOf(string role) => _look.Role(role).Mark is { Length: > 0 } mark ? "mark-" + mark : "";

            /// <summary>True: the look has painted this plate for the very sign that the part shows, such as button-arena, and the sign with it.</summary>
            /// <summary>So wide is each of the end pieces of the main call, and a little air. Nothing lies on them.</summary>
            public float Ends => _look.Slice(Jewel.Call + "-main") + 4;

            public bool Plate(string picture, string tint, Box? at = null)
            {
                if (State == State.Disabled) tint = "off";
                // button-heal is a button in the color of healing and not the painted one with that sign: the slot for a healing item was a plain field (T-250).
                var sign = tint != "off" && E.Icon != null && !_look.HasColor("plate_" + E.Icon) && _look.Has(picture + "-" + E.Icon);
                if (sign) (picture, tint) = (picture + "-" + E.Icon, "");
                else (picture, tint) = InColor(picture, tint);
                // Sunk in and flat are other pictures, if the look has them: a shape, not only a color.
                var name = State == State.Pressed && _look.Has(picture + "_down") ? picture + "_down"
                    : State == State.Disabled && _look.Has(picture + "_flat") ? picture + "_flat" : picture;
                Picture("", at ?? Box, name, tint, "box");
                return sign;
            }

            /// <summary>
            /// A look may paint a picture once more for one color, such as button-heal. It is drawn as it is painted: a gold frame stays gold,
            /// where a tint would color all of it. Pictures of the look that do not come in colors are tinted.
            /// </summary>
            private (string Picture, string Tint) InColor(string picture, string tint) =>
                tint != "" && _look.Has(picture + "-" + tint) ? (picture + "-" + tint, "") : (picture, tint);

            /// <summary>A tall picture loses its best part on a wide card. A look may bring another cut of it, such as place-banner.</summary>
            public string ForBanner(string picture) => _look.Has(picture + "-banner") ? picture + "-banner" : picture;

            public void Picture(string name, Box box, string picture, string tint, string counts, bool cover = false)
            {
                if (State == State.Disabled && tint == "ready") tint = "off";
                (picture, tint) = InColor(picture, tint);
                if (State == State.Loading && name != "" && (picture.StartsWith("band", StringComparison.Ordinal) || !_look.Has(picture))) Bone(name, box);
                else _pieces.Add(new Piece(E.Id + name, PieceKind.Picture, box) { Picture = picture, Tint = tint, Counts = counts, Cover = cover });
            }

            /// <summary>Gold round the plate. Only on a part that can be used: what is dull or still loads calls nobody.</summary>
            public void Ornament(string name, Box box, string picture, int layer)
            {
                if (!Ready) return;
                _pieces.Insert(layer == 0 ? 0 : _pieces.Count, new Piece(E.Id + name, PieceKind.Picture, box) { Picture = picture });
            }

            public void Icon(string name, Box box, string icon, string tint, string counts = "box")
            {
                if (State == State.Loading) Bone(name, box.Grown(-box.Width * .12f));
                else if (icon.StartsWith("element_", StringComparison.Ordinal))
                {
                    // The badge of an element is a sign too, with a picture and colors of its own.
                    (icon, tint) = InColor(icon, State == State.Disabled || Dull ? "faded" : icon);
                    _pieces.Add(new Piece(E.Id + name, PieceKind.Picture, box) { Picture = icon, Tint = tint, Counts = counts });
                }
                else _pieces.Add(new Piece(E.Id + name, PieceKind.Picture, box) { Picture = "icon_" + icon, Tint = State == State.Disabled ? "faded" : tint, Counts = counts });
            }

            public void Badge(string name, Box box, string element, string counts)
            {
                if (State == State.Loading && name != "") Bone(name, box);
                else
                {
                    var (picture, tint) = InColor("element_" + element, State == State.Disabled ? "faded" : "element_" + element);
                    _pieces.Add(new Piece(E.Id + name, PieceKind.Picture, box) { Picture = picture, Tint = tint, Counts = counts });
                }
            }

            /// <summary>A short label in the middle of its mark, if the look has one for it.</summary>
            public void Mark(string name, Box box, string? text, string role)
            {
                if (!string.IsNullOrEmpty(text) && State != State.Loading && MarkOf(role) is { Length: > 0 } mark) Picture(name + "/Under", box, mark, "", "art");
                Word(name, box, text, role);
            }

            public void Ring(string name, Box box, float share, string tint) =>
                _pieces.Add(new Piece(E.Id + name, PieceKind.Ring, box) { Picture = "ring", Share = share, Tint = State == State.Disabled && name != "" ? "off" : tint, Counts = name == "" ? "box" : "art" });

            public void Bar(string name, Box box, float share, string tint, float lost = 0, string counts = "box")
            {
                _pieces.Add(new Piece(E.Id + name, PieceKind.Picture, box) { Picture = "bar", Tint = "edge", Counts = counts });
                if (State == State.Loading) return;
                var inside = box.Grown(-Math.Min(5, box.Height * .2f));
                var full = Math.Min(1, Math.Max(0, share));
                // What was just taken away stays visible for a moment, behind what is left.
                if (lost > 0) _pieces.Add(new Piece(E.Id + name + "/Lost", PieceKind.Picture, inside.Part(0, 0, inside.Width * Math.Min(1, full + lost), inside.Height)) { Picture = "bar_fill", Tint = "lost" });
                if (full > 0) _pieces.Add(new Piece(E.Id + name + "/Fill", PieceKind.Picture, inside.Part(0, 0, inside.Width * full, inside.Height)) { Picture = "bar_fill", Tint = State == State.Disabled ? "off" : tint });
            }

            public void Word(string name, Box box, string? text, string role, string align = "center", bool lines = false, bool keep = false, string color = "")
            {
                if (string.IsNullOrEmpty(text) && !keep) return;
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
                    Text = text!,
                    Role = role,
                    Align = align,
                    Lines = lines,
                    Counts = "text",
                    WordColor = (State == State.Disabled || Dull) && role != "onStar" ? "offText" : color,
                });
            }

            /// <summary>What the state adds, on top of everything.</summary>
            public void Finish()
            {
                if (_pieces.Count == 0) return;
                // The piece that has the name of the part. A platform lies behind it.
                var first = _pieces.FirstOrDefault(p => p.Id == E.Id) ?? _pieces[0];
                if ((CanBeTouched(E) || E.Swipe != null) && E.Part != "scrim")
                {
                    var least = _look.Size(Tap);
                    first.Hit = new Box(Box.X, Box.Y, Box.Width - Free, Box.Height).AtLeast(least, least);
                    if (E.HitNumbers is { } h)
                    {
                        float wide = Box.Width / E.Rect.Width, high = Box.Height / E.Rect.Height;
                        first.Hit = Box.Part((h[0] - E.Rect.X) * wide, (h[1] - E.Rect.Y) * high, h[2] * wide, h[3] * high).AtLeast(least, least);
                    }
                    // A painted house that a finger may touch is a picture and no part of the kit, although it is pressed like a button. So it says no name: tools/ui, "A part is never art".
                    if (E.Part != "art" && !(E.Part == "icon-button" && E.Form == "picture")) first.Part = E.Part;
                }
                else if (E.Part != "text" && E.Part != "art" && E.Part != "scrim" && E.Part != "star-row") first.Part = E.Part;
                switch (State)
                {
                    case State.Pressed when E.Form != "stand" && !first.Picture.EndsWith("_down", StringComparison.Ordinal):
                        // Right on the plate, under the words: they stay as clear as before.
                        _pieces.Insert(_pieces.IndexOf(first) + 1, new Piece(E.Id + "/Pressed", PieceKind.Picture, Box) { Picture = "edge_down", Tint = "shade" });
                        break;
                    case State.Loading when _pieces.All(p => p.Picture != "bone"):
                        Bone("/Soon", Box.Part(Box.Width * .3f, Box.Height * .4f, Box.Width * .4f, Box.Height * .2f));
                        break;
                    case State.Selected:
                        Add("/Chosen", new Box(Box.X, Box.Y - Above, Box.Width, Box.Height + Above).Grown(8), "edge_chosen", "chosen", "art");
                        Corner("/Tick", "tick", "chosen", right: true);
                        // A card that is one of many says it across as well.
                        if (E.Text3 == null || !E.Part.EndsWith("-card", StringComparison.Ordinal)) break;
                        Picture("/Across", Box.Part(6, Box.Height / 2 - 26, Box.Width - 12, 52), "band", "shade", "mark");
                        Word("/Across/Word", Box.Part(8, Box.Height / 2 - 24, Box.Width - 16, 48), E.Text3, "small");
                        break;
                    case State.Disabled:
                        Corner("/Lock", "lock", "offText", right: true);
                        break;
                    case State.New:
                        Corner("/New", "new", "new", right: false);
                        break;
                }
                if (E.Flag != null || Walks)
                {
                    // Over a tab it is as wide as the tab. Over anything else it starts beside the sign for new.
                    var wide = E.Part == "tab" ? Box.Width - 8 : Math.Min(Box.Width - 100, 300);
                    var flag = E.Part == "tab" ? Box.Part(4, -30, wide, 44) : Box.Part(48, -20, wide, 54);
                    if (Box.Width < 220 && E.Part.EndsWith("-card", StringComparison.Ordinal)) flag = Box.Part(30, -14, Box.Width - 40, 40);
                    if (E.FlagRole != null) flag = Box.Part(20, -26, Box.Width - 40, 54);
                    flag = E.Flag == null ? NoRoom : FlagAt ?? flag;
                    Add("/Flag", flag, "ribbon", E.FlagTint ?? "heal", "mark");
                    _pieces.Add(new Piece(E.Id + "/Flag/Word", PieceKind.Word, flag) { Text = E.Flag ?? "", Role = E.FlagRole ?? (flag.Height >= 54 ? "flag" : "small"), Counts = "text" });
                }
                if (E.Mark == null) return;
                // The last tab at the foot ends at the edge of the glass: there it stands further in, whole, and the tick beside it. On a tab that has only a word it would touch that.
                var at = new Box(Box.Right - Marked, Box.Y - 16, 52, 52);
                Add("/Mark", at, "mark", "danger", "mark");
                _pieces.Add(new Piece(E.Id + "/Mark/Count", PieceKind.Word, at) { Text = E.Mark, Role = "small", Counts = "text" });
            }

            /// <summary>
            /// A small card of a list becomes another one while a finger moves it (LongList). So it always has all the signs that such a card can
            /// have, and one that it does not show takes no room: then nothing has to be built when the next one has it.
            /// </summary>
            public bool Walks => E.At == Placing.List && Box.Width < 220 && E.Part.EndsWith("-card", StringComparison.Ordinal);
            public Box NoRoom => new Box(Box.X, Box.Y, 0, 0);

            private float Marked => E.Part == "tab" && E.Icon != null ? 60 : 48;

            private void Corner(string name, string icon, string tint, bool right) =>
                Add(name, new Box(right ? Box.Right - (E.Mark == null ? 40 : Marked + 50) : Box.X - 4, Box.Y + MarksFrom, 44, 44), "icon_" + icon, tint, "mark");

            private void Add(string name, Box box, string picture, string tint, string counts) =>
                _pieces.Add(new Piece(E.Id + name, PieceKind.Picture, box) { Picture = picture, Tint = tint, Counts = counts });

            private void Bone(string name, Box box) => Add(name, box, "bone", "bone", "art");
        }
    }
}
