using Game.Config;
using Game.Sim;
using AutoArtsOf = Game.Config.AutoArts;

namespace Game.Balance;

/// <summary>Who holds the phone.</summary>
public enum Style
{
    /// <summary>Every slot On, all the time. For information.</summary>
    Auto,
    /// <summary>Plays by hand and well, but with the eyes and the hand of a person.</summary>
    Careful,
    /// <summary>A normal player on auto, who has never opened the settings: they are those of a new unit in the config.</summary>
    NewUnits,
}

/// <summary>
/// The good player. Looks three times a second and gives each unit one order. It knows the kits only through what they do, so it
/// plays every team: heals when somebody needs it, protects when the big attack is announced, stuns to stop it, saves break
/// values while the boss is Broken, and holds Arts for a moment when the boss is about to break.
/// </summary>
/// <param name="ailments">Of the fight: how long one lasts that does not say it.</param>
/// <param name="plans">What each hero saves gauge for. Null: the dearest button there is gauge for, which is nearly always the cheapest.</param>
public sealed class CarefulPlayer(GameConfig config, BattleSetup setup, IReadOnlyList<Plan>? plans = null, Sim.StatusRules? ailments = null)
{
    private const int LooksEvery = 10;
    /// <summary>Under this share of the break bar it waits with the Arts, for the +25% of a Broken boss.</summary>
    private const int NearlyBrokenBp = 1_000;
    private const int HealUnderBp = 6_000;
    /// <summary>Before awakening nobody saves gauge for anything dearer, so there is no reason to wait longer: under 60% too many teams were too late.</summary>
    private const int HealEarlyUnderBp = 8_000;
    /// <summary>The Arts of a breaker start here (the upper half of combat.actions.arts.breakValue).</summary>
    private const int StrongBreak = 2_000;

    private static readonly InputAction[] Order = [InputAction.SuperArts, InputAction.TrueArts, InputAction.Arts, InputAction.Equip1, InputAction.Equip2, InputAction.Equip3, InputAction.Skill];

    private readonly PlanMemory[] _memory = [.. (plans ?? []).Select(plan => new PlanMemory(plan, ailments ?? new Sim.StatusRules()))];
    private readonly int _orbs = config.Bosses.OrbsToCast;
    private readonly bool _bossStage = setup.Waves[^1].Enemies.Any(e => e.Unit.IsBoss);

    public static AutoSetup Hands { get; } = new() { Modes = [AutoMode.Off, AutoMode.Off, AutoMode.Off, AutoMode.Off, AutoMode.Off] };

    /// <summary>
    /// What an awakened team saves for when nobody has looked for more: the button that auto play uses too, so that by hand and on auto differ in the hand and not
    /// in the button. Null: before that there is one kind of Arts and nothing to save for.
    /// </summary>
    public static IReadOnlyList<Plan>? UsualPlans(GameConfig config, BattleSetup setup)
    {
        var button = config.Combat.Auto.NewUnitArts switch { AutoArtsOf.TrueArts => InputAction.TrueArts, AutoArtsOf.SuperArts => InputAction.SuperArts, _ => InputAction.Arts };
        return button != InputAction.Arts && setup.Players.All(player => player.Unit.ActionIn(Plan.SlotOf(button)) != null) ? [.. setup.Players.Select(_ => Plan.One(button))] : null;
    }

