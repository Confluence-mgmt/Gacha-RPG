namespace Game.Sim
{
    /// <summary>A hit whose moment came in this tick, on one target. Lives only from step 5 to step 6.</summary>
    public readonly struct PendingHit
    {
        public PendingHit(int source, int target, ActionConfig action, int hitIndex, int actionSerial)
        {
            Source = source;
            Target = target;
            Action = action;
            HitIndex = hitIndex;
            ActionSerial = actionSerial;
        }

        public int Source { get; }
        public int Target { get; }
        public ActionConfig Action { get; }
        public int HitIndex { get; }
        public int ActionSerial { get; }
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
