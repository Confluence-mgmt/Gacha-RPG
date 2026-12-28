using System;
using System.Threading.Tasks;
using MagicOnion;
using MessagePack;

namespace Game.Contracts
{
    /// <summary>
    /// A raid room, over one live connection. Everything that a player sees comes through <see cref="IRoomHubReceiver"/>, in one
    /// order for everybody. An answer here only says whether the deed counted: null, or a code, and then nothing changed.
    /// After connecting, ask <see cref="Join"/> with an empty code first: a player who is in a room gets back into it.
    /// </summary>
    /// <remarks>
    /// Every request has an id like any other that changes something. Here only that of <see cref="Tap"/> is remembered: the same id counts
    /// once. All others are done again when they come again, and a second one can be refused: "leave" twice says "rooms_not_in_room", and
    /// a phrase is shown twice. So after a hole in the network look at OnRoom first, and ask again only if it does not show the deed.
    /// </remarks>
    public interface IRoomHub : IStreamingHub<IRoomHub, IRoomHubReceiver>
    {
        Task<RoomAnswer> Create(CreateRoomRequest request);

        Task<RoomAnswer> Join(JoinRoomRequest request);

        /// <summary>On purpose. During the fight it costs the reward, and there is no way back.</summary>
        Task<RoomAnswer> Leave(RoomRequest request);

        /// <summary>Only the host.</summary>
        Task<RoomAnswer> ChooseRaid(ChooseRaidRequest request);

        Task<RoomAnswer> ChooseUnits(ChooseRoomUnitsRequest request);

        Task<RoomAnswer> SetReady(SetReadyRequest request);

        /// <summary>Only the host, and only before the start.</summary>
        Task<RoomAnswer> Remove(RemoveFromRoomRequest request);

        /// <summary>
        /// It counts in the next tick that the server plays. "rooms_input_late": the phone was more than a second behind, and nothing
        /// happened. Ask again with the tick that is on the screen by then, if the button is still ready. The same id will do.
        /// </summary>
        Task<RoomAnswer> Tap(RoomTapRequest request);

        /// <summary>It is done also when somebody in the room may not see it. Nobody hears of that.</summary>
        Task<RoomAnswer> Say(SayInRoomRequest request);

        /// <summary>After the results: back to the lobby with the same people.</summary>
        Task<RoomAnswer> PlayAgain(RoomRequest request);
    }

    public interface IRoomHubReceiver
    {
        /// <summary>The room as it is now, after every change of it.</summary>
        void OnRoom(RoomInfo room);

        /// <summary>
        /// A fight, from its beginning or from the middle: make the battle, play Inputs up to Tick, then go on with OnSteps. Also
        /// after coming back, and then it replaces what the phone had.
        /// </summary>
        void OnFight(RoomFightInfo fight);

        /// <summary>Play the battle up to Tick, with these inputs in their ticks. No tick is left out.</summary>
        void OnSteps(RoomSteps steps);

        /// <summary>The fight is over and saved.</summary>
        void OnResult(RoomResult result);

        /// <summary>What this player got for it. It comes after OnResult. If it does not come: IRoomService.GetLastRoomFight.</summary>
        void OnReward(RoomReward reward);

        void OnPhrase(RoomPhrase phrase);

        /// <summary>The player is in this room no longer.</summary>
        void OnClosed(RoomClosed closed);
    }

    /// <summary>The number that both sides have to agree on.</summary>
    public static class RoomsVersion
    {
        /// <summary>
        /// Goes up by one with every change of the messages of a room that an older app would misread. For another result of the same fight
        /// there is SimInfo.Version, which goes along as SimVersion. Whether two builds really fight alike is proved by
        /// RoomFightInfo.StartHash and by the hashes in RoomSteps.
        /// </summary>
        public const int Current = 1;
    }

    public enum RoomKind
    {
        /// <summary>Whoever has the code.</summary>
        Code,
        /// <summary>Friends of the host, by the code or with one tap on the friend.</summary>
        Friends,
        /// <summary>Members of the host's guild.</summary>
        Guild,
        /// <summary>Whom the matchmaking brings.</summary>
        Public,
    }

