using System;

namespace Game.Sim
{
    /// <summary>
    /// Everything that runs on a unit for a while. The list StatusState.Running is the truth; the mask, the barrier, the taunt
    /// and the stats are made from it again after each change.
    /// </summary>
    public sealed class StatusModule : BattleModule, IStatus
    {
        /// <summary>
        /// What enemies of an earlier wave gave without an end is over: their passives left with them. An ailment that stays until
        /// it is cleansed is no passive, and stays.
        /// </summary>
        public override void OnWaveStart(BattleContext ctx)
        {
            foreach (UnitState unit in ctx.State.Units)
                if (unit.Present && EndAll(ctx, unit, EndReason.GiverLeft)) Refresh(ctx, unit);
        }

        public override void OnDeath(BattleContext ctx, UnitState unit)
        {
            EndAll(ctx, unit, EndReason.Fall);
            Refresh(ctx, unit);

            // Nobody stands before the covered ones any more. A cover that lasts for ever works again when the defender is back.
            foreach (UnitState other in ctx.State.Units)
            {
                RefList<RunningEffect> list = other.Status.Running;
                for (int i = 0; i < list.Count;)
                {
                    if (list[i].Effect.Kind == EffectKind.Cover && list[i].Source == unit.Index && !list[i].IsForever) End(ctx, other, i);
                    else i++;
                }
            }
        }

        public override void OnRevive(BattleContext ctx, UnitState unit) => Refresh(ctx, unit);

        // ---- Giving

        public void Apply(BattleContext ctx, UnitState source, UnitState target, EffectConfig effect)
        {
            if (!target.Targetable) return;
            switch (effect.Kind)
            {
                case EffectKind.Ailment: GiveAilment(ctx, source, target, effect); break;
                case EffectKind.StatBuff:
                case EffectKind.Taunt: Start(ctx, target, NewRun(ctx, source, effect, effect.DurationTicks)); break;
                case EffectKind.Cover:
                    if (source != target && source.Side == target.Side) Start(ctx, target, NewRun(ctx, source, effect, effect.DurationTicks));
                    break;
                case EffectKind.Barrier: GiveBarrier(ctx, source, target, effect); break;
                case EffectKind.Heal: GiveHeal(ctx, source, target, effect); break;
                case EffectKind.Drain:
                    RunningEffect drain = NewRun(ctx, source, effect, effect.DurationTicks);
                    drain.Amount = AmountOf(ctx, source, target, effect);
                    if (drain.Amount > 0) Start(ctx, target, drain);
                    break;
                case EffectKind.Cleanse:
                    EndAll(ctx, target, EndReason.Cleanse);
                    Refresh(ctx, target);
                    break;
            }
        }

        private static void GiveAilment(BattleContext ctx, UnitState source, UnitState target, EffectConfig effect)
        {
            StatusKind kind = effect.StatusKind;
            StatusRules rules = ctx.Config.Status;
            StatusSpec spec = rules.Of(kind);
            RunningEffect run = NewRun(ctx, source, effect, effect.DurationTicks > 0 ? effect.DurationTicks : spec.DurationTicks);
            run.Level = Math.Max(1, effect.Level);
            run.Amount = DamagePerSecond(ctx, spec, source, target);

            bool bossRule = target.Config.IsBoss && Array.IndexOf(rules.BossResists, kind) >= 0;
            long chance = effect.ChanceBp + source.Stats[StatKind.StatusChanceUp];
            if (spec.UnitsCanResist) chance -= target.Stats[StatKinds.Resist(kind)];
            if (bossRule) chance = Math.Min(chance, SimInfo.FullBp) - target.Status.StunResistBp(kind, ctx.Tick);
            if (chance < SimInfo.FullBp && !ctx.Rng.Status.Chance(chance))
            {
                ctx.Emit(EventOf(BattleEventType.StatusResisted, target, run));
                return;
            }

            if (bossRule) target.Status.RaiseStunResist(kind, ctx.Tick, rules);
            Start(ctx, target, run);
        }

        private static void GiveBarrier(BattleContext ctx, UnitState source, UnitState target, EffectConfig effect)
        {
            RunningEffect run = NewRun(ctx, source, effect, effect.DurationTicks);
            run.Amount = run.Left = AmountOf(ctx, source, target, effect);
            if (run.Amount > 0) Start(ctx, target, run);
        }

