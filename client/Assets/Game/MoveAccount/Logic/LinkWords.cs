using System;
using System.Globalization;
using System.Linq;
using Game.Contracts;
using Game.Strings;

namespace Game.MoveAccount
{
    /// <summary>What happened to the logins of the account, in words. A kind that this app does not know yet gets a general sentence.</summary>
    public static class LinkWords
    {
        public static string Day(long atMs) => DateTimeOffset.FromUnixTimeMilliseconds(atMs).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        public static string Name(StringTable words, LoginProvider login) => login == LoginProvider.Apple ? words.Text(TextIds.Apple) : login == LoginProvider.Google ? words.Text(TextIds.Google) : "";

        /// <param name="now">What is linked by now: a login that went is either kept for some days or over for good.</param>
        public static string Of(StringTable words, LinkNews news, LinksInfo now)
        {
            var login = Name(words, news.Provider);
            var needsLogin = news.Kind == LinkNewsKind.PhoneAdded || news.Kind == LinkNewsKind.Linked || news.Kind == LinkNewsKind.Unlinked || news.Kind == LinkNewsKind.EndedByProvider;
            var opens = now.Logins.FirstOrDefault(l => l.Provider == news.Provider);
            string Say(string id) => words.Text(id, ("day", Day(news.AtMs)), ("login", login), ("until", opens?.KeptUntilMs is { } until ? Day(until) : ""));
            if (needsLogin && login == "") return Say(TextIds.Something);
            switch (news.Kind)
            {
                case LinkNewsKind.PhoneAdded: return Say(TextIds.PhoneAdded);
                case LinkNewsKind.Linked: return Say(TextIds.NewsLinked);
                case LinkNewsKind.Unlinked: return Say(opens == null ? TextIds.EndedForGood : TextIds.Unlinked);
                case LinkNewsKind.DeletionPlanned: return words.Text(TextIds.DeletionPlanned, ("day", Day(news.AtMs)), ("menu", words.Text(TextIds.Menu)), ("data", words.Text(TextIds.PersonalData)), ("keep", words.Text(TextIds.Keep)));
                case LinkNewsKind.EndedByProvider:
                    return Say(TextIds.EndedByProvider) + (opens is { IsLinked: false, KeptUntilMs: { } } ? " " + Say(TextIds.EndedStillOpens) : "") + (now.OnlyThisPhone ? " " + Say(TextIds.LinkAnother) : "");
                case LinkNewsKind.DeletionTakenBack: return Say(TextIds.DeletionTakenBack);
                default: return Say(TextIds.Something);
            }
        }
    }
}
