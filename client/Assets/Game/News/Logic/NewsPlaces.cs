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
            yield return new MenuPlace(Event, desk =>
            {
                if (watch.Event is { } one) desk.Go(new EventListPage(one));
            })
            {
                Picture = _ => watch.Event is { } one ? BannerArt.CardOfEvent(one.Id) : null,
                IsThere = () => watch.Event != null,
                Name = desk => watch.Event is { } one ? ExploringPage.NameOf(desk, one) : null,
                Line = desk => watch.Event is { } one ? desk.Left(NewsWatch.Ends(desk, one)) : null,
            };
        }

        public static void Bring(NewsWatch watch)
        {
            foreach (var place in All(watch)) MenuPlaces.Add(place);
            MenuPlaces.AddBanners("News", watch.Offers);
        }
    }
}
