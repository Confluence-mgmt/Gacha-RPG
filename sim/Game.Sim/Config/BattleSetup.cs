using System;

namespace Game.Sim
{
    /// <summary>Who fights whom. Read only.</summary>
    public sealed record BattleSetup
    {
        /// <summary>The place in this list is the slot on the side of the players.</summary>
        public UnitSetup[] Players { get; init; } = Array.Empty<UnitSetup>();
        public WaveSetup[] Waves { get; init; } = Array.Empty<WaveSetup>();
    }

    public sealed record WaveSetup
    {
        /// <summary>The place in this list is the slot on the side of the enemies.</summary>
        public UnitSetup[] Enemies { get; init; } = Array.Empty<UnitSetup>();

        /// <summary>They are the team of another player: each plays by its own auto settings with all its Arts and items, and their hits drop orbs for them,
        /// all as on the side of the players. False: enemies of a stage, which use the skill that is ready, by chance.</summary>
        public bool IsTeam { get; init; }
    }

    public sealed record UnitSetup
    {
        public UnitConfig Unit { get; init; } = new UnitConfig();

        /// <summary>Which player's unit it is, and which one of theirs. Inputs name a unit this way. Not used for enemies.</summary>
        public int PlayerSlot { get; init; }
        public int UnitSlot { get; init; }

        /// <summary>Where it stands at the start, in 1/1000 of a field unit. X is across, Y is depth.</summary>
        public int StartX { get; init; }
        public int StartY { get; init; }

        /// <summary>The "content" factor of the damage formula, in basis points. 10,000: no change.</summary>
        public int ContentBp { get; init; } = SimInfo.FullBp;
        public AutoSetup Auto { get; init; } = new AutoSetup();
    }
}
