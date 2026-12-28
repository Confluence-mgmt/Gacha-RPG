using System;
using MagicOnion;
using MessagePack;

namespace Game.Contracts
{
    /// <summary>
    /// Friends, requests and blocks. Other players come only with the id of an entry in one of the lists of GetFriends, never
    /// with an id of the player. An entry that is not there any more is ErrorCodes.NotFound: ask for the lists again.
    /// Refusals: SocialErrorCodes. Those about the own account (TooYoung, StageNotWon, AccountLeaves, FriendsClosed) come from
    /// every call here, also from the two that only read or say here: then show no friends.
    /// </summary>
    public interface IFriendService : IService<IFriendService>
    {
        /// <summary>Once after each Login, and then again after RepeatAfterMs while the app is open. Friends see "online" from this.</summary>
        UnaryResult<HereReply> SayHere(HereRequest request);

        /// <summary>All of it as it was at one moment.</summary>
        UnaryResult<GetFriendsReply> GetFriends();

        /// <summary>
        /// By code or after a battle. "Sent" never says that somebody will see it: a code that nobody has, a player who blocks
        /// and one who cannot have friends give the same answer. So say "if somebody has this code, they can see your request".
        /// Two who ask each other are friends at once.
        /// </summary>
        UnaryResult<AskFriendReply> AskFriend(AskFriendRequest request);

        /// <summary>
        /// An entry of Sent. It is gone from both lists, and the other one is not told. It still counts until its end: this
        /// player cannot ask the same person before, and it is one of those in SentCount.
        /// </summary>
        UnaryResult<FriendDoneReply> TakeBack(FriendEntryRequest request);

        UnaryResult<FriendInfo> AcceptFriend(FriendEntryRequest request);

        /// <summary>The other one is not told.</summary>
        UnaryResult<FriendDoneReply> DeclineFriend(FriendEntryRequest request);

        /// <summary>Ends it for both.</summary>
        UnaryResult<FriendDoneReply> Unfriend(FriendEntryRequest request);

        /// <summary>Somebody from Friends, Waiting or Met. The other one is not told, and a friendship ends.</summary>
        UnaryResult<BlockedInfo> Block(FriendEntryRequest request);

        UnaryResult<FriendDoneReply> Unblock(FriendEntryRequest request);

        /// <summary>From now on nobody has the old code. Friends and blocks stay.</summary>
        UnaryResult<HereReply> ChangeFriendCode(ChangeFriendCodeRequest request);
    }

    [MessagePackObject]
    public sealed class GetFriendsReply
    {
        /// <summary>The player's own, nine signs, to show in groups of three. Empty before the first SayHere.</summary>
        [Key(0)] public string Code { get; set; } = "";

        [Key(1)] public int MostFriends { get; set; }

        /// <summary>The oldest friend first.</summary>
        [Key(2)] public FriendInfo[] Friends { get; set; } = Array.Empty<FriendInfo>();

        /// <summary>Who asked this player, the oldest first. One can be gone before it was answered.</summary>
        [Key(3)] public WaitingInfo[] Waiting { get; set; } = Array.Empty<WaitingInfo>();

        /// <summary>Whom this player asked, the oldest first.</summary>
        [Key(4)] public SentInfo[] Sent { get; set; } = Array.Empty<SentInfo>();

        [Key(5)] public BlockedInfo[] Blocked { get; set; } = Array.Empty<BlockedInfo>();

        /// <summary>From battles a short time ago, the newest first.</summary>
        [Key(6)] public MetInfo[] Met { get; set; } = Array.Empty<MetInfo>();

        /// <summary>The time of the server, for everything here that ends.</summary>
        [Key(7)] public long NowMs { get; set; }

        /// <summary>So many requests of this player count, also those that were taken back.</summary>
        [Key(8)] public int SentCount { get; set; }

        [Key(9)] public int MostSent { get; set; }

        /// <summary>From then on the player can ask somebody again. 0: now. Before that TooManySent.</summary>
        [Key(10)] public long NextSendMs { get; set; }

        /// <summary>The rooms for friends of which one of Friends is the host, and in which this player could sit down now. Of a room that he cannot enter nothing is said.</summary>
        [Key(11)] public FriendRoomInfo[] Rooms { get; set; } = Array.Empty<FriendRoomInfo>();
    }

    [MessagePackObject]
    public sealed class FriendInfo
    {
        [Key(0)] public Guid Id { get; set; }

