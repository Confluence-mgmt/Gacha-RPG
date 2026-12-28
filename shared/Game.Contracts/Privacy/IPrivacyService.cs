using System;
using Grpc.Core;
using MagicOnion;
using MessagePack;

namespace Game.Contracts
{
    /// <summary>
    /// The age question, the monthly spending limit, the player's own data and deleting the account. All of it is open to
    /// everybody at any age, and stays open while the account is about to be deleted.
    /// What cannot be done now has its code in a field "...Refused" of the screen, so the app shows it before the tap. A step
    /// that is refused all the same brings PrivacyRefused: how things are now.
    /// </summary>
    public interface IPrivacyService : IService<IPrivacyService>
    {
        /// <summary>After each login, and after a refusal with a code of PrivacyErrorCodes.</summary>
        UnaryResult<PrivacyInfo> GetPrivacy();

        /// <summary>
        /// The month and year of birth. Ask it without a hint about what depends on it, start with empty fields, and show both
        /// once more before sending. The server works out the band, saves only that and forgets the date.
        /// </summary>
        UnaryResult<PrivacyInfo> AnswerAge(AnswerAgeRequest request);

        /// <summary>After each login, and before a paid pull or a purchase: the country of the store account.</summary>
        UnaryResult<PrivacyInfo> SayCountry(SayCountryRequest request);

        /// <summary>A lower limit holds at once, a higher one after a wait. SpendingInfo says which.</summary>
        UnaryResult<PrivacyInfo> SetSpendingLimit(SetSpendingLimitRequest request);

        /// <summary>What would be lost. Show all of it, then ask again whether the player is sure.</summary>
        UnaryResult<DeletionWarningInfo> GetDeletionWarning(GetDeletionWarningRequest request);

        /// <summary>
        /// Deletes the account, after a wait or at once. While a login at Apple or Google opens the account, only after the wait
        /// (privacy_has_login). Every login that opens it now opens it until the end of the wait, and the other phones get news.
        /// The page says all of this before the player says yes:
        /// - Friendships, requests and codes end now and do not come back, also if the player changes their mind.
        /// - Bought crystals end with the account and are not paid back by us. A refund is a matter of the store. Days of a monthly
        ///   card that are left end too.
        /// - What stays, for as long as the game runs: the history of the crystals and items that came and went, of the units
        ///   and equipment, of every pull and of the drops, with the balances. They prove that nothing was made or lost. They
        ///   are under the number of the account, without a login or a name. The number tells when the account was made.
        /// - What may be left at Apple or Google, and how to end it there: DeletionInfo.LiveLinks, in the warning as Running.
        /// - The age group stays for a while with a checksum of this device, so that deleting and starting again is no way to
        ///   another one. The next account on this device can see it in its export.
        /// At once and with no payment under way, everything is gone with this answer, the session and the stored answer too. So a
        /// repeat gets NotLoggedIn. What to do then: DeletionInfo.IsRunning.
        /// </summary>
        UnaryResult<DeletionInfo> DeleteAccount(DeleteAccountRequest request);

        /// <summary>Takes the deletion back while DeletionInfo.CanTakeBack.</summary>
        UnaryResult<DeletionInfo> KeepAccount(KeepAccountRequest request);

        /// <summary>Writes everything we hold about the player into one file. Then load its parts.</summary>
        UnaryResult<ExportInfo> ExportData(ExportDataRequest request);

        /// <summary>One part of the file. Put them together in their order: UTF-8, JSON.</summary>
        UnaryResult<ExportPart> GetExportPart(GetExportPartRequest request);
    }

    /// <summary>The youngest first. An app that does not know a number takes the youngest.</summary>
    public enum PlayerAgeBand { Child = 0, YoungTeen = 1, OldTeen = 2, Adult = 3 }

    public enum PrivacyDoor { Linking = 1, Friends = 2, Guild = 3, CoopWithStrangers = 4, Purchase = 5, PaidPull = 6, ChatSigns = 7, NameChoice = 8 }

    public enum DoorReason
    {
        None = 0,
        /// <summary>Not there for anybody yet.</summary>
        Closed = 1,
        /// <summary>
        /// The text for it is kind, says that this is not available for this account, and nothing else: no age, no "yet" and no
        /// way to change the answer, or it teaches what to type the next time.
        /// </summary>
        Age = 2,
        Country = 3,
        /// <summary>Taking the deletion back opens it again.</summary>
        AccountLeaves = 4,
    }

    [MessagePackObject]
    public sealed class PrivacyInfo
    {
        /// <summary>The clock of the server, in milliseconds since 1970, UTC, like all times here.</summary>
        [Key(0)] public long NowMs { get; set; }

