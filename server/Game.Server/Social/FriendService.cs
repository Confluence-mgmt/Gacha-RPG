using System.Data;
using Game.Contracts;
using Game.Server.Data;
using Game.Server.Hosting;
using Grpc.Core;
using MagicOnion;
using Npgsql;

namespace Game.Server.Social;

public sealed class FriendService(NpgsqlDataSource database, ChangeHandler changes, FriendTerms terms, FriendStore store, SocialPeople people)
    : PlayerServiceBase<IFriendService>(changes), IFriendService
{
    private readonly FriendBook book = new(terms.Friends);

    public async UnaryResult<HereReply> SayHere(HereRequest request) => await ChangeAsync("Social.SayHere", request, async change =>
    {
        var now = await OpenAsync(change);
        await FriendStore.SeenAsync(change, now);
        return Here(await FriendStore.CodeAsync(change.Command, change.Cancel));
    });

    public async UnaryResult<HereReply> ChangeFriendCode(ChangeFriendCodeRequest request) => await ChangeAsync("Social.ChangeFriendCode", request, async change =>
    {
        await OpenAsync(change);
        if (await FriendStore.CodeAsync(change.Command, change.Cancel) != request.SeenCode) throw Refused(SocialErrorCodes.CodeChanged);
        return Here(await store.NewCodeAsync(change));
    });

    public async UnaryResult<GetFriendsReply> GetFriends()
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
        return new()
        {
            Code = await FriendStore.CodeAsync(Command, Cancel),
            MostFriends = terms.Friends.MostFriends,
            Friends = [.. friends.Select(row => FriendReplies.Friend(row.Id, row.Other(me), row.Since, known))],
            Waiting = [.. rows.Asks.Where(ask => ask.To == me && !ask.Hidden && known.Open(me, ask.From)).Select(ask => new WaitingInfo { Id = ask.Id, Tag = FriendReplies.Tag(ask.From), Rank = known.Rank(ask.From) })],
            Sent = [.. rows.Asks.Where(ask => ask.From == me).Select(ask => FriendReplies.Sent(ask.Id, ask.To, ask.Code, ask.At, terms.Friends.RequestDays))],
            Blocked = [.. rows.Blocks.Select(row => FriendReplies.Blocked(row.Id, row.Other, row.At))],
            Met = [.. met.Select(row => FriendReplies.Met(row, friends.Any(friend => friend.Other(me) == row.Other)))],
        };

        NpgsqlCommand Command(string sql) => new(sql, connection, view) { Parameters = { new("me", me) } };
    }

    public async UnaryResult<AskFriendReply> AskFriend(AskFriendRequest request) => await ChangeAsync("Social.AskFriend", request, async change =>
    {
        if (string.IsNullOrEmpty(request.Code) == (request.MetId == Guid.Empty)) throw RefusedException.BadRequest();
        var code = request.MetId == Guid.Empty ? FriendCode.Read(request.Code) ?? throw Refused(SocialErrorCodes.CodeWrong) : null;
        var (now, other, rows, known) = await OpenWithAsync(change, at => code == null ? store.MetAsync(change, request.MetId, at) : FriendStore.WithCodeAsync(change, code));
        if (other == null && code == null) throw RefusedException.NotFound();
        if (other == change.PlayerId) throw Refused(SocialErrorCodes.Self);
        // Whoever it belongs to by now: else asking again would tell that the code was changed.
        if (code != null && rows.Asks.Any(ask => ask.From == change.PlayerId && ask.Code == code)) throw Refused(SocialErrorCodes.AlreadyAsked);

        var pair = new FriendPair(rows, known, change.PlayerId, other);
        var done = Done(book.AskFromOutside(pair.Me, pair.Other, pair.IsOpen, now));
        await store.DropOldAsksAsync(change, now);
        var made = (await pair.SaveAsync(change, done, code, terms, now))!.Value;
        return done.Friends
            ? new AskFriendReply { Friend = FriendReplies.Friend(made, other!.Value, now, known) }
            : new AskFriendReply { Sent = FriendReplies.Sent(made, other, code, now, terms.Friends.RequestDays) };
    });

    public async UnaryResult<FriendInfo> AcceptFriend(FriendEntryRequest request) => await ChangeAsync("Social.AcceptFriend", request, async change =>
    {
        var (made, other, now, known) = await EntryAsync(change, _ => FriendStore.WaitingAsync(change, request.EntryId), book.Accept);
        return FriendReplies.Friend(made!.Value, other, now, known);
    });

    public async UnaryResult<FriendDoneReply> DeclineFriend(FriendEntryRequest request) => await ChangeAsync("Social.DeclineFriend", request, async change =>
    {
        await EntryAsync(change, _ => FriendStore.WaitingAsync(change, request.EntryId), book.Decline);
        return new FriendDoneReply { EntryId = request.EntryId };
    });

    public async UnaryResult<FriendDoneReply> Unfriend(FriendEntryRequest request) => await ChangeAsync("Social.Unfriend", request, async change =>
    {
        await EntryAsync(change, _ => FriendStore.FriendAsync(change, request.EntryId), book.Unfriend);
        return new FriendDoneReply { EntryId = request.EntryId };
    });

    public async UnaryResult<BlockedInfo> Block(FriendEntryRequest request) => await ChangeAsync("Social.Block", request, async change =>
    {
        var (made, other, now, _) = await EntryAsync(change, at => store.AnybodyAsync(change, request.EntryId, at), book.Block, at => store.MetAsync(change, request.EntryId, at));
        return FriendReplies.Blocked(made!.Value, other, now);
    });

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
    private async Task<(DateTimeOffset Now, Guid? Other, FriendRows Rows, PeopleNow People)> OpenWithAsync(Change change, Func<DateTimeOffset, Task<Guid?>> find)
    {
        var me = change.PlayerId;
        var before = await find(await NowAsync(change));
        Guid[] both = before is { } one && one != me ? [me, one] : [me];
        await store.LockAsync(change, both);
        var now = await NowAsync(change);
        var other = await find(now) == before ? before : null;
        var rows = await store.ReadAsync(change.Command, both, now, change.Cancel);
        var known = await people.ReadAsync(change.Command, [.. both, .. rows.Everybody()], now, change.Cancel);
        return known.Closed(me) is { } closed ? throw Refused(closed) : (now, other, rows, known);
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