        /// <summary>Six digits, always the same ones for one player, to tell apart people of the same name, and those who have none. It says nothing and finds nobody.</summary>
        [Key(1)] public int Tag { get; set; }

        [Key(2)] public int Rank { get; set; }

        [Key(3)] public bool Online { get; set; }

        [Key(4)] public long SinceMs { get; set; }

        /// <summary>Empty: this player has none. Show "Player" and the Tag then, and never say why: IPlayerNameService.</summary>
        [Key(5)] public string Name { get; set; } = "";
    }

    [MessagePackObject]
    public sealed class FriendRoomInfo
    {
        /// <summary>FriendInfo.Id of the host. Join with JoinRoomRequest.Friend.</summary>
        [Key(0)] public Guid Friend { get; set; }

        /// <summary>The id in stages.json.</summary>
        [Key(1)] public string Stage { get; set; } = "";

        [Key(2)] public int Players { get; set; }

        [Key(3)] public int MostPlayers { get; set; }
    }

    [MessagePackObject]
    public sealed class WaitingInfo
    {
        [Key(0)] public Guid Id { get; set; }

        [Key(1)] public int Tag { get; set; }

        [Key(2)] public int Rank { get; set; }

        /// <summary>Empty: this player has none. Show "Player" and the Tag then, and never say why: IPlayerNameService.</summary>
        [Key(3)] public string Name { get; set; } = "";
    }

    [MessagePackObject]
    public sealed class SentInfo
    {
        [Key(0)] public Guid Id { get; set; }

        /// <summary>What was typed, without spaces. Empty: asked after a battle, then there is a Tag.</summary>
        [Key(1)] public string Code { get; set; } = "";

        /// <summary>
        /// 0 when asked by code: this says nothing about whose code it is. Somebody who fought along with that person can still
        /// find out: asking them after the battle is then AlreadyAsked.
        /// </summary>
        [Key(2)] public int Tag { get; set; }

        [Key(3)] public long AtMs { get; set; }

        /// <summary>From then on the player can ask again.</summary>
        [Key(4)] public long EndsAtMs { get; set; }

        /// <summary>As FriendInfo.Name. Always empty where Tag is 0.</summary>
        [Key(5)] public string Name { get; set; } = "";
    }

    [MessagePackObject]
    public sealed class BlockedInfo
    {
        [Key(0)] public Guid Id { get; set; }

        [Key(1)] public int Tag { get; set; }

        [Key(2)] public long AtMs { get; set; }

        /// <summary>As FriendInfo.Name.</summary>
        [Key(3)] public string Name { get; set; } = "";
    }

    [MessagePackObject]
    public sealed class MetInfo
    {
        [Key(0)] public Guid Id { get; set; }

        [Key(1)] public int Tag { get; set; }

        [Key(2)] public long AtMs { get; set; }

        /// <summary>A friend already, so the results screen offers nothing.</summary>
        [Key(3)] public bool IsFriend { get; set; }

        /// <summary>As FriendInfo.Name.</summary>
        [Key(4)] public string Name { get; set; } = "";
    }

    /// <summary>For the results screen. The call that ends a battle has it in its answer.</summary>
    [MessagePackObject]
    public sealed class FirstBattleInfo
    {
        /// <summary>For people the player had never fought with. Empty: nobody new, or the most was reached.</summary>
        [Key(0)] public ItemCount[] Gives { get; set; } = Array.Empty<ItemCount>();

        /// <summary>After Gives. Null when there was nothing.</summary>
        [Key(1)] public Balances? Balances { get; set; }

        /// <summary>Everybody who fought along. AskFriend takes the Id.</summary>
        [Key(2)] public MetInfo[] People { get; set; } = Array.Empty<MetInfo>();
    }

