using System.Collections.Generic;
using MasterMemory;
using MessagePack;

namespace Game.Config
{
    /// <summary>The name that a player gives themselves: player_names.json.</summary>
    [MemoryTable("player_names"), MessagePackObject(true)]
    public sealed record PlayerNameRules
    {
        public const string OnlyId = "player_names";
        [PrimaryKey] public string Id { get; init; } = OnlyId;
        public TextLimits Name { get; init; } = new();
        /// <summary>After a change so many days until the next one. The first name is no change.</summary>
        public int ChangeDays { get; init; }
        /// <summary>Null in a version from before the reports: then nobody can report a name.</summary>
        public NameReportRules? Reports { get; init; }
        /// <summary>Real letters, no digits.</summary>
        public int LeastLetters { get; init; }
        /// <summary>In the whole name. A telephone number has more.</summary>
        public int MostDigits { get; init; }
        /// <summary>No name has one of these as a word of its own.</summary>
        public IReadOnlyList<string> Reserved { get; init; } = new string[0];
        /// <summary>These not inside a longer word either.</summary>
        public IReadOnlyList<string> ReservedInside { get; init; } = new string[0];
        /// <summary>Ordinary words that have one of those in them.</summary>
        public IReadOnlyList<string> Harmless { get; init; } = new string[0];
    }

    /// <summary>Reports of the names of others.</summary>
    [MessagePackObject(true)]
    public sealed record NameReportRules
    {
        /// <summary>So many names one player can report in 24 hours.</summary>
        public int PerDay { get; init; }
        /// <summary>So many days a report stays after support closed it.</summary>
        public int KeepDays { get; init; }
    }
}