        /// <summary>False: ask the age question.</summary>
        [Key(1)] public bool AgeAnswered { get; set; }

        /// <summary>
        /// Null before the answer: then nothing is known, and only what a child may do is open. Else keep it where it outlives
        /// the app, and send it as PhoneSays with the first answer after the app was installed again. Never keep or send a
        /// band that did not come from here.
        /// </summary>
        [Key(2)] public PlayerAgeBand? Band { get; set; }

        /// <summary>What is open to this player. The server asks again at every use.</summary>
        [Key(3)] public DoorInfo[] Doors { get; set; } = Array.Empty<DoorInfo>();

        [Key(4)] public SpendingInfo Spending { get; set; } = new SpendingInfo();

        [Key(5)] public DeletionInfo Deletion { get; set; } = new DeletionInfo();

        /// <summary>The last export. Null: none, or it is gone again.</summary>
        [Key(6)] public ExportInfo? Export { get; set; }

        /// <summary>Null: the age question can be answered. Else the code: do not ask it now.</summary>
        [Key(7)] public string? AgeRefused { get; set; }

        /// <summary>Null: ExportData would make a file now. Else the code. ExportTooSoon: Export says from when on.</summary>
        [Key(8)] public string? ExportRefused { get; set; }
    }

    [MessagePackObject]
    public sealed class DoorInfo
    {
        [Key(0)] public PrivacyDoor Door { get; set; }

        /// <summary>
        /// Nothing about this player stands in the way. What is between two players can still be closed because of the other
        /// one. Nobody is told that.
        /// </summary>
        [Key(1)] public bool IsOpen { get; set; }

        /// <summary>Only for this player's own screen.</summary>
        [Key(2)] public DoorReason Why { get; set; }
    }

    [MessagePackObject]
    public sealed class SpendingInfo
    {
        /// <summary>In US cents a month, by the price in the shop. Null: no limit.</summary>
        [Key(0)] public long? LimitCents { get; set; }

        /// <summary>This month, payments under way included.</summary>
        [Key(1)] public long UsedCents { get; set; }

        /// <summary>Null: no limit.</summary>
        [Key(2)] public long? LeftCents { get; set; }

        /// <summary>A higher limit was asked for and waits.</summary>
        [Key(3)] public bool RaiseWaits { get; set; }

        /// <summary>With RaiseWaits. Null: to no limit.</summary>
        [Key(4)] public long? RaiseToCents { get; set; }

        /// <summary>With RaiseWaits: from then on it holds.</summary>
        [Key(5)] public long RaiseAtMs { get; set; }

        /// <summary>Then the count starts again.</summary>
        [Key(6)] public long NextMonthAtMs { get; set; }

        /// <summary>Null: a higher limit can be asked for. Else the code: then a limit that is set now can only be lowered. Say so first.</summary>
        [Key(7)] public string? RaiseRefused { get; set; }

        /// <summary>The part of UsedCents that is begun or waits for the payment. What is not paid in the end counts no longer.</summary>
        [Key(8)] public long WaitingCents { get; set; }

        /// <summary>So long a higher limit waits before it holds. 0: there can be none, see RaiseRefused.</summary>
        [Key(9)] public long RaiseWaitMs { get; set; }
    }

    [MessagePackObject]
    public sealed class DeletionInfo
    {
        /// <summary>
        /// The account is about to go. Show it at each login, and keep EndsAtMs and the PlayerId on the phone. The job deletes
        /// it, and then a call gets NotLoggedIn, as after a session that has ended. So: with NotLoggedIn after EndsAtMs do not
        /// log in by itself. Say that the account was to be deleted on that day, with a button to go on. The login behind the
        /// button gives the same PlayerId (it is still there) or another one: then say that the old account was deleted, and
        /// that this is a new game.
        /// </summary>
        [Key(0)] public bool IsRunning { get; set; }

        [Key(1)] public long EndsAtMs { get; set; }

        /// <summary>With a payment still under way it goes then, at the latest.</summary>
        [Key(2)] public long LatestAtMs { get; set; }

        [Key(3)] public bool CanTakeBack { get; set; }

        /// <summary>
        /// Everything is gone. Forget the session. Keep the secret of this device: a new game on it logs in with the same one.
        /// Do not log in by itself, only when the player taps "new game".
        /// </summary>
        [Key(4)] public bool IsDone { get; set; }

