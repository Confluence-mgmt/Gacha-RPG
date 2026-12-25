using static Game.Server.Social.SocialCheck;

namespace Game.Server.Social;

/// <param name="Hidden">The one who was asked does not see it, because that one blocks, declined or could not be asked. The sender must never be told.</param>
/// <param name="Dead">The sender does not want it any more, since a block or because it was taken back: it is no yes, and only keeps the sender waiting.</param>
/// <param name="Taken">The sender took it back, and does not see it either.</param>
public sealed record FriendRequest(long From, long To, DateTimeOffset At, bool Hidden = false, bool Dead = false, bool Taken = false);

/// <summary>All of one player. Server only: it holds what others hide. For the app there is <see cref="FriendBook.Seen"/>.</summary>
/// <param name="Requests">Sent and received. One between two players is in both states.</param>
/// <param name="Blocked">Whom this player has blocked.</param>
public sealed record FriendState(long Player, IReadOnlyList<long> Friends, IReadOnlyList<FriendRequest> Requests, IReadOnlyList<long> Blocked);

/// <summary>What the player may know.</summary>
public sealed record FriendView(IReadOnlyList<long> Friends, IReadOnlyList<long> Asked, IReadOnlyList<long> Waiting, IReadOnlyList<long> Blocked);

public enum FriendRefusal
{
    Self, AlreadyFriends, AlreadyAsked,
    /// <summary>The player has to unblock the other one first.</summary>
    YouBlocked,
    Full, OtherFull, TooManySent, OtherHasTooMany, NoRequest, NotFriends, AlreadyBlocked, NotBlocked, TooManyBlocked,
}

/// <param name="Friends">True: the two are friends now.</param>
public sealed record FriendChange(FriendState Me, FriendState Other, bool Friends);

/// <param name="Refused">Null: it is done, save the change.</param>
public sealed record FriendAnswer(FriendRefusal? Refused, FriendChange? Change);

/// <summary>
/// Friends, requests and blocks between two players. No database in here, and nothing is changed: each call gives the new
/// state of both. A refusal is the player's mistake, an exception that of the caller.
/// Somebody who is blocked gets the same answers as anybody else and sees the same: the request is kept, but hidden.
/// </summary>
public sealed class FriendBook
{
    private readonly FriendRules rules;

    /// <exception cref="ArgumentException">The rules are nonsense.</exception>
    public FriendBook(FriendRules rules)
    {
        Need(rules is { MostFriends: >= 1, MostSent: >= 1, MostWaiting: >= 1, RequestDays: >= 1 and <= 3_650, MostBlocked: >= 1 }, "a limit for friends is too low, or requests stay for ever");
        this.rules = rules;
    }

    public FriendView Seen(FriendState state, DateTimeOffset now)
    {
        state = Open(state, now);
        var asked = Sent(state).Where(request => !request.Taken).Select(request => request.To).ToArray();
        // Nobody is in both lists: that would tell that something was between the two.
        return new(state.Friends, asked, [.. Waiting(state).Select(request => request.From).Except(asked)], state.Blocked);
    }

    /// <summary>Two who ask each other are friends at once.</summary>
    public FriendAnswer Ask(FriendState me, FriendState other, DateTimeOffset now)
    {
        if (Start(ref me, ref other, now) is { } self) return Refuse(self);
        if (me.Blocked.Contains(other.Player)) return Refuse(FriendRefusal.YouBlocked);
        if (me.Friends.Contains(other.Player)) return Refuse(FriendRefusal.AlreadyFriends);
        // Also one that this player had declined or did not see because of an own block: now it is wanted.
        if (Between(me, other.Player, me.Player) is { Dead: false }) return Join(me, other);
        if (Between(me, me.Player, other.Player) != null) return Refuse(FriendRefusal.AlreadyAsked);
        if (NoRoom(me, other) is { } full) return Refuse(full);
        if (Sent(me).Count() >= rules.MostSent) return Refuse(FriendRefusal.TooManySent);
        if (Waiting(other).Count() >= rules.MostWaiting) return Refuse(FriendRefusal.OtherHasTooMany);
        // Only now: everything above is the same for somebody who is blocked.
        var blocked = other.Blocked.Contains(me.Player);
        var request = new FriendRequest(me.Player, other.Player, now, Hidden: blocked);
        // Theirs was there and is no yes any more: this one takes its place, and that one can say yes to it.
        if (!blocked) (me, other) = (Drop(me, other.Player, me.Player), Drop(other, other.Player, me.Player));
        return Done(me with { Requests = [.. me.Requests, request] }, other with { Requests = [.. other.Requests, request] });
    }

