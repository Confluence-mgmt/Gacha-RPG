using Game.BattleView;
using Game.Sim;

namespace Game.Motion
{
    /// <summary>
    /// Did an ability bring anything about besides damage? The sim has no word for that, so its events and its state after the tick are compared with
    /// the effects of the ability, by kind and by who gets them. What cannot be told apart that way is refused in words before the fight (<see cref="Fault"/>).
    /// </summary>
    internal sealed class Gifts
    {
        private readonly Fight _fight;

        /// <summary>The ailment of each unit that lasts longest, as it was after the tick before.</summary>
        private readonly (int Kind, int Until)[] _ails;

        public Gifts(Fight fight)
        {
            _fight = fight;
            _ails = new (int, int)[fight.Figures.Count];
            Remember();
        }

        /// <summary>Why nobody could say whether this ability brought something, or null.</summary>
        /// <param name="last">The tick of its last hit, or the one at which one without hits gives.</param>
        public static string? Fault(ActionConfig action, int last)
        {
            var (brings, heals, breaks, toWeakest) = (0, 0, false, false);
            foreach (var hit in action.Hits) breaks |= hit.AtTick == last && hit.BreakDamage > 0;
            if (action.Effects.Length > 0 && action.EffectsAtTick != last) return Late(action.EffectsAtTick);
            foreach (var effect in action.Effects)
                if (Look(effect) is { } fault) return fault;
            foreach (var hit in action.Hits)
                foreach (var effect in hit.Effects)
                    if ((hit.AtTick != last ? Late(hit.AtTick) : Look(effect)) is { } fault) return fault;
            if (brings == 0) return "an effect 'gives', and in the config the ability brings nothing besides damage";
            return toWeakest && heals > 1 ? Cannot("two heals at once, one of them for the weakest") : null;

            string? Look(EffectConfig effect)
            {
                if (effect.Kind == EffectKind.SpendHealth || effect.Kind == EffectKind.Drain) return null; // what it costs is no gift
                brings++;
                var isHeal = effect.Kind == EffectKind.Heal;
                var isAtOnce = effect.Kind == EffectKind.GaugeGift || (isHeal && effect.DurationTicks == 0);
                if (isHeal && isAtOnce)
                {
                    heals++;
                    toWeakest |= effect.Target == EffectTarget.LowestHealthAlly;
                }
                if (effect.Kind == EffectKind.ItemsReady) return Cannot("items that are ready again");
                if (effect.Kind == EffectKind.CooldownCut) return Cannot("a shorter cooldown");
                if (breaks && (effect.Kind == EffectKind.BreakDamage || effect.Kind == EffectKind.BreakBarCut)) return Cannot("break damage beside that of the hit");
                if (effect.Kind == EffectKind.GaugeGift && effect.Target == EffectTarget.LowestHealthAlly) return Cannot("gauge for the weakest");
                if ((isHeal || effect.Kind == EffectKind.GaugePerSecond) && effect.DurationTicks == SimInfo.Forever) return Cannot("something each second without an end");
                return isAtOnce && effect.ChanceBp < SimInfo.FullBp ? Cannot("a heal or gauge that comes only sometimes") : null;
            }

            string Late(int tick) => $"an effect 'gives' at the last hit or the moment of 'gives' (R92), tick {last}, and the sim brings it at tick {tick}";
            static string Cannot(string what) => $"an effect 'gives', and the ability brings {what}: the fight does not tell whether that came";
        }

        /// <summary>After each tick: who still has an ailment.</summary>
        public void Remember()
        {
            var units = _fight.State.Units;
            for (var i = 0; i < _ails.Length; i++)
            {
                _ails[i] = (0, 0);
                var running = units[i].Status.Running;
                for (var k = 0; k < running.Count; k++)
                    if (running[k].Effect.Kind == EffectKind.Ailment && running[k].Until > _ails[i].Until) _ails[i] = ((int)running[k].Effect.StatusKind, running[k].Until);
            }
        }

        /// <summary>In the tick in which this ability gives.</summary>
        public bool Came(UnitState source, ActionConfig action)
        {
            foreach (var effect in action.Effects)
                if (Came(source, effect)) return true;
            foreach (var hit in action.Hits)
                foreach (var effect in hit.Effects)
                    if (Came(source, effect)) return true;
            return false;
        }

