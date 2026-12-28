namespace Game.Sim
{
    /// <summary>
    /// The state that a unit brings itself into for a while, such as Kaeda's burning blade: one state, one clock, two stages. Written by
    /// the flow only (steps 6, 8 and 10).
    /// </summary>
    public sealed class StanceState : IHashed
    {
        /// <summary>The highest stage.</summary>
        public const int Most = 2;

        /// <summary>0: it is not in the state. The second stage has everything of the first.</summary>
        public int Stage;

        /// <summary>It ends in step 8 of this tick. 0 without a state. What is left of it: Until less the tick of now.</summary>
        public int Until;

        public void AddTo(ref StateHasher hash)
        {
            // Only where it says something, so that every fight from before it was there keeps its hash.
            if (Stage == 0 && Until == 0) return;
            hash.Add(Stage);
            hash.Add(Until);
        }
    }
}
