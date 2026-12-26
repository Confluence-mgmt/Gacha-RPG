using System.Collections.Generic;
using MasterMemory;
using MessagePack;

// raids.json, section 13.3. No default value may stand here either, see Economy.cs. Only the validator holds the numbers against each other.
namespace Game.Config
{
    /// <summary>What a room can be opened for. A level of the Weekly Raid has the rewards too, any other raid gives what its stage drops.</summary>
    [MemoryTable("raid"), MessagePackObject(true)]
    public sealed record Raid
    {
        [PrimaryKey] public string Id { get; init; } = "";
        public string Stage { get; init; } = "";
        /// <summary>With every win.</summary>
        public IReadOnlyList<Cost>? Always { get; init; }
        /// <summary>On top of that with the first wins of a week.</summary>
        public IReadOnlyList<Cost>? Full { get; init; }
        /// <summary>The same, but never more than are left of those of the week.</summary>
        public int? Crystals { get; init; }
        /// <summary>The same, but once for ever. Only the last level of a boss has one.</summary>
        public string? Frame { get; init; }
    }

    /// <summary>All of raids.json but the raids themselves, one row, because the lists have an order.</summary>
    [MemoryTable("weekly_raid"), MessagePackObject(true)]
    public sealed record WeeklyRaidContent
    {
        public const string OnlyId = "weekly_raid";
        [PrimaryKey] public string Id { get; init; } = OnlyId;
        public WeeklyRaidNumbers Rules { get; init; } = new WeeklyRaidNumbers();
        public IReadOnlyList<WeeklyRaidBoss> Bosses { get; init; } = new WeeklyRaidBoss[0];
        public IReadOnlyList<WeeklyRaidRule> BossRules { get; init; } = new WeeklyRaidRule[0];
        /// <summary>The oldest first. A new order is a new line that begins in a coming week.</summary>
        public IReadOnlyList<WeeklyRaidPlan> Weeks { get; init; } = new WeeklyRaidPlan[0];
    }

    [MessagePackObject(true)]
    public sealed record WeeklyRaidNumbers
    {
        public int FullWinsPerWeek { get; init; }
        public int CrystalsPerWeek { get; init; }
        public int LevelsPerBoss { get; init; }
        public int RulesPerBoss { get; init; }
        /// <summary>One change of a rule adds at most so much to a stat.</summary>
        public int MostRiseBp { get; init; }
        /// <summary>All rules of a week together take at most so much off the damage of a hit, and off the attack of a team.</summary>
        public int MostCutBp { get; init; }
    }

    [MessagePackObject(true)]
    public sealed record WeeklyRaidBoss
    {
        public string Id { get; init; } = "";
        /// <summary>From the easiest on, by their ids in "raids".</summary>
        public IReadOnlyList<string> Levels { get; init; } = new string[0];
        /// <summary>Those that count when the week names none.</summary>
        public IReadOnlyList<string> Rules { get; init; } = new string[0];
        /// <summary>Why it stands in no week. Null: it stands in one, now, before or later.</summary>
        public string? Closed { get; init; }
    }

    /// <summary>Something that is different about a fight, from the start to the end. Rows of effects.json.</summary>
    [MessagePackObject(true)]
    public sealed record WeeklyRaidRule
    {
        public string Id { get; init; } = "";
        /// <summary>What the boss has.</summary>
        public IReadOnlyList<string> Boss { get; init; } = new string[0];
        /// <summary>What every unit of the players has.</summary>
        public IReadOnlyList<string> Team { get; init; } = new string[0];
    }

    /// <summary>From this week on these bosses come one after the other, and then again from the first one.</summary>
    [MessagePackObject(true)]
    public sealed record WeeklyRaidPlan
    {
        /// <summary>The first day of a week, such as "2027-01-04".</summary>
        public string From { get; init; } = "";
        public IReadOnlyList<WeeklyRaidTurn> Turns { get; init; } = new WeeklyRaidTurn[0];
    }

    [MessagePackObject(true)]
    public sealed record WeeklyRaidTurn
    {
        public string Boss { get; init; } = "";
        /// <summary>Null: those of the boss.</summary>
        public IReadOnlyList<string>? Rules { get; init; }
    }
}
