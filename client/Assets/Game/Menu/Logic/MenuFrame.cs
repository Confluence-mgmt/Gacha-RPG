using System;
using System.Collections.Generic;
using System.Linq;
using Game.Contracts;
using Game.UiKit;

namespace Game.Menu
{
    /// <summary>
    /// The frame that every page of the menus stands in, once: top bar, title plate, Back, main button and six tabs. Measures:
    /// docs/REFERENCE_TOUR.md, "On every menu screen", 140 more at the top and 369 more at the bottom.
    /// </summary>
    public static class MenuFrame
    {
        public const string Home = "Home", TabPrefix = "Tabs/", PlacePrefix = "Places/", Back = "Back", Main = "Main", Title = "Title", Close = "Close", Lead = "Lead";

        /// <summary>From the left. Their place in the row stays free as long as nobody brings the place.</summary>
        public static readonly string[] Tabs = { Home, "Units", "Equip", "Shop", "Summon", "Menu" };

        /// <summary>The bar of the quest places, from the left.</summary>
        public static readonly string[] QuestPlaces = { Home, "World", "Shrines", "Side", "Exploring" };

        private static readonly string[] Icons = { "home", "units", "equip", "shop", "summon", "book" };
        private static readonly string[] PlaceIcons = { "home", "map", "lantern", "book", "boots" };

        /// <summary>Where the tabs begin.</summary>
        private const float Foot = 2044;

        /// <summary>The window of a list ends here when Back or a main button stands under it: neither ever lies on a row.</summary>
        public const float AboveBack = 1880;

        /// <summary>
        /// So much of a list is under the dark at an end where it goes on, and a line closes it, so that a row cut in two looks like one that goes on behind a frame. At rest no row is cut: the window ends with a whole one, and an arrow says that more follows (Placing.Window).
        /// The dark (edge_in, edge_out) covers .38 at most: words under it can still be read, as tools/ui measures it in the pictures of Unity. A darker one is red there.
        /// </summary>
        internal const float SoftHigh = 96;

        private const string TopEdge = "List/Top edge", FootEdge = "List/Foot edge";

        /// <summary>A pop-up lies over a page with a list of its own, and no two things on the glass have one name.</summary>
        private static string Named(MenuPage page, string id) => page is MenuPopUp ? page.GetType().Name + "/" + id : id;

        /// <summary>The bar at the top and the tabs. They stand still while pages change, and their numbers come from TopBar.</summary>
        internal static ScreenLayout Bars(MenuDesk desk, MenuPage page, TopBar top)
        {
            var parts = new List<Element>();
            if (page.HasTopBar) parts.AddRange(top.Parts());
            if (page.Foot == MenuFoot.Tabs || page.Foot == MenuFoot.Dark) parts.AddRange(TabRow(desk));
            if (page.Foot == MenuFoot.Dark)
                foreach (var e in parts.Where(e => e.Part == "tab")) (e.Tint, e.State, e.Mark, e.Flag) = ("off", State.Normal, null, null);
            if (page.Foot == MenuFoot.Quests) parts.AddRange(QuestBar(desk));
            foreach (var e in parts) e.Still = true;
            return new ScreenLayout("frame", parts);
        }

