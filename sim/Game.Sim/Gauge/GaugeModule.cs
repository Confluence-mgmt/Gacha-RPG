using System;

namespace Game.Sim
{
    /// <summary>
    /// The Arts gauge. It fills from generators, yellow orbs and gifts, and from nothing else: not by itself, and not from
    /// being hit. GaugeGainUp of the unit that gains counts for all three.
    /// </summary>
    public sealed class GaugeModule : BattleModule, IGauge
    {
        public override void OnBattleStart(BattleContext ctx)
        {
            foreach (UnitState unit in ctx.State.Units) unit.Gauge.MaxMilli = MaxOf(ctx.Config.Gauge, unit.Config.Tier);
        }

        public override void OnDeath(BattleContext ctx, UnitState unit)
        {
            RefList<Generator> list = unit.Gauge.Generators;
            for (int i = list.Count - 1; i >= 0; i--)
                if (!list[i].Effect.SurvivesDeath) End(ctx, unit, i);
            ShowPerSecond(ctx, unit);
        }

        public override void OnRevive(BattleContext ctx, UnitState unit) => ShowPerSecond(ctx, unit);

        // ---- Orbs

        public void DropEther(BattleContext ctx)
        {
            GaugeRules rules = ctx.Config.Gauge;
            if (rules.PowerPerOrbBp <= 0) return;
            for (int i = 0; i < ctx.LandedHits.Count; i++)
            {
                LandedHit hit = ctx.LandedHits[i];
                UnitState source = ctx.State.Units[hit.Source];
                // Orbs are for the players. An enemy's hit drops none, so a player gains nothing from being hit either.
                if (source.Side != Side.Players) continue;
                if (hit.TargetWasBroken && !rules.BrokenTargetsDrop) continue;
                CountPower(ctx, rules, source.Gauge, hit);
            }
        }

        private static void CountPower(BattleContext ctx, GaugeRules rules, GaugeState gauge, in LandedHit hit)
        {
            if (gauge.OrbSerial != hit.ActionSerial)
            {
                gauge.OrbSerial = hit.ActionSerial;
                gauge.OrbsDropped = 0;
            }

            if (gauge.OrbsDropped >= rules.MaxOrbsPerAction) return;
            gauge.OrbPowerBp += hit.RateBp;
            while (gauge.OrbPowerBp >= rules.PowerPerOrbBp && gauge.OrbsDropped < rules.MaxOrbsPerAction)
            {
                gauge.OrbPowerBp -= rules.PowerPerOrbBp;
                gauge.OrbsDropped++;
                DropOrb(ctx, rules, hit);
            }

            // Power above the limit of one action is lost. Kept, it would drop its orbs with the next actions.
            if (gauge.OrbsDropped >= rules.MaxOrbsPerAction) gauge.OrbPowerBp = 0;
        }

        private static void DropOrb(BattleContext ctx, GaugeRules rules, in LandedHit hit)
        {
            UnitState? ally = RandomPlayerUnit(ctx);
            if (ally == null) return;
            long amount = WithBonus(ally, rules.OrbMilli);
            Change(ally, amount);
            ctx.Emit(new BattleEvent(BattleEventType.EtherDropped, hit.Target, ally.Index)
            {
                ActionSerial = hit.ActionSerial,
                Amount = amount,
            });
        }

        private static UnitState? RandomPlayerUnit(BattleContext ctx)
        {
            int count = 0;
            for (int i = 0; i < ctx.State.PlayerCount; i++)
                if (ctx.State.Units[i].Targetable) count++;
            if (count == 0) return null;
            int left = ctx.Rng.Ether.NextBelow(count);
            for (int i = 0; ; i++)
                if (ctx.State.Units[i].Targetable && left-- == 0) return ctx.State.Units[i];
        }

        // ---- Gifts and costs

        public void Gain(BattleContext ctx, UnitState source, UnitState target, long amountMilli)
        {
            if (!target.Targetable || amountMilli <= 0) return;
            long gained = Change(target, WithBonus(target, amountMilli));
            if (gained > 0) EmitChange(ctx, source.Index, target, gained);
        }