    [MessagePackObject]
    public sealed class HereRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }
    }

    [MessagePackObject]
    public sealed class HereReply
    {
        /// <summary>The player's own friend code.</summary>
        [Key(0)] public string Code { get; set; } = "";

        [Key(1)] public long RepeatAfterMs { get; set; }
    }

    /// <summary>One of the two, never both.</summary>
    [MessagePackObject]
    public sealed class AskFriendRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }

        /// <summary>As typed. Small letters, spaces and dashes do not matter, O is 0, I and L are 1.</summary>
        [Key(1)] public string Code { get; set; } = "";

        /// <summary>The Id of an entry in Met.</summary>
        [Key(2)] public Guid MetId { get; set; }
    }

    /// <summary>One of the two is there.</summary>
    [MessagePackObject]
    public sealed class AskFriendReply
    {
        [Key(0)] public SentInfo? Sent { get; set; }

        /// <summary>The other one had asked too: friends now.</summary>
        [Key(1)] public FriendInfo? Friend { get; set; }
    }

    [MessagePackObject]
    public sealed class FriendEntryRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }

        /// <summary>Of the entry the player tapped. So it is about what the player saw, also when another phone was faster.</summary>
        [Key(1)] public Guid EntryId { get; set; }
    }

    [MessagePackObject]
    public sealed class FriendDoneReply
    {
        /// <summary>This one is gone from the list.</summary>
        [Key(0)] public Guid EntryId { get; set; }
    }

    [MessagePackObject]
    public sealed class ChangeFriendCodeRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }

        /// <summary>The one on the screen. If it is another by now, the player sees that one first.</summary>
        [Key(1)] public string SeenCode { get; set; } = "";
    }

    public static class SocialErrorCodes
    {
        /// <summary>Nobody can have friends now.</summary>
        public const string FriendsClosed = "social_friends_closed";

        /// <summary>This player's own age, or the age question has no answer yet.</summary>
        public const string TooYoung = "social_too_young";

        public const string StageNotWon = "social_stage_not_won";

        /// <summary>This player's account is about to be deleted.</summary>
        public const string AccountLeaves = "social_account_leaves";

        /// <summary>No code looks like that: a typing mistake. It says nothing about whether somebody has a code.</summary>
        public const string CodeWrong = "social_code_wrong";

        /// <summary>The own code is another one by now.</summary>
        public const string CodeChanged = "social_code_changed";

        /// <summary>The player's own code.</summary>
        public const string Self = "social_self";

        public const string AlreadyFriends = "social_already_friends";

        /// <summary>Wait until the end of the first request, also when it was taken back.</summary>
        public const string AlreadyAsked = "social_already_asked";

        /// <summary>Unblock first.</summary>
        public const string YouBlocked = "social_you_blocked";

        public const string AlreadyBlocked = "social_already_blocked";

        /// <summary>This player has as many friends as there can be.</summary>
        public const string FriendsFull = "social_friends_full";

        /// <summary>Only about somebody who asked this player. The request stays.</summary>
        public const string OtherFull = "social_other_full";

        /// <summary>Also those that were taken back count until their end.</summary>
        public const string TooManySent = "social_too_many_sent";

        public const string TooManyBlocked = "social_too_many_blocked";

        /// <summary>Nobody can be in a guild now.</summary>
        public const string GuildsClosed = "social_guilds_closed";

        /// <summary>This player's rank.</summary>
        public const string RankTooLow = "social_rank_too_low";

        public const string NotInGuild = "social_not_in_guild";

        /// <summary>The player is in a guild already.</summary>
        public const string InGuild = "social_in_guild";

        /// <summary>Not long enough since leaving the last one: GetGuildReply.WaitUntilMs.</summary>
        public const string GuildWait = "social_guild_wait";

        public const string GuildFull = "social_guild_full";

        /// <summary>So many wait for an answer of this guild that nobody more can ask.</summary>
        public const string GuildBusy = "social_guild_busy";

        /// <summary>Name, text, Open, the own role or who is left is not what the player saw. Ask for the page again.</summary>
        public const string GuildChanged = "social_guild_changed";

        /// <summary>The own role may not do this, or not to this member.</summary>
        public const string NoRight = "social_no_right";

        public const string AlreadyInvited = "social_already_invited";

        /// <summary>This guild has invited as many as it can.</summary>
        public const string TooManyInvites = "social_too_many_invites";

        public const string AlreadyThatRole = "social_already_that_role";

        public const string OfficersFull = "social_officers_full";

        /// <summary>For today.</summary>
        public const string TooManyRemoved = "social_too_many_removed";

        /// <summary>For today.</summary>
        public const string TooManyReports = "social_too_many_reports";

        /// <summary>The name was taken away. Until GuildPage.EditFromMs nobody can change it.</summary>
        public const string EditWait = "social_edit_wait";

        /// <summary>Another guild has it, or one that looks the same.</summary>
        public const string NameTaken = "social_name_taken";

        public const string NameTooShort = "social_name_too_short";

        public const string NameTooLong = "social_name_too_long";

        /// <summary>A letter or sign that names cannot have.</summary>
        public const string NameSign = "social_name_sign";

        public const string NameBadWord = "social_name_bad_word";

        public const string TextTooLong = "social_text_too_long";

        public const string TextSign = "social_text_sign";

        public const string TextBadWord = "social_text_bad_word";
    }
}
