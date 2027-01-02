using System;
using MagicOnion;
using MessagePack;

namespace Game.Contracts
{
    /// <summary>
    /// Energy, login rewards and missions. Every answer has all three as they are now, so the screen needs no second call.
    /// All times are the server's, in milliseconds since 1970, UTC. Count down from ServerTimeMs, never from the phone's clock.
    /// </summary>
    public interface IDailyService : IService<IDailyService>
    {
        UnaryResult<DailyInfo> GetDaily();

        /// <summary>
        /// Once after each Login, before the first screen. New numbers for energy in the config count from here. It gives
        /// nothing and is never refused.
        /// </summary>
        UnaryResult<DailyReply> Open(OpenDailyRequest request);

        /// <summary>The reward of today. DailyErrorCodes.LoginClaimed when it was fetched already.</summary>
        UnaryResult<DailyReply> ClaimLogin(ClaimLoginRequest request);

        /// <summary>The reward of one finished mission, that of the oldest day first. ErrorCodes.NotFound when there is no such mission now.</summary>
        UnaryResult<DailyReply> ClaimMission(ClaimMissionRequest request);

        /// <summary>Every reward of a mission that is ready.</summary>
        UnaryResult<DailyReply> ClaimAllMissions(ClaimAllMissionsRequest request);

        /// <summary>One refill, on top of the energy there is. WalletErrorCodes.NotEnough when the player cannot pay.</summary>
        UnaryResult<DailyReply> BuyEnergy(BuyEnergyRequest request);
    }

    [MessagePackObject]
    public sealed class DailyInfo
    {
        [Key(0)] public long ServerTimeMs { get; set; }

        /// <summary>When the next day of the game begins: a new login reward, new daily missions, new refills.</summary>
        [Key(1)] public long DayEndsAtMs { get; set; }

        [Key(2)] public EnergyInfo Energy { get; set; } = new EnergyInfo();

        [Key(3)] public LoginInfo Login { get; set; } = new LoginInfo();

        /// <summary>
        /// In the order of the screen. One id can be there twice: that of an older day whose reward still waits comes first,
        /// and is what ClaimMission gives first.
        /// </summary>
        [Key(4)] public MissionInfo[] Missions { get; set; } = Array.Empty<MissionInfo>();
    }

    [MessagePackObject]
    public sealed class EnergyInfo
    {
        /// <summary>Can be more than Cap after a refill.</summary>
        [Key(0)] public int Points { get; set; }

        [Key(1)] public int Cap { get; set; }

        /// <summary>0: none comes, it is full.</summary>
        [Key(2)] public long NextPointAtMs { get; set; }

        /// <summary>After the next point, one more each time so much has passed, up to Cap.</summary>
        [Key(3)] public int MsForOnePoint { get; set; }

        /// <summary>What one refill gives.</summary>
        [Key(4)] public int RefillPoints { get; set; }

        /// <summary>What one refill costs.</summary>
        [Key(5)] public ItemCount[] RefillPrice { get; set; } = Array.Empty<ItemCount>();

        /// <summary>How many more can be bought before DayEndsAtMs.</summary>
        [Key(6)] public int RefillsLeft { get; set; }

        /// <summary>Goes back with BuyEnergy, so that nobody pays another price than the one shown.</summary>
        [Key(7)] public string Offer { get; set; } = "";

        /// <summary>Until then story stages cost no energy. 0 or in the past: they do.</summary>
        [Key(8)] public long StoryFreeUntilMs { get; set; }
    }

    [MessagePackObject]
    public sealed class LoginInfo
    {
        [Key(0)] public bool CanClaim { get; set; }

        /// <summary>When the next one can be claimed. 0: now.</summary>
        [Key(1)] public long NextAtMs { get; set; }

        /// <summary>They run side by side, one claim gives the next day of each. One for new accounts is gone when it is over.</summary>
        [Key(2)] public LoginTrackInfo[] Tracks { get; set; } = Array.Empty<LoginTrackInfo>();
    }

    [MessagePackObject]
    public sealed class LoginTrackInfo
    {
        /// <summary>The id in the config.</summary>
        [Key(0)] public string Id { get; set; } = "";