        public bool TrySpend(BattleContext ctx, UnitState unit, long amountMilli)
        {
            if (unit.Gauge.Milli < amountMilli) return false;
            if (amountMilli <= 0) return true;
            unit.Gauge.Milli -= amountMilli;
            EmitChange(ctx, unit.Index, unit, -amountMilli);
            return true;
        }

        // ---- Generators

        public void AddGenerator(BattleContext ctx, UnitState source, UnitState target, EffectConfig effect)
        {
            RefList<Generator> list = target.Gauge.Generators;
            var added = new Generator
            {
                Effect = effect,
                Source = source.Index,
                StartTick = ctx.Tick,
                Until = Ticks.After(ctx.Tick, effect.DurationTicks),
            };

            int old = FindRunning(list, source, effect);
            if (old >= 0)
            {
                // Refreshed. With a new start every 29 ticks it would never pay, so the old start stays.
                added.StartTick = list[old].StartTick;
                list.RemoveAt(old);
            }
            else
            {
                ctx.Emit(EventOf(BattleEventType.GeneratorStarted, target, added));
            }

            int holder = FindHolder(list, effect.GaugeCategory);
            added.Counts = holder < 0 || Beats(ctx, added, list[holder]);
            if (added.Counts && holder >= 0)
            {
                // The seconds of a category go on when the winner changes. Two units taking turns would else lose or double pay.
                added.StartTick = list[holder].StartTick;
                list[holder].Counts = false;
            }

            list.Add(added);
            ShowPerSecond(ctx, target);
        }

        public void GainPerSecond(BattleContext ctx)
        {
            foreach (UnitState unit in ctx.State.Units)
            {
                // Who is at 0 health falls in the next step, and OnDeath ends what has to end.
                if (!unit.Targetable) continue;
                RefList<Generator> list = unit.Gauge.Generators;
                for (int i = 0; i < list.Count; i++)
                {
                    ref Generator generator = ref list[i];
                    if (Works(ctx, unit, generator) && Ticks.PaysSecond(ctx.Tick, generator.StartTick, generator.Until))
                        Gain(ctx, ctx.State.Units[generator.Source], unit, generator.Effect.Amount);
                }

                for (int i = list.Count - 1; i >= 0; i--)
                {
                    if (list[i].Until != SimInfo.Forever && list[i].Until <= ctx.Tick) End(ctx, unit, i);
                }

                ShowPerSecond(ctx, unit);
            }
        }

        /// <summary>The same effect from the same unit. Independent ones always add, so they are never refreshed.</summary>
        private static int FindRunning(RefList<Generator> list, UnitState source, EffectConfig effect)
        {
            if (effect.GaugeCategory == GaugeCategory.Independent) return -1;
            for (int i = 0; i < list.Count; i++)
                if (list[i].Source == source.Index && list[i].Effect.Id == effect.Id && list[i].Effect.GaugeCategory == effect.GaugeCategory)
                    return i;
            return -1;
        }

        /// <summary>
        /// Does the later one win against the earlier one? It does when it gives as much or more in total. Against one that never
        /// ends the gain per second decides (ruling R36), or a weak passive would switch off every skill.
        /// Asked when one arrives or ends, not on every tick: that would drop a strong one shortly before its end.
        /// </summary>
        private static bool Beats(BattleContext ctx, in Generator later, in Generator earlier) =>
            later.Effect.SurvivesDeath || earlier.Effect.SurvivesDeath
                ? later.Effect.Amount >= earlier.Effect.Amount
                : TotalLeft(ctx, later) >= TotalLeft(ctx, earlier);

        /// <summary>The one that counts in a category, or -1. Always -1 for Independent, where each one counts.</summary>
        private static int FindHolder(RefList<Generator> list, GaugeCategory category)
        {
            if (category == GaugeCategory.Independent) return -1;
            for (int i = 0; i < list.Count; i++)
                if (list[i].Counts && list[i].Effect.GaugeCategory == category) return i;
            return -1;
        }

