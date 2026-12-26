using System;
using MagicOnion;
using MessagePack;

namespace Game.Contracts
{
    /// <summary>
    /// The Weekly Raid: one boss for a week, five levels, as many tries as somebody wants. Only the page is here. It is fought in a raid
    /// room (IRoomHub) with WeeklyRaidLevel.Raid, and what a win gave stands in RoomReward.Raid.
    /// </summary>
    public interface IWeeklyRaidService : IService<IWeeklyRaidService>
    {
        UnaryResult<WeeklyRaidInfo> GetWeeklyRaid();
    }

    [MessagePackObject]
    public sealed class WeeklyRaidInfo
    {
        /// <summary>
        /// Why this player cannot play it now: ProgressErrorCodes.FeatureLocked, or a code of WeeklyRaidErrorCodes, and with one of
        /// those everything below is empty. Null: it is open.
        /// </summary>
        [Key(0)] public string? Refused { get; set; }

        /// <summary>The boss of this week, by its id. For its name and picture.</summary>
        [Key(1)] public string Boss { get; set; } = "";

        /// <summary>When the next boss comes: Unix time in milliseconds. A fight that begins before still counts for this week.</summary>
        [Key(2)] public long EndsAtMs { get; set; }

        /// <summary>What is different about the fight in this week, by id. All of them at once.</summary>
        [Key(3)] public string[] Rules { get; set; } = Array.Empty<string>();

        /// <summary>From the easiest on.</summary>
        [Key(4)] public WeeklyRaidLevel[] Levels { get; set; } = Array.Empty<WeeklyRaidLevel>();

        /// <summary>
        /// Wins of this week that still give everything. Show it before "ready": the next win uses one up, at whatever level, also one
        /// that is halved because the player did nothing.
        /// </summary>
        [Key(5)] public int FullWinsLeft { get; set; }

        [Key(6)] public int FullWinsPerWeek { get; set; }

        /// <summary>Wins of this week with a reward, also after the full ones.</summary>
        [Key(7)] public int Wins { get; set; }

        /// <summary>That the raid has given in this week, over all levels.</summary>
        [Key(8)] public int Crystals { get; set; }

        [Key(9)] public int CrystalsPerWeek { get; set; }

        /// <summary>All frames that the player has from raids, of all weeks.</summary>
        [Key(10)] public string[] Frames { get; set; } = Array.Empty<string>();
    }

    [MessagePackObject]
    public sealed class WeeklyRaidLevel
    {
        /// <summary>For CreateRoomRequest.Raid. The config says which stage it is, and so its energy.</summary>
        [Key(0)] public string Raid { get; set; } = "";

        /// <summary>With every win. What the stage drops comes on top.</summary>
        [Key(1)] public ItemCount[] Always { get; set; } = Array.Empty<ItemCount>();

        /// <summary>Only with a full win, besides.</summary>
        [Key(2)] public ItemCount[] Full { get; set; } = Array.Empty<ItemCount>();

        /// <summary>The same, but no more than are left of this week.</summary>
        [Key(3)] public int Crystals { get; set; }

        /// <summary>The same, once for ever. Null: this level has none.</summary>
        [Key(4)] public string? Frame { get; set; }
    }

    /// <summary>A room says them too, for a raid of this feature.</summary>
    public static class WeeklyRaidErrorCodes
    {
        /// <summary>For everybody: the config does not have all its numbers yet.</summary>
        public const string Closed = "weekly_raid_closed";

        /// <summary>The first one is still to come.</summary>
        public const string NoRaidNow = "weekly_raid_none_now";

        /// <summary>This boss is not the one of this week. A room that stayed together over the change has to choose anew.</summary>
        public const string OtherWeek = "weekly_raid_other_week";
    }
}