        /// <summary>At once, or with a duration: this much each second.</summary>
        private static void GiveHeal(BattleContext ctx, UnitState source, UnitState target, EffectConfig effect)
        {
            RunningEffect run = NewRun(ctx, source, effect, effect.DurationTicks);
            run.Amount = Share(AmountOf(ctx, source, target, effect), SimInfo.FullBp + source.Stats[StatKind.HealingUp]);
            run.Amount = Share(run.Amount, ctx.Config.Status.HealingBp);
            if (run.Amount <= 0) return;
            if (effect.DurationTicks > 0) Start(ctx, target, run);
            else Heal(ctx, target, run);
        }

        private static RunningEffect NewRun(BattleContext ctx, UnitState source, EffectConfig effect, int duration) => new RunningEffect
        {
            Effect = effect,
            Source = source.Index,
            StartTick = ctx.Tick,
            Until = Ticks.After(ctx.Tick, duration),
            Length = duration,
            Off = IsOff(source, effect),
            Amount = effect.MostAtHealthBp > 0 ? ConditionFlow.Grown(source, effect) : 0,
        };

        private static bool IsOff(UnitState giver, EffectConfig effect) => ConditionFlow.IsWhile(effect) && !ConditionFlow.HoldsFor(effect.OnlyIf!, giver);

        private static void Start(BattleContext ctx, UnitState target, RunningEffect run)
        {
            RefList<RunningEffect> list = target.Status.Running;
            int giver = run.Source;
            if (run.Effect.MaxStacks > 0 && OldestOfTooMany(list, run) is var oldest && oldest >= 0)
            {
                // Its seconds go on too, for the same reason as below.
                run.StartTick = list[oldest].StartTick;
                End(ctx, target, oldest);
            }

            // The seconds go on when one takes the place of another, now or later. With a new start every 29 ticks it would
            // never pay, and with a clock for each a change between two would lose or double a payment.
            for (int i = 0; i < list.Count; i++)
                if (!list[i].Waits && Replaces(run, list[i])) run.StartTick = list[i].StartTick;

            for (int i = 0; i < list.Count;)
            {
                RunningEffect old = list[i];
                if (!Replaces(run, old) || AreRivals(run, old))
                {
                    i++;
                }
                else if (IsState(old.Effect.Kind))
                {
                    Merge(ctx, old, ref run);
                    list.RemoveAt(i);
                }
                else
                {
                    End(ctx, target, i);
                }
            }

            list.Add(run);
            Elect(list, run);
            run.Source = giver;
            EmitStart(ctx, target, run);
            Refresh(ctx, target);
        }

        /// <summary>The place of the oldest layer if there is no room for one more, else -1. Two questions of one row are two things, and each has its own layers.
        /// A barrier that is used up is still there until step 8, and it is always the oldest.</summary>
        private static int OldestOfTooMany(RefList<RunningEffect> list, in RunningEffect added)
        {
            int oldest = -1, layers = 0;
            for (int i = 0; i < list.Count; i++)
            {
                if (!SameGroup(list[i].Effect, added.Effect) || !list[i].Effect.CanStack) continue;
                if (oldest < 0) oldest = i;
                layers++;
            }

            return layers >= added.Effect.MaxStacks ? oldest : -1;
        }

        /// <summary>Being hit by a shorter or weaker one again must not help: the longer time and the stronger damage stay.</summary>
        private static void Merge(BattleContext ctx, in RunningEffect old, ref RunningEffect run)
        {
            run.Level = NextLevel(ctx, old, run);
            run.Until = Math.Max(run.Until, old.Until);
            run.Length = run.IsForever ? SimInfo.Forever : run.Until - ctx.Tick;
            if (old.Amount <= run.Amount) return;
            run.Amount = old.Amount;
            run.Source = old.Source;
        }

        /// <summary>Bleed adds up to the highest level there is, whoever gave it (ruling R37). Others keep the higher one.</summary>
        private static int NextLevel(BattleContext ctx, in RunningEffect old, in RunningEffect added)
        {
            int highest = ctx.Config.Status.Of(added.Effect.StatusKind).DamageTakenByLevelBp.Length;
            return added.Effect.Kind == EffectKind.Ailment && highest > 0
                ? Math.Min(old.Level + added.Level, highest)
                : Math.Max(old.Level, added.Level);
        }

        /// <summary>A unit has it or not. The others have a strength, and there "newest replaces" is the rule.</summary>
        private static bool IsState(EffectKind kind) => kind == EffectKind.Ailment || kind == EffectKind.Cover || kind == EffectKind.Taunt;

