namespace Game.Sim
{
    /// <summary>Where units are and what an attack covers. Folder Movement.</summary>
    public interface IMovement : IBattleModule, IMovementStep
    {
        /// <summary>
        /// The nearest Targetable unit of the other side, a taunting one first. Null when nobody is left. An action that strikes
        /// more than one is aimed as if nobody taunted (ruling R22).
        /// </summary>
        UnitState? PickTarget(BattleContext ctx, UnitState unit, ActionConfig? action = null);

        /// <summary>May the unit start this action on this target from where it stands?</summary>
        bool InReach(BattleContext ctx, UnitState unit, UnitState target, ActionConfig action);

        /// <summary>
        /// Adds the Index of every Targetable unit of the other side that the area covers, in index order, each once.
        /// <paramref name="target"/> is where the action is aimed. The list is not emptied first.
        /// </summary>
        void CollectTargets(BattleContext ctx, UnitState source, UnitState target, AreaSpec area, RefList<int> result);

        /// <summary>Pushes a unit away from the source.</summary>
        void Push(BattleContext ctx, UnitState source, UnitState target, long distanceMilli);
    }
}
