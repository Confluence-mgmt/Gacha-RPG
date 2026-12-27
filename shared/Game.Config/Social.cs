using System.Collections.Generic;
using MasterMemory;
using MessagePack;

// Friends, guilds, rooms and what a player may at which age: social.json, rooms.json and "privacy" in regions.json. No default value
// may stand here either, see Economy.cs. Only the validator holds them against each other.
namespace Game.Config
{
    /// <summary>The whole of social.json, one row. Sections 13.5 and 13.6. Which stage and rank open friends and guilds: the unlocks in stages.json.</summary>
    [MemoryTable("social"), MessagePackObject(true)]
    public sealed record SocialNumbers
    {
        public const string OnlyId = "social";
        [PrimaryKey] public string Id { get; init; } = OnlyId;
        public FriendNumbers Friends { get; init; } = new FriendNumbers();
        public GuildNumbers Guilds { get; init; } = new GuildNumbers();
        /// <summary>Of a guild.</summary>
        public TextLimits Names { get; init; } = new TextLimits();
        /// <summary>What a guild says about itself.</summary>
        public TextLimits Texts { get; init; } = new TextLimits();
        public IReadOnlyList<RudeWord> BadWords { get; init; } = new RudeWord[0];
        /// <summary>Why the bad words are not the real ones yet. Null: they are.</summary>
        public string? BadWordsMissing { get; init; }
        /// <summary>Harmless words with a bad one inside.</summary>
        public IReadOnlyList<string> AllowedWords { get; init; } = new string[0];
    }

    [MessagePackObject(true)]
    public sealed record FriendNumbers
    {
        public int MostFriends { get; init; }
        /// <summary>Open requests one player can have sent.</summary>
        public int MostSent { get; init; }
        /// <summary>Open requests that can wait for one player.</summary>
        public int MostWaiting { get; init; }
        public int RequestDays { get; init; }
        public int MostBlocked { get; init; }
        /// <summary>For the first battle with each new person.</summary>
        public Cost FirstBattle { get; init; } = new Cost();
        /// <summary>From all persons together, ever.</summary>
        public int FirstBattlesMost { get; init; }
        /// <summary>For so long after the last sign of the app a player is online.</summary>
        public int OnlineMinutes { get; init; }
        /// <summary>For so long after a battle somebody can be asked without a code.</summary>
        public int MetHours { get; init; }
        /// <summary>So many of them are shown.</summary>
        public int MostMet { get; init; }
    }

    [MessagePackObject(true)]
    public sealed record GuildNumbers
    {
        public int MostMembers { get; init; }
        public int MostOfficers { get; init; }
        /// <summary>A leader who was not seen for so long is replaced.</summary>
        public int LeaderGoneDays { get; init; }
        /// <summary>Only by somebody who has been a member for so long.</summary>
        public int LeastDaysToLead { get; init; }
        /// <summary>Open invitations of one guild.</summary>
        public int MostInvites { get; init; }
        /// <summary>Open invitations that can wait for one player.</summary>
        public int MostInvitesWaiting { get; init; }
        /// <summary>Open requests that can wait for one guild.</summary>
        public int MostRequests { get; init; }
        /// <summary>Open requests one player can have sent.</summary>
        public int MostRequestsSent { get; init; }
        public int RequestDays { get; init; }
        public int LeaveWaitHours { get; init; }
        public int MostRemovedPerDay { get; init; }
        /// <summary>For so long somebody who was removed has to ask, also when the guild is open.</summary>
        public int RemovedDays { get; init; }
        /// <summary>So many own raid wins in a week are "took part".</summary>
        public int GoalOwnWins { get; init; }
        /// <summary>In rising order.</summary>
        public IReadOnlyList<GuildGoal> GoalSteps { get; init; } = new GuildGoal[0];
        /// <summary>Reports of names and texts by one player.</summary>
        public int ReportsPerDay { get; init; }
        /// <summary>After an admin took a name away, nobody changes it for so long.</summary>
        public int EditWaitDays { get; init; }
        /// <summary>So many guilds one search shows.</summary>
        public int MostFound { get; init; }
    }

    [MessagePackObject(true)]
    public sealed record GuildGoal
    {
        /// <summary>Of the whole guild in one week.</summary>
        public int Wins { get; init; }
        /// <summary>To every member who took part.</summary>
        public IReadOnlyList<Cost> Gives { get; init; } = new Cost[0];
    }

    [MessagePackObject(true)]
    public sealed record TextLimits
    {
        /// <summary>Letters and digits only. 0: it may stay empty.</summary>
        public int MinLetters { get; init; }
        /// <summary>Everything, spaces too.</summary>
        public int MaxLetters { get; init; }
        public int MaxBytes { get; init; }
        /// <summary>Signs that are allowed beside letters, digits and spaces.</summary>
        public string Marks { get; init; } = "";
    }

    [MessagePackObject(true)]
    public sealed record RudeWord
    {
        public string Word { get; init; } = "";
        /// <summary>For short words that are also a part of harmless ones.</summary>
        public bool WholeOnly { get; init; }
    }

