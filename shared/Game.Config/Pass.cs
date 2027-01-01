using System.Collections.Generic;
using MasterMemory;
using MessagePack;

// The pass: pass.json. No default value may stand here either, see Economy.cs.
namespace Game.Config
{
    /// <summary>The whole of pass.json, one row. The lists are in the order of time and of the steps.</summary>
    [MemoryTable("pass_content"), MessagePackObject(true)]
    public sealed record PassContent
    {
        public const string OnlyId = "pass";
        [PrimaryKey] public string Id { get; init; } = OnlyId;
        public PassNumbers Rules { get; init; } = new PassNumbers();
        public IReadOnlyList<PassSeasonTimes> Seasons { get; init; } = new PassSeasonTimes[0];
        public IReadOnlyList<PassStep> Steps { get; init; } = new PassStep[0];
    }

    [MessagePackObject(true)]
    public sealed record PassNumbers
    {
        public PassPoints PointsPerMission { get; init; } = new PassPoints();
        public int PointsPerStep { get; init; }
    }

    /// <summary>For each mission whose reward is claimed, by its period.</summary>
    [MessagePackObject(true)]
    public sealed record PassPoints
    {
        public int Daily { get; init; }
        public int Weekly { get; init; }
        public int Once { get; init; }

        public int Of(MissionTime period) => period switch { MissionTime.Daily => Daily, MissionTime.Weekly => Weekly, _ => Once };
    }

    [MessagePackObject(true)]
    public sealed record PassSeasonTimes
    {
        /// <summary>Points and what was taken belong to it, so it is never used again and never taken out.</summary>
        public string Id { get; init; } = "";
        public string StartsAt { get; init; } = "";
        /// <summary>The first moment after it.</summary>
        public string EndsAt { get; init; } = "";
    }

    [MessagePackObject(true)]
    public sealed record PassStep
    {
        public Reward Free { get; init; } = new Reward();
        public Reward Paid { get; init; } = new Reward();
    }
}
