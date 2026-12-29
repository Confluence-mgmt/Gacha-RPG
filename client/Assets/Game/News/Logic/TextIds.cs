namespace Game.News
{
    /// <summary>Every text of the news, by its id in strings/text/news.en.json. A test looks up all of them.</summary>
    public static class TextIds
    {
        public const string Title = "news.title";
        public const string NoneTitle = "news.none_title";
        public const string None = "news.none";
        public const string New = "news.new";
        public const string ReadAll = "news.read_all";
        public const string Go = "news.go";
        public const string Day = "news.day";
        public const string Left = "news.left";
        public const string Over = "news.over";

        /// <summary>Of an event that has not begun: on its card, and in the window behind it.</summary>
        public const string Starts = "news.starts", StartsAbout = "news.starts_about";

        public const string Summon = "news.summon";
        public const string Portal = "news.portal";
        public const string OpenedTitle = "news.opened_title";

        /// <summary>And the kind that the server says.</summary>
        public const string Kind = "news.kind.";

        /// <summary>And what has opened, a name of Unlock in small letters.</summary>
        public const string Opened = "news.opened.", OpenedAbout = "news.opened_about.";
    }
}
