using System.Security.Cryptography;
using Game.Config;
using Game.Contracts;
using Game.Server.Configs;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Sim;
using Grpc.Core;
using MessagePack;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Game.Server.Battles;

/// <param name="Replayed">Null only when it cannot be checked, like the config.</param>
/// <param name="TooManyReplays">That is why it cannot be checked, and not a fault of ours.</param>
public sealed record Verdict(BattleResult Result, Replayed? Replayed, GameConfig? Config, bool TooManyReplays = false);

/// <summary>Plays a finished battle again and says how it ended. It changes nothing, so it runs before the change.</summary>
public sealed class BattleChecker(
    ConfigArchive configs, ReplayRoom room, ChecksUnderWay underWay, ChangeHandler changes, TimeProvider clock, IOptions<BattleSettings> settings, ILogger<BattleChecker> log)
{
    /// <summary>Before anything else is done with it. All of this costs nothing.</summary>
    public void CheckShape(FinishBattleRequest request)
    {
        if (request.RequestId == Guid.Empty || request.AppVersion is not { Length: <= 32 } version || !version.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '+' or '-'))
            throw RefusedException.BadRequest();
        if (request.Taps is not { } taps || taps.Length > settings.Value.MostTaps || request.Ticks < 1 || request.Ticks > settings.Value.MostTicks)
            throw BadLog();
    }

    /// <summary>Refuses what is impossible, and only then plays it again.</summary>
    public async Task<Verdict> CheckAsync(Guid player, SavedBattle battle, FinishBattleRequest request, CancellationToken cancel)
    {
        var verdict = await CheckBySimAsync(player, battle, request, cancel);
        if (!battle.IsOfAnotherSim || verdict.Result == BattleResult.Won) return verdict;
        log.LogInformation("Battle {Token} is not counted: it began with version {Began} of the sim, and this server has {Ours}", battle.Token, battle.SimVersion, SimInfo.Version);
        return new(BattleResult.CannotCheck, verdict.Replayed, null);
    }

    private async Task<Verdict> CheckBySimAsync(Guid player, SavedBattle battle, FinishBattleRequest request, CancellationToken cancel)
    {
        if (!Replay.IsPossible(request.Taps, request.Ticks, battle.Units.Length)) throw BadLog();
        GameConfig config;
        try
        {
            config = await configs.GetAsync(battle.Config, cancel);
        }
        catch (ConfigGoneException e)
        {
            log.LogError(e, "Battle {Token} ends without a result: its config cannot be read", battle.Token);
            return new(BattleResult.CannotCheck, null, null);
        }

        var terms = BattleTerms.From(config);
        if (request.Ticks > terms.MostTicksAfter(battle.Age)) throw new RefusedException(StatusCode.FailedPrecondition, BattleErrorCodes.TooEarly);

        var sent = new FinishBattleRequest { Token = request.Token, Taps = request.Taps, Won = request.Won, Ticks = request.Ticks, EndHash = request.EndHash };
        var finish = Convert.ToHexString(SHA256.HashData(MessagePackSerializer.Serialize(sent, Wire.Options, cancel)));
        return await underWay.JoinOrBeginAsync(player, finish, () => ReplayAsync(player, battle, config, terms, request), cancel);
    }

    private async Task<Verdict> ReplayAsync(Guid player, SavedBattle battle, GameConfig config, BattleTerms terms, FinishBattleRequest request)
    {
        Replayed? replayed;
        try
        {
            // One player alone: all units have the slot of the first player.
            BattleInput[] inputs = [.. request.Taps.Select(tap => Replay.ToSim(tap, 0))];
            replayed = await room.RunAsync(
                stop => Replay.Run(Replay.Begin(config, battle.Stage, battle.Units, battle.Seed).Create(), inputs, request.Ticks, stop), CancellationToken.None,
                () => CountAsync(player, battle.Token, terms.MostReplays));
        }
        catch (Exception e) when (e is not (OperationCanceledException or RefusedException or NpgsqlException or TimeoutException))
        {
            log.LogError(e, "Battle {Token} ends without a result: the sim fails", battle.Token);
            return new(BattleResult.CannotCheck, null, null);
        }
        if (replayed is null)
        {
            log.LogWarning("Battle {Token} ends without a result: it was played again {Most} times", battle.Token, terms.MostReplays);
            return new(BattleResult.CannotCheck, null, null, TooManyReplays: true);
        }

        var won = replayed.Outcome == BattleOutcome.Victory;
        if (replayed.Outcome != BattleOutcome.Running && (won, replayed.Ticks, replayed.Hash, replayed.Taps) == (request.Won, request.Ticks, request.EndHash, request.Taps.Length))
            return new(won ? BattleResult.Won : BattleResult.Lost, replayed, config);

        // An older app, a mistake of ours, or a changed log. From here it cannot be told apart, so nobody is accused.
        log.LogWarning(
            "Battle {Token} on {Stage} differs. App {AppVersion}: won {Won}, tick {Ticks}, {Hash}. Server: {Outcome}, tick {OurTicks}, {OurHash}. Config {Config}",
            battle.Token, battle.Stage, request.AppVersion, request.Won, request.Ticks, request.EndHash, replayed.Outcome, replayed.Ticks, replayed.Hash, battle.Config);
        return new(BattleResult.Differs, replayed, config);
    }

    /// <summary>In a change of its own, before the replay: so it counts whatever becomes of the replay and of the call.</summary>
    private Task<bool> CountAsync(Guid player, Guid token, int most) => changes.RunForJobAsync(
        $"Battles.Replay.{token}.{Guid.NewGuid()}", DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime), player,
        (change, _) => BattleStore.CountReplayAsync(change, token, most), CancellationToken.None);

    private static RefusedException BadLog() => new(StatusCode.InvalidArgument, BattleErrorCodes.BadLog);
}
