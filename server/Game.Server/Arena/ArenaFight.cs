using Game.Config;
using Game.Contracts;
using Game.Server.Battles;
using Game.Sim;
using Game.Sim.FromConfig;

namespace Game.Server.Arena;

/// <summary>A fight of the Arena, of the copies that the server keeps. How it is put together: <see cref="ArenaSetup"/>, which the app calls too (README.md).</summary>
public static class ArenaFight
{
    /// <param name="defenders">As <see cref="Shown"/> makes them. Those of a fight from before T-070 have no modes, and it goes on as it began.</param>
    public static Beginning Begin(GameConfig config, IEnumerable<BattleUnit> attackers, IEnumerable<BattleUnit> defenders, int damageBp, int healingBp, ulong seed)
    {
        var (rules, setup) = ArenaSetup.Make(config, [.. attackers.Select(Fighters.ToSim)], [.. defenders.Select(Fighters.ToSim)], damageBp, healingBp);
        return new(rules, setup, seed);
    }

    /// <summary>What the other player gets of a copy. The fight comes out the same without the rest. The auto settings are all there, with a mode for each slot: the team plays by them.</summary>
    public static BattleUnit[] Shown(GameConfig config, IEnumerable<BattleUnit> team) => [.. team.Select(unit => new BattleUnit
    {
        Unit = unit.Unit,
        Tier = unit.Tier,
        MaxHealth = unit.MaxHealth,
        Attack = unit.Attack,
        Defense = unit.Defense,
        Items = unit.Items,
        Worn = unit.Worn, // what the abilities do: without it the phone would make another fight
        PlayerSlot = unit.PlayerSlot,
        UnitSlot = unit.UnitSlot,
        Auto = new()
        {
            Modes = [.. ArenaSetup.WithModes(config, [.. (unit.Auto?.Modes ?? []).Select(mode => (AutoMode)mode)]).Select(mode => (int)mode)],
            Arts = unit.Auto?.Arts,
            Rules = unit.Auto?.Rules ?? [],
        },
    })];
}
