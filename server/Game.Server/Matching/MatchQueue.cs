using System.Collections.Immutable;

namespace Game.Server.Matching;

public sealed record Raid(string Boss, int Level);

/// <summary>Nothing more is known of a player's age. No answer yet counts as the youngest.</summary>
public enum AgeBand { Unknown, Under13, Under16, Under18, Older }

/// <summary>A player who wants a raid. Everything but the connection and the delays is from the server itself. Stays on the server.</summary>
/// <param name="Connection">Another one for each phone and each time it connects.</param>
/// <param name="Unlocked">Far enough in the game for raids with others.</param>
/// <param name="Delays">In ms to each region, as the phone measured them.</param>
/// <param name="Blocked">The players this one has blocked. Who blocked this one stands with them.</param>
public sealed record Seeker(
    long Player, string Connection, Raid Raid, int Power, string Version, AgeBand Age, bool Unlocked,
    IReadOnlyDictionary<string, int> Delays, IReadOnlyCollection<long> Blocked);

public enum FillAnswer { None, KeepWaiting, Fill }

/// <param name="Number">The place in the line. A lower one came earlier.</param>
/// <param name="Since">On the clock of the queue.</param>
/// <param name="AskedAt">When the offer to fill the seats was last made. Null: not yet.</param>
public sealed record Waiting(Seeker Who, long Number, TimeSpan Since, TimeSpan? AskedAt = null, FillAnswer Answer = FillAnswer.None);

/// <param name="Left">The last few times that the player left, the line or a group.</param>
/// <param name="Lost">The last few times that the connection was lost in a group.</param>
/// <param name="LastGroup">The last group that was counted, so that each counts once.</param>
/// <param name="PausedUntil">On the clock of the queue.</param>
public sealed record Leaves(ImmutableArray<TimeSpan> Left, ImmutableArray<TimeSpan> Lost, TimeSpan PausedUntil, long LastGroup);

/// <summary>Everybody who waits. It lives in memory and starts empty.</summary>
/// <param name="Clock">The highest time that any call gave. It never goes back.</param>
/// <param name="NextGroup">The number of the next group that starts.</param>
public sealed record MatchQueue(
    ImmutableDictionary<long, Waiting> Waiting, ImmutableDictionary<long, Leaves> Leaves, TimeSpan Clock, long NextNumber, long NextGroup)
{
    public static MatchQueue Empty { get; } =
        new(ImmutableDictionary<long, Waiting>.Empty, ImmutableDictionary<long, Leaves>.Empty, TimeSpan.Zero, 1, 1);

    internal MatchQueue At(TimeSpan now) => now > Clock ? this with { Clock = now } : this;
}

/// <summary>No reason here may tell anybody about somebody's age or that somebody was blocked.</summary>
public enum MatchRefusal
{
    UnknownRaid,
    /// <summary>This version of the app is not served. Tell the player to update.</summary>
    UpdateNeeded,
    /// <summary>Raids with others are not open for this player, for whatever cause. There is only this one answer for all of them.</summary>
    NotOpen,
    /// <summary>The phone sent no delays, or one that cannot be.</summary>
    BadDelay,
    /// <summary>The phone reached none of our regions.</summary>
    NoRegion,
    /// <summary>The player's own list of blocked people is too long. It says nothing about the lists of others.</summary>
    TooManyBlocked,
    /// <summary>Left too often. The answer says how long the pause still is.</summary>
    Paused,
    /// <summary>Not in the line, or no longer: the group may have started, or another phone took over.</summary>
    NotWaiting,
    /// <summary>There was no offer to answer yet.</summary>
    NotOffered,
}

/// <param name="Refused">Null: it was done.</param>
/// <param name="Queue">What to go on with, always. Unchanged when refused, but for <see cref="MatchRefusal.NotOpen"/>: that also ends a wait.</param>
/// <param name="Closed">This other connection of the same player no longer waits. Tell that phone.</param>
/// <param name="PauseLeft">Only with <see cref="MatchRefusal.Paused"/>.</param>
public sealed record MatchAnswer(MatchRefusal? Refused, MatchQueue Queue, string? Closed = null, TimeSpan? PauseLeft = null);

/// <summary>A group that starts. Stays on the server: the players know who blocked whom.</summary>
/// <param name="Players">Whoever waited longest comes first.</param>
/// <param name="Host">Pays and brings the unit more. Drawn, so that nobody can wait or rejoin their way out of paying.</param>
/// <param name="Number">Another one for each group since the server started.</param>
public sealed record Match(long Number, Raid Raid, string Version, string Region, int Seats, IReadOnlyList<Seeker> Players, long Host)
{
    public int FreeSeats => Seats - Players.Count;

    /// <summary>
    /// Somebody was lost or left between the start of the group and that of the fight. The others go on, and the free seat is
    /// filled with <see cref="Borrowing"/>. Count it with <see cref="Matchmaker.LeftGroup"/> or <see cref="Matchmaker.LostGroup"/>.
    /// </summary>
    /// <param name="connection">Another than the one that started: it is an older phone, and nothing happens. Null: whatever phone it is, as for a ban.</param>
    /// <returns>Null: nobody is left.</returns>
    public Match? Without(long player, string? connection, Func<int, int> below)
    {
        var left = Players.Where(one => !(one.Player == player && (connection == null || one.Connection == connection))).ToArray();
        if (left.Length == Players.Count) return this;
        if (left.Length == 0) return null;
        return this with { Players = left, Host = player == Host ? Draw(left, below).Player : Host };
    }

    internal static T Draw<T>(IReadOnlyList<T> from, Func<int, int> below) => from[Below(from.Count, below)];

    internal static int Below(int limit, Func<int, int> below)
    {
        var number = below(limit);
        return number >= 0 && number < limit
            ? number
            : throw new ArgumentOutOfRangeException(nameof(below), "the source gave a number that is not below the limit");
    }
}

/// <summary>Ask this phone: "Start now with borrowed units?"</summary>
public sealed record FillOffer(long Player, string Connection);

/// <param name="Starts">In the order of whoever waited longest in them.</param>
/// <param name="Offers">In the order of the line.</param>
public sealed record MatchRound(MatchQueue Queue, IReadOnlyList<Match> Starts, IReadOnlyList<FillOffer> Offers);