        private static bool Replaces(in RunningEffect newer, in RunningEffect older)
        {
            EffectConfig a = newer.Effect, b = older.Effect;
            if (a.Kind != b.Kind) return false;
            return a.Kind switch
            {
                EffectKind.Ailment => a.StatusKind == b.StatusKind,
                EffectKind.Taunt => true,
                EffectKind.Cover => newer.Source == older.Source,
                // An effect may raise two stats with one group, so the stat counts too.
                _ => !b.CanStack && SameGroup(a, b),
            };
        }

        /// <summary>One that grows is of another group than one that does not: at full health it is worth nothing, and would take the place of one that is.</summary>
        private static bool SameGroup(EffectConfig a, EffectConfig b) =>
            a.Kind == b.Kind && a.StackGroup == b.StackGroup && a.StatKind == b.StatKind && Grows(a) == Grows(b) && Equals(a.OnlyIf, b.OnlyIf);

        private static bool Grows(EffectConfig effect) => effect.MostAtHealthBp > 0;

        /// <summary>
        /// One without an end against a timed one: neither replaces the other. The larger one counts and the other waits (ruling
        /// R39), or a 5% skill would switch off a 30% passive. The same for two givers who are asked about themselves: the newer one may be
        /// off, or worth less, while the older one is not.
        /// </summary>
        private static bool AreRivals(in RunningEffect a, in RunningEffect b) =>
            !IsState(a.Effect.Kind) && (a.IsForever != b.IsForever || (a.Source != b.Source && (Grows(a.Effect) || ConditionFlow.IsWhile(a.Effect))));

        /// <summary>
        /// Decides again who counts and who waits among the rivals of this one. Asked when one comes, ends or is used up, and not
        /// on every hit: a barrier that counts goes on until it is empty. No clock moves here: Start gave all of a group the same.
        /// </summary>
        private static void Elect(RefList<RunningEffect> list, in RunningEffect changed)
        {
            if (IsState(changed.Effect.Kind)) return;
            for (int i = 0; i < list.Count; i++)
            {
                ref RunningEffect one = ref list[i];
                if (!SameGroup(one.Effect, changed.Effect) || IsUsedUp(one)) continue;
                bool waits = false;
                for (int j = 0; j < list.Count; j++)
                {
                    if (!AreRivals(one, list[j]) || IsUsedUp(list[j]) || one.Off || list[j].Off || !Replaces(list[Math.Max(i, j)], list[Math.Min(i, j)])) continue;
                    // Equal: the newer one.
                    waits |= j > i ? ValueOf(list[j]) >= ValueOf(one) : ValueOf(list[j]) > ValueOf(one);
                }

                one.Waits = waits;
            }
        }

        private static long ValueOf(in RunningEffect run) => run.Effect.Kind switch
        {
            EffectKind.StatBuff => run.BonusBp,
            EffectKind.Barrier => run.Left,
            _ => run.Amount,
        };

        private static bool IsUsedUp(in RunningEffect run) => run.Effect.Kind == EffectKind.Barrier && run.Left <= 0;

        // ---- Time

        public void AdvanceStatusTimers(BattleContext ctx)
        {
            // One look at each effect in a tick. The second one, for what may be over or has to be asked, only for those units that have any of it.
            int tick = ctx.Tick;
            long asks = 0;
            foreach (UnitState unit in ctx.State.Units)
            {
                RefList<RunningEffect> list = unit.Status.Running;
                bool ends = false, stands = unit.Targetable;
                int count = list.Count;
                RunningEffect[] running = list.Items; // paying adds and removes nothing
                // Who is at 0 health falls in step 10, and OnDeath ends what has to end.
                for (int i = 0; i < count && stands; i++)
                {
                    ref RunningEffect run = ref running[i];
                    EffectConfig effect = run.Effect;
                    EffectKind kind = effect.Kind;
                    ends |= run.Until <= tick || effect.Stage > 0 || (kind == EffectKind.Barrier && run.Left <= 0);
                    if (kind == EffectKind.StatBuff)
                    {
                        if (CanChange(effect)) asks |= Bit(unit);
                        continue;
                    }

                    if (run.Waits || !Ticks.PaysSecond(tick, run.StartTick, run.Until)) continue;
                    // It may use up a barrier that stands before it in the list.
                    Pay(ctx, unit, run);
                    ends = true;
                    stands = unit.Targetable;
                }

                if (!stands) asks |= Bit(unit);
                else if (ends && EndAll(ctx, unit, EndReason.Over)) Refresh(ctx, unit);
            }

            if (asks == 0) return;
            foreach (UnitState unit in ctx.State.Units)
                if (unit.Present && (asks & Bit(unit)) != 0) AskAgain(ctx, unit);
        }