        /// <summary>
        /// Where a link with this account may still live on the side of the provider, also after the account is gone: say so, and how to end it
        /// by hand. Apple: Settings, the own name, Sign in with Apple, or account.apple.com. Google: myaccount.google.com/connections.
        /// It is filled without a deletion too, so the page can say it before the yes. Empty: nothing is left there.
        /// </summary>
        [Key(5)] public LoginProvider[] LiveLinks { get; set; } = Array.Empty<LoginProvider>();

        /// <summary>Those of LiveLinks that ILinkEndingService.EndLogin can end now with a fresh code. Of the others the player ends it by hand.</summary>
        [Key(6)] public LoginProvider[] EndsWithCode { get; set; } = Array.Empty<LoginProvider>();
    }

    [MessagePackObject]
    public sealed class ExportInfo
    {
        [Key(0)] public Guid Id { get; set; }

        [Key(1)] public long MadeAtMs { get; set; }

        /// <summary>The size of the file.</summary>
        [Key(2)] public long Bytes { get; set; }

        /// <summary>Counted from 0 up to one less than this.</summary>
        [Key(3)] public int Parts { get; set; }

        /// <summary>From then on another one can be made, and this one is gone.</summary>
        [Key(4)] public long NextAtMs { get; set; }
    }

    [MessagePackObject]
    public sealed class ExportPart
    {
        [Key(0)] public byte[] Content { get; set; } = Array.Empty<byte>();
    }

