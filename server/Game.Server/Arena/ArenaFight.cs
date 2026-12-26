using Game.Config;
using Game.Contracts;
using Game.Server.Battles;
using Game.Sim;
using Game.Sim.FromConfig;

namespace Game.Server.Arena;

/// <summary>
/// A fight of the Arena for the sim: the attackers as the players, the saved team as one wave of enemies. The app does exactly
/// the same (README.md), and StartHash proves it.
/// </summary>
/// <remarks>
/// The sim plays auto rules, and drops orbs, only for the players. An enemy has its basic attack and four slots for skills, and
/// uses what is ready. So a defender's skill stays where it is, and its Arts and items go into the other three. Arts still cost
/// their gauge. Its Auto says which Arts, and nothing else of it counts.
/// </remarks>
public static class ArenaFight
{
    private static readonly ActionSlot[] Free = [ActionSlot.EnemySkill2, ActionSlot.EnemySkill3, ActionSlot.EnemySkill4];

    public static Beginning Begin(GameConfig config, IEnumerable<BattleUnit> attackers, IEnumerable<BattleUnit> defenders, int damageBp, int healingBp, ulong seed)
    {
        var rules = RulesFromConfig.Make(config);
        // Any stage: only the units of the players are taken from it.
        var stage = config.Tables.StageTable.All[0].Id;
        // The factor of the content is for all damage of hits. Damage over time does not go through it, so its strength is less.
        var content = Part(config.Combat.Damage.ContentBp, damageBp);
        UnitSetup[] mine = [.. Side(attackers).Select(unit => unit with { ContentBp = content, Auto = unit.Auto with { Modes = [.. unit.Auto.Modes.Select(InTheArena)] } })];
        UnitSetup[] theirs = [.. Side(defenders).Select(unit => Defender(rules, unit) with { ContentBp = content })];
        return new(rules with
        {
            Status = rules.Status with
            {
                HealingBp = healingBp,
                Effects = [.. rules.Status.Effects.Select(effect => effect with
                {
                    MaxHealthPerSecondBp = Part(effect.MaxHealthPerSecondBp, damageBp),
                    CasterAttackPerSecondBp = Part(effect.CasterAttackPerSecondBp, damageBp),
                    BossCasterAttackPerSecondBp = Part(effect.BossCasterAttackPerSecondBp, damageBp),
                })],
            },
            // So that a bonus for Arts also counts for those that a defender has in another slot. No enemy has anything else in it.
            Damage = rules.Damage with { ArtsDamageUpSlots = [.. rules.Damage.ArtsDamageUpSlots, Free[0]] },
        }, new() { Players = mine, Waves = [new() { Enemies = theirs }] }, seed);

        IEnumerable<UnitSetup> Side(IEnumerable<BattleUnit> team) => SetupFromConfig.Make(config, stage, [.. team.Select(Fighters.ToSim)]).Players;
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

    /// <summary>
    /// Ruling R64. No unit of a player is a boss for the sim, so whoever left "Boss only" as it comes would never use Arts or
    /// items here. The settings are full by now: SetupFromConfig puts those of a new unit where there are none.
    /// </summary>
    private static AutoMode InTheArena(AutoMode mode) => mode == AutoMode.BossOnly ? AutoMode.On : mode;

    /// <summary>One item of three has no slot left: the last one that it wears.</summary>
    private static UnitSetup Defender(BattleConfig rules, UnitSetup unit)
    {
        ActionConfig[] all = unit.Unit.Actions;
        var moved = all.Where(action => action.Slot is >= ActionSlot.Equip1 and <= ActionSlot.Equip3).OrderBy(action => action.Slot).AsEnumerable();
        if (ArtsOf(rules, unit) is { } arts) moved = moved.Prepend(arts);
        return unit with
        {
            Unit = unit.Unit with
            {
                Actions = [.. all.Where(action => action.Slot is ActionSlot.Basic or ActionSlot.Skill), .. moved.Zip(Free, (action, slot) => action with { Slot = slot })],
            },
            StartX = rules.Movement.FieldWidthMilli - unit.StartX,
            PlayerSlot = 0,
            UnitSlot = 0,
            Auto = new(),
        };
    }

    /// <summary>As the auto mode of the sim chooses: the ones that were set, else the next lower ones that the unit has and can pay, else the next higher.</summary>
    private static ActionConfig? ArtsOf(BattleConfig rules, UnitSetup unit)
    {
        var chosen = ActionSlot.Arts + (int)(unit.Auto.Arts ?? rules.Auto.NewUnitArts);
        var most = unit.Unit.Tier switch { UnitTier.Ascended => rules.Gauge.MaxAscendedMilli, UnitTier.Awakened => rules.Gauge.MaxAwakenedMilli, _ => rules.Gauge.MaxMilli };
        ActionConfig[] can = [.. unit.Unit.Actions.Where(action => action.Slot is >= ActionSlot.Arts and <= ActionSlot.SuperArts && action.GaugeCostMilli <= most)];
        return can.Where(action => action.Slot <= chosen).MaxBy(action => action.Slot) ?? can.MinBy(action => action.Slot);
    }

    private static int Part(int whole, int bp) => (int)((long)whole * bp / ArenaRules.Whole);
}
