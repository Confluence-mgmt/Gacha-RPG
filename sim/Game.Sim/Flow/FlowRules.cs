namespace Game.Sim
{
    /// <summary>Numbers of the battle as a whole.</summary>
    public sealed record FlowRules
    {
        /// <summary>The battle is lost when it lasts this long. 0: no limit.</summary>
        public int TimeLimitTicks { get; init; }
    }
}
