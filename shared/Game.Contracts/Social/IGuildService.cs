using System;
using MagicOnion;
using MessagePack;

namespace Game.Contracts
{
    /// <summary>
    /// Guilds. Other members come only with the id of an entry in GetGuild, never with an id of the player. An entry or a guild
    /// that is not there any more is ErrorCodes.NotFound: ask for the page again. Refusals: SocialErrorCodes. Those about the own
    /// account (TooYoung, AccountLeaves, GuildsClosed) come from every call here: then show no guilds. RankTooLow too, but only
    /// for somebody who is in no guild: whoever is in one stays, also when the rank for it goes up.
    /// </summary>
    public interface IGuildService : IService<IGuildService>
    {
        /// <summary>The whole screen: the own guild, or without one the invitations and requests.</summary>
        UnaryResult<GetGuildReply> GetGuild();

        /// <summary>With a Search the names that begin so, else some open ones with places. Never all of them.</summary>
        UnaryResult<ListGuildsReply> ListGuilds(ListGuildsRequest request);

        /// <summary>The player leads it.</summary>
        UnaryResult<GuildDoneReply> FoundGuild(FoundGuildRequest request);

        /// <summary>Comes in at once if the guild is open or has invited the player, else it is a request.</summary>
        UnaryResult<JoinGuildReply> JoinGuild(JoinGuildRequest request);

        /// <summary>An entry of Asked. Afterwards the player can ask that guild again.</summary>
        UnaryResult<GuildDoneReply> TakeBackGuildRequest(GuildEntryRequest request);

        /// <summary>The guild is not told.</summary>
        UnaryResult<GuildDoneReply> DeclineGuildInvite(GuildEntryRequest request);

        /// <summary>
        /// Leader and officers. "Invited" never says that somebody will see it: a code that nobody has, a player who blocks and
        /// one who cannot be in a guild give the same answer. By code also a member and somebody who is invited already.
        /// </summary>
        UnaryResult<InviteToGuildReply> InviteToGuild(InviteToGuildRequest request);

        /// <summary>Leader and officers. An entry of Asking.</summary>
        UnaryResult<GuildDoneReply> AcceptMember(GuildEntryRequest request);

        /// <summary>Leader and officers. The player is not told.</summary>
        UnaryResult<GuildDoneReply> DeclineMember(GuildEntryRequest request);

        /// <summary>Leader and officers, only somebody with a lower role.</summary>
        UnaryResult<GuildDoneReply> RemoveMember(GuildEntryRequest request);

        /// <summary>Only the leader: makes an officer, or a plain member again.</summary>
        UnaryResult<GuildDoneReply> SetOfficer(SetOfficerRequest request);

        /// <summary>Only the leader. The old one becomes an officer, or a member when there is no place.</summary>
        UnaryResult<GuildDoneReply> HandOverGuild(GuildEntryRequest request);

        /// <summary>Only the leader: name, text, and whether anybody can come in.</summary>
        UnaryResult<GuildDoneReply> EditGuild(EditGuildRequest request);

        /// <summary>After the leader the officer who was seen last leads, without one the member. The last one closes the guild.</summary>
        UnaryResult<GuildDoneReply> LeaveGuild(LeaveGuildRequest request);

        /// <summary>A name or text that should not be there. The guild is not told.</summary>
        UnaryResult<GuildDoneReply> ReportGuild(ReportGuildRequest request);
    }

    public enum GuildPlace
    {
        Member = 0,
        Officer = 1,
        Leader = 2,
    }

    [MessagePackObject]
    public sealed class GetGuildReply
    {
        /// <summary>Null: the player is in none.</summary>
        [Key(0)] public GuildPage? Guild { get; set; }

        /// <summary>Only without a guild or while in another one. The oldest first.</summary>
        [Key(1)] public GuildInviteInfo[] Invites { get; set; } = Array.Empty<GuildInviteInfo>();

        /// <summary>Guilds this player asked, the oldest first. One can be gone before it was answered. Coming into a guild ends them all.</summary>
        [Key(2)] public GuildAskInfo[] Asked { get; set; } = Array.Empty<GuildAskInfo>();

        /// <summary>From then on the player can come into a guild again. 0: now.</summary>
        [Key(3)] public long WaitUntilMs { get; set; }

        /// <summary>The time of the server, for everything here that ends.</summary>
        [Key(4)] public long NowMs { get; set; }
    }

    /// <summary>What everybody may see of a guild.</summary>
    [MessagePackObject]
    public sealed class GuildInfo
    {
        [Key(0)] public Guid Id { get; set; }

