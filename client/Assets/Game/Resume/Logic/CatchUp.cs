using Game.BattleOverlay;
using Game.BattleView;

namespace Game.Resume
{
    /// <summary>
    /// Plays the saved taps again, without a picture. The very fight that is played here goes on afterwards: each tick is worked out once, and
    /// at each mark its hash has to be the one that stood there.
    /// </summary>
    public static class CatchUp
    {
        /// <summary>At the first speed this is one tick.</summary>
        private const float OneTick = 1f / Game.Sim.SimInfo.TicksPerSecond;

        /// <param name="fight">At its start.</param>
        /// <returns>What each unit did so far. Null: this app does not come to the same fight.</returns>
        public static Tally? Play(Fight fight, SavedFight saved)
        {
            var tally = new Tally(fight);
            var next = 0;
            foreach (var mark in saved.Marks)
            {
                while (fight.State.Tick < mark.Tick)
                {
                    var tick = fight.State.Tick + 1;
                    for (; next < mark.Taps && saved.Taps[next].Tick == tick; next++) fight.Press(saved.Taps[next]);
                    fight.SkipMoment();
                    fight.Pass(OneTick);
                    if (fight.State.Tick != tick) return null; // it is over here, and was not over there
                }
                if (next != mark.Taps || fight.Hash != mark.Hash) return null;
            }
            return tally;
        }
    }
}