        [Key(1)] public LoginDayInfo[] Days { get; set; } = Array.Empty<LoginDayInfo>();

        /// <summary>So many of Days, from the first, are claimed. The one after them is next.</summary>
        [Key(2)] public int Claimed { get; set; }

        /// <summary>It starts again after the last day.</summary>
        [Key(3)] public bool Repeats { get; set; }
    }

    [MessagePackObject]
    public sealed class LoginDayInfo
    {
        /// <summary>Item is the id of a currency, a material or a piece of equipment.</summary>
        [Key(0)] public ItemCount[] Rewards { get; set; } = Array.Empty<ItemCount>();
    }

    /// <summary>Later versions may add some: show a mission of an unknown kind like Once.</summary>
    public enum MissionRepeat
    {
        Daily,
        Weekly,
        /// <summary>Once for each account, without an end.</summary>
        Once,
    }

    public enum MissionProgress
    {
        Open,
        /// <summary>The reward can be claimed.</summary>
        Ready,
        Claimed,
    }

    [MessagePackObject]
    public sealed class MissionInfo
    {
        /// <summary>The id in the config. The text for it is in the strings file.</summary>
        [Key(0)] public string Id { get; set; } = "";

        [Key(1)] public MissionRepeat Repeat { get; set; }

        [Key(2)] public MissionProgress State { get; set; }

        /// <summary>Never more than Goal.</summary>
        [Key(3)] public int Done { get; set; }

        [Key(4)] public int Goal { get; set; }

        /// <summary>Item is the id of a currency, a material or a piece of equipment.</summary>
        [Key(5)] public ItemCount[] Rewards { get; set; } = Array.Empty<ItemCount>();

        /// <summary>Until then something can be done for it. 0: no end.</summary>
        [Key(6)] public long EndsAtMs { get; set; }

        /// <summary>Until then its reward can be claimed. 0: no end.</summary>
        [Key(7)] public long ClaimUntilMs { get; set; }
    }

    /// <summary>The answer of every call here that changes something.</summary>
    [MessagePackObject]
    public sealed class DailyReply
    {
        /// <summary>What came and where it is: in the box or in the mail. Its Balances also hold what was paid.</summary>
        [Key(0)] public Received Received { get; set; } = new Received();

        /// <summary>Everything as it is after this change.</summary>
        [Key(1)] public DailyInfo Daily { get; set; } = new DailyInfo();
    }

    [MessagePackObject]
    public sealed class OpenDailyRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }
    }

    [MessagePackObject]
    public sealed class ClaimLoginRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }
    }

    [MessagePackObject]
    public sealed class ClaimMissionRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }

        /// <summary>MissionInfo.Id.</summary>
        [Key(1)] public string Mission { get; set; } = "";
    }

    [MessagePackObject]
    public sealed class ClaimAllMissionsRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }

        /// <summary>MissionInfo.Id of those that the player sees on his page. Null, as older apps send it: every one.</summary>
        [Key(1)] public string[]? Missions { get; set; }
    }

    [MessagePackObject]
    public sealed class BuyEnergyRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }

        /// <summary>EnergyInfo.Offer, as the player saw it.</summary>
        [Key(1)] public string Offer { get; set; } = "";
    }

    /// <summary>Nothing changed. Ask for the state again with GetDaily.</summary>
    public static class DailyErrorCodes
    {
        /// <summary>Also from every call that starts something that costs energy.</summary>
        public const string NotEnoughEnergy = "daily_not_enough_energy";

        /// <summary>All refills of this day are used.</summary>
        public const string RefillLimit = "daily_refill_limit";

        /// <summary>A refill costs or gives something else than the player saw.</summary>
        public const string OfferChanged = "daily_offer_changed";

        /// <summary>More energy than can be counted.</summary>
        public const string TooMuchEnergy = "daily_too_much_energy";

        public const string LoginClaimed = "daily_login_claimed";

        public const string MissionClaimed = "daily_mission_claimed";

        public const string MissionNotFinished = "daily_mission_not_finished";

        public const string NothingToClaim = "daily_nothing_to_claim";
    }
}
