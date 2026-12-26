using System;
using System.Globalization;
using Game.Strings;

namespace Game.Boot
{
    /// <summary>What the start screen shows in each step, in words that are ready. The Unity part only draws it.</summary>
    public sealed class StartPage
    {
        private StartPage(string? status, string? title = null, string? body = null, string? retry = null, string? startNew = null, string? update = null, string? giveUp = null)
        {
            Status = status;
            Title = title;
            Body = body;
            Retry = retry;
            StartNew = startNew;
            Update = update;
            GiveUp = giveUp;
        }

        /// <summary>One quiet line while the app works. Null when there is a box with Title and Body.</summary>
        public string? Status { get; }

        public string? Title { get; }
        public string? Body { get; }

        // The buttons. Null: not there.
        public string? Retry { get; }
        public string? StartNew { get; }
        public string? Update { get; }
        public string? GiveUp { get; }

        /// <param name="oldPlayer">For SecretLost, when it is known.</param>
        /// <param name="canGiveUp">StartFlow.CanGiveUp.</param>
        /// <param name="gaveUp">StartFlow.GaveUp: then the key may still come back, and the words say so.</param>
        /// <param name="hasStorePage">Without one there is no Update button: it would lead nowhere.</param>
        public static StartPage For(StartStep step, StringTable texts, Guid? oldPlayer, bool hasStorePage, bool canGiveUp = false, bool gaveUp = false)
        {
            string T(string id) => texts.Text(id);
            switch (step)
            {
                case StartStep.Connecting: return new StartPage(T(TextIds.Connecting));
                case StartStep.LoggingIn: return new StartPage(T(TextIds.LoggingIn));
                case StartStep.Ready: return new StartPage("");
                case StartStep.Offline: return new StartPage(null, T(TextIds.OfflineTitle), T(TextIds.OfflineBody), T(TextIds.Retry));
                case StartStep.UpdateNeeded:
                    return new StartPage(null, T(TextIds.UpdateTitle), T(TextIds.UpdateBody), T(TextIds.Retry), update: hasStorePage ? T(TextIds.UpdateButton) : null);
                case StartStep.SecretLater: return new StartPage(null, T(TextIds.SecretLaterTitle), T(TextIds.SecretLaterBody), T(TextIds.Retry), giveUp: canGiveUp ? T(TextIds.SecretLaterGiveUp) : null);
                case StartStep.SecretLost:
                    var body = T(gaveUp ? TextIds.SecretLostBodyClosed : TextIds.SecretLostBody);
                    if (oldPlayer != null) body += "\n\n" + texts.Text(TextIds.SecretLostPlayer, ("player", oldPlayer));
                    return new StartPage(null, T(TextIds.SecretLostTitle), body, T(TextIds.Retry), T(TextIds.SecretLostStartNew));
                default: return new StartPage(null, T(TextIds.TroubleTitle), T(TextIds.TroubleBody), T(TextIds.Retry));
            }
        }
    }

    /// <summary>The words of the stand-in for Home, until T-039.</summary>
    public static class HomeWords
    {
        public static string Rank(StringTable texts, int rank) => texts.Text(TextIds.PlayerRank, ("rank", rank));

        /// <summary>Always UTC and written the same way on every phone.</summary>
        public static string Time(StringTable texts, DateTimeOffset now) =>
            texts.Text(TextIds.ServerTime, ("time", now.UtcDateTime.ToString("yyyy-MM-dd HH:mm:ss 'UTC'", CultureInfo.InvariantCulture)));
    }
}