    /// <summary>
    /// What a phone may ask. Whoever cannot be asked, for whatever reason, gives the answer of somebody who only does not say
    /// yes: the asker sees a request that waits. So a code that does not exist, a child, somebody who blocks and somebody
    /// whose lists are full are one and the same from outside.
    /// </summary>
    /// <param name="other">Nobody has this code: somebody made up, with nothing.</param>
    /// <param name="canBeAsked">False: there is no such player, or friends are closed for that one.</param>
    public FriendAnswer AskFromOutside(FriendState me, FriendState other, bool canBeAsked, DateTimeOffset now)
    {
        if (canBeAsked)
        {
            var answer = Ask(me, other, now);
            if (answer.Refused is not (FriendRefusal.OtherFull or FriendRefusal.OtherHasTooMany)) return answer;
            // That one asked first, so there is nothing to hide, and "their list is full" helps.
            if (Between(Open(me, now), other.Player, me.Player) is { Dead: false }) return answer;
        }
        if (Start(ref me, ref other, now) is { } self) return Refuse(self);
        if (me.Blocked.Contains(other.Player)) return Refuse(FriendRefusal.YouBlocked);
        if (Between(me, me.Player, other.Player) != null) return Refuse(FriendRefusal.AlreadyAsked);
        if (me.Friends.Count >= rules.MostFriends) return Refuse(FriendRefusal.Full);
        if (Sent(me).Count() >= rules.MostSent) return Refuse(FriendRefusal.TooManySent);
        // Never shown to the other one, but if they ask by themselves it counts as a yes.
        var request = new FriendRequest(me.Player, other.Player, now, Hidden: true);
        return Done(me with { Requests = [.. me.Requests, request] }, other with { Requests = [.. other.Requests, request] });
    }

    /// <summary>
    /// The one who asked wants it no more. It is gone for both, but counts until it runs out: else asking and taking back would
    /// be a way to ask again and again, or to try one code after the other.
    /// </summary>
    public FriendAnswer TakeBack(FriendState me, FriendState other, DateTimeOffset now)
    {
        if (Start(ref me, ref other, now) is { } self) return Refuse(self);
        return Between(me, me.Player, other.Player) is { Taken: false } mine ? Done(Without(me), Without(other)) : Refuse(FriendRefusal.NoRequest);

        FriendState Without(FriendState state) => state with { Requests = [.. state.Requests.Select(request => request == mine ? request with { Hidden = true, Dead = true, Taken = true } : request)] };
    }

    public FriendAnswer Accept(FriendState me, FriendState other, DateTimeOffset now)
    {
        if (Start(ref me, ref other, now) is { } self) return Refuse(self);
        return Between(me, other.Player, me.Player) is { Hidden: false } ? Join(me, other) : Refuse(FriendRefusal.NoRequest);
    }

    /// <summary>For the sender nothing changes, so asking again has to wait until the request runs out.</summary>
    public FriendAnswer Decline(FriendState me, FriendState other, DateTimeOffset now)
    {
        if (Start(ref me, ref other, now) is { } self) return Refuse(self);
        return Between(me, other.Player, me.Player) is { Hidden: false } ? Done(Declined(me), Declined(other)) : Refuse(FriendRefusal.NoRequest);

        FriendState Declined(FriendState state) => state with { Requests = [.. state.Requests.Select(request => request.From == other.Player && request.To == me.Player ? request with { Hidden = true } : request)] };
    }

    /// <summary>Ends it for both.</summary>
    public FriendAnswer Unfriend(FriendState me, FriendState other, DateTimeOffset now)
    {
        if (Start(ref me, ref other, now) is { } self) return Refuse(self);
        return me.Friends.Contains(other.Player) ? Done(Without(me, other.Player), Without(other, me.Player)) : Refuse(FriendRefusal.NotFriends);
    }

