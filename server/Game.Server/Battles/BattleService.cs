using System.Buffers.Binary;
using System.Security.Cryptography;
using Game.Config;
using Game.Contracts;
using Game.Server.Box;
using Game.Server.Configs;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Progress;
using Game.Server.Ranks;
using Grpc.Core;
using MagicOnion;
using MessagePack;
using Microsoft.Extensions.Options;

namespace Game.Server.Battles;

public sealed class BattleService(
    ChangeHandler changes, GameConfig config, ServerConfig server, IOptions<ServerSettings> serverSettings, BattleStore store, BattleChecker checker, ReplayRoom room,
    PlayerBox box, Fighters fighters, IStageGate gate, IStageDrops drops, IStageCost cost, BattleRewards rewards, IPlayerRanks ranks, ILogger<BattleService> log)
    : PlayerServiceBase<IBattleService>(changes), IBattleService
{
    private const string Finish = "Battles.Finish"; // also the reason in the ledger, the box and the mail

    [Switch(Stage = nameof(StartBattleRequest.Stage))]
    public async UnaryResult<BattleInfo> StartBattle(StartBattleRequest request) =>
        await ChangeAsync("Battles.Start", request, async change =>
        {
            SimDoor.Check(request.SimVersion); // before all else: whatever is wrong beside it, the update comes first
            var team = CheckTeam(request);
            if (request.ConfigHash != server.LiveHash.ToString()) throw Refused(BattleErrorCodes.OtherConfig);
            if (!config.Tables.StageTable.TryFindById(request.Stage ?? "", out var stage)) throw RefusedException.NotFound();

            if (await BattleStore.StartsWithoutResultAsync(change) >= BattleTerms.From(config).StartsWithoutResultAnHour)
                throw new RefusedException(StatusCode.ResourceExhausted, BattleErrorCodes.TooManyStarts);
            ClosedBattle? closed = null;
            if (await store.FindOpenAsync(change) is { } open)
            {
                if (open.Left > TimeSpan.Zero)
                {
                    Context.CallContext.ResponseTrailers.Add(BattleTrailers.OpenBattle, open.Token.ToString());
                    throw Refused(BattleErrorCodes.StillOpen);
                }
                closed = new() { Token = open.Token, Stage = open.Stage, CostBack = (await EndWithoutResultAsync(change, request, open.Token, Ends.TooLate)).Points };
            }
            await gate.EnterAsync(change, stage);
            drops.NeedOdds(config, stage);

            var units = await box.UnitsAsync(change, request.Units);
            if (units.DistinctBy(unit => unit.Unit).Count() != units.Count) throw Refused(BoxErrorCodes.TeamSameUnit);
            var items = await box.AllItemsAsync(change);
            BattleUnit[] fight = [.. units.Select((unit, place) => fighters.Make(config, unit, items, team[place], playerSlot: 0, unitSlot: place))];

            var seed = await BattleStore.UnusedSeedAsync(change, stage.Id, server.LiveHash)
                ?? (BinaryPrimitives.ReadUInt64LittleEndian(RandomNumberGenerator.GetBytes(sizeof(ulong))), null);
            var beginning = Replay.Begin(config, stage.Id, fight, seed.Number);
            _ = beginning.Create(); // what the sim cannot play fails here, and the change with it
            var token = Guid.NewGuid();
            EnergyMove paid;
            try
            {
                paid = await cost.TakeAsync(change, token, stage);
            }
            catch (RefusedException e) when (e.Data[SwitchedOff.Trailer] is byte[] off)
            {
                Context.CallContext.ResponseTrailers.Add(SwitchedOff.Trailer, off); // what the player reads
                throw;
            }
            var saved = await store.BeginAsync(
                change, request, token, stage.Id, server.LiveHash, seed, fight, beginning.Fingerprint, paid.Points,
                TimeSpan.FromMilliseconds(config.Combat.Battle.TimeLimitMs) + BattleTerms.From(config).ResumeWithin);
            var info = saved.ToInfo(BackIfGivenUp(saved));
            (info.Energy, info.Closed) = (paid.Now, closed);
            return info;
        });

    public async UnaryResult<GetOpenBattleReply> GetOpenBattle() =>
        new() { Battle = await store.FindOpenAsync(PlayerId, Cancel) is { } open ? open.ToInfo(BackIfGivenUp(open)) : null };

    [Switch(StaysOpen = "the battle has begun, and its energy is paid")]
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
                var back = await EndWithoutResultAsync(change, request, battle.Token, differs ? Ends.Differs : verdict.TooManyReplays ? Ends.TooManyReplays : Ends.CannotCheck, verdict.Replayed,
                    differs ? MessagePackSerializer.Serialize(request, Wire.Options, change.Cancel) : null);
                return new FinishBattleReply { Result = verdict.Result, CostBack = back.Points, Energy = back.Now };
            }

            var won = verdict.Result == BattleResult.Won;
            await store.EndAsync(change, request, battle.Token, won ? Ends.Won : Ends.Lost, verdict.Replayed);
            if (!won) return new() { Result = BattleResult.Lost };
            var stage = verdict.Config!.Tables.StageTable.FindById(battle.Stage);
            var (received, units, loot, sold) = await rewards.GiveAsync(change, request, Finish, new(
                battle.Token, stage, verdict.Config, battle.Units, battle.StartedAt, verdict.Replayed!.Falls, verdict.Replayed.End));
            // Last, when the win is written down: so what it opens together with a new rank is found. Ruling R57.
            var wonBefore = await WonBefore.AskAsync(change, battle.Stage);
            var rank = await ranks.EarnAsync(change, wonBefore ? battle.Paid : stage.Energy);
            return new() { Result = BattleResult.Won, Received = received, Units = units, Loot = loot, Sold = sold, Rank = rank, FreeAgain = wonBefore && battle.Paid < stage.Energy };
        });
    }

    [Switch(StaysOpen = "the battle has begun, and its energy is paid")]
    public async UnaryResult<GiveUpBattleReply> GiveUpBattle(GiveUpBattleRequest request) =>
        await ChangeAsync("Battles.GiveUp", request, async change =>
        {
            var back = await EndWithoutResultAsync(change, request, request.Token, Ends.GivenUp);
            return new GiveUpBattleReply { CostBack = back.Points, Energy = back.Now };
        });

    /// <summary>First the end, which works only once, then what it cost, if that comes back.</summary>
    private async Task<EnergyMove> EndWithoutResultAsync(Change change, IChangeRequest request, Guid token, string end, Replayed? replayed = null, byte[]? phoneLog = null)
    {
        // Another one, or none: then EndAsync refuses.
        var open = await store.FindOpenAsync(change) is { } found && found.Token == token ? found : null;
        var comesBack = open is not null && ComesBack(open, end);
        await store.EndAsync(change, request, token, end, replayed, comesBack && Counts(open!, end), phoneLog);
        if (comesBack) return await cost.GiveBackAsync(change, token);
        log.LogWarning("Battle {Token} of player {Player} ends as {End} without a refund: too old, or too many of them today", token, change.PlayerId, end);
        return EnergyMove.None;
    }

    private int BackIfGivenUp(SavedBattle open) => ComesBack(open, Ends.GivenUp) ? open.Paid : 0;

    private bool ComesBack(SavedBattle open, string end) =>
        // Payments are forgotten after RequestDays (Daily/PlayerEnergy.cs). By then the energy is long full again.
        open.Age < TimeSpan.FromDays(serverSettings.Value.RequestDays) - TimeSpan.FromHours(1)
        && (!Counts(open, end) || open.CheckedRefunds < BattleTerms.From(config).CheckedRefundsADay);

    /// <summary>The server had work with it, so its refund is one of the few of the day. Not when an update of the server came in between: that is our doing.</summary>
    private static bool Counts(SavedBattle open, string end) => !open.IsOfAnotherSim && (open.Replays > 0 || end is Ends.Differs or Ends.CannotCheck or Ends.TooManyReplays);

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