        /// <summary>A page in its order from the back to the front: the place, the title, what the page brings, and over it Back and the main button.</summary>
        internal static ScreenLayout Page(MenuDesk desk, MenuPage page)
        {
            var parts = new List<Element>();
            if (page.Ground is { } ground) parts.Add(Make.Part("Place", "art", "fill", 0, 0, 1080, 2340, e => (e.Art, e.Form) = (ground == MenuPage.QuietGround ? GroundOf(page) : ground, "cover")));
            if (page.Title != null && page.Foot == MenuFoot.Quests) parts.Add(Make.Part(Title, "name-plate", "top", 225, 190, 630, 90, e => (e.Text, e.Role) = (page.Title, "title")));
            else if (HasStillPlate(page)) parts.Add(Make.Room("Title/Room", "top", 395, 84)); // the plate itself stands still
            var own = page.Parts().ToArray();
            parts.AddRange(own);
            // Over what the page brings, as the plate that stands still is: a weapon may be higher than the strip it is on.
            if (page.Title != null && page.Foot != MenuFoot.Quests && !HasStillPlate(page)) parts.Add(TitlePlate(page));
            // A pop-up ends where it says. The list of a page ends over Back and the main button, and without them over the tabs.
            if (own.Any(e => e.At == Placing.List))
            {
                parts.Add(Make.Room("Foot", "bottom", page.HasBack || page.Main != null ? AboveBack : page.Foot != MenuFoot.Nothing ? Foot : Placing.DrawnHeight - Placing.DrawnBelow));
            }
            if (LeadOf(desk, page, parts) is { } lead)
            {
                parts.Add(lead);
                if (Leads[page.LeadsTo!].Before is { } house) parts.Add(Make.Part(Lead + "/Before", "art", Placing.List, lead.Rect.Right - 324, lead.Rect.Y + 2, 217, 226, e => e.Art = house));
                // A banner could be only a picture. The arrow of a row says that it leads somewhere.
                parts.Add(Make.Part(Lead + "/Go", "art", Placing.List, lead.Rect.Right - 82, lead.Rect.MiddleY - 28, 56, 56, e => (e.Art, e.Tint) = ("icon_next", lead.Tint == "off" ? "off" : "ready")));
            }
            Soften(desk, page, parts);
            if (page.HasBack) parts.Add(Make.Part(Back, "second-button", "over", 16, 1909, 212, 112, e => (e.Text, e.Form) = (desk.Words.Text(TextIds.Back), "back")));
            if (page.Main != null) parts.Add(Make.Part(Main, "main-button", "over", 300, 1892, 480, 132, e =>
            {
                e.Text = page.AsksAgain ? desk.Words.Text(TextIds.Retry) : page.Main;
                e.Means = page.MainMeans;
                if (!page.MainReady && !page.AsksAgain) e.Tint = "off";
            }));
            return Of(page, parts);
        }

        /// <summary>
        /// What a short list can lead to, and what one sees of it: the picture, and what stands cut out before it. The house of the Alchemist is the one on the islands, before the sky of the shops.
        /// And what must be open for it: a place may let everybody look (the ranking of the raid), and a banner still leads nobody to what he cannot do yet.
        /// </summary>
        public static readonly IReadOnlyDictionary<string, (string Art, string? Before, Unlock? Needs)> Leads = new Dictionary<string, (string, string?, Unlock?)>
        {
            ["Raid"] = (BannerArt.Raid, null, Unlock.WeeklyRaid),
            ["Missions"] = (BannerArt.Missions, null, Unlock.DailyMissions),
            ["Alchemist"] = (BannerArt.GroundOf("hue_shop"), "town_alchemist", Unlock.Shop),
            ["Join"] = (BannerArt.Join, null, Unlock.Coop),
            [Story] = (BannerArt.OfPlace(1, 1), null, null),
        };

        /// <summary>The story: it is open from the first day, so it is what a page leads to while nothing else is (T-280).</summary>
        public const string Story = "World";

        /// <summary>The first of these that is open, and else the story: a page is no emptier for a new player than for one who has everything.</summary>
        public static string LeadOr(MenuDesk desk, params string[] to) => to.FirstOrDefault(t => LeadPlace(desk, t) != null) ?? Story;

        /// <summary>So many times as high as drawn a short list gets at most: larger words come first, and then the page fills.</summary>
        private static float Stretches(MenuDesk desk, MenuPage page) => page.MostStretch * Math.Max(1, desk.Look.LetterScale);

