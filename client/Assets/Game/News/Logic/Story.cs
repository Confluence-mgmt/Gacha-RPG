using System;
using Game.Contracts;
using Game.Menu;
using Game.Strings;

namespace Game.News
{
    /// <summary>One piece of news as this phone says it.</summary>
    public sealed class Story
    {
        private Story(NewsInfo info, string title, string text) => (Info, Title, Text) = (info, title, text);

        public NewsInfo Info { get; }
        public string Title { get; }
        public string Text { get; }

        /// <summary>Null: it names something that this app does not have.</summary>
        public static Story? Of(StringTable words, NewsInfo info) =>
            Looks.Say(words, info.Title) is { } title && Looks.Say(words, info.Text) is { } text ? new Story(info, title, text) : null;

        public string Kind(StringTable words) => words.Text(TextIds.Kind + (words.HasText(TextIds.Kind + Info.Kind) ? Info.Kind : "notice"));

        /// <summary>One may be reading it when it ends.</summary>
        public bool IsOver(MenuDesk desk) => desk.Now.ToUnixTimeMilliseconds() >= Info.EndsAtMs;

        /// <summary>Such as "4 January, UTC", by the clock of the server.</summary>
        public string Day(StringTable words)
        {
            var day = DateTimeOffset.FromUnixTimeMilliseconds(Info.StartsAtMs);
            return words.Text(TextIds.Day, ("day", day.Day), ("month", words.Text(Menu.TextIds.PlayerMonth + day.Month)));
        }

    }
}
