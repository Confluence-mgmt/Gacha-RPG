namespace Game.Sim
{
    /// <summary>Why an action cannot start now, or an input was not taken.</summary>
    public enum ActionRefusal
    {
        None, NoSuchUnit, NoSuchAction, WrongTick, UnitDown, CannotAct, Sealed, Cursed, OnCooldown, NotEnoughGauge, Busy, BadValue,
    }

    public enum CancelReason { Replaced, CannotAct, NoTarget, Down }

    /// <summary>Starting and stopping actions. Part of the flow. Taps, auto play, enemies and bosses all use it.</summary>
    public interface IActions
    {
        /// <summary>Could it start now? Changes nothing.</summary>
        ActionRefusal Check(BattleContext ctx, UnitState unit, ActionSlot slot);

        /// <summary>
        /// Pays the cost and starts it. The target is replaced by the nearest one when it is null or gone. A running basic
        /// attack is cancelled.
        /// </summary>
        ActionRefusal TryStart(BattleContext ctx, UnitState unit, ActionSlot slot, UnitState? target = null);

        /// <summary>Stops what the unit is doing. Nothing happens when it does nothing.</summary>
        void Cancel(BattleContext ctx, UnitState unit, CancelReason reason);
    }

    /// <summary>Gives an effect to the units it is meant for, through the module that handles its kind. Part of the flow.</summary>
    public interface IEffects
    {
        /// <param name="hitTarget">Who was hit. For the effects of an action: who it is aimed at. For passives: the unit itself.</param>
        void Apply(BattleContext ctx, UnitState source, UnitState hitTarget, EffectConfig effect);
    }
}
