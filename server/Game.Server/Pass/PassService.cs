using System.Data;
using Game.Contracts;
using Game.Server.Box;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Privacy;
using Grpc.Core;
using MagicOnion;
using Npgsql;

namespace Game.Server.Pass;

[AsksNobody("it gives what was played for. Nothing here takes money: who sells the paid row (T-127) asks there", nameof(GetPass), nameof(ClaimPassReward), nameof(ClaimAllPassRewards))]
public sealed class PassService(NpgsqlDataSource database, ChangeHandler changes, PassBook book, PassStore store, PlayerBox box, TimeProvider clock)
    : PlayerServiceBase<IPassService>(changes), IPassService
{
    public async UnaryResult<PassInfo> GetPass()
    {
        await using var connection = await database.OpenConnectionAsync(Cancel);
        // One view for both reads, or a claim between them would show a reward twice.
        await using var view = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, Cancel);
        return book.ToInfo(await store.ReadAsync(sql => new(sql, connection, view) { Parameters = { new("me", PlayerId) } }, Cancel), clock.GetUtcNow());
    }

    [Switch]
    public async UnaryResult<PassReply> ClaimPassReward(ClaimPassRewardRequest request) => await ClaimAsync("Pass.ClaimPassReward", request, (state, now) =>
    {
        var place = new PassPlace(request.Season ?? "", request.Step, request.Paid);
        return book.StateOf(state, place, now) switch
        {
            null => throw RefusedException.NotFound(),
            PassRewardState.Closed => throw Refused(PassErrorCodes.PaidRowClosed),
            PassRewardState.Taken => throw Refused(PassErrorCodes.Taken),
            PassRewardState.Ahead => throw Refused(PassErrorCodes.NotReached),
            _ => [place],
        };
    });

    [Switch]
    public async UnaryResult<PassReply> ClaimAllPassRewards(ClaimAllPassRewardsRequest request) => await ClaimAsync("Pass.ClaimAllPassRewards", request, (state, now) =>
        book.Ready(state, now) is { Count: > 0 } ready ? ready : throw Refused(PassErrorCodes.NothingToClaim));

    /// <summary>Under the player's lock, and the time is taken there too: a call may have waited for it over the end of a season.</summary>
    private Task<PassReply> ClaimAsync<TRequest>(string call, TRequest request, Func<PassState, DateTimeOffset, IReadOnlyList<PassPlace>> choose)
        where TRequest : IChangeRequest => ChangeAsync(call, request, async change =>
    {
        var now = clock.GetUtcNow();
        var state = await store.ReadAsync(change.Command, change.Cancel);
        var places = choose(state, now);
        await store.TakeAsync(change, request, places, now);
        var gifts = places.Select(book.RewardOf).GroupBy(reward => reward.Id!, StringComparer.Ordinal).Select(same => Gift.Goods(same.Key, same.Sum(reward => (long)reward.Count))).ToArray();
        var received = await box.GiveAsync(change, request, call, gifts);
        return new PassReply { Received = received, Now = book.ToInfo(state with { Taken = state.Taken.Concat(places).ToHashSet() }, now) };
    });

    private static RefusedException Refused(string code) => new(StatusCode.FailedPrecondition, code);
}
