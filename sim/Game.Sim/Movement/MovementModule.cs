namespace Game.Sim
{
    // PLACEHOLDER until T-012: everybody stands still, everything is in reach, every area hits only the target.
    public sealed class MovementModule : BattleModule, IMovement
    {
        public override void OnBattleStart(BattleContext ctx)
        {
            foreach (UnitState unit in ctx.State.Units)
            {
                unit.Movement.X = unit.Movement.HomeX = unit.Setup.StartX;
                unit.Movement.Y = unit.Movement.HomeY = unit.Setup.StartY;
            }
        }

        public void MoveUnits(BattleContext ctx) { }

        public UnitState? PickTarget(BattleContext ctx, UnitState unit)
        {
            foreach (UnitState other in ctx.State.Units)
                if (other.Targetable && other.Side != unit.Side) return other;
            return null;
        }

        public bool InReach(BattleContext ctx, UnitState unit, UnitState target, ActionConfig action) => true;

        public void CollectTargets(BattleContext ctx, UnitState source, UnitState target, AreaSpec area, RefList<int> result) =>
            result.Add(target.Index);

        public void Push(BattleContext ctx, UnitState source, UnitState target, long distanceMilli) { }
    }
}
