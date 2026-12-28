namespace Game.Sim
{
    /// <summary>Numbers of the battle as a whole.</summary>
    public sealed record FlowRules
    {
        /// <summary>The battle is lost when it lasts this long. 0: no limit. A Continue starts the time anew.</summary>
        public int TimeLimitTicks { get; init; }

        /// <summary>Are the skills of the players full at the start of every wave?</summary>
        public bool SkillsReadyAtWaveStart { get; init; }

        /// <summary>Does a skill stop a basic attack in the middle? False: it waits for the end of it.</summary>
        public bool SkillCancelsBasic { get; init; }

        /// <summary>Health of every unit after a Continue, as a share of the most it can have.</summary>
        public int ContinueHealBp { get; init; }
        public bool ContinueFailsBonusGoals { get; init; }

        /// <summary>
        /// Arts Chain: Arts of another player that begin at most this long after the last ones that counted are one link more.
        /// The chain is off while this or <see cref="ArtsChainStepBp"/> is 0.
        /// </summary>
        public int ArtsChainTicks { get; init; }

        /// <summary>What each link adds to the damage, and the most that all of them add.</summary>
        public int ArtsChainStepBp { get; init; }
        public int ArtsChainMaxBp { get; init; }

        /// <summary>So much faster the cooldown of an item can run at most, whatever adds up: 10,000 is twice as fast. 0: always at the usual speed.</summary>
        public int ItemSpeedUpMaxBp { get; init; }
    }
}