        private bool Came(UnitState source, EffectConfig effect)
        {
            var units = _fight.State.Units;
            if (effect.Kind == EffectKind.GaugePerSecond || (effect.Kind == EffectKind.Heal && effect.DurationTicks > 0))
            {
                // Such a heal has no event when it begins, and gauge none when it is lengthened.
                foreach (var unit in units)
                    if (IsFor(source, effect, unit) && Runs(source, effect, unit)) return true;
                return false;
            }
            var events = _fight.Events;
            for (var i = 0; i < events.Count; i++)
            {
                var what = events[i];
                if (what.Type == BattleEventType.WaveCleared) return false; // from here on it is what a new battle brings with it
                if (what.Target >= 0 && IsFor(source, effect, units[what.Target]) && Tells(source, effect, i)) return true;
            }
            return false;
        }

        private bool Runs(UnitState source, EffectConfig effect, UnitState unit)
        {
            var until = Ticks.After(_fight.State.Tick, effect.DurationTicks);
            var (running, generators) = (unit.Status.Running, unit.Gauge.Generators);
            for (var i = 0; i < running.Count; i++)
                if (running[i].Effect.Id == effect.Id && running[i].Source == source.Index && running[i].Until == until) return true;
            for (var i = 0; i < generators.Count; i++)
                if (generators[i].Effect.Id == effect.Id && generators[i].Source == source.Index && generators[i].Until == until) return true;
            return false;
        }

        private bool Tells(UnitState source, EffectConfig effect, int at)
        {
            var what = _fight.Events[at];
            switch (effect.Kind)
            {
                // These two do not say who did it.
                case EffectKind.Revive: return what.Type == BattleEventType.UnitRevived;
                case EffectKind.Cleanse:
                    // Not one that was over by itself, and not all that ends when somebody falls.
                    var ail = _ails[what.Target];
                    return what.Type == BattleEventType.StatusEnded && what.Kind == ail.Kind && ail.Until > _fight.State.Tick && _fight.State.Units[what.Target].Alive;
            }
            if (what.Source != source.Index) return false;
            switch (effect.Kind)
            {
                case EffectKind.Ailment: return what.Type == BattleEventType.StatusLanded && what.Kind == (int)effect.StatusKind;
                case EffectKind.StatBuff: return what.Type == BattleEventType.BuffStarted && what.Kind == (int)effect.StatKind && what.Amount == effect.RateBp && what.Extra == effect.DurationTicks;
                case EffectKind.Barrier: return what.Type == BattleEventType.BarrierStarted && what.Extra == effect.DurationTicks;
                case EffectKind.Cover: return what.Type == BattleEventType.CoverStarted;
                case EffectKind.Taunt: return what.Type == BattleEventType.TauntStarted;
                case EffectKind.Push: return what.Type == BattleEventType.Pushed;
                case EffectKind.BreakDamage:
                case EffectKind.BreakBarCut: return what.Type == BattleEventType.BreakDamaged;
                // A full gauge takes nothing, and then nothing from his gauge per second either. So where any came, his gift came.
                case EffectKind.GaugeGift: return what.Type == BattleEventType.GaugeChanged && what.Amount > 0;
                case EffectKind.Heal: return what.Type == BattleEventType.Healed && what.Amount > 0 && IsFirst(at, effect.Target == EffectTarget.LowestHealthAlly);
                default: return false;
            }
        }

        /// <summary>The heal of an ability comes before what he gave earlier and what pays each second, and it is told even when it healed nothing.</summary>
        private bool IsFirst(int at, bool ofAll)
        {
            var events = _fight.Events;
            for (var i = 0; i < at; i++)
                if (events[i].Type == BattleEventType.Healed && events[i].Source == events[at].Source && (ofAll || events[i].Target == events[at].Target)) return false;
            return true;
        }

        private static bool IsFor(UnitState source, EffectConfig effect, UnitState unit)
        {
            if (effect.OnlyElement is { } element && unit.Config.Element != element) return false;
            if (effect.OnlyRace is { } race && unit.Config.Race != race) return false;
            var isFriend = unit.Side == source.Side;
            switch (effect.Target)
            {
                case EffectTarget.Self: return unit == source;
                case EffectTarget.OtherAllies: return isFriend && unit != source;
                case EffectTarget.HitTarget:
                case EffectTarget.AllEnemies: return !isFriend;
                default: return isFriend;
            }
        }
    }
}
