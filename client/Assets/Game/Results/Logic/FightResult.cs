using System;
using Game.Contracts;

namespace Game.Results
{
    /// <summary>What one unit did in the fight, for the four tabs.</summary>
    public sealed class UnitSums
    {
        public UnitSums(string unit, long[] sums) => (Unit, Sums) = (unit, sums);

        /// <summary>Its id in the config.</summary>
        public string Unit { get; }

        /// <summary>By Game.BattleOverlay.Count.</summary>
        public long[] Sums { get; }
    }

    /// <summary>A fight that came to its end on this phone, and the one request that tells the server. What it gave only his answer says.</summary>
    public sealed class FightResult
    {
        public FightResult(Guid player, string stage, long[] team, FinishBattleRequest end, UnitSums[] units) =>
            (Player, Stage, Team, End, Units) = (player, stage, team, end, units);

        public Guid Player { get; }
        public string Stage { get; }

        /// <summary>By the ids in the box, for Again.</summary>
        public long[] Team { get; }

        /// <summary>Always this one, with this id: so the server answers a repeat as the first time.</summary>
        public FinishBattleRequest End { get; }

        public UnitSums[] Units { get; }
    }
}
