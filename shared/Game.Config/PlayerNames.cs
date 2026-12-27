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
        /// <summary>Nobody can be called so, also not with a number behind it.</summary>
        public IReadOnlyList<string> Reserved { get; init; } = new string[0];
    }
}
