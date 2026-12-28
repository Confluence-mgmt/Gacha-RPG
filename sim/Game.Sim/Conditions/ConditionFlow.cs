namespace Game.Sim
{
    /// <summary>
    /// Answers the questions of <see cref="ConditionKind"/>, for effects and for auto play. It changes nothing but the two notes in
    /// ActionState, and only for an effect that asks for them.
    /// </summary>
    internal static class ConditionFlow
    {
        // ---- One word, one meaning: auto play asks here too

        public static bool IsUnder(UnitState unit, long shareBp) => unit.Health * SimInfo.FullBp < shareBp * unit.MaxHealth;

        /// <summary>One that has no levels is at level 1.</summary>
        public static bool HasStatus(UnitState unit, StatusKind kind, int level)
        {
            if (!unit.Status.Has(kind)) return false;
            if (level <= 1) return true;
            RefList<RunningEffect> list = unit.Status.Running;
            for (int i = 0; i < list.Count; i++)
                if (list[i].Effect.Kind == EffectKind.Ailment && list[i].Effect.StatusKind == kind && list[i].Level >= level) return true;
            return false;
        }

        // ---- When it comes

        /// <summary>Does it come to this unit now? One that takes its question with it always comes.</summary>
        /// <param name="aimedAt">Whom the action is aimed at, or who was hit.</param>
        public static bool Comes(UnitState source, UnitState target, UnitState aimedAt, EffectConfig effect)
        {
            if (!(effect.OnlyIf is { } condition) || IsWhile(effect) || IsAgainst(effect)) return true;
            UnitState enemy = target.Side != source.Side ? target : aimedAt;
            return AsksAboutEnemy(condition.Kind) ? enemy.Side != source.Side && HoldsAgainst(condition, enemy) : HoldsFor(condition, source);
        }

        /// <summary>It came, so this use is the first one of this action and stays it for the rest of its effects.</summary>
        public static void Came(UnitState source, EffectConfig effect)
        {
            if (effect.OnlyIf is { Kind: ConditionKind.FirstUse }) source.Action.SetFirstUse(source.Action.Slot, source.Action.InStance, source.Action.Serial);
        }

        /// <summary>It has to wait until all hits of the tick have landed: the last one may be the critical one.</summary>
        public static bool IsAfterHits(EffectConfig effect) => effect.OnlyIf is { Kind: ConditionKind.Critical };

        public static void NoteCritical(UnitState source, ActionConfig action)
        {
            if (source.Action.WasCritical) return;
            foreach (EffectConfig effect in action.Effects) source.Action.WasCritical |= IsAfterHits(effect);
            foreach (HitConfig hit in action.Hits)
                foreach (EffectConfig effect in hit.Effects) source.Action.WasCritical |= IsAfterHits(effect);
        }

        // ---- As long as it lasts

        /// <summary>A buff that counts only while the answer about its giver is yes: RunningEffect.Off.</summary>
        public static bool IsWhile(EffectConfig effect) =>
            effect.Kind == EffectKind.StatBuff && effect.OnlyIf is { Kind: ConditionKind.OwnHealthAtLeast or ConditionKind.OwnHealthUnder or ConditionKind.NoAilment };

        /// <summary>A buff for the own side that counts only against enemies for whom the answer is yes: <see cref="StatsAgainst"/>.</summary>
        public static bool IsAgainst(EffectConfig effect) =>
            effect.Kind == EffectKind.StatBuff && effect.OnlyIf is { } condition && AsksAboutEnemy(condition.Kind)
            && effect.Target != EffectTarget.HitTarget && effect.Target != EffectTarget.AllEnemies;

        /// <summary>
        /// How much a buff with MostAtHealthBp is worth now. Rounded down twice, so it never reaches RateBp too early. For one who has fallen: nothing, as every
        /// answer about himself is no.
        /// </summary>
        public static long Grown(UnitState giver, EffectConfig effect)
        {
            if (!giver.Targetable) return 0;
            long missingBp = (giver.MaxHealth - giver.Health) * SimInfo.FullBp / giver.MaxHealth, span = SimInfo.FullBp - effect.MostAtHealthBp;
            return missingBp >= span ? effect.RateBp : effect.RateBp * missingBp / span;
        }

        /// <summary>For one who has fallen the answers about his health and ailments are no. What his action did is done: hits of one tick are simultaneous.</summary>
        public static bool HoldsFor(EffectCondition condition, UnitState own) => condition.Kind switch
        {
            ConditionKind.OwnHealthAtLeast => own.Targetable && !IsUnder(own, condition.ShareBp),
            ConditionKind.OwnHealthUnder => own.Targetable && IsUnder(own, condition.ShareBp),
            ConditionKind.NoAilment => own.Targetable && !own.Status.HasAilment,
            ConditionKind.Critical => own.Action.WasCritical,
            ConditionKind.FirstUse => own.Action.FirstUse(own.Action.Slot, own.Action.InStance) is var first && (first == 0 || first == own.Action.Serial),
            _ => false,
        };

        public static bool HoldsAgainst(EffectCondition condition, UnitState enemy) => condition.Kind switch
        {
            ConditionKind.EnemyBroken => enemy.Break.IsBroken,
            ConditionKind.EnemyHealthUnder => IsUnder(enemy, condition.ShareBp),
            ConditionKind.EnemyHasStatus => HasStatus(enemy, condition.StatusKind, condition.Level),
            _ => false,
        };

        private static bool AsksAboutEnemy(ConditionKind kind) => kind >= ConditionKind.EnemyBroken && kind <= ConditionKind.EnemyHasStatus;
    }
}
