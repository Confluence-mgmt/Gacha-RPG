namespace Game.Sim
{
    /// <summary>
    /// What an effect can ask for. The words that auto play has too mean the same there. "Own" is the unit whose ability it is, never whoever
    /// gets the effect. "Enemy" is the one it is about: whoever is hit, and for an effect on the own side whoever the action is aimed at.
    /// </summary>
    public enum ConditionKind
    {
        /// <summary>ShareBp. Exactly that much holds here, and does not hold in the next one.</summary>
        OwnHealthAtLeast,
        OwnHealthUnder,
        /// <summary>No ailment on the unit itself. The gauge category of this name asks whoever gets the gauge.</summary>
        NoAilment,
        EnemyBroken,
        /// <summary>ShareBp.</summary>
        EnemyHealthUnder,
        /// <summary>StatusKind, at Level or above.</summary>
        EnemyHasStatus,
        /// <summary>A hit of this action so far was critical, whoever took it. Asked after all hits of the tick.</summary>
        Critical,
        /// <summary>The first use of this action in the fight that comes to its effects. The one that takes its place in the state is another action. One that was stopped before was none.</summary>
        FirstUse,
    }

    /// <summary>
    /// "Only if" of an effect. It is asked when the effect comes, with one exception: a stat buff takes a question about oneself with it for its
    /// whole time, and one for the own side also a question about the enemy. Then it counts while, or against whom, the answer is yes.
    /// </summary>
    public sealed record EffectCondition : IHashed
    {
        public ConditionKind Kind { get; init; }

        /// <summary>A share of the most health.</summary>
        public int ShareBp { get; init; }
        public StatusKind StatusKind { get; init; }
        public int Level { get; init; }

        public void AddTo(ref StateHasher hash)
        {
            // One step for all four, because a running effect adds it in every tick. Kinds and statuses are fewer than 32.
            hash.Add((int)Kind + (32 * (int)StatusKind) + (1_024 * Level), ShareBp);
        }
    }
}
