using System;
using MagicOnion;
using MessagePack;

namespace Game.Contracts
{
    /// <summary>For after a room, on any server and without a live connection.</summary>
    public interface IRoomService : IService<IRoomService>
    {
        /// <summary>
        /// The newest fight of this player in a room. For a phone that was away when it ended, and after an update of the server: it
        /// says whether there is something to be sorry for, and what came back.
        /// </summary>
        UnaryResult<GetLastRoomFightReply> GetLastRoomFight();
    }

    [MessagePackObject]
    public sealed class GetLastRoomFightReply
    {
        /// <summary>Null: there is none.</summary>
        [Key(0)] public LastRoomFight? Last { get; set; }
    }

    [MessagePackObject]
    public sealed class LastRoomFight
    {
        [Key(0)] public Guid Fight { get; set; }

        [Key(1)] public string Raid { get; set; } = "";

        [Key(2)] public RoomOutcome Outcome { get; set; }

        [Key(3)] public long StartedAtMs { get; set; }

        /// <summary>Energy that this player paid and really got back.</summary>
        [Key(4)] public int EnergyBack { get; set; }

        /// <summary>Null: nothing yet, or nothing at all because the player left.</summary>
        [Key(5)] public RoomReward? Reward { get; set; }

        /// <summary>The reward is still being given. Ask again in a moment.</summary>
        [Key(6)] public bool RewardComes { get; set; }

        /// <summary>This player paid for a fight that was not won, and the energy is still on its way back. Ask again in a moment.</summary>
        [Key(7)] public bool EnergyComes { get; set; }
    }
}
