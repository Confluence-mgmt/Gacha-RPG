using System.Text.RegularExpressions;

namespace Game.Config.Validator;

/// <summary>news.json. Pictures, places, length and markup are held by its schema.</summary>
internal sealed partial class LinkCheck
{
    [Check]
    private void News()
    {
        foreach (var news in tables.NewsItemTable.All)
        {
            CheckTimes("news", news.Id, "startsAt", news.StartsAt, "endsAt", news.EndsAt);
            foreach (var (key, words) in new[] { ("title", news.Title), ("text", news.Text) })
            {
                var plain = NameInWords().Replace(words, "");
                if (plain.IndexOfAny(['{', '}']) >= 0) Bad("news", news.Id, $"{key}: what stands in brackets is no name like {{name:item.gold}}");
                if (WayOut().Match(plain) is { Success: true } out_) Bad("news", news.Id, $"{key}: \"{out_.Value}\" leads out of the game, or looks like it");
            }
        }
    }

    [GeneratedRegex(@"\{name:[a-z][a-z0-9_.]*\}")]
    private static partial Regex NameInWords();

    /// <summary>An address, with or without its beginning: "https://", "javascript:x", "www.", "example.com", "me@example".</summary>
    [GeneratedRegex(@"\S*(://|[a-z]{2,}:[a-z/]|\bwww\.|@|[\w-]\.[a-z]{2,})\S*", RegexOptions.IgnoreCase)]
    private static partial Regex WayOut();
}