        /// <summary>Of name, text and Open as they are here. Send it back with what the player does to this guild.</summary>
        [Key(1)] public Guid Mark { get; set; }

        [Key(2)] public string Name { get; set; } = "";

        [Key(3)] public string About { get; set; } = "";

        /// <summary>Anybody can come in. Else they ask.</summary>
        [Key(4)] public bool Open { get; set; }

        [Key(5)] public int Members { get; set; }

        [Key(6)] public int MostMembers { get; set; }
    }

    [MessagePackObject]
    public sealed class GuildPage
    {
        [Key(0)] public GuildInfo Info { get; set; } = new();

        /// <summary>The leader first, then the officers, then who is there longest.</summary>
        [Key(1)] public GuildMemberInfo[] Members { get; set; } = Array.Empty<GuildMemberInfo>();

        [Key(2)] public GuildPlace MyRole { get; set; }

        [Key(3)] public GuildGoalInfo Goal { get; set; } = new();

        [Key(4)] public GuildRoomInfo[] Rooms { get; set; } = Array.Empty<GuildRoomInfo>();

        /// <summary>Who wants to come in, the oldest first. Empty for a plain member.</summary>
        [Key(5)] public GuildAskingInfo[] Asking { get; set; } = Array.Empty<GuildAskingInfo>();

        /// <summary>Whom the guild invited, the oldest first. Empty for a plain member.</summary>
        [Key(6)] public GuildInvitedInfo[] Invited { get; set; } = Array.Empty<GuildInvitedInfo>();

        /// <summary>From then on the leader can change name and text. 0: now.</summary>
        [Key(7)] public long EditFromMs { get; set; }
    }

    [MessagePackObject]
    public sealed class GuildMemberInfo
    {
        [Key(0)] public Guid Id { get; set; }

        /// <summary>The same as FriendInfo.Tag.</summary>
        [Key(1)] public int Tag { get; set; }

        [Key(2)] public int Rank { get; set; }

        [Key(3)] public GuildPlace Role { get; set; }

        /// <summary>Raids won for this guild in this week.</summary>
        [Key(4)] public long Wins { get; set; }

        [Key(5)] public bool IsMe { get; set; }

        /// <summary>As FriendInfo.Name.</summary>
        [Key(6)] public string Name { get; set; } = "";
    }

    [MessagePackObject]
    public sealed class GuildGoalInfo
    {
        /// <summary>All raids that members won this week.</summary>
        [Key(0)] public long Wins { get; set; }

        /// <summary>So many own wins are "took part".</summary>
        [Key(1)] public int OwnWinsNeeded { get; set; }

        [Key(2)] public GuildStepInfo[] Steps { get; set; } = Array.Empty<GuildStepInfo>();

        [Key(3)] public long EndsAtMs { get; set; }
    }

    [MessagePackObject]
    public sealed class GuildStepInfo
    {
        [Key(0)] public long Wins { get; set; }

        [Key(1)] public ItemCount[] Gives { get; set; } = Array.Empty<ItemCount>();

        [Key(2)] public bool Reached { get; set; }

        /// <summary>This player has it for this week, from this guild or another. It comes by mail within a minute.</summary>
        [Key(3)] public bool Mine { get; set; }
    }

    [MessagePackObject]
    public sealed class GuildRoomInfo
    {
        [Key(0)] public string Code { get; set; } = "";

        [Key(1)] public string Stage { get; set; } = "";

        [Key(2)] public int Players { get; set; }

        [Key(3)] public int MostPlayers { get; set; }
    }

    [MessagePackObject]
    public sealed class GuildAskingInfo
    {
        [Key(0)] public Guid Id { get; set; }

        [Key(1)] public int Tag { get; set; }

        [Key(2)] public int Rank { get; set; }

        /// <summary>As FriendInfo.Name.</summary>
        [Key(3)] public string Name { get; set; } = "";
    }

    [MessagePackObject]
    public sealed class GuildInvitedInfo
    {
        [Key(0)] public Guid Id { get; set; }

        /// <summary>What was typed. Empty: from a list, then there is a Tag.</summary>
        [Key(1)] public string Code { get; set; } = "";

        /// <summary>0 when invited by code: this says nothing about whose code it is.</summary>
        [Key(2)] public int Tag { get; set; }

        /// <summary>From then on the guild can invite this one again.</summary>
        [Key(3)] public long EndsAtMs { get; set; }

        /// <summary>As FriendInfo.Name. Always empty where Tag is 0.</summary>
        [Key(4)] public string Name { get; set; } = "";
    }

    [MessagePackObject]
    public sealed class GuildInviteInfo
    {
        /// <summary>For DeclineGuildInvite. To accept it, send JoinGuild with the Guild.</summary>
        [Key(0)] public Guid Id { get; set; }

