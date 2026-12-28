using System.Data;
using Game.Contracts;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.PlayerNames;
using Game.Server.Privacy;
using Grpc.Core;
using MagicOnion;
using Npgsql;

namespace Game.Server.Social;

public sealed class FriendService(NpgsqlDataSource database, ChangeHandler changes, FriendTerms terms, FriendStore store, FriendPlaces places, SocialPeople people, NameBook names, EntryNames entries, IFriendRooms rooms)
    : PlayerServiceBase<IFriendService>(changes), IFriendService
{
    private readonly FriendBook book = new(terms.Friends);

    [Asks(Feature.Friends)]
    public async UnaryResult<HereReply> SayHere(HereRequest request) => await ChangeAsync("Social.SayHere", request, async change =>
    {
        var now = await OpenAsync(change);
        await FriendStore.SeenAsync(change, now);
        return Here(await FriendStore.CodeAsync(change.Command, change.Cancel));
    });

    [Asks(Feature.Friends)]
    public async UnaryResult<HereReply> ChangeFriendCode(ChangeFriendCodeRequest request) => await ChangeAsync("Social.ChangeFriendCode", request, async change =>
    {
        await OpenAsync(change);
        if (await FriendStore.CodeAsync(change.Command, change.Cancel) != request.SeenCode) throw Refused(SocialErrorCodes.CodeChanged);
        return Here(await store.NewCodeAsync(change));
    });

    [Asks(Feature.Friends)]
    public async UnaryResult<GetFriendsReply> GetFriends()
    {
        var (reply, friends) = await LookAsync();
        // Not inside the look: this asks the database again, and whoever holds one connection must not wait for another (server/README.md).
        var open = friends.Length == 0 ? null : await rooms.OpenAsync(PlayerId, friends, Cancel);
        if (open is { Count: > 0 }) reply.Rooms = [.. friends.Index().Where(one => open.ContainsKey(one.Item)).Select(one => Of(reply.Friends[one.Index], open[one.Item]))];
        return reply;

        static FriendRoomInfo Of(FriendInfo friend, FriendRoomInfo room)
        {
            room.Friend = friend.Id;
            return room;
        }
    }

    /// <returns>And who the friends are, in the same order.</returns>
    private async Task<(GetFriendsReply Reply, Guid[] Friends)> LookAsync()
    {
        await using var connection = await database.OpenConnectionAsync(Cancel);
        // One view for all the reads, or a friend could still be there as a request.
        await using var view = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, Cancel);
        var me = PlayerId;
        var now = await FriendStore.NowAsync(Command, Cancel);
        var rows = await store.ReadAsync(Command, [me], now, Cancel);
        var met = await store.MetAsync(Command, now, Cancel);
        var known = await people.ReadAsync(Command, [me, .. rows.Everybody(), .. met.Select(row => row.Other)], now, Cancel);
        if (known.Closed(me) is { } closed) throw Refused(closed);

        var friends = rows.Friends.Where(row => known.Open(me, row.Other(me))).ToArray();
        var named = await names.ReadAsync(Command, [.. rows.Everybody(), .. met.Select(row => row.Other)], Cancel);
        string Name(Guid other) => named.GetValueOrDefault(other, NameBook.None);
        // The oldest first, with those that were taken back.
        var counting = rows.Asks.Where(ask => ask.From == me).ToArray();
        return (new()
        {
            Code = await FriendStore.CodeAsync(Command, Cancel),
            MostFriends = terms.Friends.MostFriends,
            Friends = [.. friends.Select(row => FriendReplies.Friend(row.Id, row.Other(me), row.Since, known, Name(row.Other(me))))],
            Waiting = [.. rows.WaitingFor(me).Where(ask => known.Open(me, ask.From)).Select(ask => new WaitingInfo { Id = ask.Id, Tag = FriendReplies.Tag(ask.From), Rank = known.Rank(ask.From), Name = Name(ask.From) })],
            Sent = [.. rows.SentBy(me).Select(ask => FriendReplies.Sent(ask.Id, ask.To, ask.Code, ask.At, terms.Friends.RequestDays, ask.To is { } to ? Name(to) : NameBook.None))],
            Blocked = [.. rows.Blocks.Select(row => FriendReplies.Blocked(row.Id, row.Other, row.At, Name(row.Other)))],
            Met = [.. met.Select(row => FriendReplies.Met(row, friends.Any(friend => friend.Other(me) == row.Other), Name(row.Other)))],
            NowMs = now.ToUnixTimeMilliseconds(),
            SentCount = counting.Length,
            MostSent = terms.Friends.MostSent,
            NextSendMs = counting.Length < terms.Friends.MostSent ? 0 : counting[^terms.Friends.MostSent].At.AddDays(terms.Friends.RequestDays).ToUnixTimeMilliseconds(),
        }, [.. friends.Select(row => row.Other(me))]);

        NpgsqlCommand Command(string sql) => new(sql, connection, view) { Parameters = { new("me", me) } };
    }

    [Asks(Feature.Friends)]
    public async UnaryResult<AskFriendReply> AskFriend(AskFriendRequest request) => await entries.AddAsync(PlayerId, await ChangeAsync("Social.AskFriend", request, async change =>
    {
        if (string.IsNullOrEmpty(request.Code) == (request.MetId == Guid.Empty)) throw RefusedException.BadRequest();
        var code = request.MetId == Guid.Empty ? FriendCode.Read(request.Code) ?? throw Refused(SocialErrorCodes.CodeWrong) : null;
        // First without the locks: whoever asks again and again is refused before waiting for the other player.
        var (now, other, rows, known) = await OpenWithAsync(
            change, at => code == null ? store.MetAsync(change, request.MetId, at) : FriendStore.WithCodeAsync(change, code), seen => Answer(seen), code);
        var (pair, answer) = Answer((now, other, rows, known));
        var done = Done(answer);
        await store.DropOldAsksAsync(change, now);
        var made = (await pair.SaveAsync(change, done, code, terms, now))!.Value;
        return done.Friends
            ? new AskFriendReply { Friend = FriendReplies.Friend(made, other!.Value, now, known) }
            : new AskFriendReply { Sent = FriendReplies.Sent(made, other, code, now, terms.Friends.RequestDays) };

        (FriendPair Pair, FriendAnswer Answer) Answer((DateTimeOffset Now, Guid? Other, FriendRows Rows, PeopleNow People) seen)
        {
            if (seen.Other == null && code == null) throw RefusedException.NotFound();
            if (seen.Other == change.PlayerId) throw Refused(SocialErrorCodes.Self);
            // Whoever it belonged to then: else asking again would tell that the code was changed.
            if (code != null && seen.Rows.Asks.Any(ask => ask.From == change.PlayerId && ask.Code == code && (seen.Other == null || ask.To != seen.Other))) throw Refused(SocialErrorCodes.AlreadyAsked);
            var between = new FriendPair(seen.Rows, seen.People, change.PlayerId, seen.Other);
            var answer = book.AskFromOutside(between.Me, between.Other, between.IsOpen, seen.Now);
            // That the other one is full can change during the wait. Everything else is the player's own.
            return answer.Refused is null or FriendRefusal.OtherFull ? (between, answer) : throw Reason(answer.Refused.Value);
        }
    }), Cancel);

    /// <summary>Only the player's own lock, so nothing here depends on the other one.</summary>
    [Asks(Feature.Friends)]
    public async UnaryResult<FriendDoneReply> TakeBack(FriendEntryRequest request) => await ChangeAsync("Social.TakeBack", request, async change =>
    {
        var me = change.PlayerId;
        var now = await OpenAsync(change);
        var sent = (await store.ReadAsync(change.Command, [me], now, change.Cancel)).SentBy(me).SingleOrDefault(ask => ask.Id == request.EntryId) ?? throw RefusedException.NotFound();
        await FriendStore.TakeBackAsync(change, sent.Id);
        return new FriendDoneReply { EntryId = request.EntryId };
    });

    [Asks(Feature.Friends)]
    public async UnaryResult<FriendInfo> AcceptFriend(FriendEntryRequest request) => await entries.AddAsync(PlayerId, await ChangeAsync("Social.AcceptFriend", request, async change =>
    {
        var (made, other, now, known) = await EntryAsync(change, _ => FriendStore.WaitingAsync(change, request.EntryId), book.Accept);
        return FriendReplies.Friend(made!.Value, other, now, known);
    }), Cancel);

    [Asks(Feature.Friends)]
    public async UnaryResult<FriendDoneReply> DeclineFriend(FriendEntryRequest request) => await ChangeAsync("Social.DeclineFriend", request, async change =>
    {
        await EntryAsync(change, _ => FriendStore.WaitingAsync(change, request.EntryId), book.Decline);
        return new FriendDoneReply { EntryId = request.EntryId };
    });

    [Asks(Feature.Friends)]
    public async UnaryResult<FriendDoneReply> Unfriend(FriendEntryRequest request) => await ChangeAsync("Social.Unfriend", request, async change =>
    {
        await EntryAsync(change, _ => FriendStore.FriendAsync(change, request.EntryId), book.Unfriend);
        return new FriendDoneReply { EntryId = request.EntryId };
    });

    [Asks(Feature.Friends)]
    [Switch(StaysOpen = "nobody waits until they may keep a person away")]
    public async UnaryResult<BlockedInfo> Block(FriendEntryRequest request) => await entries.AddAsync(PlayerId, await ChangeAsync("Social.Block", request, async change =>
    {
        var (made, other, now, _) = await EntryAsync(change, at => store.AnybodyAsync(change, request.EntryId, at), book.Block, at => store.MetAsync(change, request.EntryId, at));
        return FriendReplies.Blocked(made!.Value, other, now);
    }), Cancel);

    [Asks(Feature.Friends)]
    [Switch(StaysOpen = "nobody waits until they may keep a person away")]
    public async UnaryResult<FriendDoneReply> Unblock(FriendEntryRequest request) => await ChangeAsync("Social.Unblock", request, async change =>
    {
        await EntryAsync(change, _ => FriendStore.BlockedAsync(change, request.EntryId), book.Unblock, _ => FriendStore.BlockedAsync(change, request.EntryId));
        return new FriendDoneReply { EntryId = request.EntryId };
    });

    /// <summary>One step with somebody from a list of this player.</summary>
    /// <param name="alwaysShown">
    /// Finds the entry in the lists that somebody stays in who can have no friends any more. In the others that one is gone,
    /// and an old entry must not tell that there still is a row.
    /// </param>
    private async Task<(Guid? Made, Guid Other, DateTimeOffset Now, PeopleNow People)> EntryAsync(
        Change change, Func<DateTimeOffset, Task<Guid?>> find, Func<FriendState, FriendState, DateTimeOffset, FriendAnswer> step,
        Func<DateTimeOffset, Task<Guid?>>? alwaysShown = null)
    {
        var (now, found, rows, known) = await OpenWithAsync(change, find);
        var other = found ?? throw RefusedException.NotFound();
        var pair = new FriendPair(rows, known, change.PlayerId, other);
        if (!pair.IsOpen && (alwaysShown == null || await alwaysShown(now) != other)) throw RefusedException.NotFound();
        var made = await pair.SaveAsync(change, Done(step(pair.Me, pair.Other, now)), null, terms, now);
        return (made, other, now, known);
    }

    /// <summary>Only this player's own things.</summary>
    private async Task<DateTimeOffset> OpenAsync(Change change)
    {
        await store.LockAsync(change, change.PlayerId);
        var now = await NowAsync(change);
        return (await people.ReadAsync(change.Command, [change.PlayerId], now, change.Cancel)).Closed(change.PlayerId) is { } closed ? throw Refused(closed) : now;
    }

    private static Task<DateTimeOffset> NowAsync(Change change) => FriendStore.NowAsync(change.Command, change.Cancel);

    /// <summary>
    /// Finds the other player, takes both locks and reads everything under them. What was found has to be the same afterwards:
    /// the entry the player tapped, or the owner of the code, may have changed during the wait.
    /// </summary>
    /// <param name="first">Gets everything as it is before the locks, and may refuse.</param>
    /// <param name="code">What was typed, if the other one is found by it. Then that is what is busy, and not the player: whether
    /// others are asking too must be the same for a code that nobody has.</param>
    private async Task<(DateTimeOffset Now, Guid? Other, FriendRows Rows, PeopleNow People)> OpenWithAsync(
        Change change, Func<DateTimeOffset, Task<Guid?>> find, Action<(DateTimeOffset Now, Guid? Other, FriendRows Rows, PeopleNow People)>? first = null, string? code = null)
    {
        var me = change.PlayerId;
        var start = await NowAsync(change);
        var before = await find(start);
        Guid[] both = before is { } one && one != me ? [me, one] : [me];
        first?.Invoke(await ReadAsync(start, before));
        using (code == null ? places.Take(before ?? Guid.NewGuid()) : places.TakeForCode(code))
        {
            if (code != null) await FriendStore.LockCodeAsync(change, code);
            await store.LockAsync(change, both);
        }
        var now = await NowAsync(change);
        return await ReadAsync(now, await find(now) == before ? before : null);

        async Task<(DateTimeOffset, Guid?, FriendRows, PeopleNow)> ReadAsync(DateTimeOffset at, Guid? other)
        {
            var rows = await store.ReadAsync(change.Command, both, at, change.Cancel);
            var known = await people.ReadAsync(change.Command, [.. both, .. rows.Everybody()], at, change.Cancel);
            return known.Closed(me) is { } closed ? throw Refused(closed) : (at, other, rows, known);
        }
    }

    private static FriendChange Done(FriendAnswer answer) => answer.Refused is { } reason ? throw Reason(reason) : answer.Change!;

    private static RefusedException Reason(FriendRefusal reason) => reason switch
    {
        FriendRefusal.Self => Refused(SocialErrorCodes.Self),
        FriendRefusal.AlreadyFriends => Refused(SocialErrorCodes.AlreadyFriends),
        FriendRefusal.AlreadyAsked => Refused(SocialErrorCodes.AlreadyAsked),
        FriendRefusal.YouBlocked => Refused(SocialErrorCodes.YouBlocked),
        FriendRefusal.AlreadyBlocked => Refused(SocialErrorCodes.AlreadyBlocked),
        FriendRefusal.Full => Refused(SocialErrorCodes.FriendsFull),
        FriendRefusal.OtherFull => Refused(SocialErrorCodes.OtherFull),
        FriendRefusal.TooManySent => Refused(SocialErrorCodes.TooManySent),
        FriendRefusal.TooManyBlocked => Refused(SocialErrorCodes.TooManyBlocked),
        // The entry is there, but not for this player any more.
        FriendRefusal.NoRequest or FriendRefusal.NotFriends or FriendRefusal.NotBlocked => RefusedException.NotFound(),
        _ => throw new InvalidOperationException($"No answer for {reason}"), // AskFromOutside never says that the other one has too many
    };

    private static RefusedException Refused(string code) => new(StatusCode.FailedPrecondition, code);

    private HereReply Here(string code) => new() { Code = code, RepeatAfterMs = TimeSpan.FromMinutes(terms.OnlineMinutes).Ticks / TimeSpan.TicksPerMillisecond / 2 };
}