        /// <summary>Cards that end there leave room for a whole banner on this glass. first, last: as drawn.</summary>
        public static bool HasRoomForLead(MenuDesk desk, float first, float last) =>
            IsShort(last - first, first) && last + LeadAir + LeadHigh <= AboveBack - (Placing.DrawnHeight - Placing.DrawnAbove - Placing.DrawnBelow - desk.GlassHigh);

        /// <summary>How much of this glass is free between the end of a short list, as high as it may get, and the foot of the page. last: where the list ends as drawn. from: the foot of the lowest thing that hangs over it.</summary>
        public static float Under(MenuDesk desk, MenuPage page, float last, float from = ListGrowsFrom) =>
            AboveBack - (Placing.DrawnHeight - Placing.DrawnAbove - Placing.DrawnBelow - desk.GlassHigh) - from - (last - from) * Stretches(desk, page);

        private const float LeadHigh = 234, LeadAir = 40, CardsLead = 420, Rim = 10;

        /// <summary>Under rows so high in all a banner comes: they fill less than half of their room. However far down a picture above them pushes them, that room is measured from where a list begins without one.</summary>
        public static bool IsShort(float high, float first, float end = AboveBack) => high < (end - Math.Min(first, ListTop)) / 2;

        private const float ListTop = 535;

        /// <summary>The foot of the title plate: from here on a short list gets higher. And so much of the glass may stay free under its banner.</summary>
        private const float ListGrowsFrom = 479, MostLeft = .15f;

        /// <summary>The place that such a banner would lead to. Null: there is none, or it is not open.</summary>
        public static MenuPlace? LeadPlace(MenuDesk desk, string to) =>
            desk.Player.Loaded && MenuPlaces.FindThere(to) is { } place && desk.WhyNot(place) == null && !desk.Player.Progress.Unlocks.Any(u => u.What == Leads[to].Needs && !u.Open) ? place : null;

        /// <summary>The banner under a short list. Null: the list is long enough, still on its way, or nothing is open there.</summary>
        private static Element? LeadOf(MenuDesk desk, MenuPage page, List<Element> parts)
        {
            if (page.LeadsTo is not { } to || LeadPlace(desk, to) is not { } place) return null;
            var rows = parts.Where(e => e.At == Placing.List && e.Rect.Width > 1).ToArray();
            if (rows.Length == 0 || rows.Any(e => e.State == State.Loading)) return null;
            var end = parts.Where(e => e.At == "bottom").Select(e => e.Rect.Y).Min();
            float first = page.RowsFrom ?? rows.Min(e => e.Rect.Y), last = rows.Max(e => e.Rect.Bottom);
            if (!IsShort(last - first, first, end) || last + LeadAir + LeadHigh > end) return null;
            var word = TextIds.Lead + to.ToLowerInvariant();
            // As wide as the rows, and under cards as wide as a row would be.
            var wide = rows.OrderByDescending(e => e.Rect.Width).First().Rect;
            var (left, width) = wide.Width > 900 ? (wide.X, wide.Width) : (54, 972);
            var foot = end - (Placing.DrawnHeight - Placing.DrawnAbove - Placing.DrawnBelow - desk.GlassHigh); // where the list ends on this glass
            // Cards keep their size, so under a few of them the banner itself takes more of the room. Rows get higher, and it takes what they still leave (T-280).
            // But never so much that what one knows its picture by is cut: the missions were a bare green wall.
            var grows = rows.Any(e => e.Rect.Width < 220 && e.Part.EndsWith("-card", StringComparison.Ordinal)) ? 1 : Stretches(desk, page);
            var high = wide.Width > 900 ? LeadHigh + Math.Max(0, (foot - ListGrowsFrom) / grows - (last + LeadAir + LeadHigh - ListGrowsFrom) - MostLeft * desk.GlassHigh / grows)
                : Math.Max(LeadHigh, Math.Min(CardsLead, (foot - last - LeadAir) * .6f));
            high = Math.Min(high, (BannerArt.Highest(Leads[to].Art, width - 2 * Rim) + 2 * Rim) / grows);
            return Make.Part(Lead, "banner-card", Placing.List, left, last + LeadAir, width, high, e =>
            {
                (e.Form, e.Art, e.Text, e.Text3) = ("place", Leads[to].Art, desk.Words.Text(word), desk.Words.Text(word + ".about"));
                desk.Sign(e, place);
            });
        }

