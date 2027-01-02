using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Game.Contracts;
using Game.Menu;
using Game.UiKit;

namespace Game.Units
{
    /// <summary>
    /// The team as every page shows it that has the four beside each other: one strip from side to side in the color of its leader, the sign of his element in it, and the figures on lit platforms before
    /// it. Below it, on the pages of the tabs, one console with all buttons. Every picture is a file of its own that can be drawn anew: pictures.json.
    /// </summary>
    public sealed class TeamStrip
    {
        /// <summary>From one member of the team to the next, as in the recording.</summary>
        public const float First = 5, Step = 271, Wide = 257;

        /// <summary>The strip is wider than any phone, so that it goes on beside the page on a tablet. From its floor line to the feet, and to its lower end.</summary>
        private const float Whole = 1560, Before = 58, Floor = 314;

        private const int Ascended = (int)Game.Config.Tier.Ascended;

        private readonly float _top, _feet, _high;
        private readonly string _hangs;

        private TeamStrip(float top, float feet, string hangs, float high) => (_top, _feet, _hangs, _high) = (top, feet, hangs, high);

        /// <summary>Over the console: the figures stand right above it on every phone, and a taller one has more wall over them.</summary>
        public static readonly TeamStrip OverConsole = new TeamStrip(480, 1054, "bottom", 440);

        /// <summary>Where something else of the page comes below it, it is as high on every phone.</summary>
        /// <param name="high">Of the place of one hero, which a finger taps.</param>
        public static TeamStrip At(float top, float feet, float high = 440) => new TeamStrip(top, feet, "top", high);

        /// <summary>It stands on what comes below it, which stands on the foot of the page: the wall takes whatever a taller phone has.</summary>
        public static TeamStrip StandingOn(float feet, float high) => new TeamStrip(480, feet, "bottom", high);

        /// <summary>Under the figures. Arrows and dots of a page with several teams stand there.</summary>
        public float Foot => _feet + 142;

        /// <summary>What lies behind the figures. It stays while the teams change, and only its color becomes another one.</summary>
        public IEnumerable<Element> Ground(MenuDesk desk, IReadOnlyList<UnitInfo?> team, TeamLife life)
        {
            var leader = team.FirstOrDefault(u => u != null);
            var element = leader == null ? "neutral" : Things.ElementOf(desk.Config, leader.Unit);
            var kind = element == "neutral" ? "empty" : leader!.Tier >= Ascended ? "ascended" : element;
            var (x, line, grows) = ((1080 - Whole) / 2, _feet - Before, _hangs == "bottom");
            yield return Make.Part("Strip", "art", grows ? "tall" : "top", x, _top, Whole, line - _top, e => (e.Art, e.Form) = ("strip_wall_" + kind, grows ? "cover" : "")); // a taller phone sees more of it, and nothing is pulled
            // As large as the wall is high.
            var sign = line - _top - 30;
            if (element != "neutral") yield return Make.Part("StripSign", "art", grows ? "between" : "top", (1080 - sign) / 2, _top + 22, sign, sign, e => e.Art = "strip_sign_" + element);
            yield return Make.Part("StripFloor", "art", _hangs, x, line, Whole, Floor, e => e.Art = "strip_floor_" + kind);
            yield return Light(life);
            yield return Make.Part("StripEdge", "art", "top", x, _top, Whole, 40, e => e.Art = "strip_edge_" + kind);
        }

        /// <summary>A soft light, which goes from side to side over the wall, the sign and the floor, behind the figures.</summary>
        private Element Light(TeamLife life)
        {
            var high = _feet + OnFloor - _top;
            return Make.Part("StripLight", "art", _hangs == "bottom" ? "tall" : "top", 540 - LightWide / 2 + LightWay * life.Side, _top, LightWide, high, e => e.Art = "strip_light");
        }

        private const float LightWide = 1400, LightWay = 420, OnFloor = 150;

        /// <summary>One step of all that lives: the parts that are another now. The page that has them calls Change for each, and nothing is built anew.</summary>
        /// <param name="member">The id of a member without his place.</param>
        public IEnumerable<Element> Living(MenuDesk desk, TeamLife life, string member, IReadOnlyList<UnitInfo?> team, string? swipe)
        {
            yield return Light(life);
            for (var i = 0; i < team.Count; i++)
                if (life.Turned(i) && team[i] != null) yield return Member(desk, member + i, team, swipe, life);
        }

        /// <summary>
        /// The stage on which one of them grows, or a thing: the same wall and floor, from the title down behind the material, and he stands half as large again, three pixels of the glass for one of his.
        /// unit null: a thing, its sign and the color of it.
        /// </summary>
        public static IEnumerable<Element> Stage(string? unit, string? element, bool ascended, string picture, string? tint)
        {
            const float Top = 480, Line = GrowFloor, End = 1650; // the gold edge at its foot lies behind the panel of the material
            var known = element != null && element != "neutral";
            var kind = !known ? "empty" : ascended ? "ascended" : element;
            float x = (1080 - Whole) / 2, reach = unit != null && Reach.TryGetValue(unit, out var r) ? r.Right * 1.5f : 0;
            yield return Make.Part("Strip", "art", "top", x, Top, Whole, Line - Top, e => e.Art = "strip_wall_" + kind);
            yield return Make.Part("StripFloor", "art", "tall", x, Line, Whole, End - Line, e => e.Art = "strip_floor_" + kind);
            yield return Make.Part("StripEdge", "art", "top", x, Top, Whole, 40, e => e.Art = "strip_edge_" + kind);
            yield return Make.Part("Platform", "art", "amid", GrowMiddle - 225, GrowFeet - Parts.PlatformFeet * 1.5f, 450, 600, e => e.Art = "platform_" + (known ? element : "plain"));
            // The edge of a phone cuts nothing of him: he stands so far to the left, and what is long there lies behind the values.
            var aside = Math.Min(0, (float)Math.Floor((1076 - reach - GrowMiddle) / 3) * 3);
            if (unit != null) yield return Make.Part("Picture", "art", "amid", GrowMiddle - 360 + aside, GrowFeet - 624, 720, 624, e => e.Art = Figure(unit));
            else yield return Make.Part("Picture", "art", "amid", GrowMiddle - 160, GrowFeet - 350, 320, 320, e => (e.Art, e.Tint) = (picture, tint));
        }

