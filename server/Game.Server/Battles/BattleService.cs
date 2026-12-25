using System.Buffers.Binary;
using System.Security.Cryptography;
using Game.Config;
using Game.Contracts;
using Game.Server.Box;
using Game.Server.Configs;
using Game.Server.Data;
using Game.Server.Hosting;
using Grpc.Core;
using MagicOnion;
using MessagePack;
using Microsoft.Extensions.Options;

namespace Game.Server.Battles;

public sealed class BattleService(
    ChangeHandler changes, GameConfig config, ServerConfig server, IOptions<BattleSettings> settings, IOptions<ServerSettings> serverSettings, BattleStore store, BattleChecker checker, ReplayRoom room,
    PlayerBox box, Fighters fighters, IStageGate gate, IStageCost cost, BattleRewards rewards, ILogger<BattleService> log)
    : PlayerServiceBase<IBattleService>(changes), IBattleService
{
    private const string Finish = "Battles.Finish"; // also the reason in the ledger, the box and the mail

    public async UnaryResult<BattleInfo> StartBattle(StartBattleRequest request) =>
        await ChangeAsync("Battles.Start", request, async change =>
        {
            var team = CheckTeam(request);
            if (request.ConfigHash != server.LiveHash.ToString()) throw Refused(BattleErrorCodes.OtherConfig);
            if (!config.Tables.StageTable.TryFindById(request.Stage ?? "", out var stage)) throw RefusedException.NotFound();

            if (await BattleStore.StartsWithoutResultAsync(change) >= BattleTerms.From(config).StartsWithoutResultAnHour)
                throw new RefusedException(StatusCode.ResourceExhausted, BattleErrorCodes.TooManyStarts);
            if (await store.FindOpenAsync(change) is { } open)
            {
                if (open.Left > TimeSpan.Zero)
                {
                    Context.CallContext.ResponseTrailers.Add(BattleTrailers.OpenBattle, open.Token.ToString());
                    throw Refused(BattleErrorCodes.StillOpen);
                }
                await EndWithoutResultAsync(change, request, open.Token, Ends.TooLate);
            }
            await gate.EnterAsync(change, stage);

            var units = await box.UnitsAsync(change, request.Units);
            if (units.DistinctBy(unit => unit.Unit).Count() != units.Count) throw Refused(BoxErrorCodes.TeamSameUnit);
            var items = await box.AllItemsAsync(change);
            BattleUnit[] fight = [.. units.Select((unit, place) => fighters.Make(config, unit, items, team[place], playerSlot: 0, unitSlot: place))];

            var seed = await store.UnusedSeedAsync(change, stage.Id) ?? BinaryPrimitives.ReadUInt64LittleEndian(RandomNumberGenerator.GetBytes(sizeof(ulong)));
            var battle = Replay.Begin(config, stage.Id, fight, seed);
            var limit = config.Combat.Battle.TimeLimitMs is > 0 and var ms ? TimeSpan.FromMilliseconds(ms) : TimeSpan.FromSeconds((double)settings.Value.MostTicks / Sim.SimInfo.TicksPerSecond);
            var saved = await store.BeginAsync(
                change, request, new(Guid.NewGuid(), stage.Id, server.LiveHash, seed, fight, battle.StateHash(), default, default, false, default), limit + BattleTerms.From(config).ResumeWithin);
            await cost.TakeAsync(change, saved.Token, stage);
            return saved.ToInfo();
        });

    public async UnaryResult<GetOpenBattleReply> GetOpenBattle() => new() { Battle = (await store.FindOpenAsync(PlayerId, Cancel))?.ToInfo() };

    public async UnaryResult<FinishBattleReply> FinishBattle(FinishBattleRequest request)
    {
        checker.CheckShape(request);
        // The replay comes before the change: it would keep the player's lock and a connection of the database.
        using var place = await room.ForPlayerAsync(PlayerId, Cancel);
        var battle = await store.FindAsync(PlayerId, request.Token, Cancel);
        Verdict? verdict = null;
        // An id that is known gets its first answer or a refusal from the handler below, and costs no replay.
        if (!battle.Ended && !await store.IsKnownAsync(PlayerId, request.RequestId, Cancel))
        {
            if (battle.Left == TimeSpan.Zero) throw Refused(BattleErrorCodes.TooLate);
            verdict = await checker.CheckAsync(PlayerId, battle, request, Cancel);
        }

        return await ChangeAsync(Finish, request, async change =>
        {
            // Ended, and not one of our repeats, or the handler would have given back the first answer.
            if (verdict is null) throw Refused(BattleErrorCodes.Over);
            if (verdict.Result is BattleResult.Differs or BattleResult.CannotCheck)
            {
                var differs = verdict.Result == BattleResult.Differs;
                var back = await EndWithoutResultAsync(change, request, battle.Token, differs ? Ends.Differs : Ends.CannotCheck, verdict.Replayed,
                    differs ? MessagePackSerializer.Serialize(request, Wire.Options, change.Cancel) : null);
                return new FinishBattleReply { Result = verdict.Result, CostBack = back };
            }

            var won = verdict.Result == BattleResult.Won;
            await store.EndAsync(change, request, battle.Token, won ? Ends.Won : Ends.Lost, verdict.Replayed);
            if (!won) return new() { Result = BattleResult.Lost };
            var (received, units) = await rewards.GiveAsync(change, request, Finish, new(
                battle.Token, verdict.Config!.Tables.StageTable.FindById(battle.Stage), verdict.Config, battle.Units, battle.StartedAt, verdict.Replayed!.End));
            return new() { Result = BattleResult.Won, Received = received, Units = units };
        });
    }

    public async UnaryResult<GiveUpBattleReply> GiveUpBattle(GiveUpBattleRequest request) =>
        await ChangeAsync("Battles.GiveUp", request, async change =>
            new GiveUpBattleReply { CostBack = await EndWithoutResultAsync(change, request, request.Token, Ends.GivenUp) });

    /// <summary>First the end, which works only once, then what it cost, if that comes back.</summary>
    private async Task<int> EndWithoutResultAsync(Change change, IChangeRequest request, Guid token, string end, Replayed? replayed = null, byte[]? phoneLog = null)
    {
        var (comesBack, counts) = (false, false);
        if (await BattleStore.RefundFactsAsync(change, token) is { } facts)
        {
            counts = facts.Replays > 0 || end is Ends.Differs or Ends.CannotCheck;
            // Payments are forgotten after RequestDays (Daily/PlayerEnergy.cs). By then the energy is long full again.
            var isKnown = facts.Age < TimeSpan.FromDays(serverSettings.Value.RequestDays) - TimeSpan.FromHours(1);
            comesBack = isKnown && (!counts || facts.CheckedRefunds < BattleTerms.From(config).CheckedRefundsADay);
            if (isKnown && !comesBack) log.LogWarning("Battle {Token} ends as {End} without a refund: too many of player {Player} today", token, end, change.PlayerId);
        }
        await store.EndAsync(change, request, token, end, replayed, comesBack && counts, phoneLog);
        return comesBack ? await cost.GiveBackAsync(change, token) : 0;
    }

    /// <returns>The auto settings for each unit.</returns>
    private BattleAuto?[] CheckTeam(StartBattleRequest request)
    {
        if (request.Units is not { } units || units.Length < 1 || units.Length > config.Combat.Battle.UnitsPerParty) throw Refused(BattleErrorCodes.BadTeam);
        var auto = request.Auto is { Length: > 0 } ? request.Auto : new BattleAuto?[units.Length];
        if (auto.Length != units.Length || !Array.TrueForAll(auto, one => Fighters.Allows(config, one))) throw Refused(BattleErrorCodes.BadAuto);
        return auto;
    }

    private static RefusedException Refused(string code) => new(StatusCode.FailedPrecondition, code);
}
