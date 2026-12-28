using System;
using MagicOnion;
using MessagePack;

namespace Game.Contracts
{
    /// <summary>
    /// For a player who is logged in: what is linked, linking, and locking out a lost phone.
    /// Every proof of a login goes the same way: BeginProof, then the window of Apple or Google with SignInNumber.Nonce, then the call
    /// with a LoginProof. After a refusal ask GetLinks: it says how things are now.
    /// </summary>
    public interface ILinkingService : IService<ILinkingService>
    {
        /// <summary>At the start of the app, on the page and after each refusal.</summary>
        UnaryResult<LinksInfo> GetLinks();

        /// <summary>A one-time number for one sign-in of this player. A repeat gives a new one, the old one runs out by itself.</summary>
        UnaryResult<SignInNumber> BeginProof(BeginProofRequest request);

        /// <summary>Links a login to this account. Linking the same one again is no error.</summary>
        UnaryResult<LinksInfo> Link(LinkRequest request);

        /// <summary>
        /// Takes a link away. It needs a new sign-in with any login that is linked, or a thief could do it. The login goes on opening this
        /// account until LinkedLogin.KeptUntilMs, and signing in with it links it again. No other account can have it meanwhile. Say so
        /// before the tap: nobody can end it earlier.
        /// </summary>
        UnaryResult<LinksInfo> Unlink(UnlinkRequest request);

        /// <summary>
        /// Every other phone loses its way into this account, at once. This is what locks a lost phone. The app there gets
        /// not_logged_in, and its next login makes a new guest account: the PlayerId of the answer is then another one.
        /// </summary>
        UnaryResult<LinksInfo> SignOutOthers(SignOutOthersRequest request);

        /// <summary>The player has read the news on this phone.</summary>
        UnaryResult<LinksInfo> SeeNews(SeeNewsRequest request);
    }

    /// <summary>An app that does not know a number shows nothing for it.</summary>
    public enum LoginProvider { None = 0, Apple = 1, Google = 2 }

    /// <summary>What a sign-in with Apple or Google brought.</summary>
    [MessagePackObject]
    public sealed class LoginProof
    {
        [Key(0)] public LoginProvider Provider { get; set; }

        /// <summary>SignInNumber.Number, unchanged.</summary>
        [Key(1)] public string Number { get; set; } = "";

        /// <summary>The identity token (a JWT), unchanged. Keep it nowhere and write it into no log. The server does neither.</summary>
        [Key(2)] public string Token { get; set; } = "";
    }

    [MessagePackObject]
    public sealed class SignInNumber
    {
        /// <summary>Goes back to our server in the LoginProof and to nobody else. Good for one call and its repeats.</summary>
        [Key(0)] public string Number { get; set; } = "";

        /// <summary>
        /// Goes into the window as its nonce, unchanged, for Apple and for Google. It is the SHA-256 of Number in small hex letters, so
        /// whoever finds a token has not found the number.
        /// </summary>
        [Key(1)] public string Nonce { get; set; } = "";

        /// <summary>Server time in milliseconds since 1970, UTC. After that begin again.</summary>
        [Key(2)] public long EndsAtMs { get; set; }
    }

