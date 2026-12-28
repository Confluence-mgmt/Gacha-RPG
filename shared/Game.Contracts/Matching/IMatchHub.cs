using System;
using System.Threading.Tasks;
using MagicOnion;
using MessagePack;

namespace Game.Contracts
{
    /// <summary>
    /// The line for a raid with strangers, over one live connection. Whoever hangs up is out of the line. After OnFound the rest
    /// happens in a room: connect to IRoomHub and join with an empty code, at once.
    /// </summary>
    /// <remarks>
    /// The requests have ids like all that change something, but nobody has to remember them here: joining again for the same raid
    /// keeps the place in the line, and a second "leave" only says "matching_not_waiting".
    /// </remarks>
    public interface IMatchHub : IStreamingHub<IMatchHub, IMatchHubReceiver>
    {
        /// <summary>
        /// One tap. Also to come back after a lost connection or on another phone: the newest phone counts. A refusal changes nothing about
        /// a wait from before, with one exception: whoever may not play with strangers by now waits no longer, and OnEnded says so too.
        /// </summary>
        Task<MatchReply> Join(JoinMatchRequest request);

        /// <summary>Too often in a short time costs a pause: PauseMs.</summary>
        Task<MatchReply> Leave(LeaveMatchRequest request);

        /// <summary>To OnOffer. The last answer before the start counts.</summary>
        Task<MatchReply> Answer(AnswerMatchRequest request);
    }

    public interface IMatchHubReceiver
    {
        /// <summary>
        /// Nobody was found for a while. Ask: "Start now, with borrowed units in the free places?" The computer plays those, and they
        /// are labeled. Without an answer the player goes on waiting, and may start along with somebody who said yes. It comes again later.
        /// </summary>
        void OnOffer(MatchOffer offer);

        /// <summary>The group is there, and a room with a seat for this player. The fight begins by itself as soon as all have come.</summary>
        void OnFound(MatchFound found);

        /// <summary>
        /// The player waits no longer, for another reason than an own tap. An older phone hears one more when its wait is over:
        /// "matching_other_phone". After OnFound that changes nothing: the seat in the room is there.
        /// </summary>
        void OnEnded(MatchEnded ended);
    }

    [MessagePackObject]
    public sealed class JoinMatchRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }

        /// <summary>RoomsVersion.Current of this app. Another one never meets this one.</summary>
        [Key(1)] public int Version { get; set; }

        /// <summary>The config that the app plays with: GetConfigVersionReply.ContentHash.</summary>
        [Key(2)] public string ConfigHash { get; set; } = "";

        /// <summary>The id in raids.json. Each level of a boss has its own.</summary>
        [Key(3)] public string Raid { get; set; } = "";

        /// <summary>
        /// By the ids in the box: as many as a whole raid has, the most liked first. The first one always comes along and says how
        /// strong the others should be. More of them come when there are too few people and too few units to borrow.
        /// </summary>
        [Key(4)] public long[] Units { get; set; } = Array.Empty<long>();

        /// <summary>One for each unit, or nothing at all, as in ChooseRoomUnitsRequest.</summary>
        [Key(5)] public BattleAuto?[] Auto { get; set; } = Array.Empty<BattleAuto?>();

        /// <summary>To every region of the config that the phone reaches.</summary>
        [Key(6)] public RegionDelay[] Delays { get; set; } = Array.Empty<RegionDelay>();

        /// <summary>As in StartBattleRequest.</summary>
        [Key(7)] public int SimVersion { get; set; }
    }

    [MessagePackObject]
    public sealed class RegionDelay
    {
        [Key(0)] public string Region { get; set; } = "";

        [Key(1)] public int Ms { get; set; }
    }

    [MessagePackObject]
    public sealed class LeaveMatchRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }
    }

    [MessagePackObject]
    public sealed class AnswerMatchRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }

        /// <summary>True: start now. The host among those who start pays the energy, and that can be this player.</summary>
        [Key(1)] public bool Fill { get; set; }
    }

    [MessagePackObject]
    public sealed class MatchReply
    {
        /// <summary>Null: done. Else a code of MatchingErrorCodes, or of the feature that said no.</summary>
        [Key(0)] public string? Refused { get; set; }

        /// <summary>With the text for the player, when the code is one of SwitchesErrorCodes.</summary>
        [Key(1)] public SwitchedOff? Off { get; set; }

        /// <summary>For so long the player cannot join, because of leaving too often. 0: no pause.</summary>
        [Key(2)] public int PauseMs { get; set; }

        /// <summary>After Join: for so long the player has been in the line already.</summary>
        [Key(3)] public int WaitedMs { get; set; }
    }

    [MessagePackObject]
    public sealed class MatchOffer
    {
        [Key(0)] public int WaitedMs { get; set; }
    }

    [MessagePackObject]
    public sealed class MatchFound
    {
        [Key(0)] public string Raid { get; set; } = "";

        /// <summary>With this one. Fewer than a raid has places: the rest is filled with borrowed units.</summary>
        [Key(1)] public int Players { get; set; }

        /// <summary>Whoever is not in the room by then loses the seat.</summary>
        [Key(2)] public int JoinWithinMs { get; set; }
    }

    [MessagePackObject]
    public sealed class MatchEnded
    {
        /// <summary>A code of MatchingErrorCodes, or of the feature that said no. "not_logged_in": log in and connect again.</summary>
        [Key(0)] public string Code { get; set; } = "";

        /// <summary>With the text for the player, when the code is one of SwitchesErrorCodes.</summary>
        [Key(1)] public SwitchedOff? Off { get; set; }

        /// <summary>The connection ends too.</summary>
        [Key(2)] public bool Ends { get; set; }

        /// <summary>As in MatchReply.</summary>
        [Key(3)] public int PauseMs { get; set; }
    }
}
