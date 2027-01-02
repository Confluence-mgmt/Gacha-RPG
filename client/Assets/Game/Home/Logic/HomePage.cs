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
        public const float FigureStays = 5500, BandStays = 2500, BannerStays = 4500, FigureTurns = 650, BannerTurns = 280;

        /// <summary>So far to the side nobody sees a figure any more, also on a tablet.</summary>
        private const float Out = 1300;

        /// <summary>The same for the offer below, which is narrower and stands left.</summary>
        private const float Beside = -1200;

        /// <summary>
        /// Where the figures stand: the painted ones have one foot line and reach over at most so much of their frame (Art/Heroes). So none of them has the banner over
        /// the head or the glowing button over a boot, on any glass. Behind them lies the ground, in the same frame.
        /// </summary>
        public const float FigureTop = 498, FigureHigh = 858, FigureWide = 532, FootLine = HeroArt.FootLine;

        /// <summary>What of the frame a figure fills: left, top, right and bottom as shares. A test holds the pictures against it.</summary>
        public static readonly float[] Filled = { 29 / 1050f, 159 / 1694f, 1021 / 1050f, 1620 / 1694f };

        /// <summary>A breath of the figure, and how much taller it gets with it.</summary>
        private const float FigureBreath = 3800, FigureRises = .012f;

        /// <summary>A title of the news can be a whole sentence: from so many letters on it is smaller.</summary>
        private const int LongTitle = 22;

        /// <summary>Home is seen for a moment before the login reward of the day comes up.</summary>
        private const float LoginWaits = 700;

        /// <summary>
        /// Whether the first session of the player still runs. True: Home leads there by itself. Null: neither the phone nor the server has said it yet, and
        /// until then Home shows nothing, so that a new player never sees it for a moment. The feature FirstSession sets it.
        /// </summary>
        public static Func<MenuDesk, bool?>? Session { get; set; }

        /// <summary>Where Home leads then.</summary>
        public const string SessionPlace = "FirstSession";

        /// <summary>Unity says it: this player wants less movement, so the light of the button and the figure stand still.</summary>
        public static Func<bool>? Still { get; set; }

        /// <summary>The one button that glows: what the server says is next. A breath of its light in milliseconds.</summary>
        private const string Next = "Continue", Glow = Next + "/Glow", NextStage = Next + "/Stage";
        private const float Breath = 2200;

        /// <summary>
        /// So often what lives by itself takes a step, in milliseconds: the breath, the light of the button, the air. No step is larger than about a point of the glass, so nobody
        /// sees steps, and between two of them Home makes nothing new. Something that turns still moves with every picture.
        /// </summary>
        public const float Beat = 50;

        /// <summary>
        /// The air behind the hero, from the back to the front: light, far sparks, near ones. How long its way lasts and how far it goes to each side: the far one a third of the near
        /// one, so there is depth. None of the times fits into another one or into the breath, so the whole never looks like a loop.
        /// </summary>
        private static readonly (string Id, string Art, float Lasts, float Way, float X, float Y, float Width, float Height)[] Air =
        {
            ("Air/Light", "home_light", 7100, 16, 190, 560, 700, 800),
            ("Air/Far", "home_sparks_far", 11_300, 8, 60, 560, 960, 740),
            ("Air/Near", "home_sparks_near", 8900, 24, 60, 600, 960, 740),
        };

        private const string AskAgain = "Go", RaidPlace = "Raid";
        private readonly Patience _patience = new Patience();

        private const string Figure = "Figure", Gone = "Figure/Before", Banner = "Banner", Under = "Banner/Next";

        private static readonly Spot[] Spots =
        {
            new Spot("Gifts", "icon-button", "gift", "top", 659, 370, 130, 118),
            new Spot("News", "icon-button", "news", "top", 801, 370, 130, 118),
            new Spot("Items", "icon-button", "potion", "top", 943, 370, 130, 118),
            new Spot("Starter", "icon-button", "mission", "top", 21, 600, 220, 220, "round", "support"),
            new Spot("Event_missions", "icon-button", "star", "top", 852, 664, 206, 206, "round"),
            new Spot("Expedition", "icon-button", "lantern", "top", 865, 898, 191, 177, "round"),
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

        private readonly Turning _figures = new Turning(FigureTurns), _offers = new Turning(BannerTurns);
        private float _stands, _bannerStands, _breath, _beat, _here;

        /// <summary>What the server said last about the raid of this week. Null: nothing yet, or nobody can play it now.</summary>
        private WeeklyRaidInfo? _raid;
        private bool _asksRaid;

        /// <summary>How long ago it was asked. Home can stand open when a boss goes: then it asks for the next one, and not more often than this while the server still says the old one.</summary>
        private float _raidSince;
        private const float RaidAgain = 60_000;

        /// <summary>It was drawn at rest already, for who wants less movement.</summary>
        private bool _calm;

        /// <summary>How long the band with the values is there. Null: it is not.</summary>
        private float? _band;

        private (long Unit, GrowthInfo Growth)? _values;

        /// <summary>The ids of the places that have a button here. README.md in Menu says what each one is.</summary>
        public static IEnumerable<string> Places => Spots.Select(s => s.Id);

        public override bool HasBack => false;
        public override bool HasTopBar => !IsQuiet;
        public override MenuFoot Foot => IsQuiet ? MenuFoot.Nothing : MenuFoot.Tabs;
        public override Way Way => Way.Fade;
        public override string? Ground => BrightGround;

        private bool IsQuiet => Session != null && Session(Desk) != false;
        private static bool IsCalm => Still?.Invoke() == true;
        private IReadOnlyList<UnitInfo> Team => Desk.Player.Team;
        private UnitInfo Chosen => Team[Turning.Of(_figures.To, Team.Count)];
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
                // Like cards on each other: the upper one slides out over the edge of the glass, and the next one lies below it already.
                var upper = (int)Math.Floor(_offers.At);
                // It is always there, and waits beside the glass: so nothing is opened anew when a slide begins or ends, and no finger loses its button (T-278).
                if (banners.Length > 1) yield return Offer(Under, banners[Turning.Of(upper + 1, banners.Length)], 0, !_offers.Moves);
                yield return Offer(Banner, banners[Turning.Of(upper, banners.Length)], -(_offers.At - upper) * (560 + (Desk.GlassWidth - 1080) / 2), false);
                yield return Make.Part("Banner/Dots", "star-row", "top", 150, 550, 240, 30, e => (e.Form, e.Count, e.Max) = ("orbs", Turning.Of(_offers.To, banners.Length) + 1, banners.Length));
            }
            yield return Make.Part("Console", "art", "bottom", 0, 1582, 1080, 470, e => (e.Art, e.Held) = ("home_console", true));
            foreach (var spot in Spots)
                if (MenuPlaces.FindThere(spot.Id) is { } place && place.For?.Invoke(Desk.Player) != false)
                {
                    if (spot.Id == Next) yield return Light();
                    yield return Button(spot, place);
                    // Inside of its frame, before the word.
                    if (spot.Id == Next && StageOf(place.Line?.Invoke(Desk)) is { } number)
                        yield return Make.Part(NextStage, "name-plate", spot.At, spot.X + 16, spot.Y + 17, 90, 50, e => (e.Text, e.Role, e.Tint) = (number, "label", "title"));
                }
            if (_band == null || Team.Count == 0) yield break;
            foreach (var e in Band(Chosen)) yield return e;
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
            else if (id != Banner && id != Under) Desk.Go(id);
            // What he sees there, also while it slides out.
            else if (Banners is { Length: > 0 } banners && banners[Turning.Of((int)Math.Floor(_offers.At) + (id == Under ? 1 : 0), banners.Length)] is { } offer) Desk.Go(offer.Place, offer.With);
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
            _here = Desk.PopUp == null && !Desk.Busy ? _here + milliseconds : 0;
            if (_here >= LoginWaits && LoginPopUp.IsDue(Desk)) Desk.Open(new LoginPopUp());
            _breath += milliseconds;
            _beat += milliseconds;
            var beats = _beat >= Beat;
            if (beats) _beat %= Beat;
            _raidSince += milliseconds;
            if (Desk.Player.Loaded && (_asksRaid || beats && _raidSince >= RaidAgain && _raid is { Refused: null } raid && raid.EndsAtMs <= Desk.Now.ToUnixTimeMilliseconds()))
            {
                (_asksRaid, _raidSince) = (false, 0);
                _ = LoadRaidAsync();
            }
            _bannerStands += milliseconds;
            if (_bannerStands >= BannerStays) TurnBanner(1);
            var slides = _offers.Tick(milliseconds);
            if (_figures.Tick(milliseconds))
            {
                Show();
                return;
            }
            if (slides) Show();
            else if (beats && !(IsCalm && _calm)) Live();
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

        /// <summary>One step of all that lives. Places and sizes only: no light grows brighter or darker, so nothing here can flash (R85).</summary>
        private void Live()
        {
            _calm = IsCalm;
            if (MenuPlaces.FindThere(Next) != null) Change(Light());
            if (Team.Count == 0) return;
            foreach (var air in Air) Change(Drifting(air));
            Change(Standing(Figure, Chosen, 0));
        }

        /// <summary>A long flat round, so it never stops and never turns back at once.</summary>
        private Element Drifting((string Id, string Art, float Lasts, float Way, float X, float Y, float Width, float Height) air)
        {
            var at = IsCalm ? 0 : _breath * Math.PI * 2 / air.Lasts;
            float side = air.Way * (float)Math.Sin(at), up = air.Way / 2 * (float)(1 - Math.Cos(at));
            return Make.Part(air.Id, "art", "between", air.X + side, air.Y - up, air.Width, air.Height, e => (e.Art, e.Held) = (air.Art, true));
        }

        /// <summary>A small rim of light. glow.png has its edge 90 of 640 and of 300 inside, so the picture is a little smaller than the button needs: its edge lies under the plate.</summary>
        private Element Light()
        {
            var spot = Spots.First(s => s.Id == Next);
            var more = IsCalm ? 0 : 6 * (1 - (float)Math.Cos(_breath * Math.PI * 2 / Breath));
            float wide = 576 + more, high = 252 + more;
            return Make.Part(Glow, "art", spot.At, spot.X + spot.Width / 2 - wide / 2, spot.Y + spot.Height / 2 - high / 2, wide, high, e => (e.Art, e.Tint) = ("glow", "skill"));
        }

        private Element Button(Spot spot, MenuPlace place) => Make.Part(spot.Id, spot.Part, spot.At, spot.X, spot.Y, spot.Width, spot.Height, e =>
        {
            (e.Form, e.Icon, e.Tint) = (spot.Form, spot.Icon, spot.Tint);
            // The three small ones at the top are only pictures.
            if (spot.Part != "icon-button" || spot.Form == "round") e.Text = place.Name?.Invoke(Desk) ?? Desk.Words.Text(TextIds.Button + spot.Id.ToLowerInvariant());
            if (spot.Id == Next) e.Role = "section"; // what to do is larger than where it leads
            if (spot.Part == "banner-card") (e.Art, e.Role) = (place.Picture?.Invoke(Desk) ?? place.Art, "small"); // "The War Banners" has to fit
            e.Text2 = place.Line?.Invoke(Desk) ?? (spot.Id == RaidPlace ? RaidState() : null);
            e.Runs = spot.Id == RaidPlace && RaidRuns;
            Desk.Sign(e, place);
        });

        /// <summary>"2-4", when the line of Continue names the stage of the story that the server says is next, and not something that helps first.</summary>
        private string? StageOf(string? line)
        {
            if (!Desk.Player.Loaded || line == null) return null;
            var next = Desk.Player.Progress.Next;
            if (next.Kind != NextKind.Story || next.Stage == null || !Desk.Words.HasName("stage." + next.Stage) || line != Desk.Words.Name("stage." + next.Stage)) return null;
            if (!Desk.Config.Tables.StageTable.TryFindById(next.Stage, out var row) || !(row.Story is { } story)) return null;
            return story.Chapter + "-" + story.Number;
        }

        /// <summary>How long the boss of this week stays, or the rank that is missing. Null: nobody knows, and then the button says only its name.</summary>
        private string? RaidState()
        {
            if (!Desk.Player.Loaded) return null;
            if (Desk.Player.Progress.Unlocks.FirstOrDefault(u => u.What == Unlock.WeeklyRaid) is { Open: false } shut) return shut.Rank > 0 ? Desk.Words.Text(TextIds.RaidRank, ("rank", shut.Rank)) : null;
            return RaidRuns ? Desk.Words.Text(TextIds.RaidEnds, ("time", Desk.Left(_raid!.EndsAtMs))) : null;
        }

        private bool RaidRuns => _raid is { Refused: null } raid && raid.EndsAtMs > Desk.Now.ToUnixTimeMilliseconds();

        private Element Offer(string id, MenuBanner b, float aside, bool waits) => Make.Part(id, "banner-card", "top", 4 + (waits ? Beside : aside), 384, 530, 160, e =>
        {
            (e.Form, e.Role, e.Text, e.Art, e.Swipe, e.Held) = (waits ? "waits" : "place", b.Text.Length > LongTitle ? "label" : "button", b.Text, b.Art, Banner, id == Under);
            (e.Follows, e.Means, e.Runs) = (Banner, b.Place + " " + b.With, b.UntilMs != null);
            if (b.UntilMs is { } until) e.Text2 = Desk.Left(until);
        });

        /// <summary>The one that comes or stands, and behind it the one that goes.</summary>
        private IEnumerable<Element> Figures()
        {
            var team = Team;
            if (team.Count == 0) yield break;
            yield return Make.Part("Figure/Ground", "art", "between", 540 - FigureWide / 2, FigureTop, FigureWide, FigureHigh, e => (e.Art, e.Held) = ("home_ground", true));
            foreach (var air in Air) yield return Drifting(air);
            var gone = _figures.To > _figures.At ? _figures.To - 1 : _figures.To + 1;
            if (team.Count > 1) yield return Standing(Gone, team[Turning.Of(gone, team.Count)], _figures.Moves ? Out * (gone - _figures.At) : Out);
            yield return Standing(Figure, Chosen, Out * (_figures.To - _figures.At));
        }

        /// <summary>It breathes: a little taller and back, and its feet stay where they are.</summary>
        private Element Standing(string id, UnitInfo unit, float aside)
        {
            var more = IsCalm ? 1 : 1 + FigureRises * (1 - (float)Math.Cos(_breath * Math.PI * 2 / FigureBreath)) / 2;
            var (x, y, wide, high) = HeroArt.Stand(unit.Unit, 540 - FigureWide * more / 2 + aside, FigureTop + FigureHigh * FootLine * (1 - more), FigureWide * more, FigureHigh * more);
            return Make.Part(id, "art", "between", x, y, wide, high, e =>
            {
                e.Art = Things.Figure(unit.Unit);
                if (id == Figure) (e.HitNumbers, e.Swipe) = (new float[] { 256, 600, 580, 600 }, Figure);
            });
        }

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
            if (_figures.Moves || Team.Count == 0) return;
            _band = 0;
            Show();
            _ = LoadValuesAsync(Chosen.Id);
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
            _asksRaid = true;
            return Task.CompletedTask;
        }

        /// <summary>Only for the one line on its button. Home does not wait for it, and without an answer it says what it said before.</summary>
        private async Task LoadRaidAsync()
        {
            if (!(MenuPlaces.FindThere(RaidPlace) is { Line: null, Feature: { } } place) || Desk.WhyNot(place) != null) return;
            if (Desk.Player.Progress.Unlocks.FirstOrDefault(u => u.What == Unlock.WeeklyRaid) is { Open: false }) return;
            try { _raid = await Desk.Server.Service<IWeeklyRaidService>().GetWeeklyRaid(); }
            catch (Grpc.Core.RpcException) { return; }
            Show();
        }

        private void TurnFigure(int way)
        {
            _stands = 0;
            if (Team.Count < 2) return;
            _band = null;
            _figures.Turn(way);
            Show();
        }

        private void TurnBanner(int way)
        {
            _bannerStands = 0;
            if (Banners.Length < 2) return;
            _offers.Turn(way);
            Show();
        }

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
