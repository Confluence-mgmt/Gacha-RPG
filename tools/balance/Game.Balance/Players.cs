using Game.Config;
using Game.Sim;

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
public sealed class CarefulPlayer(GameConfig config, BattleSetup setup)
{
    private const int LooksEvery = 10;
    /// <summary>Under this share of the break bar it waits with the Arts, for the +25% of a Broken boss.</summary>
    private const int NearlyBrokenBp = 1_000;
    private const int HealUnderBp = 6_000;
    /// <summary>The Arts of a breaker start here (the upper half of combat.actions.arts.breakValue).</summary>
    private const int StrongBreak = 2_000;

    private static readonly InputAction[] Order = [InputAction.SuperArts, InputAction.TrueArts, InputAction.Arts, InputAction.Equip1, InputAction.Equip2, InputAction.Equip3, InputAction.Skill];

    private readonly int _orbs = config.Bosses.OrbsToCast;
    private readonly bool _bossStage = setup.Waves[^1].Enemies.Any(e => e.Unit.IsBoss);

    public static AutoSetup Hands { get; } = new() { Modes = [AutoMode.Off, AutoMode.Off, AutoMode.Off, AutoMode.Off, AutoMode.Off] };

    public void Look(BattleState state, List<BattleInput> inputs)
    {
        inputs.Clear();
        if (state.Tick % LooksEvery != 0) return;
        var boss = state.Units.FirstOrDefault(u => u.Targetable && u.Side == Side.Enemies && u.Config.IsBoss);
        var lowest = state.Units.Take(state.PlayerCount).Where(u => u.Targetable).Select(u => u.Health * 10_000 / u.MaxHealth).DefaultIfEmpty(10_000).Min();
        // One of a kind is enough: two units do not heal or protect at the same moment.
        bool healed = false, protects = false, stunned = false;
        for (var i = 0; i < state.PlayerCount; i++)
        {
            var unit = state.Units[i];
            if (!unit.CanAct || (unit.Action.Phase != ActionPhase.None && unit.Action.Slot != ActionSlot.Basic)) continue;
            foreach (var input in Order)
            {
                var action = unit.Config.ActionIn(ActionSlot.Skill + (int)input);
                if (action == null || state.Tick + 1 < unit.Action.ReadyAt(action.Slot) || unit.Gauge.Milli < action.GaugeCostMilli) continue;
                var does = What(action);
                if (!Wants(does, action, boss, lowest, healed, protects, stunned)) continue;
                healed |= does.Heals;
                protects |= does.Protects;
                stunned |= does.Stuns;
                inputs.Add(new(state.Tick + 1, setup.Players[i].PlayerSlot, setup.Players[i].UnitSlot, input));
                break;
            }
        }
    }

    private bool Wants((bool Heals, bool Protects, bool Stuns) does, ActionConfig action, UnitState? boss, long lowest, bool healed, bool protects, bool stunned)
    {
        var broken = boss?.Break.IsBroken == true;
        var orbs = boss?.Break.Orbs ?? 0;
        // A stun late empties the most orbs.
        if (does.Stuns) return boss == null ? !_bossStage : !stunned && !broken && !boss.Status.IsStunned && orbs >= _orbs - 1;
        if (does.Heals) return !healed && lowest < HealUnderBp;
        if (does.Protects) return !protects && (orbs >= _orbs || lowest < HealUnderBp / 2);
        if (boss == null || broken) return true;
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
