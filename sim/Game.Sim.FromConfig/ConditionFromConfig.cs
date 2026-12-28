using System;
using C = Game.Config;

namespace Game.Sim.FromConfig
{
    /// <summary>"onlyIf" of an entry in the effects of a skill. What could never hold, or would be asked at a moment that means nothing, is refused.</summary>
    internal static class ConditionFromConfig
    {
        /// <param name="of">The skill it stands in.</param>
        /// <param name="isPassive">One that is always there, so without a moment.</param>
        /// <param name="inThisAction">It counts for the hits of this very action.</param>
        public static EffectConfig Add(C.GameConfig config, C.AppliedEffect applied, C.Skill of, EffectConfig effect, bool isPassive, bool inThisAction)
        {
            if (!(applied.OnlyIf is { } row)) return effect;
            effect = effect with { OnlyIf = Make(config, row, of) };
            if (inThisAction && !IsAboutEnemy(effect.OnlyIf!.Kind)) throw Refused(of, applied.Effect + ": a bonus for this action can ask about the enemy only");
            if (WhyNot(effect, of, isPassive) is { } reason) throw Refused(of, applied.Effect + ": " + reason);
            return effect;
        }

        private static EffectCondition Make(C.GameConfig config, C.EffectCondition row, C.Skill of)
        {
            var kind = (ConditionKind)row.Is;
            bool health = kind == ConditionKind.OwnHealthAtLeast || kind == ConditionKind.OwnHealthUnder || kind == ConditionKind.EnemyHealthUnder;
            bool status = kind == ConditionKind.EnemyHasStatus;
            if (health != (row.HealthBp != null)) throw Refused(of, "\"healthBp\" belongs to a question about health, and to no other");
            if (status != (row.Status != null) || (!status && row.Level != null)) throw Refused(of, "\"status\" and \"level\" belong to \"enemy_has_status\", and to no other");
            int level = row.Level ?? (status ? 1 : 0);
            if (row.Status is { } asked && level > Highest(config, asked)) throw Refused(of, FormattableString.Invariant($"{asked} never gets to level {level}"));
            return new EffectCondition { Kind = kind, ShareBp = row.HealthBp ?? 0, StatusKind = (StatusKind)(row.Status ?? default), Level = level };
        }

        /// <summary>Only one with levels in status.json gets above the first.</summary>
        private static int Highest(C.GameConfig config, C.StatusKind status)
        {
            int levels = config.Tables.StatusEffectTable.FindById(status).DamageTakenByLevelBp?.Count ?? 0;
            return levels > 0 ? levels : 1;
        }

        private static bool IsAboutEnemy(ConditionKind kind) => kind == ConditionKind.EnemyBroken || kind == ConditionKind.EnemyHealthUnder || kind == ConditionKind.EnemyHasStatus;

        private static string? WhyNot(EffectConfig effect, C.Skill of, bool isPassive)
        {
            ConditionKind kind = effect.OnlyIf!.Kind;
            bool isAction = of.Kind != C.ActionKind.Passive, forOwnSide = effect.Target != EffectTarget.HitTarget && effect.Target != EffectTarget.AllEnemies;
            bool aboutEnemy = IsAboutEnemy(kind);
            if (effect.Kind == EffectKind.Revive) return "whoever calls back asks nothing, or auto play would wait for the wrong moment";
            if (effect.Kind == EffectKind.Stance || effect.Kind == EffectKind.StanceUp) return "a state asks nothing, or auto play would go for it when it does not come";
            if (of.When == C.PassiveMoment.SelfFell && !aboutEnemy) return "who fell answers no to everything about himself";
            if (!isAction && (kind == ConditionKind.Critical || kind == ConditionKind.FirstUse)) return "only an action is critical or used";
            if (kind == ConditionKind.Critical && ((of.PowerBp ?? 0) == 0 || of.Hits.Count == 0)) return "an action without damage is never critical";
            if (isPassive && effect.Kind != EffectKind.StatBuff) return "on a passive that is always there only a bonus can go on and off";
            if (!aboutEnemy) return null;
            if (isPassive && !forOwnSide) return "it would be asked once, at the start of the fight";
            if (!forOwnSide) return null;
            if (effect.Kind != EffectKind.StatBuff) return isAction ? null : "a moment is aimed at no enemy";
            return EffectFromConfig.IsOfAnAttacker(effect.StatKind) ? null : "a bonus against some enemies is one that makes hits stronger";
        }

        private static ConfigToSimException Refused(C.Skill of, string reason) => new ConfigToSimException("skill " + of.Id, reason);
    }
}