        /// <summary>Only these can be another one after a tick: a buff that asks about its giver, and one that grows. A question about the enemy is asked at the hit.</summary>
        private static bool CanChange(EffectConfig effect) => effect.MostAtHealthBp > 0 || (effect.OnlyIf != null && ConditionFlow.IsWhile(effect));

        /// <summary>Two units that are 64 apart share one. That costs a look and changes nothing.</summary>
        private static long Bit(UnitState unit) => 1L << unit.Index;

        /// <summary>
        /// The one moment in a tick when a buff that asks about its giver goes on or off, and one that grows with what its giver has lost changes. All health and all ailments of the tick are settled by
        /// then, and nothing here changes them, so it is the same for everybody, whatever the order of the units.
        /// </summary>
        private static void AskAgain(BattleContext ctx, UnitState unit)
        {
            RefList<RunningEffect> list = unit.Status.Running;
            bool changed = false;
            int count = list.Count;
            RunningEffect[] running = list.Items;
            for (int i = 0; i < count; i++)
            {
                ref RunningEffect run = ref running[i];
                if (!CanChange(run.Effect)) continue;
                bool grows = Grows(run.Effect);
                UnitState giver = ctx.State.Units[run.Source];
                bool off = IsOff(giver, run.Effect);
                long amount = grows ? ConditionFlow.Grown(giver, run.Effect) : run.Amount;
                if (off == run.Off && amount == run.Amount) continue;
                run.Off = off;
                run.Amount = amount;
                Elect(list, run);
                changed = true;
            }

            if (changed) Refresh(ctx, unit);
        }

        private static void Pay(BattleContext ctx, UnitState unit, RunningEffect run)
        {
            if (run.Effect.Kind == EffectKind.Heal) Heal(ctx, unit, run);
            if (run.Effect.Kind == EffectKind.Drain)
            {
                long paid = unit.LoseHealth(Math.Min(run.Amount, unit.Health - 1));
                ctx.Emit(new BattleEvent(BattleEventType.HealthSpent, run.Source, unit.Index) { Amount = paid });
            }

            if (run.Effect.Kind != EffectKind.Ailment || run.Amount <= 0 || !ctx.Modules.Break.AllowsDamage(ctx, unit, null)) return;
            long lost = unit.LoseHealth(Absorb(ctx, unit, run.Amount));
            ctx.Emit(new BattleEvent(BattleEventType.DamageOverTime, run.Source, unit.Index) { Kind = (int)run.Effect.StatusKind, Amount = lost });
        }

        private static void Heal(BattleContext ctx, UnitState unit, in RunningEffect run) => Heal(ctx, unit, run.Source, run.Amount);

        private static void Heal(BattleContext ctx, UnitState unit, int source, long full)
        {
            long amount = full;
            if (unit.Status.Has(StatusKind.Disease)) amount = Share(amount, ctx.Config.Status.Of(StatusKind.Disease).HealingReceivedBp);
            amount = Math.Max(0, Math.Min(amount, unit.MaxHealth - unit.Health));
            unit.Health += amount;
            ctx.Emit(new BattleEvent(BattleEventType.Healed, source, unit.Index) { Amount = amount, Extra = full });
        }

        /// <summary>Kept in parts of a point for the whole action, so many small hits give back as much as a large one, and the most is one for all of them.</summary>
        public void HealByDamage(BattleContext ctx, UnitState unit, long shareBp)
        {
            if (!unit.Targetable) return;
            long before = unit.Action.HealedByDamageBp, after = Math.Min(before + shareBp, unit.MaxHealth * ctx.Config.Status.HealByDamageMaxBp);
            unit.Action.HealedByDamageBp = after;
            long amount = Share((after / SimInfo.FullBp) - (before / SimInfo.FullBp), ctx.Config.Status.HealingBp);
            if (amount > 0) Heal(ctx, unit, unit.Index, amount);
        }

        // ---- Hits

        public bool RollMiss(BattleContext ctx, UnitState source) =>
            source.Status.Has(StatusKind.Blind) && ctx.Rng.Status.Chance(ctx.Config.Status.Of(StatusKind.Blind).MissBp);

