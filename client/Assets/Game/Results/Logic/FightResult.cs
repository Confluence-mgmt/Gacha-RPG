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
        public FightResult(Guid player, string stage, long[] team, FinishBattleRequest end, UnitSums[] units, long untilMs = 0, long withinMs = 0) =>
            (Player, Stage, Team, End, Units, UntilMs, WithinMs) = (player, stage, team, end, units, untilMs, withinMs);

        public Guid Player { get; }
        public string Stage { get; }

        /// <summary>By the ids in the box, for Again.</summary>
        public long[] Team { get; }

        /// <summary>Always this one, with this id: so the server answers a repeat as the first time.</summary>
        public FinishBattleRequest End { get; }

        public UnitSums[] Units { get; }

        /// <summary>Until then the server takes it, by his clock, and so long it was when the fight began here.</summary>
        public long UntilMs { get; }
        public long WithinMs { get; }

        /// <summary>For the same end, told once more as if for the first time: the server answers by the Token then.</summary>
        public FightResult WithNewId() => new FightResult(Player, Stage, Team, new FinishBattleRequest
        {
            RequestId = Guid.NewGuid(),
            Token = End.Token,
            Taps = End.Taps,
            Won = End.Won,
            Ticks = End.Ticks,
            EndHash = End.EndHash,
            AppVersion = End.AppVersion,
        }, Units, UntilMs, WithinMs);
    }
}