    public enum RoomStage
    {
        Lobby,
        Countdown,
        /// <summary>The server takes the energy and makes the fight.</summary>
        Starting,
        Fighting,
        Results,
    }

    public enum RoomOutcome
    {
        /// <summary>Only from GetLastRoomFight: connect and join with an empty code. If there is no room, ask again in a minute: it was
        /// cut off, and the energy is on its way back.</summary>
        Running,
        Won,
        Lost,
        /// <summary>A fault of ours or an update of the server. Nobody loses anything. Say sorry.</summary>
        Cancelled,
    }

    [MessagePackObject]
    public sealed class RoomAnswer
    {
        /// <summary>Null: done. Else a code of RoomsErrorCodes, or of the feature that said no.</summary>
        [Key(0)] public string? Refused { get; set; }

        /// <summary>With the text for the player, when the code is one of SwitchesErrorCodes.</summary>
        [Key(1)] public SwitchedOff? Off { get; set; }
    }

    /// <summary>For what needs no more to be said.</summary>
    [MessagePackObject]
    public sealed class RoomRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }
    }

    [MessagePackObject]
    public sealed class CreateRoomRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }

        /// <summary>RoomsVersion.Current of this app.</summary>
        [Key(1)] public int Version { get; set; }

        /// <summary>The config that the app plays with: GetConfigVersionReply.ContentHash.</summary>
        [Key(2)] public string ConfigHash { get; set; } = "";

        /// <summary>The id in raids.json.</summary>
        [Key(3)] public string Raid { get; set; } = "";

        [Key(4)] public RoomKind Kind { get; set; }

        /// <summary>As in StartBattleRequest.</summary>
        [Key(5)] public int SimVersion { get; set; }
    }

    [MessagePackObject]
    public sealed class JoinRoomRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }

        /// <summary>RoomsVersion.Current of this app.</summary>
        [Key(1)] public int Version { get; set; }

        /// <summary>As in CreateRoomRequest.</summary>
        [Key(2)] public string ConfigHash { get; set; } = "";

        /// <summary>As the player typed it. Empty, and no Friend: back to one's own room, or "rooms_no_room".</summary>
        [Key(3)] public string Code { get; set; } = "";

        /// <summary>In place of the code: the id of the entry in GetFriendsReply.Friends. That friend must be the host of a room for friends.</summary>
        [Key(4)] public Guid? Friend { get; set; }

        /// <summary>As in StartBattleRequest.</summary>
        [Key(5)] public int SimVersion { get; set; }
    }

    [MessagePackObject]
    public sealed class ChooseRaidRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }

        [Key(1)] public string Raid { get; set; } = "";
    }

    [MessagePackObject]
    public sealed class ChooseRoomUnitsRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }

        /// <summary>
        /// By the ids in the box, up to four, the most liked first. As many of them come along as RoomSeat.Brings says, and that
        /// changes with the people. They fight as they are when the countdown ends.
        /// </summary>
        [Key(1)] public long[] Units { get; set; } = Array.Empty<long>();

        /// <summary>One for each unit, or nothing at all, as in StartBattleRequest.</summary>
        [Key(2)] public BattleAuto?[] Auto { get; set; } = Array.Empty<BattleAuto?>();
    }

    [MessagePackObject]
    public sealed class SetReadyRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }

        /// <summary>False from the host while the countdown runs stops it.</summary>
        [Key(1)] public bool Ready { get; set; }

        /// <summary>RoomInfo.Version on the player's screen. "Yes" counts only for the boss, the host and the people that the player saw.</summary>
        [Key(2)] public int Seen { get; set; }
    }

    [MessagePackObject]
    public sealed class RemoveFromRoomRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }

        [Key(1)] public int Seat { get; set; }
    }

    [MessagePackObject]
    public sealed class RoomTapRequest : IChangeRequest
    {
        /// <summary>Of this tap. When it is sent again, after a hole in the network, the same.</summary>
        [Key(0)] public Guid RequestId { get; set; }

        /// <summary>The tick on the screen. The tap counts in the next one that the server plays, which OnSteps tells everybody.</summary>
        [Key(1)] public int SeenTick { get; set; }

        /// <summary>Place in RoomFightInfo.Units.</summary>
        [Key(2)] public int Unit { get; set; }

        /// <summary>The number of Game.Sim.InputAction. Continue is not allowed.</summary>
        [Key(3)] public int Action { get; set; }

        [Key(4)] public int Target { get; set; }
    }

    [MessagePackObject]
    public sealed class SayInRoomRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }

        /// <summary>The number of a sticker or a quick phrase, from 0.</summary>
        [Key(1)] public int Phrase { get; set; }
    }

    [MessagePackObject]
    public sealed class RoomInfo
    {
        /// <summary>Only a higher one is newer.</summary>
        [Key(0)] public int Version { get; set; }

        [Key(1)] public string Code { get; set; } = "";

        [Key(2)] public RoomKind Kind { get; set; }

        [Key(3)] public RoomStage Stage { get; set; }

        [Key(4)] public string Raid { get; set; } = "";

        /// <summary>RoomSeat.Number of whoever chooses and pays the next fight.</summary>
        [Key(5)] public int Host { get; set; }

        /// <summary>RoomSeat.Number of the player who gets this.</summary>
        [Key(6)] public int You { get; set; }

        /// <summary>In the order in which they came.</summary>
        [Key(7)] public RoomSeat[] Seats { get; set; } = Array.Empty<RoomSeat>();

        /// <summary>What is left of the countdown.</summary>
        [Key(8)] public int StartsInMs { get; set; }

        /// <summary>Why the last start did not come about, such as too little energy of the host. A code, or null.</summary>
        [Key(9)] public string? Problem { get; set; }

        /// <summary>With the text for the player, when Problem is one of SwitchesErrorCodes.</summary>
        [Key(10)] public SwitchedOff? Off { get; set; }

        /// <summary>
        /// Only in a public room, until its first fight begins: the group of IMatchHub is still coming. It starts by itself, with whoever is
        /// there, and until then nobody chooses, says ready or removes anybody: that is "rooms_started".
        /// </summary>
        [Key(11)] public bool Gathers { get; set; }

        /// <summary>
        /// From the beginning of a fight until the next lobby: as in RoomFightInfo.Borrowed, with the names as they are now. Show these: a name can be taken
        /// away, and then the room comes once more with the same Version.
        /// </summary>
        [Key(12)] public RoomBorrowed[] Borrowed { get; set; } = Array.Empty<RoomBorrowed>();
    }

    [MessagePackObject]
    public sealed class RoomSeat
    {
        /// <summary>From 0, and BattleUnit.PlayerSlot in the fight. The same as long as the player is in the room.</summary>
        [Key(0)] public int Number { get; set; }

        /// <summary>Six digits to tell people apart, as in FriendInfo.Tag. Names can be the same.</summary>
        [Key(1)] public int Tag { get; set; }

        /// <summary>False: auto fights for this player. The others are not told why.</summary>
        [Key(2)] public bool Here { get; set; }

        [Key(3)] public bool Ready { get; set; }

        /// <summary>How many of Units come along as the room is now.</summary>
        [Key(4)] public int Brings { get; set; }

        [Key(5)] public RoomUnit[] Units { get; set; } = Array.Empty<RoomUnit>();

        /// <summary>As FriendInfo.Name. It can change while the Version stays the same: show the newest RoomInfo.</summary>
        [Key(6)] public string Name { get; set; } = "";
    }

    [MessagePackObject]
    public sealed class RoomUnit
    {
        /// <summary>The id in the config.</summary>
        [Key(0)] public string Unit { get; set; } = "";

        /// <summary>As in UnitInfo.</summary>
        [Key(1)] public int Tier { get; set; }

        [Key(2)] public int Level { get; set; }
    }

    [MessagePackObject]
    public sealed class RoomFightInfo
    {
        /// <summary>The same in RoomResult and RoomReward.</summary>
        [Key(0)] public Guid Fight { get; set; }

        [Key(1)] public string Stage { get; set; } = "";

        [Key(2)] public ulong Seed { get; set; }

        [Key(3)] public string ConfigHash { get; set; } = "";

        /// <summary>
        /// All of them, in the order in which they go into the battle: README.md of Battles/ has the lines that make PlayerUnits of
        /// them. Those of other players have no Id and no Luck.
        /// </summary>
        [Key(4)] public BattleUnit[] Units { get; set; } = Array.Empty<BattleUnit>();

        /// <summary>Goes into FlowRules of the battle before it is made, until combat.json has these numbers.</summary>
        [Key(5)] public RoomArtsChain ArtsChain { get; set; } = new RoomArtsChain();

        /// <summary>BattleFingerprint.Of what goes into Battle.Create. Another one: this app cannot show the fight, so ask for an update.</summary>
        [Key(6)] public ulong StartHash { get; set; }

        /// <summary>How far the fight is.</summary>
        [Key(7)] public int Tick { get; set; }

        /// <summary>All inputs until then, in their order.</summary>
        [Key(8)] public RoomInput[] Inputs { get; set; } = Array.Empty<RoomInput>();

        /// <summary>The names of the rules of this raid. They go into the BattleSetup before the battle is made. Empty for most raids.</summary>
        [Key(9)] public string[] Rules { get; set; } = Array.Empty<string>();

        /// <summary>
        /// Units that nobody in the room has brought: copies from players who raided lately, and the auto rules play them. Label them. Only
        /// in a public room, and then a player can bring fewer units than RoomSeat.Brings said.
        /// </summary>
        [Key(10)] public RoomBorrowed[] Borrowed { get; set; } = Array.Empty<RoomBorrowed>();
    }

    [MessagePackObject]
    public sealed class RoomBorrowed
    {
        /// <summary>BattleUnit.PlayerSlot in Units. Nobody sits on that seat.</summary>
        [Key(0)] public int Seat { get; set; }

        /// <summary>Of the owner, as in RoomSeat.Tag.</summary>
        [Key(1)] public int Tag { get; set; }

        /// <summary>Of the owner, as RoomSeat.Name. As it was when the fight began.</summary>
        [Key(2)] public string Name { get; set; } = "";
    }

    /// <summary>As in Game.Sim.FlowRules.</summary>
    [MessagePackObject]
    public sealed class RoomArtsChain
    {
        [Key(0)] public int Ticks { get; set; }

        [Key(1)] public int StepBp { get; set; }

        [Key(2)] public int MostBp { get; set; }
    }

    /// <summary>Game.Sim.BattleInput. The server makes them, also those of the auto rules for whoever is away.</summary>
    [MessagePackObject]
    public sealed class RoomInput
    {
        [Key(0)] public int Tick { get; set; }

        [Key(1)] public int PlayerSlot { get; set; }

        [Key(2)] public int UnitSlot { get; set; }

        [Key(3)] public int Action { get; set; }

        [Key(4)] public int Target { get; set; }
    }

    [MessagePackObject]
    public sealed class RoomSteps
    {
        [Key(0)] public int Tick { get; set; }

        [Key(1)] public RoomInput[] Inputs { get; set; } = Array.Empty<RoomInput>();

        /// <summary>
        /// Now and then, and at the end: StateHash() after Tick. If the phone has another one, its fight went wrong. Join with an empty
        /// code gives it the truth.
        /// </summary>
        [Key(2)] public ulong? Hash { get; set; }
    }

    [MessagePackObject]
    public sealed class RoomResult
    {
        [Key(0)] public Guid Fight { get; set; }

        [Key(1)] public RoomOutcome Outcome { get; set; }
    }

    [MessagePackObject]
    public sealed class RoomReward
    {
        [Key(0)] public Guid Fight { get; set; }

        [Key(1)] public RoomOutcome Outcome { get; set; }

        /// <summary>Everything, also what went to the mail. Empty after a defeat.</summary>
        [Key(2)] public Received Received { get; set; } = new Received();

        /// <summary>Which of it came from Luck, and whether it was halved.</summary>
        [Key(3)] public StageLoot Loot { get; set; } = new StageLoot();

        /// <summary>For people whom the player had never fought with, and who can be asked to be friends.</summary>
        [Key(4)] public FirstBattleInfo First { get; set; } = new FirstBattleInfo();

        /// <summary>What a raid with rewards of its own gave, such as the weekly raid. Null for all others.</summary>
        [Key(5)] public RoomRaidReward? Raid { get; set; }

        /// <summary>What the win did for the player's rank. Null after a defeat, and for a win from before there were ranks.</summary>
        [Key(6)] public RankEarned? Rank { get; set; }

        /// <summary>
        /// Copies that this player lets go by itself (ISellingService), and for how much. They are in Loot and not in Received, only their gold is in
        /// Received.Balances. Null: none.
        /// </summary>
        [Key(7)] public AutoSold? Sold { get; set; }

        /// <summary>The player's own units that got XP, as they are now. Empty after a defeat, and for a win from before rooms gave any.</summary>
        [Key(8)] public UnitInfo[] Units { get; set; } = Array.Empty<UnitInfo>();

        /// <summary>
        /// For each player who fought to the end, this one too, the one thing that they did best, by their seats. Also after a defeat. The same for
        /// everybody. Nobody for a borrowed unit. Empty for a fight from before there was praise.
        /// </summary>
        [Key(9)] public RoomPraise[] Praises { get; set; } = Array.Empty<RoomPraise>();
    }

    /// <summary>What somebody can be praised for. The names stand in the database: never rename them, and new ones come at the end.</summary>
    public enum RoomPraiseKind
    {
        /// <summary>To the end with the others, and nothing else to tell. The amount is 0.</summary>
        Company,
        /// <summary>Health that the enemies lost.</summary>
        Damage,
        /// <summary>Health that this player's units gave back to the team.</summary>
        Healing,
        /// <summary>Taken off the break bars.</summary>
        Breaking,
        /// <summary>Health lost for others: blows that were meant for them.</summary>
        Covering,
        /// <summary>So often an Arts joined the chain of the others.</summary>
        Chaining,
        /// <summary>Health that this player's units lost to the enemies.</summary>
        Enduring,
    }

    [MessagePackObject]
    public sealed class RoomPraise
    {
        /// <summary>RoomSeat.Number in that fight.</summary>
        [Key(0)] public int Seat { get; set; }

        /// <summary>As RoomSeat.Tag. The seat can be somebody else's by now.</summary>
        [Key(1)] public int Tag { get; set; }

        [Key(2)] public RoomPraiseKind Kind { get; set; }

        [Key(3)] public long Amount { get; set; }
    }

    [MessagePackObject]
    public sealed class RoomRaidReward
    {
        /// <summary>One of the full rewards of this week.</summary>
        [Key(0)] public bool Full { get; set; }

        [Key(1)] public bool Halved { get; set; }

        /// <summary>On top of RoomReward.Received.</summary>
        [Key(2)] public Received Received { get; set; } = new Received();

        /// <summary>The id of a frame that is new. Null: none.</summary>
        [Key(3)] public string? Frame { get; set; }

        /// <summary>Full rewards of this week, with this one.</summary>
        [Key(4)] public int WinsOfWeek { get; set; }

        /// <summary>Crystals from this raid in this week, with these.</summary>
        [Key(5)] public int CrystalsOfWeek { get; set; }
    }

    [MessagePackObject]
    public sealed class RoomPhrase
    {
        [Key(0)] public int Seat { get; set; }

        [Key(1)] public int Phrase { get; set; }
    }

    [MessagePackObject]
    public sealed class RoomClosed
    {
        /// <summary>
        /// "rooms_barred": the host asked the player to go. "rooms_no_room": the room is over. "rooms_other_phone": the player is on
        /// another phone now. "rooms_server_stops": an update; an open fight costs nobody anything. "rooms_broken": a fault of ours.
        /// "not_logged_in": the session has ended, by a login elsewhere or because it was too old. Log in and connect again. A fight goes on
        /// meanwhile as after a hang-up.
        /// </summary>
        [Key(0)] public string Code { get; set; } = "";

        /// <summary>The connection ends too.</summary>
        [Key(1)] public bool Ends { get; set; }
    }
}
