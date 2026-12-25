// One interface for each of the 12 steps of a tick (spec 4.3). BattleSteps.Run calls them in this order.
namespace Game.Sim
{
    /// <summary>1. Applies the taps of the players.</summary>
    public interface IInputStep { void ApplyInputs(BattleContext ctx); }

    /// <summary>2. Lets units act by their auto settings and rules.</summary>
    public interface IAutoStep { void ApplyAutoRules(BattleContext ctx); }

    /// <summary>3. Boss orbs and the choices of enemies.</summary>
    public interface IEnemyStep { void ChooseForEnemies(BattleContext ctx); }

    /// <summary>4. Moves everybody.</summary>
    public interface IMovementStep { void MoveUnits(BattleContext ctx); }

    /// <summary>5. Starts, advances and ends actions, and collects the hits and effects whose tick has come. Applies nothing.</summary>
    public interface IActionStep { void AdvanceActions(BattleContext ctx); }

    /// <summary>6. Damage, break and the effects of those hits.</summary>
    public interface IDamageStep { void ResolveHits(BattleContext ctx); }

    /// <summary>7. Yellow orbs for the hits that landed.</summary>
    public interface IEtherStep { void DropEther(BattleContext ctx); }

    /// <summary>8. Everything that runs out or ticks over time, apart from the gauge.</summary>
    public interface ITimerStep { void AdvanceTimers(BattleContext ctx); }

    /// <summary>9. Gauge from generators.</summary>
    public interface IGaugeGainStep { void GainPerSecond(BattleContext ctx); }

    /// <summary>10. Units at 0 health fall, units with ReviveHealth come back.</summary>
    public interface IDeathStep { void ResolveDeaths(BattleContext ctx); }

    /// <summary>11. Next wave, victory or defeat.</summary>
    public interface IWaveStep { void CheckWaveEnd(BattleContext ctx); }

    /// <summary>12. The hash of the state.</summary>
    public interface IHashStep { void HashState(BattleContext ctx); }
}
