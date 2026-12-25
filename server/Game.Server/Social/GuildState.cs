namespace Game.Server.Social;

/// <summary>The higher one is worth more.</summary>
public enum GuildRole { Member, Officer, Leader }

/// <param name="Promote">Also back to a plain member.</param>
/// <param name="EditText">The name, the text, and whether the guild is open.</param>
public enum GuildRight { Invite, Accept, Remove, Promote, EditText, HandOver }

/// <summary>What a player did for the goal in one week. It belongs to the player and goes along into the next guild.</summary>
/// <param name="Wins">Since joining the guild of now.</param>
/// <param name="Paid">The steps, from 0, that were paid this week, by whatever guild.</param>
public sealed record PlayerWeek(DateOnly Week, long Wins, IReadOnlyList<int> Paid);

/// <param name="Week">Null: never won anything for a goal.</param>
public sealed record GuildMember(long Player, GuildRole Role, DateTimeOffset JoinedAt, DateTimeOffset LastSeen, PlayerWeek? Week = null);

/// <param name="Hidden">The player does not see it, because the inviter is blocked or because it was declined. The guild must never be told.</param>
/// <param name="Dead">The inviter has lost the right or the guild since: it lets nobody in any more, and only keeps the guild waiting.</param>
public sealed record GuildInvite(long Player, long By, DateTimeOffset At, bool Hidden = false, bool Dead = false);

/// <param name="Hidden">It was declined. The player must not be told.</param>
/// <param name="Taken">The player took it back: it lets nobody in, and only remembers a no until it runs out.</param>
public sealed record JoinRequest(long Player, DateTimeOffset At, bool Hidden = false, bool Taken = false);

public sealed record Removal(long Player, DateTimeOffset At, DateOnly Day);

/// <param name="Reached">For each step that was reached, when that was.</param>
public sealed record GuildWeek(DateOnly Week, long Wins, IReadOnlyList<DateTimeOffset> Reached);

/// <summary>Server only: it holds what is hidden. For the members there is <see cref="GuildHall.Seen"/>. Name and text are not here, so that they get into no log.</summary>
public sealed record Guild(
    long Id, bool Open, IReadOnlyList<GuildMember> Members, IReadOnlyList<GuildInvite> Invites, IReadOnlyList<JoinRequest> Requests, IReadOnlyList<Removal> Removed, GuildWeek? Goal);

/// <summary>What members may know beside the list of members.</summary>
public sealed record GuildView(IReadOnlyList<long> Invited, IReadOnlyList<long> Asking);

/// <summary>A player as seen by a guild that he or she may join.</summary>
/// <param name="Guild">The one of now. Null: none.</param>
/// <param name="LeftAt">When the player last left a guild. Null: never, or was removed from the last one.</param>
/// <param name="RequestsSent">Open ones, to all guilds, hidden ones too, without those taken back.</param>
/// <param name="InvitesWaiting">Open ones, from all guilds, without the hidden ones.</param>
public sealed record GuildSeeker(long Player, long? Guild, DateTimeOffset? LeftAt, PlayerWeek? Week, int RequestsSent, int InvitesWaiting);

public enum GuildRefusal
{
    /// <summary>The one who asks is not in this guild.</summary>
    NotMember,
    /// <summary>The other one is not in this guild.</summary>
    NoSuchMember,
    /// <summary>The role does not have this right at all.</summary>
    NoRight,
    /// <summary>The right does not reach somebody of the same or a higher role.</summary>
    RoleTooHigh,
    Self, InGuild,
    /// <summary>Not long enough since leaving the last one.</summary>
    MustWait,
    Full, AlreadyAsked, AlreadyInvited, TooManyRequests, TooManyRequestsSent, TooManyInvites, PlayerHasTooManyInvites,
    NoRequest, NoInvite, AlreadyThatRole, OfficersFull, TooManyRemoved,
    /// <summary>The guild already counts for a later week.</summary>
    WeekOver,
}

/// <summary>Save both with the player: they are needed for the next guild.</summary>
/// <param name="LeftAt">Null: was removed, so there is no wait.</param>
public sealed record GuildLeaver(long Player, PlayerWeek? Week, DateTimeOffset? LeftAt);

/// <param name="Step">From 0.</param>
public sealed record GoalPay(long Player, int Step, IReadOnlyList<ItemAmount> Gives);

/// <param name="After">Null: the last one has left, the guild is closed.</param>
/// <param name="Gone">Who is not in the guild any more.</param>
public sealed record GuildChange(Guild? After, GuildLeaver? Gone, IReadOnlyList<GoalPay> Pays);

/// <param name="Refused">Null: it is done, save the change.</param>
public sealed record GuildAnswer(GuildRefusal? Refused, GuildChange? Change);
