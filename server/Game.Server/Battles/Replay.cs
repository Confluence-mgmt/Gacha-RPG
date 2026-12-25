using Game.Config;
using Game.Contracts;
using Game.Sim;
using Game.Sim.FromConfig;

namespace Game.Server.Battles;

/// <param name="Taps">How many of the taps came before the end.</param>
/// <param name="Falls">How often each unit of the players fell, in the order of the setup.</param>
public sealed record Replayed(BattleOutcome Outcome, int Ticks, ulong Hash, int Taps, int[] Falls, BattleState End);

/// <summary>Everything that a battle begins with.</summary>
public sealed record Beginning(BattleConfig Rules, BattleSetup Setup, ulong Seed)
{
    /// <summary>The app has to come to the same.</summary>
    public ulong Fingerprint => BattleFingerprint.Of(Rules, Setup, Seed);

    /// <summary>The battle before its first tick.</summary>
    public Battle Create() => Battle.Create(Rules, Setup, Seed);
}

/// <summary>Plays a battle again. No database and no clock in here.</summary>
public static class Replay
{
    private const int TicksBetweenLooks = 64;

    /// <exception cref="ConfigToSimException">The sim cannot do what the config asks for.</exception>
    public static Beginning Begin(GameConfig config, string stage, IEnumerable<BattleUnit> units, ulong seed) =>
        new(RulesFromConfig.Make(config), SetupFromConfig.Make(config, stage, [.. units.Select(Fighters.ToSim)]), seed);

    /// <summary>
    /// What a phone may send at all. A wrong target or a tap at a bad moment is fine: the sim refuses it, here as on the phone.
    /// </summary>
    public static bool IsPossible(IReadOnlyList<BattleTap> taps, int ticks, int units)
    {
        var last = 1;
        foreach (var tap in taps)
        {
            if (tap is null || tap.Tick < last || tap.Tick > ticks || tap.UnitSlot < 0 || tap.UnitSlot >= units) return false;
            // Without Continue: that one costs crystals, and the server itself would write it.
            if ((InputAction)tap.Action is < InputAction.Skill or > InputAction.SetAutoArts) return false;
            last = tap.Tick;
        }
        return true;
    }

    /// <summary>Plays to the end of the battle, or to <paramref name="mostTicks"/> if that comes first: then it is still running.</summary>
    /// <param name="battle">Before its first tick.</param>
    /// <param name="inputs">In the order of their ticks.</param>
    public static Replayed Run(Battle battle, BattleInput[] inputs, int mostTicks, CancellationToken stop)
    {
        var next = 0;
        var falls = new int[battle.State.PlayerCount];
        while (battle.State.Outcome == BattleOutcome.Running && battle.State.Tick < mostTicks)
        {
            if (battle.State.Tick % TicksBetweenLooks == 0) stop.ThrowIfCancellationRequested();
            var first = next;
            while (next < inputs.Length && inputs[next].Tick == battle.State.Tick + 1) next++;
            battle.Step(inputs.AsSpan(first..next));
            for (var i = 0; i < battle.Events.Count; i++)
                if (battle.Events[i] is { Type: BattleEventType.UnitDied } died && died.Target < falls.Length) falls[died.Target]++; // players come first
        }
        return new(battle.State.Outcome, battle.State.Tick, battle.StateHash(), next, falls, battle.State);
    }

    public static BattleInput ToSim(BattleTap tap, int playerSlot) => new(tap.Tick, playerSlot, tap.UnitSlot, (InputAction)tap.Action, tap.Target);
}