        /// <summary>
        /// Both ends of the list, as wide as its rows. The lower one and the arrow show themselves when they are needed (LiveScreen). The upper one would lie on the
        /// first row, so it comes only when the finger has pushed the list up (Tick).
        /// </summary>
        private static void Soften(MenuDesk desk, MenuPage page, List<Element> parts)
        {
            (page.Lid, page.Sill) = (null, null);
            var rows = parts.Where(e => e.At == Placing.List && e.Rect.Width > 1).Select(e => e.Rect).ToArray();
            if (rows.Length == 0) return;
            float left = rows.Min(r => r.X) - 4, right = rows.Max(r => r.Right) + 4;
            var top = parts.Where(e => (e.At == "top" || e.At == "roof") && !(e.Part == "art" && e.Form == "cover")).Select(e => e.Rect.Bottom).DefaultIfEmpty(Placing.DrawnAbove).Max() + Placing.Air;
            page.Lid = Make.Part(Named(page, TopEdge), "art", "lid", left, top - 1, right - left, SoftHigh, e => (e.Art, e.Tint) = ("edge_in", page.SoftTint));
            page.Sill = Make.Part(Named(page, FootEdge), "art", Placing.Sill, left, -SoftHigh, right - left, SoftHigh + 1, e => (e.Art, e.Tint) = ("edge_out", page.SoftTint));
            page.LidShown = desk.Pushed(page) > 1;
            parts.Add(Make.Room(Named(page, "List/End"), Placing.List, rows.Max(r => r.Bottom), 24));
            // Over the rows, and under what the page itself has laid over them: the dark covers no button (the map).
            var over = parts.FindIndex(parts.FindIndex(e => e.At == Placing.List), e => e.At == "over");
            parts.InsertRange(over < 0 ? parts.Count : over, new[] { SillNow(page), Make.Part(Named(page, FootEdge + "/Line"), "art", Placing.Sill, left, -2, right - left, 4, e => (e.Art, e.Tint) = ("line", "edge")), Make.Part(Named(page, "List/More"), "art", Placing.Sill, 520, 4, 40, 40, e => (e.Art, e.Tint, e.Turn) = ("icon_next", "chosen", 90)) });
            parts.Add(LidNow(page));
            parts.Add(LineNow(page));
        }

        /// <summary>With every picture: the upper end is there or not.</summary>
        internal static void Tick(MenuDesk desk, MenuPage page)
        {
            if (page.Lid == null || page.LidShown == desk.Pushed(page) > 1) return;
            page.LidShown = !page.LidShown;
            desk.Change(page, LidNow(page));
            desk.Change(page, SillNow(page));
            desk.Change(page, LineNow(page));
        }

        private static Element LineNow(MenuPage page)
        {
            var lid = LidNow(page).Rect;
            return Make.Part(Named(page, TopEdge + "/Line"), "art", "lid", lid.X, lid.Y - 1, lid.Width, 4, e => (e.Art, e.Tint) = ("line", "edge"));
        }

        private static Element SillNow(MenuPage page)
        {
            var e = page.Sill!.Copy();
            if (!page.LidShown) e.Numbers = new[] { e.Rect.X, e.Rect.Bottom - page.SoftAtRest - 1, e.Rect.Width, page.SoftAtRest + 1 };
            return e;
        }

        private static Element LidNow(MenuPage page)
        {
            var e = page.Lid!.Copy();
            if (!page.LidShown) e.Numbers = new[] { e.Rect.X, -3000, e.Rect.Width, e.Rect.Height };
            return e;
        }

