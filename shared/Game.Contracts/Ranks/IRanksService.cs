using MagicOnion;
using MessagePack;

namespace Game.Contracts
{
    /// <summary>The rank of the player. It goes up by itself, with a battle or a room that was won: their replies have a RankEarned.</summary>
    public interface IRanksService : IService<IRanksService>
    {
        UnaryResult<RankInfo> GetRank();
    }

    [MessagePackObject]
    public sealed class RankInfo
    {
        [Key(0)] public RankProgress Now { get; set; } = new RankProgress();

        /// <summary>The last rank there is today. A later version may have more.</summary>
        [Key(1)] public int LastRank { get; set; }
    }

    [MessagePackObject]
    public sealed class RankProgress
    {
        [Key(0)] public int Rank { get; set; }

        /// <summary>Since this rank began. At the last rank it still adds up.</summary>
        [Key(1)] public long Xp { get; set; }

        /// <summary>
        /// So much Xp makes the next rank. 0: this is the last one. After an update Xp can be this much already: then the next win
        /// brings the rank, so show a full bar.
        /// </summary>
        [Key(2)] public long Need { get; set; }
    }

    /// <summary>What one win did for the rank. For the results screen.</summary>
    [MessagePackObject]
    public sealed class RankEarned
    {
        /// <summary>0 for a free stage that was won before.</summary>
        [Key(0)] public long Gained { get; set; }

        [Key(1)] public RankProgress Before { get; set; } = new RankProgress();

        /// <summary>Can be several ranks higher.</summary>
        [Key(2)] public RankProgress After { get; set; } = new RankProgress();

        /// <summary>Filled up by the new rank. Null: there was none.</summary>
        [Key(3)] public EnergyInfo? Energy { get; set; }
    }
}