        [Key(1)] public GuildInfo Guild { get; set; } = new();

        [Key(2)] public long EndsAtMs { get; set; }
    }

    [MessagePackObject]
    public sealed class GuildAskInfo
    {
        [Key(0)] public Guid Id { get; set; }

        [Key(1)] public GuildInfo Guild { get; set; } = new();

        /// <summary>From then on the player can ask this guild again.</summary>
        [Key(2)] public long EndsAtMs { get; set; }
    }

    [MessagePackObject]
    public sealed class ListGuildsRequest
    {
        /// <summary>The beginning of a name. Large letters, spaces, accents and letters that look alike do not matter.</summary>
        [Key(0)] public string Search { get; set; } = "";
    }

    [MessagePackObject]
    public sealed class ListGuildsReply
    {
        /// <summary>A fixed number at most. Type more of the name to find the others.</summary>
        [Key(0)] public GuildInfo[] Guilds { get; set; } = Array.Empty<GuildInfo>();
    }

    [MessagePackObject]
    public sealed class FoundGuildRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }

        [Key(1)] public string Name { get; set; } = "";

        [Key(2)] public string About { get; set; } = "";

        [Key(3)] public bool Open { get; set; }
    }

    [MessagePackObject]
    public sealed class JoinGuildRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }

        [Key(1)] public Guid GuildId { get; set; }

        /// <summary>GuildInfo.Mark as the player saw it.</summary>
        [Key(2)] public Guid Mark { get; set; }
    }

    [MessagePackObject]
    public sealed class JoinGuildReply
    {
        /// <summary>False: the guild was asked.</summary>
        [Key(0)] public bool Joined { get; set; }

        /// <summary>When it was asked: from then on the player can ask it again.</summary>
        [Key(1)] public long EndsAtMs { get; set; }
    }

    [MessagePackObject]
    public sealed class GuildEntryRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }

        /// <summary>Of the entry the player tapped.</summary>
        [Key(1)] public Guid EntryId { get; set; }
    }

    /// <summary>One of the two, never both.</summary>
    [MessagePackObject]
    public sealed class InviteToGuildRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }

        /// <summary>A friend code, as in AskFriend.</summary>
        [Key(1)] public string Code { get; set; } = "";

        /// <summary>The Id of an entry in Friends or Met of GetFriends.</summary>
        [Key(2)] public Guid PersonId { get; set; }

        /// <summary>The guild on the screen. If it is another by now, nobody is invited.</summary>
        [Key(3)] public Guid GuildId { get; set; }
    }

    /// <summary>One of the two is there.</summary>
    [MessagePackObject]
    public sealed class InviteToGuildReply
    {
        [Key(0)] public GuildInvitedInfo? Invited { get; set; }

        /// <summary>That player had asked too, and is in now.</summary>
        [Key(1)] public bool Joined { get; set; }
    }

    [MessagePackObject]
    public sealed class SetOfficerRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }

        /// <summary>An entry of Members.</summary>
        [Key(1)] public Guid EntryId { get; set; }

        [Key(2)] public bool Officer { get; set; }
    }

    [MessagePackObject]
    public sealed class EditGuildRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }

        [Key(1)] public Guid GuildId { get; set; }

        /// <summary>GuildInfo.Mark as the player saw it.</summary>
        [Key(2)] public Guid Mark { get; set; }

        [Key(3)] public string Name { get; set; } = "";

        [Key(4)] public string About { get; set; } = "";

        [Key(5)] public bool Open { get; set; }
    }

    [MessagePackObject]
    public sealed class LeaveGuildRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }

        [Key(1)] public Guid GuildId { get; set; }

        /// <summary>MyRole as the player saw it: a leader who leaves hands the guild on.</summary>
        [Key(2)] public GuildPlace SeenRole { get; set; }

        /// <summary>The player was told that nobody else is there and the guild will be closed.</summary>
        [Key(3)] public bool Closes { get; set; }
    }

    public enum GuildReportReason
    {
        None = 0,
        Name = 1,
        About = 2,
    }

    [MessagePackObject]
    public sealed class ReportGuildRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }

        [Key(1)] public Guid GuildId { get; set; }

        /// <summary>GuildInfo.Mark as the player saw it: the words that are meant.</summary>
        [Key(2)] public Guid Mark { get; set; }

        [Key(3)] public GuildReportReason Reason { get; set; }
    }

    [MessagePackObject]
    public sealed class GuildDoneReply
    {
        /// <summary>The guild of the player now, or the one it was about.</summary>
        [Key(0)] public Guid GuildId { get; set; }
    }
}