    public void Look(BattleState state, List<BattleInput> inputs)
    {
        inputs.Clear();
        for (var i = 0; i < _memory.Length; i++) _memory[i].Saw(state.Units[i], state.Tick);
        if (state.Tick % LooksEvery != 0) return;
        var boss = state.Units.FirstOrDefault(u => u.Targetable && u.Side == Side.Enemies && u.Config.IsBoss);
        var lowest = state.Units.Take(state.PlayerCount).Where(u => u.Targetable).Select(u => u.Health * 10_000 / u.MaxHealth).DefaultIfEmpty(10_000).Min();
        // One of a kind is enough: two units do not heal or protect at the same moment.
        bool healed = false, protects = false, stunned = false;
        for (var i = 0; i < state.PlayerCount; i++)
        {
            var unit = state.Units[i];
            if (!unit.CanAct || (unit.Action.Phase != ActionPhase.None && unit.Action.Slot != ActionSlot.Basic)) continue;
            var memory = i < _memory.Length ? _memory[i] : null;
            var next = memory?.Next(unit, state.Tick);
            foreach (var input in Order)
            {
                var action = unit.ActionIn(ActionSlot.Skill + (int)input);
                if (action == null || state.Tick + 1 < unit.Action.ReadyAt(action.Slot) || unit.Gauge.Milli < action.GaugeCostMilli) continue;
                var does = What(action);
                var isArts = Plan.IsArts(input);
                var helps = does.Heals && !healed && lowest < HealUnderBp;
                // Without a plan an attack is an attack, whatever it brings besides: Dorrin's Arts protect and Pell's stun, and they are the most that those two do.
                var attacks = memory == null && isArts && action.Hits.Length > 0;
                // With a plan a button is for its turn. Somebody who is in need of a heal gets it out of turn.
                if (memory == null || !isArts || (input == next && memory.Plan.Careful && Waits(does))
                    ? !(attacks ? IsGood(action, boss) : Wants(does, action, boss, lowest, healed, protects, stunned, memory == null ? HealEarlyUnderBp : HealUnderBp))
                    : !helps && (input != next || !IsGood(action, boss) || (memory.Plan.ForBroken && boss is { Break: { BarMax: > 0, IsBroken: false } }))) continue;
                if (memory != null && action.GaugeCostMilli == 0 && IsWasted(action, boss)) continue;
                healed |= does.Heals;
                protects |= does.Protects;
                stunned |= does.Stuns;
                inputs.Add(new(state.Tick + 1, setup.Players[i].PlayerSlot, setup.Players[i].UnitSlot, input));
                break;
            }
        }
    }

    private bool Wants((bool Heals, bool Protects, bool Stuns) does, ActionConfig action, UnitState? boss, long lowest, bool healed, bool protects, bool stunned, int healUnderBp)
    {
        var broken = boss?.Break.IsBroken == true;
        var orbs = boss?.Break.Orbs ?? 0;
        // A stun late empties the most orbs.
        if (does.Stuns) return boss == null ? !_bossStage : !stunned && !broken && !boss.Status.IsStunned && orbs >= _orbs - 1;
        if (does.Heals) return !healed && lowest < healUnderBp;
        if (does.Protects) return !protects && (orbs >= _orbs || lowest < HealUnderBp / 2);
        return IsGood(action, boss);
    }

    /// <summary>A plan with such a button has two ways to use it.</summary>
    public static bool IsForAMoment(ActionConfig action) => Waits(What(action));

    private static bool Waits((bool Heals, bool Protects, bool Stuns) does) => does.Heals || does.Protects || does.Stuns;

    /// <summary>A blow that only hurts, on a boss that cannot be hurt now.</summary>
    private static bool IsWasted(ActionConfig action, UnitState? boss) => boss is { Config.Break.DamageOnlyWhileBroken: true, Break.IsBroken: false }
        && action.Effects.Length == 0 && action.Hits.All(h => h.BreakDamage == 0 && h.Effects.Length == 0);

    /// <summary>Is this a moment for damage?</summary>
    private static bool IsGood(ActionConfig action, UnitState? boss)
    {
        if (boss == null || boss.Break.IsBroken) return true;
        // Who breaks it goes first, the others wait for that.
        var breaks = action.Hits.Sum(h => (long)h.BreakDamage);
        return action.GaugeCostMilli == 0 || breaks >= boss.Break.Bar || breaks >= StrongBreak || boss.Break.Bar * 10_000 >= boss.Break.BarMax * NearlyBrokenBp;
    }

    private static (bool Heals, bool Protects, bool Stuns) What(ActionConfig action)
    {
        bool heals = false, protects = false, stuns = false;
        foreach (var effect in action.Effects.Concat(action.Hits.SelectMany(h => h.Effects)))
        {
            heals |= effect.Kind == Sim.EffectKind.Heal;
            protects |= effect.Kind is Sim.EffectKind.Barrier or Sim.EffectKind.Cover || (effect.Kind == Sim.EffectKind.StatBuff && effect.StatKind == StatKind.DamageTakenDown);
            stuns |= effect.Kind == Sim.EffectKind.Ailment && effect.StatusKind is Sim.StatusKind.Paralysis or Sim.StatusKind.Freeze or Sim.StatusKind.Faint;
        }

        return (heals, protects, stuns);
    }
}