        /// <summary>The winner of a category has ended. The best of those that waited takes over, on the same clock.</summary>
        private static void TakeOver(BattleContext ctx, RefList<Generator> list, in Generator ended)
        {
            // The best of each sort first, then those two. All in one go could turn in a circle: total, rate, rate.
            int timed = FindBest(ctx, list, ended.Effect.GaugeCategory, false);
            int forever = FindBest(ctx, list, ended.Effect.GaugeCategory, true);
            int best = Math.Max(timed, forever);
            int other = Math.Min(timed, forever);
            if (best < 0) return;
            if (other >= 0 && !Beats(ctx, list[best], list[other])) best = other;
            list[best].Counts = true;
            list[best].StartTick = ended.StartTick;
        }

        private static int FindBest(BattleContext ctx, RefList<Generator> list, GaugeCategory category, bool forever)
        {
            int best = -1;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].Effect.GaugeCategory != category || list[i].Effect.SurvivesDeath != forever) continue;
                if (best < 0 || Beats(ctx, list[i], list[best])) best = i;
            }

            return best;
        }

        /// <summary>Amount per second times the time left, in ticks.</summary>
        private static long TotalLeft(BattleContext ctx, in Generator generator) =>
            generator.Effect.Amount * (generator.Until - ctx.Tick);

        private static bool Works(BattleContext ctx, UnitState unit, in Generator generator) =>
            generator.Counts && unit.Targetable && generator.Effect.GaugeCategory switch
            {
                GaugeCategory.Hp50 => unit.Health * SimInfo.FullBp >= unit.MaxHealth * ctx.Config.Gauge.Hp50ThresholdBp,
                GaugeCategory.NoAilment => !unit.Status.HasAilment,
                _ => true,
            };

        private static void ShowPerSecond(BattleContext ctx, UnitState unit)
        {
            RefList<Generator> list = unit.Gauge.Generators;
            long sum = 0;
            for (int i = 0; i < list.Count; i++)
                if (Works(ctx, unit, list[i])) sum += WithBonus(unit, list[i].Effect.Amount);
            unit.Gauge.PerSecondMilli = sum;
        }

        private static void End(BattleContext ctx, UnitState unit, int index)
        {
            RefList<Generator> list = unit.Gauge.Generators;
            Generator ended = list[index];
            ctx.Emit(EventOf(BattleEventType.GeneratorEnded, unit, ended));
            list.RemoveAt(index);
            if (ended.Counts && ended.Effect.GaugeCategory != GaugeCategory.Independent) TakeOver(ctx, list, ended);
        }

        private static BattleEvent EventOf(BattleEventType type, UnitState unit, in Generator generator) =>
            new BattleEvent(type, generator.Source, unit.Index)
            {
                Kind = (int)generator.Effect.GaugeCategory,
                Amount = generator.Effect.Amount,
            };

        // ---- Small things

        private static long MaxOf(GaugeRules rules, UnitTier tier) => tier switch
        {
            UnitTier.Ascended => rules.MaxAscendedMilli,
            UnitTier.Awakened => rules.MaxAwakenedMilli,
            _ => rules.MaxMilli,
        };

        private static long WithBonus(UnitState unit, long amount) =>
            amount * (SimInfo.FullBp + unit.Stats[StatKind.GaugeGainUp]) / SimInfo.FullBp;

        /// <summary>Adds up to the most the unit can hold. Returns what was really added.</summary>
        private static long Change(UnitState unit, long amount)
        {
            long added = Math.Max(0, Math.Min(amount, unit.Gauge.MaxMilli - unit.Gauge.Milli));
            unit.Gauge.Milli += added;
            return added;
        }

        private static void EmitChange(BattleContext ctx, int cause, UnitState unit, long change) =>
            ctx.Emit(new BattleEvent(BattleEventType.GaugeChanged, cause, unit.Index) { Amount = change, Extra = unit.Gauge.Milli });
    }
}
