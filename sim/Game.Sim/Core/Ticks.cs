namespace Game.Sim
{
    /// <summary>Counting time. Every module uses these for what runs for a while, so that all of them count alike.</summary>
    public static class Ticks
    {
        /// <summary>The tick this many ticks later. Forever stays Forever, and a sum never runs over.</summary>
        public static int After(int tick, int duration) => duration >= SimInfo.Forever - tick ? SimInfo.Forever : tick + duration;

        /// <summary>
        /// Does an effect that pays every second pay in this tick? It pays 30, 60, 90 ticks after its start, up to and
        /// including <paramref name="until"/>: 10 seconds pay exactly 10 times. So pay first, then end what is over.
        /// </summary>
        public static bool PaysSecond(int tick, int start, int until) =>
            tick > start && tick <= until && (tick - start) % SimInfo.TicksPerSecond == 0;
    }
}
