using System;

namespace Game.Sim
{
    /// <summary>
    /// The damage formula of the spec, section 6.5. Whole numbers: attack in 1/1000, then one factor after the other in the
    /// printed order, rounded down after each; the Arts Chain of section 13.3 comes last. Another order gives other results and breaks every replay.
    /// </summary>
    public sealed class DamageModule : BattleModule, IDamage
    {
        public DamageResult Calculate(
            BattleContext ctx, UnitState source, UnitState target, ActionConfig action, HitConfig hit)
        {
            DamageRules rules = ctx.Config.Damage;
            HitFlags flags = RollCritical(ctx, source, target);
            bool critical = flags != HitFlags.None;
            long killer = source.Stats[StatKinds.Killer(target.Config.Race)];

            long damage = AttackMilli(rules, source, rules.KillerBucket == DamageBucket.Atk ? killer : 0);
            if (!critical || !rules.CriticalIgnoresDefense) damage = Times(damage, DefenseBp(rules, source, target));
            damage = Times(damage, hit.RateBp);
            damage = Times(damage, DealtBp(rules, source, action, rules.KillerBucket == DamageBucket.DamageDealt ? killer : 0));
            damage = Times(damage, TakenBp(target, action, rules.KillerBucket == DamageBucket.DamageTaken ? killer : 0));
            if (critical) damage = Times(damage, CriticalBp(rules, source, (flags & HitFlags.SuperCritical) != 0));
            damage = Times(damage, ElementBp(rules, action.Element, target.Config.Element, ref flags));
            if (target.Break.IsBroken)
            {
                flags |= HitFlags.TargetBroken;
                damage = Times(damage, rules.BrokenBp);
            }

            damage = Times(damage, source.Setup.ContentBp);
            damage = Times(damage, Bonus(source.Action.ArtsChainBp));
            return new DamageResult(Math.Max(rules.MinimumDamage, damage / SimInfo.Milli), flags);
        }

        public long AttackPowerMilli(BattleContext ctx, UnitState unit) => AttackMilli(ctx.Config.Damage, unit, 0);

        private static long AttackMilli(DamageRules rules, UnitState unit, long extraBp)
        {
            StatSheet stats = unit.Stats;
            long attack = Times(unit.Config.Attack, Bonus(stats[StatKind.AttackUp] - stats[StatKind.AttackDown] + extraBp));
            return attack <= 0 ? 0 : attack * rules.AttackScale * SimInfo.Milli / (rules.AttackHalf + attack);
        }

        /// <summary>The share that comes through the defense. Written as half / (half + D), so that 1,000 gives 8,333 and not 8,334.</summary>
        private static long DefenseBp(DamageRules rules, UnitState source, UnitState target)
        {
            StatSheet stats = target.Stats;
            long defense = Times(target.Config.Defense, Bonus(stats[StatKind.DefenseUp] - stats[StatKind.DefenseDown]));
            defense = Times(defense, Bonus(-source.Stats[StatKind.IgnoreDefense]));
            return defense <= 0 ? SimInfo.FullBp : (long)rules.DefenseHalf * SimInfo.FullBp / (rules.DefenseHalf + defense);
        }

        private static long DealtBp(DamageRules rules, UnitState source, ActionConfig action, long killer)
        {
            StatSheet stats = source.Stats;
            long sum = stats[StatKind.DamageUp] + stats[StatKinds.DamageUp(action.DamageType)]
                + stats[StatKinds.DamageUp(action.Element)] + killer;
            foreach (ActionSlot slot in rules.ArtsDamageUpSlots)
                if (slot == action.Slot) return Bonus(sum + stats[StatKind.ArtsDamageUp]);
            return Bonus(sum);
        }

        private static long TakenBp(UnitState target, ActionConfig action, long killer)
        {
            StatSheet stats = target.Stats;
            return Bonus(
                stats[StatKind.DamageTakenUp] - stats[StatKind.DamageTakenDown]
                + stats[StatKinds.ResistDown(action.DamageType)] - stats[StatKinds.ResistUp(action.DamageType)]
                + stats[StatKinds.ResistDown(action.Element)] - stats[StatKinds.ResistUp(action.Element)] + killer);
        }

        /// <summary>
        /// Draws exactly once for every hit, also when the chance is 0 or 100%, so a buff does not move the rolls that follow.
        /// A super critical hit carries both flags.
        /// </summary>
        private static HitFlags RollCritical(BattleContext ctx, UnitState source, UnitState target)
        {
            DamageRules rules = ctx.Config.Damage;
            long chance = source.Stats[StatKind.CriticalRate] - target.Stats[StatKind.CriticalResist];
            chance = Math.Min(rules.CriticalChanceMaxBp, Math.Max(rules.CriticalChanceMinBp, chance));
            if (!ctx.Rng.Crit.Chance(chance)) return HitFlags.None;
            return source.Stats[StatKind.SuperCritical] > 0 ? HitFlags.Critical | HitFlags.SuperCritical : HitFlags.Critical;
        }

        private static long CriticalBp(DamageRules rules, UnitState source, bool super)
        {
            long value = super ? rules.SuperCriticalBp : rules.CriticalBp;
            if (super && !rules.CriticalDamageUpOnSuper) return value;
            long bonus = source.Stats[StatKind.CriticalDamageUp];
            return rules.CriticalDamageUpAdds ? value + bonus : Times(value, Bonus(bonus));
        }

        private static long ElementBp(DamageRules rules, Element attack, Element target, ref HitFlags flags)
        {
            if (Beats(rules, attack, target))
            {
                flags |= HitFlags.ElementStrong;
                return rules.ElementAdvantageBp;
            }

            if (Beats(rules, target, attack))
            {
                flags |= HitFlags.ElementWeak;
                return rules.ElementDisadvantageBp;
            }

            return rules.ElementNeutralBp;
        }

        private static bool Beats(DamageRules rules, Element attacker, Element target)
        {
            foreach (ElementPair pair in rules.ElementBeats)
                if (pair.Attacker == attacker && pair.Target == target) return true;
            return false;
        }

        /// <summary>1 + the sum of a bucket. Never under 0: reductions over 100% take everything, they do not heal.</summary>
        private static long Bonus(long sumBp) => Math.Max(0, SimInfo.FullBp + sumBp);

        /// <summary>value x bp / 10,000, rounded down. Split in two, so the product in between cannot run over.</summary>
        private static long Times(long value, long bp) =>
            (value / SimInfo.FullBp * bp) + (value % SimInfo.FullBp * bp / SimInfo.FullBp);
    }
}
