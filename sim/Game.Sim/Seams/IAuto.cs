namespace Game.Sim
{
    /// <summary>Auto play. Folder Auto. Acts through ctx.Modules.Actions, the same door as a tap.</summary>
    public interface IAuto : IBattleModule, IAutoStep
    {
        /// <summary>A player changed a setting in the middle of the fight.</summary>
        void SetMode(BattleContext ctx, UnitState unit, AutoSlot slot, AutoMode mode);

        /// <summary>A player chose in the middle of the fight which of the Arts auto play uses.</summary>
        void SetArts(BattleContext ctx, UnitState unit, AutoArts arts);
    }
}
