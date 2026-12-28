using MasterMemory;
using MessagePack;

namespace Game.Config
{
    /// <summary>Something the game tells its players, from one moment to another. What may stand in it says news.schema.json: the phone has a closed list of pictures and places.</summary>
    [MemoryTable("news_item"), MessagePackObject(true)]
    public sealed record NewsItem
    {
        /// <summary>Phones remember which they have read, so it is never used again for something else.</summary>
        [PrimaryKey] public string Id { get; init; } = "";
        public string Kind { get; init; } = "";
        public string StartsAt { get; init; } = "";
        /// <summary>The first moment after it.</summary>
        public string EndsAt { get; init; } = "";
        public string Title { get; init; } = "";
        public string Text { get; init; } = "";
        public string Picture { get; init; } = "";
        /// <summary>Null: it only tells.</summary>
        public string? Place { get; init; }
    }
}
