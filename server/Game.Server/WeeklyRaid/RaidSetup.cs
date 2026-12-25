using Game.Sim;

namespace Game.Server.WeeklyRaid;

/// <summary>Puts the rules of a week into a battle.</summary>
/// <remarks>
/// The phone has to do the same, or it plays another fight: the fingerprint of the start tells. So nothing of the server is used
/// here, and it moves to Game.Sim.FromConfig as soon as the config has the rules.
/// </remarks>
public static class RaidSetup
{
    /// <param name="setup">As the stage and the party make it. It stays as it is.</param>
    /// <exception cref="ArgumentException">There is no boss, so the rules would do nothing.</exception>
    public static BattleSetup With(BattleSetup setup, IReadOnlyList<RaidRule> rules)
    {
        ArgumentNullException.ThrowIfNull(setup);
        ArgumentNullException.ThrowIfNull(rules);
        if (!setup.Waves.Any(wave => wave.Enemies.Any(enemy => enemy.Unit.IsBoss))) throw new ArgumentException("a raid without a boss", nameof(setup));
        EffectConfig[] boss = [.. rules.SelectMany(rule => rule.Boss)], team = [.. rules.SelectMany(rule => rule.Team)];
        return setup with
        {
            Players = [.. setup.Players.Select(unit => Add(unit, team))],
            Waves = [.. setup.Waves.Select(wave => wave with { Enemies = [.. wave.Enemies.Select(enemy => enemy.Unit.IsBoss ? Add(enemy, boss) : enemy)] })],
        };
    }

    private static UnitSetup Add(UnitSetup unit, EffectConfig[] effects) => unit with { Unit = unit.Unit with { Passives = [.. unit.Unit.Passives, .. effects] } };
}