        /// <summary>One step only: who covers a defender does not take what the defender takes for others.</summary>
        public UnitState RedirectHit(BattleContext ctx, UnitState target)
        {
            RefList<RunningEffect> list = target.Status.Running;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                if (list[i].Effect.Kind != EffectKind.Cover) continue;
                UnitState defender = ctx.State.Units[list[i].Source];
                if (defender.Targetable) return defender;
            }

            return target;
        }

        public long AbsorbWithBarrier(BattleContext ctx, UnitState target, long amount) => Absorb(ctx, target, amount);

        /// <summary>The oldest barrier first. An empty one stays in the list until step 8, so nothing is removed while others count.</summary>
        private static long Absorb(BattleContext ctx, UnitState target, long amount)
        {
            RefList<RunningEffect> list = target.Status.Running;
            long before = amount;
            for (int i = 0; i < list.Count && amount > 0; i++)
            {
                if (list[i].Effect.Kind != EffectKind.Barrier || list[i].Waits || IsUsedUp(list[i])) continue;
                long taken = Math.Min(amount, list[i].Left);
                list[i].Left -= taken;
                amount -= taken;
                if (!IsUsedUp(list[i])) continue;
                // One that waited may stand before this one, and takes the rest of the same hit.
                Elect(list, list[i]);
                i = -1;
            }

            if (amount == before) return amount;
            target.Status.Barrier = BarrierLeft(list);
            ctx.Emit(new BattleEvent(BattleEventType.BarrierAbsorbed, BattleEvent.NoUnit, target.Index)
            {
                Amount = before - amount,
                Extra = target.Status.Barrier,
            });
            return amount;
        }

        private static long BarrierLeft(RefList<RunningEffect> list)
        {
            long sum = 0;
            for (int i = 0; i < list.Count; i++)
                if (list[i].Effect.Kind == EffectKind.Barrier && !list[i].Waits) sum += list[i].Left;
            return sum;
        }

        // ---- Ending

        private enum EndReason { Over, Fall, Cleanse, GiverLeft }

        private static bool Ends(BattleContext ctx, in RunningEffect run, EndReason reason) => reason switch
        {
            EndReason.Fall => !run.IsForever || StanceFlow.IsOver(ctx, run.Effect, run.Source),
            EndReason.Cleanse => run.Effect.Kind == EffectKind.Ailment,
            EndReason.GiverLeft => run.IsForever && run.Effect.Kind != EffectKind.Ailment && !ctx.State.Units[run.Source].Present,
            _ => run.Until <= ctx.Tick || IsUsedUp(run) || StanceFlow.IsOver(ctx, run.Effect, run.Source),
        };

        /// <summary>The caller refreshes the unit afterwards.</summary>
        private static bool EndAll(BattleContext ctx, UnitState unit, EndReason reason)
        {
            RefList<RunningEffect> list = unit.Status.Running;
            int before = list.Count;
            for (int i = 0; i < list.Count;)
            {
                if (Ends(ctx, list[i], reason)) End(ctx, unit, i);
                else i++;
            }

            return list.Count < before;
        }

        private static void End(BattleContext ctx, UnitState unit, int index)
        {
            RunningEffect run = unit.Status.Running[index];
            unit.Status.Running.RemoveAt(index);
            if (!run.Waits) Elect(unit.Status.Running, run);
            switch (run.Effect.Kind)
            {
                case EffectKind.Ailment: ctx.Emit(EventOf(BattleEventType.StatusEnded, unit, run)); break;
                case EffectKind.StatBuff: ctx.Emit(EventOf(BattleEventType.BuffEnded, unit, run)); break;
                case EffectKind.Barrier: ctx.Emit(EventOf(BattleEventType.BarrierEnded, unit, run)); break;
                case EffectKind.Cover: ctx.Emit(EventOf(BattleEventType.CoverEnded, unit, run)); break;
                case EffectKind.Taunt: ctx.Emit(EventOf(BattleEventType.TauntEnded, unit, run)); break;
            }
        }