    /// <summary>"rules" in rooms.json, one row. Sections 13.1, 13.2 and 13.4. How many units: combat.battle.unitsPerParty.</summary>
    [MemoryTable("room_numbers"), MessagePackObject(true)]
    public sealed record RoomNumbers
    {
        public const string OnlyId = "rooms";
        [PrimaryKey] public string Id { get; init; } = OnlyId;
        public int CountdownMs { get; init; }
        /// <summary>So long a seat waits for a player whose connection is lost, before and after a fight.</summary>
        public int HoldSeatMs { get; init; }
        /// <summary>A room in which nobody does anything for so long closes.</summary>
        public int IdleMs { get; init; }
        /// <summary>So often one player may leave the lobby of the same room and come back.</summary>
        public int LeavesPerRoom { get; init; }
        /// <summary>In a fight, so long after a lost connection auto takes over.</summary>
        public int AutoAfterMs { get; init; }
        /// <summary>How old the picture may be that a player saw when tapping.</summary>
        public int MostLagMs { get; init; }
        public int InputsPerSecond { get; init; }
        /// <summary>So many may come at one moment, after a hole in the network.</summary>
        public int InputsAtOnce { get; init; }
        /// <summary>Stickers and quick phrases together.</summary>
        public int Phrases { get; init; }
        public int PhraseEveryMs { get; init; }
        /// <summary>So many wins of a day give everything to a player who did nothing in them.</summary>
        public int IdleWinsInFull { get; init; }
        /// <summary>And after that this share.</summary>
        public int IdleShareBp { get; init; }
        /// <summary>Arts of another player within this time are one link more of the chain.</summary>
        public int ArtsChainMs { get; init; }
        /// <summary>For each link.</summary>
        public int ArtsChainStepBp { get; init; }
        public int ArtsChainMostBp { get; init; }
    }

    /// <summary>
    /// The whole of matching.json, one row: raids with strangers, section 13.1. How many play: combat.battle.unitsPerParty. What a stat
    /// adds to the power: arena.json, the same. How many can be blocked: social.json.
    /// </summary>
    [MemoryTable("match_numbers"), MessagePackObject(true)]
    public sealed record MatchNumbers
    {
        public const string OnlyId = "matching";
        [PrimaryKey] public string Id { get; init; } = OnlyId;
        /// <summary>The longer a player waits, the further the others may be. The first is from the start on.</summary>
        public IReadOnlyList<MatchWait> Steps { get; init; } = new MatchWait[0];
        /// <summary>Where a server stands. The phones measure how far each is.</summary>
        public IReadOnlyList<string> Regions { get; init; } = new string[0];
        /// <summary>So long after the first look comes the offer to fill the seats with borrowed units, and again each time so much later.</summary>
        public int OfferAfterMs { get; init; }
        /// <summary>A borrowed unit is at most so much stronger or weaker than a player of the group.</summary>
        public int BorrowPowerBp { get; init; }
        /// <summary>Units are borrowed from players whose last fight with others is at most so old.</summary>
        public int RecentMs { get; init; }
        /// <summary>So often within leaveWindowMs a player may leave, or be lost after the group was shown. Each time more costs a pause.</summary>
        public int FreeLeaves { get; init; }
        public int FreeLosses { get; init; }
        public int LeaveWindowMs { get; init; }
        public int PauseMs { get; init; }
        /// <summary>So long a group waits for each of its players to come into the room.</summary>
        public int GatherMs { get; init; }
    }

    [MessagePackObject(true)]
    public sealed record MatchWait
    {
        public int AfterMs { get; init; }
        /// <summary>The stronger may have so much more power than the weaker.</summary>
        public int PowerBp { get; init; }
        /// <summary>Regions with at most this delay are good enough. The closest one always is.</summary>
        public int DelayMs { get; init; }
    }

    /// <summary>What a gate asks for. A new one is a name in the server too, and closed without a row.</summary>
    public enum GatedFeature { Linking, Friends, Guild, CoopWithStrangers, Purchase, PaidPull, ChatSigns, NameChoice }

    /// <summary>The first year of each stands in "ages". A child has no row.</summary>
    public enum YoungestBand { YoungTeen, OldTeen, Adult }

    /// <summary>"privacy" in regions.json, one row. Section 18.4.</summary>
    [MemoryTable("privacy_numbers"), MessagePackObject(true)]
    public sealed record PrivacyNumbers
    {
        public const string OnlyId = "privacy";
        [PrimaryKey] public string Id { get; init; } = OnlyId;
        /// <summary>A feature without an open row is closed for everybody.</summary>
        public IReadOnlyList<FeatureAccess> Access { get; init; } = new FeatureAccess[0];
        /// <summary>So long after the last sign of it a country goes on counting.</summary>
        public int CountryCountsDays { get; init; }
        /// <summary>For a higher spending limit.</summary>
        public int RaiseWaitDays { get; init; }
        public int DeletionWaitDays { get; init; }
        /// <summary>So much longer for a payment that is under way.</summary>
        public int PaymentWaitDays { get; init; }
        /// <summary>One export in this time, and it is kept as long.</summary>
        public int ExportEveryHours { get; init; }
        /// <summary>So long the age band of a deleted account holds for the same device.</summary>
        public int DeviceRemembersDays { get; init; }
        /// <summary>So long a login that was taken off still opens its account. Ruling R81.</summary>
        public int LinkWayBackDays { get; init; }
    }

    [MessagePackObject(true)]
    public sealed record FeatureAccess
    {
        public GatedFeature Feature { get; init; }
        public YoungestBand From { get; init; }
        /// <summary>Why nobody has it yet, whatever their age. Null: it is open.</summary>
        public string? Closed { get; init; }
    }
}
