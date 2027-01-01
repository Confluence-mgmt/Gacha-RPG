using System.Data;
using Game.Contracts;
using Game.Server.Box;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Progress;
using Grpc.Core;
using MagicOnion;
using Npgsql;

namespace Game.Server.Daily;

public sealed class DailyService(
    NpgsqlDataSource database, ChangeHandler changes, DailyBook book, DailyStore store, PlayerMissions missions, PlayerBox box, IPlayerUnlocks unlocks,
    IEnumerable<IMissionClaims> listeners)
    : PlayerServiceBase<IDailyService>(changes), IDailyService
{
    public async UnaryResult<DailyInfo> GetDaily()
    {
        await using var connection = await database.OpenConnectionAsync(Cancel);
        // One view for both reads, or a claim between them would show the reward and not the energy that goes with it.
        await using var view = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, Cancel);
        return book.ToInfo(await store.LookAsync(sql => new(sql, connection, view) { Parameters = { new("me", PlayerId) } }, Cancel));
    }

    public async UnaryResult<DailyReply> Open(OpenDailyRequest request) => await ChangeAsync("Daily.Open", request, async change =>
    {
        var state = await store.LoadAsync(change, missions: true);
        var energy = book.Energy.Settle(book.EnergyOf(state), state.Rank, state.Now);
        await store.SaveAsync(change, energy);
        return Reply(new(), state with { Energy = energy });
    });

    public async UnaryResult<DailyReply> ClaimLogin(ClaimLoginRequest request) => await ChangeAsync("Daily.ClaimLogin", request, async change =>
    {
        var state = await store.LoadAsync(change, missions: true);
        if (book.Logins.Claim(state.Login, state.Now).Change is not { } claim) throw Refused(DailyErrorCodes.LoginClaimed);
        await store.SaveAsync(change, claim.After);
        var counted = missions.Count(state.Missions, MissionKinds.Login, 1, state.Now, state.Now);
        await store.SaveAsync(change, state.Missions, counted, state.Now, null);
        return Reply(await box.GiveAsync(change, request, "Daily.ClaimLogin", book.Gifts(claim.Gets)), state with { Login = claim.After, Missions = counted });
    });

    public async UnaryResult<DailyReply> ClaimMission(ClaimMissionRequest request) => await ClaimAsync("Daily.ClaimMission", request,
        (state, now) => book.Missions.Claim(state, request.Mission ?? throw RefusedException.BadRequest(), now));

    public async UnaryResult<DailyReply> ClaimAllMissions(ClaimAllMissionsRequest request) =>
        await ClaimAsync("Daily.ClaimAllMissions", request, book.Missions.ClaimAll);

    public async UnaryResult<DailyReply> BuyEnergy(BuyEnergyRequest request) => await ChangeAsync("Daily.BuyEnergy", request, async change =>
    {
        if (request.Offer != book.Offer) throw Refused(DailyErrorCodes.OfferChanged);
        var state = await store.LoadAsync(change, missions: true);
        // Whether the player can pay is for the wallet to say.
        var bought = book.Energy.Refill(book.EnergyOf(state), state.Rank, _ => long.MaxValue, state.Now);
        if (bought.Change is not { } refill)
            throw Refused(bought.Refused == DailyRefusal.RefillLimit ? DailyErrorCodes.RefillLimit : DailyErrorCodes.TooMuchEnergy);
        await store.SaveAsync(change, refill.After);
        return Reply(await box.ExchangeAsync(change, request, "Daily.BuyEnergy", book.RefillPrice, []), state with { Energy = refill.After });
    });

    private Task<DailyReply> ClaimAsync<TRequest>(string call, TRequest request, Func<MissionState, DateTimeOffset, DailyAnswer<MissionChange>> claim)
        where TRequest : IChangeRequest => ChangeAsync(call, request, async change =>
    {
        // What was done before that is counted all the same, and waits here.
        await unlocks.NeedAsync(change, Feature.DailyMissions);
        var state = await store.LoadAsync(change, missions: true);
        var answer = claim(state.Missions, state.Now);
        if (answer.Change is not { } done)
            throw answer.Refused switch
            {
                DailyRefusal.UnknownMission => RefusedException.NotFound(),
                DailyRefusal.AlreadyClaimed => Refused(DailyErrorCodes.MissionClaimed),
                DailyRefusal.NotFinished => Refused(DailyErrorCodes.MissionNotFinished),
                DailyRefusal.NothingToClaim => Refused(DailyErrorCodes.NothingToClaim),
                var other => new InvalidOperationException($"A claim refused with {other}"),
            };
        await store.SaveAsync(change, state.Missions, done.After, state.Now, request);
        var before = state.Missions.Rows.Where(row => row.Claimed).Select(row => (row.Mission, row.Period, row.From)).ToHashSet();
        MissionPeriod[] claimed = [.. done.After.Rows.Where(row => row.Claimed && !before.Contains((row.Mission, row.Period, row.From))).Select(row => row.Period)];
        foreach (var listener in listeners) await listener.ClaimedAsync(change, claimed, state.Now);
        return Reply(await box.GiveAsync(change, request, call, book.Gifts(done.Gets)), state with { Missions = done.After });
    });

    private DailyReply Reply(Received received, DailyState now) => new() { Received = received, Daily = book.ToInfo(now) };

    private static RefusedException Refused(string code) => new(StatusCode.FailedPrecondition, code);
}
