using System;
using MagicOnion;
using MessagePack;

namespace Game.Contracts
{
    /// <summary>
    /// What the game tells its players, out of config/news.json: new news need a new config on the server, and no new app. All times are the
    /// server's, in milliseconds since 1970, UTC.
    /// </summary>
    public interface INewsService : IService<INewsService>
    {
        /// <summary>What is to be read now, the newest first.</summary>
        UnaryResult<GetNewsReply> GetNews();
    }

    [MessagePackObject]
    public sealed class GetNewsReply
    {
        [Key(0)] public long NowMs { get; set; }

        [Key(1)] public NewsInfo[] News { get; set; } = Array.Empty<NewsInfo>();
    }

    [MessagePackObject]
    public sealed class NewsInfo
    {
        /// <summary>The id in the config, never used again for other news: a phone remembers which it has read.</summary>
        [Key(0)] public string Id { get; set; } = "";

        /// <summary>"event", "new" or "notice". Later versions may add some: show one that the app does not know as a notice.</summary>
        [Key(1)] public string Kind { get; set; } = "";

        [Key(2)] public long StartsAtMs { get; set; }

        /// <summary>From this moment on it is gone.</summary>
        [Key(3)] public long EndsAtMs { get; set; }

        /// <summary>
        /// Plain words, never markup and never a link. {name:item.gold} stands for a name of the strings files. An app that does not have the name is
        /// older than the news: then leave the news out.
        /// </summary>
        [Key(4)] public string Title { get; set; } = "";

        /// <summary>As Title. A line break is a line break.</summary>
        [Key(5)] public string Text { get; set; } = "";

        /// <summary>One word out of the list of news.schema.json, no file and no address. The app has the pictures. One that it does not know: any of its own.</summary>
        [Key(6)] public string Picture { get; set; } = "";

        /// <summary>Where its button leads, one word out of the same list. Null, or one that the app does not know: no button.</summary>
        [Key(7)] public string? Place { get; set; }
    }
}
