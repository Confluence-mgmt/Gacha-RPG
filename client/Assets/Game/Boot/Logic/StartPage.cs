using System;
using System.Globalization;
using Game.Contracts;
using Game.Strings;

namespace Game.Boot
{
    /// <summary>What the start screen shows in each step, in words that are ready. StartLayout says where it stands.</summary>
    public sealed class StartPage
    {
        private StartPage(string? status, string? title = null, string? body = null, string? retry = null, string? startNew = null, string? update = null, string? giveUp = null, string? start = null, string? keep = null, string? goOn = null)
        {
            Status = status;
            Title = title;
            Body = body;
            Retry = retry;
            StartNew = startNew;
            Update = update;
            GiveUp = giveUp;
            Start = start;
            Keep = keep;
            GoOn = goOn;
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
        public string? Start { get; }
        public string? Keep { get; }
        public string? GoOn { get; }

        /// <summary>What the flow stands at. Not for AgeQuestion: that one has parts of its own.</summary>
        public static StartPage For(StartFlow flow, StringTable texts, bool hasStorePage) =>
            For(flow.Step, texts, flow.OldPlayer, hasStorePage, flow.CanGiveUp, flow.GaveUp, flow.PromisedMs, flow.Problem, flow.Deletion, flow.IsDayAhead);

        /// <param name="oldPlayer">For SecretLost, when it is known.</param>
        /// <param name="canGiveUp">StartFlow.CanGiveUp.</param>
        /// <param name="gaveUp">StartFlow.GaveUp: then the key may still come back, and the words say so.</param>
        /// <param name="hasStorePage">Without one there is no Update button: it would lead nowhere.</param>
        /// <param name="promisedMs">StartFlow.PromisedMs.</param>
        /// <param name="problem">StartFlow.Problem.</param>
        /// <param name="deletion">StartFlow.Deletion.</param>
        /// <param name="isDayAhead">StartFlow.IsDayAhead.</param>
        public static StartPage For(StartStep step, StringTable texts, Guid? oldPlayer, bool hasStorePage, bool canGiveUp = false, bool gaveUp = false, long? promisedMs = null, string? problem = null, DeletionInfo? deletion = null, bool isDayAhead = false)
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
                case StartStep.AccountGone:
                    return new StartPage(null, T(TextIds.GoneTitle), T(TextIds.GoneBody) + Why(), giveUp: GiveUpToo(), start: T(TextIds.Start));
                case StartStep.AccountUnsure:
                    var unsure = promisedMs is { } day ? texts.Text(isDayAhead ? TextIds.UnsureLastDay : TextIds.UnsureDay, ("day", Day(day))) : T(TextIds.UnsureBody);
                    return new StartPage(null, T(TextIds.UnsureTitle), unsure + Why(), giveUp: GiveUpToo(), start: T(TextIds.Start));
                case StartStep.StillThere:
                    var way = texts.Text(TextIds.StillThereDelete, ("menu", T(TextIds.Menu)), ("data", T(TextIds.PersonalData)), ("delete", T(TextIds.Delete)));
                    return new StartPage(null, T(TextIds.StillThereTitle), T(promisedMs == null ? TextIds.StillThereBody : TextIds.StillThereDay) + "\n\n" + way, goOn: T(TextIds.GoOn));
                case StartStep.NewGame: return new StartPage(null, T(TextIds.NewGameTitle), T(TextIds.NewGameBody), goOn: T(TextIds.GoOn));
                case StartStep.Leaving:
                    var it = deletion ?? new DeletionInfo();
                    var when = texts.Text(it.CanTakeBack ? TextIds.LeavingBody : TextIds.LeavingNoWay, ("day", Day(it.EndsAtMs)), ("latest", Day(it.LatestAtMs)));
                    return new StartPage(null, T(TextIds.LeavingTitle), when, keep: it.CanTakeBack ? T(TextIds.Keep) : null, goOn: T(TextIds.GoOn));
                case StartStep.AgeQuestion: return new StartPage(""); // AgeQuestion.Parts
                default: return new StartPage(null, T(TextIds.TroubleTitle), T(TextIds.TroubleBody), T(TextIds.Retry));
            }

            string? GiveUpToo() => canGiveUp ? T(TextIds.SecretLaterGiveUp) : null;
            string Why() => problem == null ? "" : "\n\n" + T(problem);
        }

        /// <summary>The same in every language and on every phone, by the time of the server.</summary>
        private static string Day(long atMs) => DateTimeOffset.FromUnixTimeMilliseconds(atMs).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }
}
