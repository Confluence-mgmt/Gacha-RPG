namespace Game.Sim
{
    /// <summary>
    /// A hit whose moment came in this tick, on one target, or the <see cref="ActionConfig.Effects"/> of an action. Lives only
    /// from step 5 to step 6.
    /// </summary>
    public readonly struct PendingHit
    {
        /// <summary>HitIndex of an entry that stands for the effects of the action and not for a hit.</summary>
        public const int EffectsOfAction = -1;

        public PendingHit(int source, int target, ActionConfig action, int hitIndex, int actionSerial, int ally = ActionState.NoTarget)
        {
            Source = source;
            Target = target;
            Ally = ally;
            Action = action;
            HitIndex = hitIndex;
            ActionSerial = actionSerial;
        }

        public int Source { get; }
        public int Target { get; }

        /// <summary>The ally that a player chose for the effects on one ally, or ActionState.NoTarget.</summary>
        public int Ally { get; }
        public ActionConfig Action { get; }
        public int HitIndex { get; }
        public int ActionSerial { get; }
        public bool IsEffects => HitIndex == EffectsOfAction;

        /// <summary>Not for an entry with IsEffects.</summary>
        public HitConfig Hit => Action.Hits[HitIndex];
    }

    /// <summary>A hit that did damage in this tick. Lives only from step 6 to step 7, where the gauge drops orbs for it.</summary>
    public readonly struct LandedHit
    {
        public LandedHit(int source, int target, int actionSerial, long rateBp, bool targetWasBroken)
        {
            Source = source;
            Target = target;
            ActionSerial = actionSerial;
            RateBp = rateBp;
            TargetWasBroken = targetWasBroken;
        }

        public int Source { get; }

        /// <summary>Who took it, after cover.</summary>
        public int Target { get; }

        /// <summary>The same for all hits of one use of an action.</summary>
        public int ActionSerial { get; }
        public long RateBp { get; }

        /// <summary>Before this hit. The hit that breaks a boss still counts as a hit on an unbroken one.</summary>
        public bool TargetWasBroken { get; }
    }
}
