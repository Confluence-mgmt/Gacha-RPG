using System.Collections.Generic;
using Game.Menu;
using Game.Quests;

namespace Game.News
{
    /// <summary>What the news bring to Home: their button, the card of the event, and the offers.</summary>
    public static class NewsPlaces
    {
        public const string News = "News", Event = "Event";

        public static IEnumerable<MenuPlace> All(NewsWatch watch)
        {
            yield return new MenuPlace(News, () => new NewsPage(watch)) { Feature = "News", IsThere = () => watch.IsThere, Mark = _ => watch.Mark };
            // What runs. While nothing runs, what comes next: its page is still empty, so a tap says when.
            yield return new MenuPlace(Event, desk =>
            {
                if (watch.Event is { } one) desk.Go(new EventListPage(one));
                else if (watch.Coming is { } begun && HasBegun(desk, begun)) desk.Go(QuestPlaces.Exploring, begun.Id); // that page asks the server
                else if (watch.Coming is { } next)
                    desk.Open(new MessagePopUp(desk.Words.Name("event." + next.Id), desk.Words.Text(TextIds.StartsAbout, ("time", desk.Left(NewsWatch.Begins(next)))), desk.Words.Text(Menu.TextIds.Close)));
            })
            {
                Picture = _ => (watch.Event?.Id ?? watch.Coming?.Id) is { } id ? BannerArt.CardOfEvent(id) : null,
                IsThere = () => watch.Event != null || watch.Coming != null,
                Name = desk => watch.Event is { } one ? ExploringPage.NameOf(desk, one) : watch.Coming is { } next ? desk.Words.Name("event." + next.Id) : null,
                Line = desk => watch.Event is { } one ? desk.Left(NewsWatch.Ends(desk, one)) : watch.Coming is { } next && !HasBegun(desk, next) ? desk.Words.Text(TextIds.Starts, ("time", desk.Left(NewsWatch.Begins(next)))) : null,
            };
        }

        private static bool HasBegun(MenuDesk desk, Game.Config.GameEvent one) => NewsWatch.Begins(one) <= desk.Now.ToUnixTimeMilliseconds();

        public static void Bring(NewsWatch watch)
        {
            foreach (var place in All(watch)) MenuPlaces.Add(place);
            MenuPlaces.AddBanners("News", watch.Offers);
        }
    }
}
