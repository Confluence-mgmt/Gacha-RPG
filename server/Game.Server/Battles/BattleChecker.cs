using Game.Config;
using Game.Contracts;
using Game.Server.Configs;
using Game.Server.Hosting;
using Game.Sim;
using Grpc.Core;
using Microsoft.Extensions.Options;

namespace Game.Server.Battles;

/// <param name="Replayed">Null only when it cannot be checked, like the config.</param>
public sealed record Verdict(BattleResult Result, Replayed? Replayed, GameConfig? Config);

/// <summary>Plays a finished battle again and says how it ended. It changes nothing, so it runs before the change.</summary>
public sealed class BattleChecker(ConfigArchive configs, ReplayRoom room, IOptions<BattleSettings> settings, ILogger<BattleChecker> log)
{
    /// <summary>Before anything else is done with it. All of this costs nothing.</summary>
    public void CheckShape(FinishBattleRequest request)
    {
        if (request.RequestId == Guid.Empty || request.AppVersion is not { Length: <= 32 } version || !version.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '+' or '-'))
            throw RefusedException.BadRequest();
        if (request.Taps is not { } taps || taps.Length > settings.Value.MostTaps || request.Ticks < 1 || request.Ticks > settings.Value.MostTicks)
            throw BadLog();
    }

    public async Task<Verdict> CheckAsync(SavedBattle battle, FinishBattleRequest request, CancellationToken cancel)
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

        Replayed replayed;
        try
        {
            // One player alone: all units have the slot of the first player.
            BattleInput[] inputs = [.. request.Taps.Select(tap => Replay.ToSim(tap, 0))];
            replayed = await room.RunAsync(stop => Replay.Run(Replay.Begin(config, battle.Stage, battle.Units, battle.Seed), inputs, request.Ticks, stop), cancel);
        }
        catch (Exception e) when (e is not (OperationCanceledException or RefusedException))
        {
            log.LogError(e, "Battle {Token} ends without a result: the sim fails", battle.Token);
            return new(BattleResult.CannotCheck, null, null);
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

    private static RefusedException BadLog() => new(StatusCode.InvalidArgument, BattleErrorCodes.BadLog);
}
