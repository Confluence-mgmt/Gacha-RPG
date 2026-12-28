using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.UiKit;

namespace Game.Home
{
    /// <summary>
    /// Home: a figure of the first team behind everything, offers that change by themselves, and a button for each place that somebody
    /// brings. Measures: docs/REFERENCE_TOUR.md, "Home".
    /// </summary>
    public sealed class HomePage : MenuPage
    {
        // Milliseconds, as measured in the recording (README.md).
        public const float FigureStays = 5500, BandStays = 2500, BannerStays = 4500;

        /// <summary>So far to the side nobody sees a figure any more, also on a tablet.</summary>
        private const float Out = 1500;

        /// <summary>
        /// Whether the first session of the player still runs. True: Home leads there by itself. Null: neither the phone nor the server has said it yet, and
        /// until then Home shows nothing, so that a new player never sees it for a moment. The feature FirstSession sets it.
        /// </summary>
        public static Func<MenuDesk, bool?>? Session { get; set; }

        /// <summary>Where Home leads then.</summary>
        public const string SessionPlace = "FirstSession";

        /// <summary>Unity says it: this player wants less movement, so the light of the button stands still.</summary>
        public static Func<bool>? Still { get; set; }

        /// <summary>The one button that glows: what the server says is next. A breath of its light in milliseconds.</summary>
        private const string Next = "Continue", Glow = Next + "/Glow";
        private const float Breath = 1400;

        private const string AskAgain = "Go";
        private readonly Patience _patience = new Patience();

        private const string Figure = "Figure", Gone = "Figure/Before", Banner = "Banner";

        private static readonly Spot[] Spots =
        {
            new Spot("Gifts", "icon-button", "gift", "top", 666, 370, 130, 118),
            new Spot("News", "icon-button", "news", "top", 806, 370, 130, 118),
            new Spot("Items", "icon-button", "chest", "top", 946, 370, 130, 118),
            new Spot("Starter", "icon-button", "mission", "top", 21, 600, 220, 220, "round", "support"),
            new Spot("Event_missions", "icon-button", "star", "top", 852, 664, 206, 206, "round"),
            new Spot("Expedition", "icon-button", "chest", "top", 865, 898, 191, 177, "round"),
            new Spot("Pass", "icon-button", "crystal", "bottom", 38, 1271, 156, 156, "round"),
            new Spot("Missions", "second-button", "check", "bottom", 0, 1465, 290, 126, "", "heal"),
            new Spot("Event", "banner-card", null, "bottom", 772, 1347, 277, 283),
            new Spot(Next, "main-button", null, "bottom", 310, 1338, 440, 128),
            new Spot("Raid", "danger-button", null, "bottom", 305, 1474, 446, 143, "arch"),
            new Spot("Quests", "main-button", "map", "bottom", 357, 1617, 346, 346, "round"),
            new Spot("Arena", "second-button", "arena", "bottom", 0, 1644, 353, 160, "", "physical"),
            new Spot("Exploring", "second-button", "boots", "bottom", 703, 1644, 360, 160),
            new Spot("Town", "second-button", "home", "bottom", 0, 1843, 353, 162, "", "heal"),
            new Spot("Join", "second-button", "friend", "bottom", 703, 1843, 360, 162, "", "support"),
        };

        private int _figure, _before, _banner, _way = 1;
        private float _stands, _bannerStands, _breath;

        /// <summary>How long the band with the values is there. Null: it is not.</summary>
        private float? _band;

        /// <summary>How long the figure has been on its way. Null: it stands.</summary>
        private float? _walks;
        private (long Unit, GrowthInfo Growth)? _values;

        /// <summary>The ids of the places that have a button here. README.md in Menu says what each one is.</summary>
        public static IEnumerable<string> Places => Spots.Select(s => s.Id);

        public override bool HasBack => false;
        public override bool HasTopBar => !IsQuiet;
        public override MenuFoot Foot => IsQuiet ? MenuFoot.Nothing : MenuFoot.Tabs;
        public override Way Way => Way.Fade;

        private bool IsQuiet => Session != null && Session(Desk) != false;
        private IReadOnlyList<UnitInfo> Team => Desk.Player.Team;
        private MenuBanner[] Banners => MenuPlaces.Banners(Desk).Where(b => b.UntilMs == null || b.UntilMs > Desk.Now.ToUnixTimeMilliseconds()).ToArray();