    [MessagePackObject]
    public sealed class BeginProofRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }

        /// <summary>Whose window will open. The number is good for no other.</summary>
        [Key(1)] public LoginProvider Provider { get; set; }
    }

    [MessagePackObject]
    public sealed class LinkRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }

        /// <summary>The login to link.</summary>
        [Key(1)] public LoginProof Login { get; set; } = new LoginProof();

        /// <summary>
        /// Needed when the account has a link already: a second sign-in, with a login that is linked. Else somebody with a stolen phone
        /// could add a login of their own, and signing out the phone would not help any more.
        /// While a login that was taken off is kept (LinksInfo.Logins), it must be that one. With several of them nothing can be linked.
        /// </summary>
        [Key(2)] public LoginProof? Confirm { get; set; }

        /// <summary>The age band that this phone remembers, if any. It can only make the account younger.</summary>
        [Key(3)] public PlayerAgeBand? PhoneSays { get; set; }
    }

    [MessagePackObject]
    public sealed class UnlinkRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }

        /// <summary>The link that goes.</summary>
        [Key(1)] public LoginProvider Provider { get; set; }

        /// <summary>A sign-in with a login that is linked: this one or the other one.</summary>
        [Key(2)] public LoginProof Confirm { get; set; } = new LoginProof();

        /// <summary>LinkedLogin.Id of the one that the player saw. If another one is linked by now, linking_not_linked. 0: whichever is linked.</summary>
        [Key(3)] public long LoginId { get; set; }
    }

    [MessagePackObject]
    public sealed class SignOutOthersRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }
    }

    [MessagePackObject]
    public sealed class SeeNewsRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }

        /// <summary>LinkNews.Id of the newest one that was shown.</summary>
        [Key(1)] public long UpTo { get; set; }
    }

    [MessagePackObject]
    public sealed class LinksInfo
    {
        /// <summary>Those that this server can check now, or that open this account. Empty: linking is not there yet, so show no page.</summary>
        [Key(0)] public LinkInfo[] Providers { get; set; } = Array.Empty<LinkInfo>();

        /// <summary>Why nothing new can be linked now, a code of PrivacyErrorCodes. Null: it can.</summary>
        [Key(1)] public string? LinkRefused { get; set; }

        /// <summary>All other phones that can open this account.</summary>
        [Key(2)] public OtherPhone[] OtherPhones { get; set; } = Array.Empty<OtherPhone>();

        /// <summary>What happened to the account and was not yet seen on this phone, the oldest first.</summary>
        [Key(3)] public LinkNews[] News { get; set; } = Array.Empty<LinkNews>();

        /// <summary>
        /// Every login that opens this account, the oldest first: also those that were taken off and are still kept. Show them, the player may
        /// not know of one.
        /// </summary>
        [Key(4)] public LinkedLogin[] Logins { get; set; } = Array.Empty<LinkedLogin>();

        /// <summary>
        /// A login that was taken off is kept. With one of them a new login needs LinkRequest.Confirm with that one, or waits until then. With
        /// several nothing new can be linked before then: all but one have run out by that time. Milliseconds since 1970, UTC. Null: none is kept.
        /// </summary>
        [Key(5)] public long? LinkWaitsUntilMs { get; set; }

        /// <summary>No login is linked and there is no other phone: whoever loses this one loses the account. Say so, and to link a login.</summary>
        [Key(6)] public bool OnlyThisPhone { get; set; }
    }

    [MessagePackObject]
    public sealed class LinkedLogin
    {
        [Key(0)] public long Id { get; set; }

        [Key(1)] public LoginProvider Provider { get; set; }

        /// <summary>False: it was taken off, and still opens this account.</summary>
        [Key(2)] public bool IsLinked { get; set; }

        /// <summary>
        /// Taken off: until when it opens this account. Linked: until when it would, if it were taken off now. Milliseconds since 1970, UTC.
        /// Null: it cannot be taken off now.
        /// </summary>
        [Key(3)] public long? KeptUntilMs { get; set; }
    }

    [MessagePackObject]
    public sealed class LinkInfo
    {
        [Key(0)] public LoginProvider Provider { get; set; }

        [Key(1)] public bool IsLinked { get; set; }

        /// <summary>
        /// New ones can be linked. False for one that is linked and was switched off since: it can only be shown.
        /// </summary>
        [Key(2)] public bool IsOpen { get; set; }
    }

    [MessagePackObject]
    public sealed class OtherPhone
    {
        /// <summary>When it got its way in. Milliseconds since 1970, UTC.</summary>
        [Key(0)] public long AddedAtMs { get; set; }

        /// <summary>When it last logged in, which an app does about once a day. Null: never.</summary>
        [Key(1)] public long? LastLoginMs { get; set; }
    }

    /// <summary>An app that does not know a number shows a general text: something about the logins of the account has changed.</summary>
    public enum LinkNewsKind
    {
        None = 0,
        PhoneAdded = 1,
        Linked = 2,
        Unlinked = 3,
        /// <summary>Somebody asked for the deletion of this account. IPrivacyService.GetPrivacy says when it goes and whether it can be taken back. No provider.</summary>
        DeletionPlanned = 4,
        /// <summary>
        /// The player ended the link on the side of the provider, or the account there is gone. LinksInfo.Logins says whether the login still
        /// opens this account. With LinksInfo.OnlyThisPhone say: link another login.
        /// </summary>
        EndedByProvider = 5,
        /// <summary>A phone took the deletion back, so the account stays. No provider. Whoever did not want that signs out the others.</summary>
        DeletionTakenBack = 6,
    }

    [MessagePackObject]
    public sealed class LinkNews
    {
        [Key(0)] public long Id { get; set; }

        [Key(1)] public LinkNewsKind Kind { get; set; }

        /// <summary>PhoneAdded: the login that the new phone used.</summary>
        [Key(2)] public LoginProvider Provider { get; set; }

        [Key(3)] public long AtMs { get; set; }
    }

    public static class LinkingErrorCodes
    {
        /// <summary>This provider is not switched on.</summary>
        public const string Off = "linking_off";

        /// <summary>The sign-in is not good. No word about why, and it says nothing about any account. Begin again.</summary>
        public const string NotProven = "linking_not_proven";

        /// <summary>The one-time number is used, too old, or was for something else. Begin again with a new one.</summary>
        public const string NumberOver = "linking_number_over";

        /// <summary>Apple or Google cannot be reached by our server. Repeat the same request a little later. Playing goes on.</summary>
        public const string ProviderAway = "linking_provider_away";

        /// <summary>The login is good and belongs to another account, or was taken off there some days ago. Nothing was changed, and nothing takes it away from there.</summary>
        public const string LoginTaken = "linking_login_taken";

        /// <summary>This account already has another login of the same provider. Unlink that one first.</summary>
        public const string OtherLogin = "linking_other_login";

        /// <summary>Confirm is missing, or its login is not linked to this account.</summary>
        public const string NeedsConfirm = "linking_needs_confirm";

        /// <summary>
        /// A login that was taken off is still kept, and Confirm is not a sign-in with it, or there are several. LinksInfo.LinkWaitsUntilMs says
        /// until when.
        /// </summary>
        public const string KeptLogin = "linking_kept_login";

        /// <summary>There is no such link.</summary>
        public const string NotLinked = "linking_not_linked";

        /// <summary>The device secret opens another account. Make a new one for this sign-in, and keep the old one.</summary>
        public const string SecretTaken = "linking_secret_taken";
    }
}