        private static void EmitStart(BattleContext ctx, UnitState unit, in RunningEffect run)
        {
            switch (run.Effect.Kind)
            {
                case EffectKind.Ailment: ctx.Emit(EventOf(BattleEventType.StatusLanded, unit, run)); break;
                case EffectKind.StatBuff: ctx.Emit(EventOf(BattleEventType.BuffStarted, unit, run)); break;
                case EffectKind.Barrier: ctx.Emit(EventOf(BattleEventType.BarrierStarted, unit, run)); break;
                case EffectKind.Cover: ctx.Emit(EventOf(BattleEventType.CoverStarted, unit, run)); break;
                case EffectKind.Taunt: ctx.Emit(EventOf(BattleEventType.TauntStarted, unit, run)); break;
            }
        }

        private static BattleEvent EventOf(BattleEventType type, UnitState unit, in RunningEffect run)
        {
            (int kind, long amount, long extra) = run.Effect.Kind switch
            {
                EffectKind.Ailment => ((int)run.Effect.StatusKind, (long)run.Length, (long)run.Level),
                EffectKind.StatBuff => ((int)run.Effect.StatKind, run.Effect.RateBp, run.Length),
                EffectKind.Barrier => (0, run.Amount, run.Length),
                _ => (0, run.Length, 0),
            };
            return new BattleEvent(type, run.Source, unit.Index) { Kind = kind, Amount = amount, Extra = extra };
        }

        // ---- What the others read

        private static void Refresh(BattleContext ctx, UnitState unit)
        {
            StatusState status = unit.Status;
            status.ActiveMask = 0;
            status.Barrier = 0;
            status.IsTaunting = false;
            status.Against = 0;
            for (int kind = 0; kind < StatKinds.Count; kind++) unit.Stats[(StatKind)kind] = 0;
            foreach (StatValue stat in unit.Config.BaseStats) unit.Stats[stat.Kind] += stat.Bp;
            if (!unit.Alive) return;

            status.Barrier = BarrierLeft(status.Running);
            for (int i = 0; i < status.Running.Count; i++)
            {
                RunningEffect run = status.Running[i];
                if (run.Waits || run.Off) continue;
                switch (run.Effect.Kind)
                {
                    case EffectKind.Ailment:
                        status.Set(run.Effect.StatusKind, true);
                        unit.Stats[StatKind.DamageTakenUp] += DamageTaken(ctx.Config.Status.Of(run.Effect.StatusKind), run.Level);
                        break;
                    case EffectKind.StatBuff when ConditionFlow.IsAgainst(run.Effect): status.Against |= StatsAgainst.Bit(run.Effect.StatKind); break;
                    case EffectKind.StatBuff: unit.Stats[run.Effect.StatKind] += run.BonusBp; break;
                    case EffectKind.Taunt: status.IsTaunting = true; break;
                }
            }
        }

        private static long DamageTaken(StatusSpec spec, int level)
        {
            int[] levels = spec.DamageTakenByLevelBp;
            return levels.Length == 0 ? 0 : levels[Math.Min(level, levels.Length) - 1];
        }

        // ---- Amounts

        /// <summary>0 for an effect that does no damage.</summary>
        private static long DamagePerSecond(BattleContext ctx, StatusSpec spec, UnitState source, UnitState target)
        {
            bool asBoss = target.Config.IsBoss && spec.BossCasterAttackPerSecondBp > 0;
            int healthBp = asBoss ? 0 : spec.MaxHealthPerSecondBp;
            int attackBp = asBoss ? spec.BossCasterAttackPerSecondBp : spec.CasterAttackPerSecondBp;
            if (healthBp == 0 && attackBp == 0) return 0;
            return Math.Max(ctx.Config.Damage.MinimumDamage, Share(target.MaxHealth, healthBp) + AttackShare(ctx, source, attackBp));
        }

        private static long AmountOf(BattleContext ctx, UnitState source, UnitState target, EffectConfig effect) => effect.Amount + effect.Basis switch
        {
            AmountBasis.SourceAttack => AttackShare(ctx, source, effect.RateBp),
            AmountBasis.TargetMaxHealth => Share(target.MaxHealth, effect.RateBp),
            AmountBasis.SourceMaxHealth => Share(source.MaxHealth, effect.RateBp),
            _ => 0,
        };

        private static long AttackShare(BattleContext ctx, UnitState source, long bp) =>
            Share(ctx.Modules.Damage.AttackPowerMilli(ctx, source), bp) / SimInfo.Milli;

        /// <summary>Rounded down. Split in two, so the product in between cannot run over.</summary>
        private static long Share(long whole, long bp) =>
            (whole / SimInfo.FullBp * bp) + (whole % SimInfo.FullBp * bp / SimInfo.FullBp);
    }
}
