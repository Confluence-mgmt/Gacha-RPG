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
                if (!list[i].Effect.SurvivesDeath || StanceFlow.IsOver(ctx, list[i].Effect, list[i].Source)) End(ctx, unit, i);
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
                // Orbs are for teams of players, for the side that strikes. The hit of an enemy of a stage drops none, so nobody gains anything from being hit.
                if (!source.IsOfTeam) continue;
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
            UnitState? ally = RandomUnitOf(ctx, ctx.State.Units[hit.Source].Side);
            if (ally == null) return;
            long amount = WithBonus(ally, rules.OrbMilli);
            Change(ally, amount);
            ctx.Emit(new BattleEvent(BattleEventType.EtherDropped, hit.Target, ally.Index)
            {
                ActionSerial = hit.ActionSerial,
                Amount = amount,
            });
        }

        private static UnitState? RandomUnitOf(BattleContext ctx, Side side)
        {
            var (from, end) = ctx.State.PlacesOf(side);
            int count = 0;
            for (int i = from; i < end; i++)
                if (ctx.State.Units[i].Targetable) count++;
            if (count == 0) return null;
            int left = ctx.Rng.Ether.NextBelow(count);
            for (int i = from; ; i++)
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

        public void GiveBack(BattleContext ctx, UnitState unit, long amountMilli)
        {
            long added = Change(unit, amountMilli);
            if (added > 0) EmitChange(ctx, unit.Index, unit, added);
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
            added.Counts = holder < 0;
            list.Add(added);
            if (holder >= 0) Challenge(ctx, list, holder);
            ShowPerSecond(ctx, target);
        }

        public void GainPerSecond(BattleContext ctx)
        {
            foreach (UnitState unit in ctx.State.Units)
            {
                // Who is at 0 health falls in the next step, and OnDeath ends what has to end.
                if (!unit.Targetable) continue;
                RefList<Generator> list = unit.Gauge.Generators;
                if (list.Count == 0) continue; // whoever took the last one out has shown the 0

                for (int i = 0; i < list.Count; i++)
                {
                    ref Generator generator = ref list[i];
                    if (Works(ctx, unit, generator) && Ticks.PaysSecond(ctx.Tick, generator.StartTick, generator.Until))
                        Gain(ctx, ctx.State.Units[generator.Source], unit, generator.Effect.Amount);
                }

                for (int i = list.Count - 1; i >= 0; i--)
                {
                    if ((list[i].Until != SimInfo.Forever && list[i].Until <= ctx.Tick) || StanceFlow.IsOver(ctx, list[i].Effect, list[i].Source)) End(ctx, unit, i);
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

        /// <summary>The newest in the list against the winner of its category. If the winner loses its place, the best of all gets it.</summary>
        private static void Challenge(BattleContext ctx, RefList<Generator> list, int holder)
        {
            int newest = list.Count - 1;
            GaugeCategory category = list[newest].Effect.GaugeCategory;
            if (!Beats(ctx, list[newest], list[holder])) return;
            // A timed one that loses to a forever one that waits changes nothing.
            int forever = FindForever(ctx, list, category);
            if (forever >= 0 && forever != newest && !Beats(ctx, list[newest], list[forever])) return;
            list[holder].Counts = false;
            Elect(ctx, list, category, list[holder].StartTick);
        }

        /// <summary>
        /// Makes the best of a category its winner. What loses to a forever one by its rate is out (ruling R36), and of the timed
        /// ones that are left the largest total wins. The seconds of a category go on when the winner changes: with a clock for
        /// each, two units taking turns would lose or double pay.
        /// </summary>
        private static void Elect(BattleContext ctx, RefList<Generator> list, GaugeCategory category, int startTick)
        {
            int forever = FindForever(ctx, list, category);
            int best = -1;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].Effect.GaugeCategory != category || list[i].Effect.SurvivesDeath) continue;
                if (forever >= 0 && !WinsOver(ctx, list, i, forever)) continue;
                if (best < 0 || Beats(ctx, list[i], list[best])) best = i;
            }

            if (best < 0) best = forever;
            if (best < 0) return;
            list[best].Counts = true;
            list[best].StartTick = startTick;
        }

        /// <summary>The best of those that never end, or -1.</summary>
        private static int FindForever(BattleContext ctx, RefList<Generator> list, GaugeCategory category)
        {
            int best = -1;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].Effect.GaugeCategory != category || !list[i].Effect.SurvivesDeath) continue;
                if (best < 0 || Beats(ctx, list[i], list[best])) best = i;
            }

            return best;
        }

        private static bool WinsOver(BattleContext ctx, RefList<Generator> list, int one, int other) =>
            one > other ? Beats(ctx, list[one], list[other]) : !Beats(ctx, list[other], list[one]);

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
            if (ended.Counts && ended.Effect.GaugeCategory != GaugeCategory.Independent)
                Elect(ctx, list, ended.Effect.GaugeCategory, ended.StartTick);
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