    /// <summary>
    /// Ends the friendship. For the other one it looks like any other end of it. Requests stay until they run out, else blocking
    /// and unblocking would be a way to ask again and again.
    /// </summary>
    public FriendAnswer Block(FriendState me, FriendState other, DateTimeOffset now)
    {
        if (Start(ref me, ref other, now) is { } self) return Refuse(self);
        if (me.Blocked.Contains(other.Player)) return Refuse(FriendRefusal.AlreadyBlocked);
        if (me.Blocked.Count >= rules.MostBlocked) return Refuse(FriendRefusal.TooManyBlocked);
        return Done(
            Without(Kill(me), other.Player) with { Blocked = [.. me.Blocked, other.Player] },
            Without(Kill(other), me.Player));

        // Nobody sees those between the two any more. Only that of the one who blocks is no yes from now on.
        FriendState Kill(FriendState state) => state with
        {
            Requests = [.. state.Requests.Select(request =>
                (request.From, request.To) == (me.Player, other.Player) ? request with { Hidden = true, Dead = true }
                : (request.From, request.To) == (other.Player, me.Player) ? request with { Hidden = true } : request)],
        };
    }

    /// <summary>Requests from before or during the block stay hidden. If this player asks now, one of the other is a yes.</summary>
    public FriendAnswer Unblock(FriendState me, FriendState other, DateTimeOffset now)
    {
        if (Start(ref me, ref other, now) is { } self) return Refuse(self);
        return me.Blocked.Contains(other.Player) ? Done(me with { Blocked = [.. me.Blocked.Where(player => player != other.Player)] }, other) : Refuse(FriendRefusal.NotBlocked);
    }

    private static FriendAnswer Refuse(FriendRefusal reason) => new(reason, null);

    private static FriendAnswer Done(FriendState me, FriendState other) => new(null, new(me, other, me.Friends.Contains(other.Player)));

    private static IEnumerable<FriendRequest> Sent(FriendState state) => state.Requests.Where(request => request.From == state.Player);

    private static IEnumerable<FriendRequest> Waiting(FriendState state) => state.Requests.Where(request => request.To == state.Player && !request.Hidden);

    private static FriendRequest? Between(FriendState state, long from, long to) => state.Requests.FirstOrDefault(request => request.From == from && request.To == to);

    private static FriendState Drop(FriendState state, long from, long to) =>
        state with { Requests = [.. state.Requests.Where(request => request.From != from || request.To != to)] };

    private static FriendState Without(FriendState state, long friend) => state with { Friends = [.. state.Friends.Where(player => player != friend)] };

    private FriendRefusal? NoRoom(FriendState me, FriendState other) =>
        me.Friends.Count >= rules.MostFriends ? FriendRefusal.Full : other.Friends.Count >= rules.MostFriends ? FriendRefusal.OtherFull : null;

    private FriendAnswer Join(FriendState me, FriendState other)
    {
        if (NoRoom(me, other) is { } full) return Refuse(full);
        return Done(Add(me, other.Player), Add(other, me.Player));

        static FriendState Add(FriendState state, long friend) =>
            Drop(Drop(state, friend, state.Player), state.Player, friend) with { Friends = [.. state.Friends, friend] };
    }

    /// <summary>Takes out what has run out, and stops a caller who read two states that do not fit.</summary>
    private FriendRefusal? Start(ref FriendState me, ref FriendState other, DateTimeOffset now)
    {
        if (me.Player == other.Player) return FriendRefusal.Self;
        (me, other) = (Open(me, now), Open(other, now));
        var (a, b) = (me.Player, other.Player);
        Need(me.Friends.Contains(b) == other.Friends.Contains(a) && Between(me, a, b) == Between(other, a, b) && Between(me, b, a) == Between(other, b, a), "the states of the two players do not fit");
        return null;
    }

    private FriendState Open(FriendState state, DateTimeOffset now) =>
        state with { Requests = [.. state.Requests.Where(request => request.At.AddDays(rules.RequestDays) > now)] };
}
