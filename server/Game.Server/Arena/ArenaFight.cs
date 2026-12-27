using Game.Config;
using Game.Contracts;
using Game.Server.Battles;
using Game.Sim.FromConfig;

namespace Game.Server.Arena;

/// <summary>A fight of the Arena, of the copies that the server keeps. How it is put together: <see cref="ArenaSetup"/>, which the app calls too (README.md).</summary>
public static class ArenaFight
{
    public static Beginning Begin(GameConfig config, IEnumerable<BattleUnit> attackers, IEnumerable<BattleUnit> defenders, int damageBp, int healingBp, ulong seed)
    {
        var (rules, setup) = ArenaSetup.Make(config, [.. attackers.Select(Fighters.ToSim)], [.. defenders.Select(Fighters.ToSim)], damageBp, healingBp);
        return new(rules, setup, seed);
    }

    /// <summary>What the other player may see of a copy. The fight comes out the same without the rest.</summary>
    public static BattleUnit[] Shown(IEnumerable<BattleUnit> team) => [.. team.Select(unit => new BattleUnit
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
        Auto = unit.Auto is null ? null : new() { Arts = unit.Auto.Arts },
    })];
}
