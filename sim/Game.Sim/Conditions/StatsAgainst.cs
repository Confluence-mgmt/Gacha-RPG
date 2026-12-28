namespace Game.Sim
{
    /// <summary>
    /// The bonuses of a unit against one enemy: its sheet, the buffs that count only against some, if this is one of them, and what the action it
    /// strikes with brings for its own hits.
    /// </summary>
    public readonly struct StatsAgainst
    {
        private readonly UnitState _own;
        private readonly UnitState? _enemy;
        private readonly ActionConfig? _action;

        /// <param name="enemy">Null: against nobody in particular, so only the sheet.</param>
        public StatsAgainst(UnitState own, UnitState? enemy, ActionConfig? action = null)
        {
            _own = own;
            _enemy = enemy;
            _action = action != null && action.Bonuses.Length > 0 ? action : null;
        }

        public long this[StatKind kind]
        {
            get
            {
                long sum = _own.Stats[kind];
                if (_enemy == null) return sum;
                if ((_own.Status.Against & Bit(kind)) != 0) sum += Extra(_enemy, kind);
                return _action == null ? sum : sum + OfAction(_action, _enemy, kind);
            }
        }

        /// <summary>Two kinds that are 64 apart share one. That costs a look and changes nothing.</summary>
        internal static long Bit(StatKind kind) => 1L << (int)kind;

        private long Extra(UnitState enemy, StatKind kind)
        {
            RefList<RunningEffect> list = _own.Status.Running;
            long sum = 0;
            for (int i = 0; i < list.Count; i++)
            {
                ref RunningEffect run = ref list[i];
                if (run.Effect.StatKind == kind && !run.Waits && ConditionFlow.IsAgainst(run.Effect) && ConditionFlow.HoldsAgainst(run.Effect.OnlyIf!, enemy))
                    sum += run.BonusBp;
            }

            return sum;
        }

        private long OfAction(ActionConfig action, UnitState enemy, StatKind kind)
        {
            long sum = 0;
            foreach (EffectConfig bonus in action.Bonuses)
                if (bonus.StatKind == kind && bonus.Stage <= _own.Stance.Stage && EffectFlow.IsOfItsKind(_own, bonus)
                    && (bonus.OnlyIf == null || ConditionFlow.HoldsAgainst(bonus.OnlyIf, enemy))) sum += bonus.RateBp;
            return sum;
        }
    }
}
