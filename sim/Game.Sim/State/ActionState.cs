namespace Game.Sim
{
    public enum ActionPhase
    {
        /// <summary>Nothing. The unit follows its movement style.</summary>
        None,
        /// <summary>Chosen and paid. Movement brings the unit into reach; step 5 starts it when IMovement.InReach says so.</summary>
        Approaching,
        /// <summary>Running: the hits come at their ticks after StartTick.</summary>
        Performing,
    }

    /// <summary>What a unit is doing. Written by the flow only. Movement reads Phase and Target.</summary>
    public sealed class ActionState : IHashed
    {
        public const int Slots = (int)ActionSlot.EnemySkill4 + 1;
        public const int NoTarget = -1;

        private readonly int[] _readyAt = new int[Slots];
        private readonly int[] _aheadBp = new int[Slots];
        private readonly int[] _firstUse = new int[2 * Slots];

        public ActionPhase Phase;

        /// <summary>Which action. Means something only when Phase is not None.</summary>
        public ActionSlot Slot;

        /// <summary>It is the one that takes the place of another while the unit is in its state.</summary>
        public bool InStance;

        /// <summary>Index of the unit it is aimed at.</summary>
        public int Target = NoTarget;

        /// <summary>Index of the ally that the player chose for an item, or NoTarget.</summary>
        public int Ally = NoTarget;
        public int StartTick;

        /// <summary>The number of this action, the same in its events and hits.</summary>
        public int Serial;
        public int NextHit;
        public bool EffectsDone;

        /// <summary>What the Arts Chain adds to the damage of all its hits, in basis points. Fixed when it begins to perform.</summary>
        public int ArtsChainBp;

        /// <summary>A hit of this action was critical. Kept only for an action with an effect that asks for it.</summary>
        public bool WasCritical;

        /// <summary>
        /// The Serial of the use that counted as the first one of the action in this slot, or 0. The one that takes its place in the state has
        /// its own. Kept only for an effect that asks for it.
        /// </summary>
        public int FirstUse(ActionSlot slot, bool inStance) => _firstUse[(int)slot + (inStance ? Slots : 0)];
        public void SetFirstUse(ActionSlot slot, bool inStance, int serial) => _firstUse[(int)slot + (inStance ? Slots : 0)] = serial;

        /// <summary>The slot can be used from this tick on.</summary>
        public int ReadyAt(ActionSlot slot) => _readyAt[(int)slot];
        public void SetReadyAt(ActionSlot slot, int tick, int aheadBp = 0)
        {
            _readyAt[(int)slot] = tick;
            _aheadBp[(int)slot] = aheadBp;
        }

        /// <summary>Does any wait end in this very tick, but for that of the basic attack? In most ticks none does.</summary>
        internal bool IsAnyReadyIn(int tick)
        {
            int[] readyAt = _readyAt;
            for (int slot = (int)ActionSlot.Skill; slot < readyAt.Length; slot++)
                if (readyAt[slot] == tick) return true;
            return false;
        }

        /// <summary>It is busy with something that no other action takes the place of: whatever is asked now, the answer is ActionRefusal.Busy or another no.</summary>
        internal bool StopsAll => Phase != ActionPhase.None && Slot != ActionSlot.Basic;

        /// <summary>The part of a tick, in basis points, that a faster cooldown is ahead of ReadyAt. A whole tick is taken off ReadyAt.</summary>
        public int AheadBp(ActionSlot slot) => _aheadBp[(int)slot];

        /// <summary>What the damage of this action has been worth in health so far, in 1/10,000 of a point, up to the most of one action. See IStatus.HealByDamage.</summary>
        public long HealedByDamageBp;

        /// <summary>ItemsReady has come for this unit in this fight.</summary>
        public bool ItemsWereReadied;

        public void AddTo(ref StateHasher hash)
        {
            hash.AddEach((int)Phase, (int)Slot, Target, Ally);
            hash.Add(StartTick, WasCritical ? 1 : 0);
            hash.Add(Serial);
            hash.Add(NextHit, ArtsChainBp);
            hash.Add(EffectsDone ? 1 : 0, InStance ? 1 : 0);
            hash.AddEach(_readyAt);
            // Only where it says something, so that every fight from before it was there keeps its hash.
            int[] firstUse = _firstUse, aheadBp = _aheadBp;
            for (int slot = 0; slot < firstUse.Length; slot++)
                if (firstUse[slot] != 0) hash.Add(slot, firstUse[slot]);
            for (int slot = 0; slot < aheadBp.Length; slot++)
                if (aheadBp[slot] != 0) hash.Add(firstUse.Length + slot, aheadBp[slot]);
            if (ItemsWereReadied) hash.Add(ItemsWereReadied);
            // Under 0, as nothing else here is.
            if (HealedByDamageBp != 0) hash.Add(~HealedByDamageBp);
        }
    }
}
