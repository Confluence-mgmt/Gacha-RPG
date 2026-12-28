namespace Game.Sim
{
    /// <summary>The bonuses of a unit against one enemy: its sheet, and the buffs that count only against some, if this is one of them.</summary>
    public readonly struct StatsAgainst
    {
        private readonly UnitState _own;
        private readonly UnitState? _enemy;

        /// <param name="enemy">Null: against nobody in particular, so only the sheet.</param>
        public StatsAgainst(UnitState own, UnitState? enemy)
        {
            _own = own;
            _enemy = enemy;
        }

        public long this[StatKind kind] => _enemy == null || (_own.Status.Against & Bit(kind)) == 0 ? _own.Stats[kind] : _own.Stats[kind] + Extra(_enemy, kind);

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
                    sum += run.Effect.RateBp;
            }

            return sum;
        }
    }
}
