using System;
using MagicOnion;
using MessagePack;

namespace Game.Contracts
{
    /// <summary>
    /// The pass: a season with steps, and two rewards at each step. Points come by themselves when the reward of a mission is claimed
    /// (IDailyService). All times are the server's, in milliseconds since 1970, UTC.
    /// </summary>
    public interface IPassService : IService<IPassService>
    {
        UnaryResult<PassInfo> GetPass();

        /// <summary>One reward of a step that is reached. ErrorCodes.NotFound when there is no such season or step.</summary>
        UnaryResult<PassReply> ClaimPassReward(ClaimPassRewardRequest request);

        /// <summary>Everything that is ready, also what waits from seasons that are over.</summary>
        UnaryResult<PassReply> ClaimAllPassRewards(ClaimAllPassRewardsRequest request);
    }

    [MessagePackObject]
    public sealed class PassInfo
    {
        [Key(0)] public long NowMs { get; set; }

        /// <summary>The one that runs. Null: none does.</summary>
        [Key(1)] public PassSeasonInfo? Season { get; set; }

        /// <summary>When none runs: the beginning of the next one. 0: nobody knows of one.</summary>
        [Key(2)] public long NextStartsAtMs { get; set; }

        /// <summary>What was reached in seasons that are over and was never taken, each thing once. ClaimAllPassRewards gives it, and it has no end.</summary>
        [Key(3)] public ItemCount[] Earlier { get; set; } = Array.Empty<ItemCount>();
    }

    [MessagePackObject]
    public sealed class PassSeasonInfo
    {
        /// <summary>The id in the config. The name for it is in the strings file.</summary>
        [Key(0)] public string Id { get; set; } = "";

        [Key(1)] public long StartsAtMs { get; set; }

        /// <summary>From then on no point counts for it any more. What was reached can still be taken.</summary>
        [Key(2)] public long EndsAtMs { get; set; }

        /// <summary>All of this season. Can be more than the last step needs.</summary>
        [Key(3)] public int Points { get; set; }

        [Key(4)] public int PointsPerStep { get; set; }

        /// <summary>The first step first.</summary>
        [Key(5)] public PassStepInfo[] Steps { get; set; } = Array.Empty<PassStepInfo>();

        /// <summary>Whether this player has the paid row of this season. Nothing sells it yet.</summary>
        [Key(6)] public bool HasPaidRow { get; set; }

        /// <summary>What a mission brings when its reward is claimed, by how often it is there.</summary>
        [Key(7)] public int PointsDaily { get; set; }

        [Key(8)] public int PointsWeekly { get; set; }

        [Key(9)] public int PointsOnce { get; set; }
    }

    public enum PassRewardState
    {
        /// <summary>The step is not reached.</summary>
        Ahead = 0,
        /// <summary>It can be taken now.</summary>
        Ready = 1,
        Taken = 2,
        /// <summary>In the paid row, and the player does not have it.</summary>
        Closed = 3,
    }

    [MessagePackObject]
    public sealed class PassStepInfo
    {
        [Key(0)] public ItemCount Free { get; set; } = new ItemCount();

        [Key(1)] public PassRewardState FreeState { get; set; }

        [Key(2)] public ItemCount Paid { get; set; } = new ItemCount();

        [Key(3)] public PassRewardState PaidState { get; set; }
    }

    [MessagePackObject]
    public sealed class PassReply
    {
        [Key(0)] public Received Received { get; set; } = new Received();

        /// <summary>Everything as it is after this change.</summary>
        [Key(1)] public PassInfo Now { get; set; } = new PassInfo();
    }

    [MessagePackObject]
    public sealed class ClaimPassRewardRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }

        /// <summary>PassSeasonInfo.Id: a tap on the last evening must not take something of the next season.</summary>
        [Key(1)] public string Season { get; set; } = "";

        /// <summary>The first step is 1.</summary>
        [Key(2)] public int Step { get; set; }

        [Key(3)] public bool Paid { get; set; }
    }

    [MessagePackObject]
    public sealed class ClaimAllPassRewardsRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }
    }

    /// <summary>Nothing changed. Ask for the state again with GetPass.</summary>
    public static class PassErrorCodes
    {
        public const string NotReached = "pass_not_reached";

        public const string Taken = "pass_taken";

        /// <summary>The player does not have the paid row.</summary>
        public const string PaidRowClosed = "pass_paid_row_closed";

        public const string NothingToClaim = "pass_nothing_to_claim";
    }
}
