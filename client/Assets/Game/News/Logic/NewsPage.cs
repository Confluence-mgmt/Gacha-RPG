using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.UiKit;

namespace Game.News
{
    /// <summary>All news there are, the newest first and twice as high. A tap opens one, and then it counts as read.</summary>
    public sealed class NewsPage : MenuPage
    {
        private const string Card = "News/", ReadAll = "ReadAll";
        private readonly NewsWatch _watch;
        private bool _loaded, _led;

        public NewsPage(NewsWatch watch) => _watch = watch;

        public override string? Title => Desk.Words.Text(TextIds.Title);

        public override string? Ground => BannerArt.Quiet;

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            var all = _watch.Shown(Desk);
            if (_loaded && all.Count == 0)
            {
                yield return Make.Part("None", "empty-state", "list", 60, 640, 960, 460, e => (e.Icon, e.Text, e.Text2) = ("news", words.Text(TextIds.NoneTitle), words.Text(TextIds.None)));
                yield break;
            }
            // Tidying up is not what one comes for: a quiet button beside the title.
            if (all.Any(s => !_watch.IsRead(s.Info.Id))) yield return Make.Part(ReadAll, "second-button", "top", 700, 375, 340, 104, e => e.Text = words.Text(TextIds.ReadAll));
            var y = 580f;
            var pictures = BannerArt.Apart(all.Select(s => Looks.Picture(s.Info.Picture).Ground));
            for (var i = 0; i < (all.Count > 0 ? all.Count : 3); i++)
            {
                var high = i == 0 ? 440f : 320f;
                if (all.Count > 0)
                {
                    var story = all[i];
                    foreach (var e in StoryCard.Of(Desk, story, Card + story.Info.Id, y, high))
                    {
                        if (e.Id == Card + story.Info.Id)
                        {
                            e.Art = pictures[i];
                            e.Tag = null; // its page says the kind. Here one sign is enough
                            if (!_watch.IsRead(story.Info.Id)) e.Flag = words.Text(TextIds.New);
                        }
                        yield return e;
                    }
                    yield return Make.Part(Card + story.Info.Id + "/Go", "art", "list", 970, y + high - 66, 48, 48, e => e.Art = "icon_next");
                }
                else yield return Make.Part("Coming " + i, "banner-card", "list", 40, y, 1000, high, e => (e.Text, e.State) = ("", State.Loading));
                y += high + 60;
            }
            yield return Make.Room("Above", "bottom", 1892 - 8); // Back lies over no title
        }

        public override async Task LoadAsync()
        {
            var reply = await Desk.Server.Service<INewsService>().GetNews();
            _watch.Take(Desk, reply.News);
            _loaded = true;
            Show();
            // A banner on Home leads to its own story. Once: the way back from there ends here.
            if (_led || !Stands || !(With is string id) || !(_watch.Shown(Desk).FirstOrDefault(s => s.Info.Id == id) is { } story)) return;
            _led = true;
            Desk.Go(new StoryPage(_watch, story));
        }

        public override void Tapped(string id)
        {
            var all = _watch.Shown(Desk);
            if (id == ReadAll) _watch.Read(Desk, all.Select(s => s.Info.Id).ToArray());
            else if (all.FirstOrDefault(s => id == Card + s.Info.Id) is { } story) Desk.Go(new StoryPage(_watch, story));
        }
    }

    /// <summary>One of them, whole. Its words are only drawn: nothing in them can be tapped. The one button leads to a place of the menus.</summary>
    public sealed class StoryPage : MenuPage
    {
        private const int LettersOnALine = 48;
        private const float LineHigh = 49;

        private readonly NewsWatch _watch;
        private readonly Story _story;

        public StoryPage(NewsWatch watch, Story story) => (_watch, _story) = (watch, story);

        private MenuPlace? Place => !_story.IsOver(Desk) && Looks.Place(_story.Info.Place) is { } id ? MenuPlaces.FindThere(id) : null;

        public override string? Title => Desk.Words.Text(TextIds.Title);
        public override string? Main => Place == null ? null : Desk.Words.Text(TextIds.Go);

        /// <summary>Dull, and a tap says why.</summary>
        public override bool MainReady => Place == null || Desk.WhyNot(Place) == null;

        public override IEnumerable<Element> Parts()
        {
            foreach (var e in StoryCard.Of(Desk, _story, "Story", 560, 520))
            {
                if (e.Id == "Story") e.Held = true;
                yield return e;
            }
            // As high as its words: about so many letters have room on a line.
            var lines = _story.Text.Split('\n').Sum(line => 1 + line.Length / LettersOnALine);
            var high = 60 + LineHigh * lines;
            yield return Make.Part("Paper", "list-row", "list", 40, 1110, 1000, high, e => e.Form = "still");
            yield return Make.Text("Words", "list", 84, 1140, 912, high - 56, _story.Text, "body", "left", true);
            if (Main != null) yield return Make.Room("Above", "bottom", 1892 - 8);
        }

        public override Task LoadAsync()
        {
            _watch.Read(Desk, _story.Info.Id);
            return Task.CompletedTask;
        }

        public override void Tapped(string id)
        {
            if (id == MenuFrame.Main && Place is { } place) Desk.Go(place.Id);
        }
    }

    /// <summary>The picture of one piece of news with its title, for the list and for its own page.</summary>
    internal static class StoryCard
    {
        /// <summary>Left of it, and how wide a picture is for its height.</summary>
        private const float X = 40, Wide = 1000;

        public static IEnumerable<Element> Of(MenuDesk desk, Story story, string id, float y, float high)
        {
            var words = desk.Words;
            var (ground, who) = Looks.Picture(story.Info.Picture);
            yield return Make.Text(id + "/Day", "list", 440, y - 46, 588, 44, story.Day(words), "label", "right");
            yield return Make.Part(id, "banner-card", "list", X, y, Wide, high, e =>
            {
                (e.Text, e.Tag, e.Art) = (story.Title, story.Kind(words), ground);
                if (story.IsOver(desk)) e.Text2 = words.Text(TextIds.Over);
                else if (story.Info.Kind == "event") e.Text2 = words.Text(TextIds.Left, ("time", desk.Left(story.Info.EndsAtMs)));
            });
            // They stand on the band with the title, from the right to the left.
            var tall = high - 88;
            var right = X + Wide - (story.Info.Kind == "event" ? 290 : 24); // clear of the time that is left
            var stand = new List<Element>();
            foreach (var (art, share, part) in who)
            {
                var (wide, up) = (tall * part * share, tall * part);
                stand.Add(Make.Part(id + "/" + art, "art", "list", right - wide, y + 12 + tall - up, wide, up, e => e.Art = art));
                right -= wide * .9f;
            }
            stand.Reverse(); // the first one is in front
            foreach (var e in stand) yield return e;
        }
    }
}