        public override IEnumerable<Element> Parts()
        {
            if (IsQuiet)
            {
                // Nobody knows yet whether he is new. When the server cannot say it, he can ask again.
                if (_patience.IsOver) yield return Make.Part(AskAgain, "main-button", "bottom", 220, 1886, 640, 156, e => (e.Text, e.Role) = (Desk.Words.Text(TextIds.GoOn), "title"));
                yield break;
            }
            foreach (var e in Figures()) yield return e;
            var banners = Banners;
            if (banners.Length > 0)
            {
                var b = banners[_banner % banners.Length];
                yield return Make.Part(Banner, "banner-card", "top", 4, 384, 530, 160, e =>
                {
                    (e.Text, e.Art, e.Swipe) = (b.Text, b.Art, Banner);
                    if (b.UntilMs is { } until) e.Text2 = Desk.Left(until);
                });
                yield return Make.Part("Banner/Dots", "star-row", "top", 150, 550, 240, 30, e => (e.Form, e.Count, e.Max) = ("orbs", _banner % banners.Length + 1, banners.Length));
            }
            foreach (var spot in Spots)
                if (MenuPlaces.FindThere(spot.Id) is { } place)
                {
                    if (spot.Id == Next) yield return Light();
                    yield return Button(spot, place);
                }
            if (_band == null || Team.Count == 0) yield break;
            foreach (var e in Band(Team[_figure % Team.Count])) yield return e;
        }

        public override void Tapped(string id)
        {
            if (id == AskAgain)
            {
                _patience.Again();
                Show();
                Desk.Refresh();
            }
            else if (id == Figure) ShowBand();
            else if (id != Banner) Desk.Go(id);
            else if (Banners is { Length: > 0 } banners) Desk.Go(banners[_banner % banners.Length].Place, banners[_banner % banners.Length].With);
        }

        public override void Swiped(string name, int way)
        {
            if (name == Banner) TurnBanner(way);
            else TurnFigure(way);
        }

        public override void Tick(float milliseconds)
        {
            if (IsQuiet)
            {
                if (Desk.PopUp == null && Session!(Desk) == true) Desk.Go(SessionPlace);
                else if (_patience.Tick(Desk, milliseconds)) Show();
                return;
            }
            _breath += milliseconds;
            if (MenuPlaces.Find(Next) != null) Change(Light());
            _bannerStands += milliseconds;
            if (_bannerStands >= BannerStays) TurnBanner(1);
            if (_walks != null)
            {
                _walks += milliseconds;
                if (_walks >= Desk.Look.Time("open")) _walks = null;
                Show();
                return;
            }
            if (_band != null)
            {
                _band += milliseconds;
                if (_band < BandStays) return;
                _band = null;
                _stands = 0;
                Show();
                return;
            }
            _stands += milliseconds;
            if (_stands >= FigureStays) TurnFigure(1);
        }

        /// <summary>glow.png has its edge 90 of 640 and of 300 inside.</summary>
        private Element Light()
        {
            var spot = Spots.First(s => s.Id == Next);
            var more = Still?.Invoke() == true ? 0 : 12 * (1 - (float)Math.Cos(_breath * Math.PI * 2 / Breath));
            float wide = spot.Width * 640 / 460 + more, high = spot.Height * 300 / 120 + more;
            return Make.Part(Glow, "art", spot.At, spot.X + spot.Width / 2 - wide / 2, spot.Y + spot.Height / 2 - high / 2, wide, high, e => (e.Art, e.Tint) = ("glow", "skill"));
        }

        private Element Button(Spot spot, MenuPlace place) => Make.Part(spot.Id, spot.Part, spot.At, spot.X, spot.Y, spot.Width, spot.Height, e =>
        {
            (e.Form, e.Icon, e.Tint) = (spot.Form, spot.Icon, spot.Tint);
            // The three small ones at the top are only pictures.
            if (spot.Part != "icon-button" || spot.Form == "round") e.Text = place.Name?.Invoke(Desk) ?? Desk.Words.Text(TextIds.Button + spot.Id.ToLowerInvariant());
            if (spot.Part == "banner-card") e.Art = place.Art;
            e.Text2 = place.Line?.Invoke(Desk);
            Desk.Sign(e, place);
        });

        private IEnumerable<Element> Figures()
        {
            var team = Team;
            if (team.Count == 0) yield break;
            var way = _walks is { } since ? Desk.Look.Ease("arrive").At(since / Desk.Look.Time("open")) : 1;
            if (team.Count > 1) yield return Standing(Gone, team[_before % team.Count], _walks == null ? Out : -Out * _way * way);
            yield return Standing(Figure, team[_figure % team.Count], Out * _way * (1 - way), e => (e.HitNumbers, e.Swipe) = (new float[] { 256, 600, 580, 600 }, Figure));
        }

