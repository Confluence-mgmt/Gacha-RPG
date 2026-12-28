using System;
using MagicOnion;
using MessagePack;

namespace Game.Contracts
{
    /// <summary>
    /// The login that the player wants to link opens another account already (linking_login_taken). Both are shown, and the player chooses.
    /// Nothing is ever merged, deleted or taken from one account to the other.
    /// "Stay here" and closing the page need no call: nothing has happened yet.
    /// </summary>
    public interface IAccountChoiceService : IService<IAccountChoiceService>
    {
        /// <summary>
        /// Shows this account and the one that the login opens. It needs a sign-in of its own: ILinkingService.BeginProof, the window, then
        /// this call. A repeat of the same request shows how both are now.
        /// </summary>
        UnaryResult<ChoiceReply> Look(ChoiceLookRequest request);

        /// <summary>
        /// "Go on with the other account". The other account gets this phone as one more way in, as after ISignInService.SignIn, and nothing
        /// else changes. The account of now is only set aside: its device secret still opens it with Login, so keep it on this phone.
        /// Save the new secret before the call. No answer came: repeat the same request. A repeat gets the first answer again.
        /// After account_choice_over or account_choice_changed nothing has happened: begin again with Look, and make no Login with the new
        /// secret, because that would make a guest.
        /// </summary>
        UnaryResult<LoginReply> GoOn(ChoiceGoOnRequest request);
    }

    [MessagePackObject]
    public sealed class ChoiceLookRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }

        [Key(1)] public LoginProof Login { get; set; } = new LoginProof();

        /// <summary>The age band that this phone remembers, if any. Send the same one with GoOn.</summary>
        [Key(2)] public PlayerAgeBand? PhoneSays { get; set; }
    }

    [MessagePackObject]
    public sealed class ChoiceGoOnRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }

        /// <summary>ChoiceReply.ChoiceId: the two accounts that the player saw.</summary>
        [Key(1)] public Guid ChoiceId { get; set; }

        /// <summary>As in LoginRequest: 32 random bytes, new ones. Never those of the account of now.</summary>
        [Key(2)] public byte[] DeviceSecret { get; set; } = Array.Empty<byte>();

        /// <summary>The age band that this phone remembers, if any. It can only make the other account younger.</summary>
        [Key(3)] public PlayerAgeBand? PhoneSays { get; set; }
    }

    /// <summary>An app that does not know a number says "please try again".</summary>
    public enum LoginOpens
    {
        None = 0,

        /// <summary>No account. It can be linked to this one: ILinkingService.Link, with a new sign-in.</summary>
        Nothing = 1,

        /// <summary>The account of now. There is nothing to choose.</summary>
        ThisAccount = 2,

        OtherAccount = 3,
    }

    [MessagePackObject]
    public sealed class ChoiceReply
    {
        [Key(0)] public LoginOpens Opens { get; set; }

        /// <summary>For GoOn. This and the rest only when it opens another account.</summary>
        [Key(1)] public Guid ChoiceId { get; set; }

        /// <summary>Until then GoOn takes it. Server time in milliseconds since 1970, UTC.</summary>
        [Key(2)] public long EndsAtMs { get; set; }

        /// <summary>The account of now. If AccountCard.HasBought, say before the switch what stays behind.</summary>
        [Key(3)] public AccountCard? Mine { get; set; }

        [Key(4)] public AccountCard? Other { get; set; }

        /// <summary>
        /// The account of now has a younger age than the other one, or the phone remembers one. Going on makes the other account as young,
        /// which can close things there. Say so before the switch.
        /// </summary>
        [Key(5)] public bool MakesOtherYounger { get; set; }
    }

    /// <summary>What a player needs to recognise an account.</summary>
    [MessagePackObject]
    public sealed class AccountCard
    {
        /// <summary>Six digits, as in FriendInfo.Tag.</summary>
        [Key(0)] public int Tag { get; set; }

        [Key(1)] public int Rank { get; set; }

        /// <summary>The strongest first, with what they wear.</summary>
        [Key(2)] public AccountUnit[] Units { get; set; } = Array.Empty<AccountUnit>();

        [Key(3)] public long CrystalsPaid { get; set; }

        [Key(4)] public long CrystalsFree { get; set; }

        /// <summary>After a refund, as in Balances.</summary>
        [Key(5)] public long CrystalsOwed { get; set; }

        /// <summary>Paid days of a monthly card that are still to come.</summary>
        [Key(6)] public int CardDays { get; set; }

        /// <summary>Purchases that the store has not ended yet. What they bring comes to this account.</summary>
        [Key(7)] public int OpenPayments { get; set; }

        /// <summary>Bought crystals, a running card, an unused ticket or an open payment: warn before it is set aside.</summary>
        [Key(8)] public bool HasBought { get; set; }

        /// <summary>When a phone of this account last showed a sign of life. Null: not known.</summary>
        [Key(9)] public long? LastPlayedMs { get; set; }

        /// <summary>The logins that open it. None: this phone may be the only way in, so offer to link it to another login first.</summary>
        [Key(10)] public LoginProvider[] Linked { get; set; } = Array.Empty<LoginProvider>();

        /// <summary>It is about to be deleted at this time. Null: it is not. The way to take that back is inside the account.</summary>
        [Key(11)] public long? DeletedAtMs { get; set; }

        /// <summary>The name of this account. Empty: it has none.</summary>
        [Key(12)] public string Name { get; set; } = "";

        /// <summary>The ticket of a Starter Pack that was not used yet.</summary>
        [Key(13)] public bool Ticket { get; set; }
    }

    [MessagePackObject]
    public sealed class AccountUnit
    {
        /// <summary>The id in the config.</summary>
        [Key(0)] public string Unit { get; set; } = "";

        /// <summary>As in UnitInfo.</summary>
        [Key(1)] public int Tier { get; set; }

        [Key(2)] public int Level { get; set; }

        [Key(3)] public int Breaks { get; set; }
    }

    public static class AccountChoiceErrorCodes
    {
        /// <summary>What was shown is too old, was used, was replaced by a newer look or belongs to another phone. Look again.</summary>
        public const string Over = "account_choice_over";

        /// <summary>
        /// The login does not open the account that was shown any more, or going on would make it younger than ChoiceReply said. Nothing has
        /// happened. Look again.
        /// </summary>
        public const string Changed = "account_choice_changed";
    }
}
