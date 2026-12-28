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

        /// <summary>The slot can be used from this tick on.</summary>
        public int ReadyAt(ActionSlot slot) => _readyAt[(int)slot];
        public void SetReadyAt(ActionSlot slot, int tick, int aheadBp = 0)
        {
            _readyAt[(int)slot] = tick;
            _aheadBp[(int)slot] = aheadBp;
        }

        /// <summary>The part of a tick, in basis points, that a faster cooldown is ahead of ReadyAt. A whole tick is taken off ReadyAt.</summary>
        public int AheadBp(ActionSlot slot) => _aheadBp[(int)slot];

        /// <summary>ItemsReady has come for this unit in this fight.</summary>
        public bool ItemsWereReadied;

        public void AddTo(ref StateHasher hash)
        {
            hash.Add((int)Phase);
            hash.Add((int)Slot);
            hash.Add(Target);
            hash.Add(Ally);
            hash.Add(StartTick);
            hash.Add(Serial);
            hash.Add(NextHit, ArtsChainBp);
            hash.Add(EffectsDone ? 1 : 0, InStance ? 1 : 0);
            foreach (int tick in _readyAt) hash.Add(tick);
            // Only where it says something, so that every fight from before it was there keeps its hash.
            for (int slot = 0; slot < Slots; slot++)
                if (_aheadBp[slot] != 0) hash.Add(Slots + slot, _aheadBp[slot]);
            if (ItemsWereReadied) hash.Add(ItemsWereReadied);
        }
    }
}
