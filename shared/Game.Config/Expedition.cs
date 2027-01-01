using System.Collections.Generic;
using MasterMemory;
using MessagePack;

// expedition.json. No default value may stand here, see Economy.cs.
namespace Game.Config
{
    /// <summary>The whole of expedition.json, one row. The places are in the order of the map.</summary>
    [MemoryTable("expedition_content"), MessagePackObject(true)]
    public sealed record ExpeditionContent
    {
        public const string OnlyId = "expedition";
        [PrimaryKey] public string Id { get; init; } = OnlyId;
        public IReadOnlyList<ExpeditionPlace> Places { get; init; } = new ExpeditionPlace[0];
    }

    [MessagePackObject(true)]
    public sealed record ExpeditionPlace
    {
        public string Id { get; init; } = "";
        /// <summary>Opens when this stage of the story is won.</summary>
        public string After { get; init; } = "";
        /// <summary>So many go, no fewer.</summary>
        public int Heroes { get; init; }
        public int AwayMs { get; init; }
        /// <summary>Written down when the heroes leave: a change here never touches a chest that is under way.</summary>
        public IReadOnlyList<Reward> Rewards { get; init; } = new Reward[0];
    }
}