        private static Element Standing(string id, UnitInfo unit, float aside, Action<Element>? more = null) =>
            // Over the glowing button there is a little less room: its feet stand on the edge of it.
            Make.Part(id, "art", "between", (MenuPlaces.Find(Next) != null ? 235 : 165) + aside, MenuPlaces.Find(Next) != null ? 350 : 390, MenuPlaces.Find(Next) != null ? 610 : 750, MenuPlaces.Find(Next) != null ? 984 : 1210, e =>
            {
                e.Art = Things.Figure(unit.Unit);
                more?.Invoke(e);
            });

        /// <summary>Element, name, stars and luck in one line, below it level and values.</summary>
        private IEnumerable<Element> Band(UnitInfo unit)
        {
            var growth = _values is { } v && v.Unit == unit.Id ? v.Growth : null;
            yield return Make.Part("Band", "name-plate", "bottom", 0, 1128, 720, 286);
            yield return Make.Part("Band/Element", "element-badge", "bottom", 28, 1142, 60, 60, e => e.Icon = Things.ElementOf(Desk.Config, unit.Unit));
            yield return Make.Text("Band/Name", "bottom", 100, 1136, 420, 46, Things.Name(Desk.Words, unit.Unit), "label");
            yield return Make.Part("Band/Stars", "star-row", "bottom", 100, 1184, 170, 32, e => e.Count = e.Max = 3 + unit.Tier);
            yield return Make.Text("Band/Luck", "bottom", 500, 1136, 190, 46, Desk.Words.Text(TextIds.Luck, ("luck", unit.Luck)), "label", "right");
            yield return Make.Text("Band/Level", "bottom", 100, 1220, 560, 46, growth == null ? null : Desk.Words.Text(TextIds.Level, ("level", unit.Level), ("cap", growth.LevelCap)), "label");
            var rows = new[] { (TextIds.Hp, "heal", growth?.Stats.Hp), (TextIds.Atk, "physical", growth?.Stats.Atk), (TextIds.Def, "defense", growth?.Stats.Def) };
            for (var i = 0; i < rows.Length; i++)
            {
                var (word, tint, value) = rows[i];
                yield return Make.Part(word, "name-plate", "bottom", 100, 1268 + 46 * i, 96, 42, e => (e.Text, e.Role, e.Tint) = (Desk.Words.Text(word), "small", tint));
                yield return Make.Text(word + "/Value", "bottom", 212, 1266 + 46 * i, 260, 46, value == null ? null : Written.Number((long)value), "number");
            }
        }

        private void ShowBand()
        {
            if (_walks != null || Team.Count == 0) return;
            _band = 0;
            Show();
            _ = LoadValuesAsync(Team[_figure % Team.Count].Id);
        }

        /// <summary>The server works out the values. Without an answer the band goes again, and says nothing wrong meanwhile.</summary>
        private async Task LoadValuesAsync(long unit)
        {
            if (_values?.Unit == unit) return;
            GrowthInfo growth;
            try { growth = await Desk.Server.Service<IGrowthService>().GetGrowth(new GetGrowthRequest { UnitId = unit }); }
            catch (Grpc.Core.RpcException) { return; }
            _values = (unit, growth);
            if (_band != null) _band = 0; // its time begins when there is something to read
            Show();
        }

        public override Task LoadAsync()
        {
            _values = null; // the unit may have grown since
            return Task.CompletedTask;
        }

        private void TurnFigure(int way)
        {
            _stands = 0;
            if (_walks != null || Team.Count < 2) return;
            _band = null;
            _before = _figure;
            _figure = Turned(_figure, way, Team.Count);
            _way = way;
            _walks = 0;
            Show();
        }

        private void TurnBanner(int way)
        {
            _bannerStands = 0;
            var count = Banners.Length;
            if (count < 2) return;
            _banner = Turned(_banner, way, count);
            Show();
        }

        private static int Turned(int now, int way, int count) => (now % count + way + count) % count;

        private sealed class Spot
        {
            public Spot(string id, string part, string? icon, string at, float x, float y, float width, float height, string form = "", string? tint = null) =>
                (Id, Part, Icon, At, X, Y, Width, Height, Form, Tint) = (id, part, icon, at, x, y, width, height, form, tint);

            public string Id { get; }
            public string Part { get; }
            public string? Icon { get; }
            public string At { get; }
            public float X { get; }
            public float Y { get; }
            public float Width { get; }
            public float Height { get; }
            public string Form { get; }
            public string? Tint { get; }
        }
    }
}
