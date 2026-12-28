namespace Game.Sim
{
    /// <summary>What UnitConfig.ActionIn finds by searching, looked up once. A unit never changes its actions in a fight, so this is no state and in no hash.</summary>
    internal sealed class ActionTable
    {
        private readonly ActionConfig?[] _usual = new ActionConfig?[ActionState.Slots];
        private readonly ActionConfig?[] _inStance = new ActionConfig?[ActionState.Slots];

        public ActionTable(UnitConfig unit)
        {
            foreach (ActionConfig action in unit.Actions)
            {
                ActionConfig?[] table = action.InStance ? _inStance : _usual;
                table[(int)action.Slot] ??= action;
                foreach (EffectConfig effect in action.Effects) CanLight |= effect.Kind == EffectKind.Stance;
            }
        }

        /// <summary>One of them can bring the unit into its state. Most units have none.</summary>
        public bool CanLight { get; }

        public ActionConfig? In(ActionSlot slot, bool inStance = false) => inStance ? _inStance[(int)slot] : _usual[(int)slot];
    }
}
