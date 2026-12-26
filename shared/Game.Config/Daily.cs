using System.Collections.Generic;
using MasterMemory;
using MessagePack;

// Days, energy, login rewards and missions: energy.json and missions.json. No default value may stand here either, see Economy.cs.
namespace Game.Config
{
    /// <summary>energy.json, one row. Section 11.2. A version from before these numbers has at most RegenMs, and 0 for the rest.</summary>
    [MemoryTable("energy"), MessagePackObject(true)]
    public sealed record EnergyRules
    {
        public const string OnlyId = "energy";
        [PrimaryKey] public string Id { get; init; } = OnlyId;
        /// <summary>One point comes back in this time.</summary>
        public int? RegenMs { get; init; }
        public int CapAtRankOne { get; init; }
        public int CapPerRank { get; init; }
        public int HighestCap { get; init; }
        public int RefillPoints { get; init; }
        /// <summary>For one refill. Empty only in versions from before it.</summary>
        public IReadOnlyList<Cost> RefillPrice { get; init; } = new Cost[0];
        public int RefillsPerDay { get; init; }
        /// <summary>So many times 24 hours after an account was made its story costs nothing.</summary>
        public int FreeStoryDays { get; init; }
    }

    /// <summary>The whole of missions.json, one row. The lists are in the order of the screen.</summary>
    [MemoryTable("daily_content"), MessagePackObject(true)]
    public sealed record DailyContent
    {
        public const string OnlyId = "daily";
        [PrimaryKey] public string Id { get; init; } = OnlyId;
        public DailyTimes Rules { get; init; } = new DailyTimes();
        public IReadOnlyList<LoginCalendar> LoginTracks { get; init; } = new LoginCalendar[0];
        public IReadOnlyList<PlayerMission> Missions { get; init; } = new PlayerMission[0];
    }

    [MessagePackObject(true)]
    public sealed record DailyTimes
    {
        /// <summary>For everything in the game that has a day, a week or a month.</summary>
        public int DayStartsAtUtcHour { get; init; }
        public WeekDay WeekStartsOn { get; init; }
        /// <summary>For so many more days, or weeks, a finished mission can still be claimed.</summary>
        public int ClaimableAfter { get; init; }
    }

    /// <summary>Rewards for days with a login, one after the other.</summary>
    [MessagePackObject(true)]
    public sealed record LoginCalendar
    {
        public string Id { get; init; } = "";
        /// <summary>After the last day it starts again. If not, it is for new accounts and ends.</summary>
        public bool Repeats { get; init; }
        /// <summary>The first day with a login first.</summary>
        public IReadOnlyList<IReadOnlyList<Reward>> Days { get; init; } = new IReadOnlyList<Reward>[0];
    }

    /// <summary>
    /// Period, Counts and Goal, or Members: then it is the reward for claiming all of those. Never taken out, only retired: players
    /// would lose what they have finished.
    /// </summary>
    [MessagePackObject(true)]
    public sealed record PlayerMission
    {
        /// <summary>Progress belongs to it. For another period or something else to do, a new one.</summary>
        public string Id { get; init; } = "";
        public MissionTime? Period { get; init; }
        public MissionCount? Counts { get; init; }
        public int? Goal { get; init; }
        public IReadOnlyList<string>? Members { get; init; }
        public IReadOnlyList<Reward> Rewards { get; init; } = new Reward[0];
        /// <summary>Nothing moves it on any more. What is finished can still be claimed.</summary>
        public bool Retired { get; init; }
    }
}
