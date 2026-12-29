using System;
using System.Collections.Generic;
using System.Linq;
using Game.UiKit;

namespace Game.Menu
{
    /// <summary>
    /// The frame that every page of the menus stands in, once: top bar, title plate, Back, main button and six tabs. Measures:
    /// docs/REFERENCE_TOUR.md, "On every menu screen", 140 more at the top and 369 more at the bottom.
    /// </summary>
    public static class MenuFrame
    {
        public const string Home = "Home", TabPrefix = "Tabs/", PlacePrefix = "Places/", Back = "Back", Main = "Main", Title = "Title", Close = "Close";

        /// <summary>From the left. Their place in the row stays free as long as nobody brings the place.</summary>
        public static readonly string[] Tabs = { Home, "Units", "Equip", "Shop", "Summon", "Menu" };

        /// <summary>The bar of the quest places, from the left.</summary>
        public static readonly string[] QuestPlaces = { Home, "World", "Shrines", "Side", "Exploring" };

        private static readonly string[] Icons = { "home", "units", "equip", "shop", "summon", "book" };
        private static readonly string[] PlaceIcons = { "home", "map", "lantern", "book", "boots" };

        /// <summary>Where the tabs begin: the window of a list ends here, and Back lies over it.</summary>
        private const float Foot = 2044;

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
            if (page.Ground != null) parts.Add(Make.Part("Place", "art", "fill", 0, 0, 1080, 2340, e => (e.Art, e.Form) = (page.Ground, "cover")));
            if (page.Title != null && page.Foot == MenuFoot.Quests) parts.Add(Make.Part(Title, "name-plate", "top", 225, 190, 630, 90, e => (e.Text, e.Role) = (page.Title, "title")));
            else if (HasStillPlate(page)) parts.Add(Make.Room("Title/Room", "top", 395, 84)); // the plate itself stands still
            else if (page.Title != null) parts.Add(TitlePlate(page));
            var own = page.Parts().ToArray();
            parts.AddRange(own);
            // A pop-up ends where it says. The list of a page goes on under Back, down to the tabs, and its last row comes to stand above Back.
            if (own.Any(e => e.At == Placing.List))
            {
                parts.Add(Make.Room("List/End", Placing.List, own.Where(e => e.At == Placing.List).Max(e => e.Rect.Bottom), 150));
                parts.Add(Make.Room("Foot", "bottom", page.Foot != MenuFoot.Nothing ? Foot : Placing.DrawnHeight - Placing.DrawnBelow));
            }
            if (page.HasBack) parts.Add(Make.Part(Back, "second-button", "over", 16, 1909, 212, 112, e => (e.Text, e.Form) = (desk.Words.Text(TextIds.Back), "back")));
            if (page.Main != null) parts.Add(Make.Part(Main, "main-button", "over", 300, 1892, 480, 132, e =>
            {
                e.Text = page.AsksAgain ? desk.Words.Text(TextIds.Retry) : page.Main;
                if (!page.MainReady && !page.AsksAgain) e.Tint = "off";
            }));
            return new ScreenLayout(page.GetType().Name, parts);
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

        private static Element TitlePlate(MenuPage page) => Make.Part(Title, "title-plate", "top", 0, 395, 640, 84, e => (e.Text, e.Text2) = (page.Title, page.TitleCount));

        /// <summary>A pop-up lies over a dark sheet, which takes every tap beside it. Nobody is ever locked in: it always has a Close.</summary>
        internal static ScreenLayout PopUp(MenuDesk desk, MenuPopUp popUp)
        {
            var parts = popUp.Parts().Prepend(Make.Part("Shade", "scrim", "fill", 0, 0, 1080, 2340)).ToList();
            popUp.FrameCloses = popUp.HasClose && parts.All(e => e.Id != Close);
            if (popUp.FrameCloses) parts.Add(Make.Part(Close, "second-button", "bottom", 330, 1893, 420, 112, e => e.Text = desk.Words.Text(TextIds.Close)));
            return new ScreenLayout(popUp.GetType().Name, parts);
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
