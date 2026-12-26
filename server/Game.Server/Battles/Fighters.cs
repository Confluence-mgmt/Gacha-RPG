using Game.Config;
using Game.Contracts;
using Game.Server.Box;
using Game.Server.Equipment;
using Game.Sim;
using Game.Sim.FromConfig;

namespace Game.Server.Battles;

/// <summary>
/// The one way in which a unit of a player becomes a unit of a fight: stages, rooms and the Arena, attack and defense. Make
/// works out the numbers once, at the start. ToSim is the same few lines that the app has: README.md.
/// </summary>
public sealed class Fighters(IUnitNumbers units, IItemNumbers items)
{
    /// <param name="worn">What it wears. What others wear is left out by itself.</param>
    /// <param name="auto">Checked before with <see cref="Allows"/>. Null: as a new unit has it.</param>
    public BattleUnit Make(GameConfig config, BoxUnit unit, IEnumerable<OwnedItem> worn, BattleAuto? auto, int playerSlot, int unitSlot)
    {
        var (growth, owned) = units.Of(config, unit);
        var (stats, workshop) = (growth.StatsOf(owned.Kind, owned.State), items.Of(config));
        var (hp, atk, def) = ((long)stats.Hp, (long)stats.Atk, (long)stats.Def);
        var slots = new string?[config.Tables.UnitTable.FindById(unit.Unit).Slots.Count];
        var abilities = new BattleItem?[slots.Length];
        foreach (var item in worn.Where(item => item.Worn?.Unit == unit.Id))
        {
            var worth = workshop.NumbersOf(item.Kind, item.State);
            (hp, atk, def) = (hp + worth.Stats.Hp, atk + worth.Stats.Atk, def + worth.Stats.Def);
            slots[item.Worn!.Slot] = item.Kind;
            abilities[item.Worn.Slot] = new() { StrengthBp = worth.StrengthBp, PowerBp = worth.PowerBp, CooldownMs = worth.CooldownMs };
        }
        return new()
        {
            Id = unit.Id,
            Unit = unit.Unit,
            Tier = (int)unit.State.Tier,
            MaxHealth = hp,
            Attack = atk,
            Defense = def,
            Items = slots,
            Worn = abilities,
            PlayerSlot = playerSlot,
            UnitSlot = unitSlot,
            Luck = unit.State.Luck,
            Auto = auto,
        };
    }

    /// <summary>The app does exactly this with the units of a BattleInfo.</summary>
    public static PlayerUnit ToSim(BattleUnit unit) => new()
    {
        UnitId = unit.Unit,
        Tier = (Tier)unit.Tier,
        MaxHealth = unit.MaxHealth,
        Attack = unit.Attack,
        Defense = unit.Defense,
        Equipment = unit.Items,
        Worn = [.. unit.Worn.Select(item => item is null ? null : new ItemPower(item.StrengthBp, item.PowerBp, item.CooldownMs))],
        PlayerSlot = unit.PlayerSlot,
        UnitSlot = unit.UnitSlot,
        Auto = unit.Auto is { } auto ? ToSim(auto) : new(),
    };

    /// <summary>May a player send these settings? Any part of them can be missing.</summary>
    public static bool Allows(GameConfig config, BattleAuto? auto)
    {
        if (auto is null) return true;
        var setup = ToSim(auto);
        return AutoCheck.Find(RulesFromConfig.Make(config).Auto, setup) == AutoProblem.None
            && setup.Rules.All(rule => config.Combat.Auto.Conditions.Any(offered => AutoFromConfig.ConditionOf(offered) == rule.Condition));
    }

    private static AutoSetup ToSim(BattleAuto auto) => new()
    {
        Modes = auto.Modes is null ? null! : [.. auto.Modes.Select(mode => (AutoMode)mode)],
        Arts = (Sim.AutoArts?)auto.Arts,
        Rules = auto.Rules is null ? null! : [.. auto.Rules.Select(rule => rule is null ? null! : new AutoRule { Condition = (Sim.AutoCondition)rule.Condition, Value = rule.Value, Action = (ActionSlot)rule.Action })],
    };
}
