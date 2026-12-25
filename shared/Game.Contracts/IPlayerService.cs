using System;
using MagicOnion;
using MessagePack;

namespace Game.Contracts
{
    /// <summary>The player is always the one the session belongs to. No request names its own player.</summary>
    public interface IPlayerService : IService<IPlayerService>
    {
        UnaryResult<GetStateReply> GetState();

        UnaryResult<GetConfigVersionReply> GetConfigVersion();
    }

    [MessagePackObject]
    public sealed class GetStateReply
    {
        [Key(0)] public Guid PlayerId { get; set; }

        [Key(1)] public int PlayerRank { get; set; }

        /// <summary>The database's clock, in milliseconds since 1970, UTC.</summary>
        [Key(2)] public long ServerTimeMs { get; set; }
    }

    [MessagePackObject]
    public sealed class GetConfigVersionReply
    {
        /// <summary>Goes up by one with every published config. 0 means none was published yet.</summary>
        [Key(0)] public int Version { get; set; }

        /// <summary>SHA-256 of the published config in lower-case hex. Empty while Version is 0.</summary>
        [Key(1)] public string ContentHash { get; set; } = "";
    }
}
