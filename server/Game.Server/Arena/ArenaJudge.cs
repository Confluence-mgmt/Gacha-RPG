using System.Security.Cryptography;
using Game.Contracts;
using Game.Server.Battles;
using Game.Server.Configs;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Sim;
using Game.Sim.FromConfig;
using Grpc.Core;
using MessagePack;
using Npgsql;

namespace Game.Server.Arena;

/// <summary>Plays a finished fight again with the teams, the seed and the config it began with. It changes nothing but the count of replays.</summary>
public sealed class ArenaJudge(ConfigArchive configs, ReplayRoom room, ChecksUnderWay underWay, BattleChecker shape, ChangeHandler changes, TimeProvider clock, ILogger<ArenaJudge> log)
{
    /// <summary>Before anything else is done with it. All of this costs nothing.</summary>
    public void CheckShape(FinishArenaRequest request) => shape.CheckShape(Sent(request));

    /// <returns>One of <see cref="FightEnds"/>.</returns>
    /// <exception cref="RefusedException">No app that works sends such taps, or the server is busy. The fight is still open.</exception>
    public async Task<string> JudgeAsync(SavedFight fight, FinishArenaRequest request, CancellationToken cancel)
    {
        if (!Replay.IsPossible(request.Taps, request.Ticks, fight.Mine.Length)) throw new RefusedException(StatusCode.InvalidArgument, BattleErrorCodes.BadLog);
        var sent = Sent(request);
        (sent.RequestId, sent.AppVersion) = (Guid.Empty, "");
        var finish = Convert.ToHexString(SHA256.HashData(MessagePackSerializer.Serialize(sent, Wire.Options, cancel)));
        var verdict = await underWay.JoinOrBeginAsync(fight.Player, finish, () => ReplayAsync(fight, request), cancel);
        return verdict.Result switch
        {
            BattleResult.Won => FightEnds.Won,
            BattleResult.Lost => FightEnds.Lost,
            // Both are lost. If one of them ended without a result, whoever is about to lose would send nonsense.
            BattleResult.Differs => FightEnds.Differs,
            _ => verdict.TooManyReplays ? FightEnds.TooManyReplays : FightEnds.NotCounted,
        };
    }

    private async Task<Verdict> ReplayAsync(SavedFight fight, FinishArenaRequest request)
    {
        Replayed? replayed;
        var begun = false;
        try
        {
            var config = await configs.GetAsync(fight.Config, CancellationToken.None);
            BattleInput[] inputs = [.. request.Taps.Select(tap => Replay.ToSim(tap, 0))];
            replayed = await room.RunAsync(
                stop => Replay.Run(TheSame(ArenaFight.Begin(config, fight.Mine, fight.Theirs, fight.DamageBp, fight.HealingBp, fight.Seed), fight).Create(), inputs, request.Ticks, stop),
                CancellationToken.None, async () => begun = await CountAsync(fight, BattleTerms.From(config).MostReplays));
        }
        catch (RefusedException) when (begun)
        {
            // Not too full, but too slow: our own limit ended it. The app is told to send the same again.
            await InChangeAsync(fight, ArenaStore.MarkCutShortAsync);
            throw;
        }
        catch (Exception e) when (fight.SimVersion != SimInfo.Version && e is OtherStartException or ConfigToSimException)
        {
            // The update that came in the middle has other rules: expected, and nobody has to look at it.
            log.LogInformation("Arena fight {Token} is not counted: it began with version {Began} of the sim, and this server has {Ours}. {Why}", fight.Id, fight.SimVersion, SimInfo.Version, e.Message);
            return new(BattleResult.CannotCheck, null, null);
        }
        catch (Exception e) when (e is not (OperationCanceledException or RefusedException or NpgsqlException or TimeoutException))
        {
            log.LogError(e, "Arena fight {Token} is not counted: its config or the sim fails", fight.Id);
            return new(BattleResult.CannotCheck, null, null);
        }
        if (replayed is null)
        {
            if (await InChangeAsync(fight, ArenaStore.WasCutShortAsync))
            {
                log.LogError("Arena fight {Token} is not counted: this server was too slow to play it again", fight.Id);
                return new(BattleResult.CannotCheck, null, null);
            }
            log.LogWarning("Arena fight {Token} of player {Player} is lost: it was played again too often", fight.Id, fight.Player);
            return new(BattleResult.CannotCheck, null, null, TooManyReplays: true);
        }
        var won = replayed.Outcome == BattleOutcome.Victory;
        if (replayed.Outcome != BattleOutcome.Running && (won, replayed.Ticks, replayed.Hash, replayed.Taps) == (request.Won, request.Ticks, request.EndHash, request.Taps.Length))
            return new(won ? BattleResult.Won : BattleResult.Lost, replayed, null);
        log.LogWarning(
            "Arena fight {Token} differs. App {AppVersion}: won {Won}, tick {Ticks}, {Hash}. Server: {Outcome}, tick {OurTicks}, {OurHash}. Config {Config}",
            fight.Id, request.AppVersion, request.Won, request.Ticks, request.EndHash, replayed.Outcome, replayed.Ticks, replayed.Hash, fight.Config);
        return new(BattleResult.Differs, replayed, null);
    }

    /// <summary>This server would begin another fight than the one the phone was given: another version of it began this one. That is no fault of the player, so the try comes back.</summary>
    private static Beginning TheSame(Beginning beginning, SavedFight fight) =>
        beginning.Fingerprint == fight.StartHash ? beginning : throw new OtherStartException($"It began with {fight.StartHash}, and now it would be {beginning.Fingerprint}");

    private sealed class OtherStartException(string what) : Exception(what);

    /// <summary>In a change of its own, before the replay: so it counts whatever becomes of the replay and of the call.</summary>
    private Task<bool> CountAsync(SavedFight fight, int most) => InChangeAsync(fight, (change, id) => ArenaStore.CountReplayAsync(change, id, most));

    private Task<bool> InChangeAsync(SavedFight fight, Func<Change, Guid, Task<bool>> work) => changes.RunForJobAsync(
        $"Arena.Replay.{fight.Id}.{Guid.NewGuid()}", DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime), fight.Player,
        (change, _) => work(change, fight.Id), CancellationToken.None);

    private static FinishBattleRequest Sent(FinishArenaRequest request) => new()
    {
        RequestId = request.RequestId,
        Token = request.Token,
        Taps = request.Taps,
        Won = request.Won,
        Ticks = request.Ticks,
        EndHash = request.EndHash,
        AppVersion = request.AppVersion,
    };
}