        /// <summary>Where the feet of whoever grows stand.</summary>
        public const float GrowMiddle = 846, GrowFeet = 1166;

        /// <summary>The floor of that stage begins here. On a tall phone he stands further to the front of it.</summary>
        private const float GrowFloor = 953;

        /// <summary>One of the four, or the free place. The last part of its id is the place, from 0.</summary>
        public Element Member(MenuDesk desk, string id, IReadOnlyList<UnitInfo?> team, string? swipe, TeamLife life)
        {
            var at = int.Parse(id.Substring(id.LastIndexOf('/') + 1));
            var unit = team[at];
            return Make.Part(id, "unit-card", _hangs, First + Step * at, _feet + (_high <= Parts.LowCard ? Parts.UnderFeetLow : Parts.UnderFeet) - _high, Wide, _high, e =>
            {
                (e.Form, e.Swipe) = ("stand", swipe);
                if (!desk.Player.Loaded) e.State = State.Loading;
                if (unit == null)
                {
                    (e.Means, e.Icon, e.Text) = ("free", "plus", desk.Words.Text(TextIds.Free));
                    return;
                }
                (e.Art, e.Icon, e.Value) = (Figure(unit.Unit) + Drawings[life.Drawing(at)], Things.ElementOf(desk.Config, unit.Unit) is var element && element != "neutral" ? element : null, Aside(team, at));
                (e.Means, e.Lives) = (unit.Id.ToString(), true);
                (e.Text, e.Text2) = (desk.Words.Text(TextIds.Level, ("level", unit.Level)), desk.Words.Text(TextIds.LuckOf, ("luck", unit.Luck)));
                if (at == 0) (e.Flag, e.FlagTint) = (desk.Words.Text(TextIds.Leader), "support");
            });
        }

        /// <summary>As he stands in a fight, pixel for pixel. Tamsin has a shadow of her own, and who has no figure yet is nobody's.</summary>
        public static string Figure(string unit) => "stand_" + (unit == "u06" || HeroArt.Painted.Contains(unit) ? unit : HeroArt.Nobody);

        /// <summary>What the name of a figure ends with: breathed in, half, and wholly out, as he does it in the fight. Preview~/idle.py cuts them out.</summary>
        public static readonly string[] Drawings = { "", "_1", "_2" };

        /// <summary>How far a figure goes to the left and to the right of its middle. It is data of the pictures and lies beside them: a new figure needs no change here. One that is not in it stands in the middle.</summary>
        public static IReadOnlyDictionary<string, (int Left, int Right)> Reach { get; private set; } = new Dictionary<string, (int, int)>();

        /// <summary>The file in Resources, without its ending.</summary>
        public const string Figures = "Units/figures";

        /// <summary>A line for each figure: its hero, how far to the left, how far to the right. UnitsFeature reads it, a test the same file.</summary>
        public static void Read(string figures) => Reach = figures.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).Select(l => l.Split(' '))
            .ToDictionary(l => l[0], l => (int.Parse(l[1], CultureInfo.InvariantCulture), int.Parse(l[2], CultureInfo.InvariantCulture)));

        /// <summary>Whoever stands beside an outer one that came inwards makes room for him by half of that way.</summary>
        private static float Aside(IReadOnlyList<UnitInfo?> team, int place)
        {
            float Of(int at) => team[at] is { } unit ? Inwards(unit.Unit, at) : 0;
            float Half(float way) => (float)Math.Round(way / 4) * 2;
            var last = team.Count - 1;
            return place == 0 || place == last ? Of(place) : place == 1 ? Half(Of(0)) : place == last - 1 ? Half(Of(last)) : 0;
        }

        /// <summary>The first and the last one stand so far inwards that the edge of a phone cuts nothing of them. By whole pixels of the figure, which are two of the glass.</summary>
        private static float Inwards(string unit, int place)
        {
            const float Room = First + Wide / 2 - 4; // from the middle of an outer platform to the edge of a phone
            if (!Reach.TryGetValue(unit, out var reach)) return 0;
            float Whole(float over) => Math.Max(0, (float)Math.Ceiling(over / 2) * 2);
            return place == 0 ? Whole(reach.Left - Room) : place == UnitsPage.SizeOfTeam - 1 ? -Whole(reach.Right - Room) : 0;
        }

        /// <summary>The one plate on which the buttons of a tab lie. It ends where the tabs begin, and at the right of its foot the place for Crests stays free (R59: what we do not have gets no button).</summary>
        public static Element Console() => Make.Part("Console", "art", "bottom", 0, 1180, 1080, 870, e => e.Art = "console");

        /// <summary>Colors of a button for which the look has pictures of their own, button-console and so on: a plain one, a main way, a quiet one. They differ in form.</summary>
        public const string Plain = "console", Main = "console_main", Quiet = "console_quiet";
    }
}