    [MessagePackObject]
    public sealed class AnswerAgeRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }

        [Key(1)] public int Year { get; set; }

        /// <summary>1 to 12.</summary>
        [Key(2)] public int Month { get; set; }

        /// <summary>
        /// 32 bytes from a cryptographic random generator, new for each answer and the same in a repeat. The server keeps a
        /// checksum of each request, and without these somebody could try all months until the checksum fits.
        /// </summary>
        [Key(3)] public byte[] Salt { get; set; } = Array.Empty<byte>();

        /// <summary>
        /// The youngest band that this phone knows of: PrivacyInfo.Band from before the app was installed again, or one from
        /// Apple's Declared Age Range or Google's age signals. Null: none. It can only make younger.
        /// </summary>
        [Key(4)] public PlayerAgeBand? PhoneSays { get; set; }
    }

    [MessagePackObject]
    public sealed class SayCountryRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }

        /// <summary>Two or three letters, as the store gives it (Apple: Storefront.countryCode). Null: the store does not say.</summary>
        [Key(1)] public string? StoreCountry { get; set; }
    }

    [MessagePackObject]
    public sealed class SetSpendingLimitRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }

        /// <summary>In US cents a month. 0: nothing at all. Null: no limit.</summary>
        [Key(1)] public long? LimitCents { get; set; }
    }

    /// <summary>Two buttons, each with its own question whether the player is sure. Never fill the second one in from the first.</summary>
    public enum DeletionChoice
    {
        /// <summary>A forgotten value. Refused.</summary>
        None = 0,
        /// <summary>With some days in which it can be taken back.</summary>
        AfterWait = 1,
        /// <summary>With no way back.</summary>
        Now = 2,
    }

    [MessagePackObject]
    public sealed class GetDeletionWarningRequest
    {
        [Key(0)] public DeletionChoice Choice { get; set; }
    }

    [MessagePackObject]
    public sealed class DeletionWarningInfo
    {
        [Key(0)] public DeletionChoice Choice { get; set; }

        /// <summary>Crystals that were paid for. They end with the account.</summary>
        [Key(1)] public long PaidCrystals { get; set; }

        [Key(2)] public long FreeCrystals { get; set; }

        /// <summary>Days of a monthly card that are still to come.</summary>
        [Key(3)] public int CardDays { get; set; }

        /// <summary>Payments under way. The account waits for them for a while.</summary>
        [Key(4)] public int OpenPayments { get; set; }

        [Key(5)] public bool LeadsGuild { get; set; }

        /// <summary>So long it can be taken back. 0: never.</summary>
        [Key(6)] public long WaitMs { get; set; }

        /// <summary>Null: DeleteAccount would do it now. Else the code.</summary>
        [Key(7)] public string? Refused { get; set; }

        /// <summary>
        /// A deletion that runs already, with its own time. WaitMs is what a new one would have. What is promised never moves later.
        /// </summary>
        [Key(8)] public DeletionInfo Running { get; set; } = new DeletionInfo();

        /// <summary>The ticket of a Starter Pack that was paid for and not used. It ends with the account.</summary>
        [Key(9)] public bool Ticket { get; set; }

        /// <summary>Always true from the server. It comes back as false from an app that does not know Ticket, and only then nobody holds it against the player.</summary>
        [Key(10)] public bool KnowsTicket { get; set; }
    }

    /// <summary>
    /// Comes with a refusal that has a code of PrivacyErrorCodes, from a call of IPrivacyService that changes something: a binary
    /// trailer, as GrowthRefused. Nothing changed and the request id is free again.
    /// </summary>
    [MessagePackObject]
    public sealed class PrivacyRefused
    {
        public const string Trailer = "privacy-refused-bin";

        /// <summary>Draw the screen from this.</summary>
        [Key(0)] public PrivacyInfo Now { get; set; } = new PrivacyInfo();

        /// <summary>From DeleteAccount: the warning as it is now. Show it, and let the player say yes again. Never do it for them.</summary>
        [Key(1)] public DeletionWarningInfo? Warning { get; set; }

        /// <summary>Null when the refusal brings none, such as not_logged_in or bad_request.</summary>
        public static PrivacyRefused? Of(RpcException refusal)
        {
            foreach (var entry in refusal.Trailers)
                if (entry.Key == Trailer) return MessagePackSerializer.Deserialize<PrivacyRefused>(entry.ValueBytes);
            return null;
        }
    }

    [MessagePackObject]
    public sealed class DeleteAccountRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }

        [Key(1)] public DeletionChoice Choice { get; set; }

        /// <summary>The warning that the player saw and said yes to. If it is no longer true, the new one has to be shown.</summary>
        [Key(2)] public DeletionWarningInfo? Seen { get; set; }
    }

    [MessagePackObject]
    public sealed class KeepAccountRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }
    }

    [MessagePackObject]
    public sealed class ExportDataRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }
    }

    [MessagePackObject]
    public sealed class GetExportPartRequest
    {
        /// <summary>ExportInfo.Id.</summary>
        [Key(0)] public Guid Id { get; set; }

        /// <summary>From 0 on.</summary>
        [Key(1)] public int Part { get; set; }
    }

    /// <summary>
    /// Nothing changed. The first four can come from every call that has a gate. Whoever is refused because of another player gets
    /// ErrorCodes.NotFound, as for somebody who does not exist.
    /// </summary>
    public static class PrivacyErrorCodes
    {
        /// <summary>Not there for anybody yet.</summary>
        public const string Closed = "privacy_closed";

        /// <summary>Because of the player's own age band. How to say it: DoorReason.Age.</summary>
        public const string NotForThisAccount = "privacy_not_for_this_account";

        /// <summary>Not in the country where the player is, or was in the last days.</summary>
        public const string CountryClosed = "privacy_country_closed";

        /// <summary>The account is about to be deleted. Taking that back opens it again.</summary>
        public const string AccountLeaves = "privacy_account_leaves";

        /// <summary>A month is 1 to 12.</summary>
        public const string NoSuchMonth = "privacy_no_such_month";

        public const string NotBornYet = "privacy_not_born_yet";

        /// <summary>Nobody is that old: a typing mistake.</summary>
        public const string TooLongAgo = "privacy_too_long_ago";

        /// <summary>It does not fit the first answer. Only support can put that right.</summary>
        public const string AnsweredBefore = "privacy_answered_before";

        /// <summary>A limit is 0 or more, or none.</summary>
        public const string NoSuchLimit = "privacy_no_such_limit";

        /// <summary>The player's own monthly limit is reached.</summary>
        public const string OverLimit = "privacy_over_limit";

        /// <summary>This purchase was started or paid before.</summary>
        public const string PurchaseKnown = "privacy_purchase_known";

        /// <summary>Neither after a wait nor at once.</summary>
        public const string NoSuchChoice = "privacy_no_such_choice";

        /// <summary>The request carries no warning.</summary>
        public const string NotWarned = "privacy_not_warned";

        /// <summary>What would be lost has changed. PrivacyRefused.Warning is the new one.</summary>
        public const string WarningChanged = "privacy_warning_changed";

        public const string DeletionRuns = "privacy_deletion_runs";

        public const string NoDeletion = "privacy_no_deletion";

        /// <summary>The player chose "at once".</summary>
        public const string NoWayBack = "privacy_no_way_back";

        /// <summary>
        /// A login at Apple or Google is linked, or was taken off and is still kept. So the account goes only after the wait, never at once:
        /// whoever holds the phone may not be the owner, and the owner can come back with that login.
        /// </summary>
        public const string HasLogin = "privacy_has_login";

        /// <summary>PrivacyInfo.Export says from when on.</summary>
        public const string ExportTooSoon = "privacy_export_too_soon";
    }
}