        /// <summary>The plate stands still while the pages of the menus change, and only its words are new. A page that fades takes its plate along.</summary>
        internal static ScreenLayout? Plate(MenuPage page)
        {
            if (!HasStillPlate(page)) return null;
            var plate = TitlePlate(page);
            plate.Still = true;
            return new ScreenLayout("plate", new[] { plate });
        }

        private static bool HasStillPlate(MenuPage page) => page.Title != null && page.Foot != MenuFoot.Quests && page.Way == Way.Page;

        /// <summary>The painted ground of the part of the app that a page belongs to.</summary>
        public static string GroundOf(MenuPage page) => page.HasScene ? MenuPage.QuietGround : BannerArt.GroundOf(page.On?.Look.HueOf(page.GetType().Name));

        private static Element TitlePlate(MenuPage page) => Make.Part(Title, "title-plate", "top", 0, 395, 640, 84, e => (e.Text, e.Text2, e.Tint) = (page.Title, page.TitleCount, page.On?.Look.HueOf(page.GetType().Name) is { Length: > 0 } hue ? hue : null));

        /// <summary>A pop-up lies over a dark sheet, which takes every tap beside it. Nobody is ever locked in: it always has a Close.</summary>
        internal static ScreenLayout PopUp(MenuDesk desk, MenuPopUp popUp)
        {
            var parts = popUp.Parts().Prepend(Make.Part("Shade", "scrim", "fill", 0, 0, 1080, 2340)).ToList();
            popUp.FrameCloses = popUp.HasClose && parts.All(e => e.Id != Close);
            Soften(desk, popUp, parts);
            if (popUp.FrameCloses) parts.Add(Make.Part(Close, "second-button", "bottom", 330, 1893, 420, 112, e => e.Text = desk.Words.Text(TextIds.Close)));
            return Of(popUp, parts);
        }

        /// <summary>Each part knows what its page is about: a finger that is down on it is not handed to the next hero.</summary>
        private static ScreenLayout Of(MenuPage page, List<Element> parts)
        {
            var target = page.Target;
            foreach (var e in parts) e.Target = target;
            return new ScreenLayout(page.GetType().Name, parts) { MostStretch = page.MostStretch };
        }

        private static IEnumerable<Element> QuestBar(MenuDesk desk)
        {
            yield return Make.Part("Bottom", "bottom-bar", "floor", 0, 2037, 1080, 303, e => e.Wide = true);
            for (var i = 0; i < QuestPlaces.Length; i++)
            {
                if (!(MenuPlaces.Find(QuestPlaces[i]) is { } place)) continue;
                var (id, icon) = (QuestPlaces[i], PlaceIcons[i]);
                yield return Make.Part(PlacePrefix + id, "icon-button", "bottom", 22 + 212 * i, 2041, 188, 188, e =>
                {
                    (e.Form, e.Icon, e.Text) = ("round", icon, desk.Words.Text(TextIds.Place + id.ToLowerInvariant()));
                    if (desk.Way.Tab == id) e.State = State.Selected;
                    desk.Sign(e, place);
                });
            }
        }

        private static IEnumerable<Element> TabRow(MenuDesk desk)
        {
            yield return Make.Part("Bottom", "bottom-bar", "floor", 0, Foot, 1080, 296, e => e.Wide = true);
            for (var i = 0; i < Tabs.Length; i++)
            {
                if (!(MenuPlaces.Find(Tabs[i]) is { } place)) continue;
                var (id, icon) = (Tabs[i], Icons[i]);
                yield return Make.Part(TabPrefix + id, "tab", "bottom", 2 + 180 * i, 2053, 176, 184, e =>
                {
                    e.Text = desk.Words.Text(TextIds.Tab + id.ToLowerInvariant());
                    // Who is at home already sees another picture on that tab.
                    e.Icon = id == Home && desk.Way.Tab == Home ? "target_all" : icon;
                    if (desk.Way.Tab == id) e.State = State.Selected;
                    desk.Sign(e, place);
                });
            }
        }
    }
}
