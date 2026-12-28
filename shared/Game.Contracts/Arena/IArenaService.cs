using System;
using Grpc.Core;
using MagicOnion;
using MessagePack;

namespace Game.Contracts
{
    /// <summary>
    /// Fights against saved teams of other players, without a live connection. The app calls OpenArena whenever it opens the
    /// screen. From then on every answer brings the next screen with it, and every refusal brings ArenaRefused. As in Battles the
    /// phone plays and sends its taps, and the server plays the same fight again: server/Game.Server/Arena/README.md.
    /// </summary>
    public interface IArenaService : IService<IArenaService>
    {
        /// <summary>The first time it opens the Arena for this player. Settles what waited: a fight that ran out, a season that is over.</summary>
        UnaryResult<ArenaReply> OpenArena(OpenArenaRequest request);

        /// <summary>Saves a copy of these units as they are now. It fights for the player and never changes with them.</summary>
        UnaryResult<ArenaReply> SetDefense(SetDefenseRequest request);

        /// <summary>A new list of opponents, at ArenaInfo.NewListAtMs or after a fight.</summary>
        UnaryResult<ArenaReply> FindOpponents(FindOpponentsRequest request);

        /// <summary>Takes a try. From here on the fight counts: one that is never finished is lost.</summary>
        UnaryResult<ArenaFightInfo> StartArena(StartArenaRequest request);

        /// <summary>The fight that was begun and is not over, for after the app was closed.</summary>
        UnaryResult<GetArenaFightReply> GetArenaFight();

        /// <summary>
        /// ErrorCodes.TryAgain when the server is busy: the fight is still open, send the same request again after a pause, before
        /// FinishWithinMs is over. If the server stays too slow for this fight, the answer is ArenaResult.NotCounted, never a loss.
        /// </summary>
        UnaryResult<ArenaFightReply> FinishArena(FinishArenaRequest request);

        /// <summary>The fight is lost at once.</summary>
        UnaryResult<ArenaFightReply> GiveUpArena(GiveUpArenaRequest request);
    }

    [MessagePackObject]
    public sealed class OpenArenaRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }
    }

    [MessagePackObject]
    public sealed class SetDefenseRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }

        /// <summary>By the ids in the box. No two copies of one unit.</summary>
        [Key(1)] public long[] Units { get; set; } = Array.Empty<long>();

        /// <summary>As in StartBattleRequest. Of these the choice of Arts is used by now, the rest is kept for later.</summary>
        [Key(2)] public BattleAuto?[] Auto { get; set; } = Array.Empty<BattleAuto?>();
    }

    [MessagePackObject]
    public sealed class FindOpponentsRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }
    }

    [MessagePackObject]
    public sealed class StartArenaRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }

        /// <summary>
        /// ArenaOpponent.Id. It is also the mark of what the player saw: it stands for this opponent with this power and this
        /// team. When the list is another one by now, the start is refused with ArenaErrorCodes.NotOffered.
        /// </summary>
        [Key(1)] public Guid OpponentId { get; set; }

        /// <summary>The team in order, by the ids in the box. No two copies of one unit.</summary>
        [Key(2)] public long[] Units { get; set; } = Array.Empty<long>();

        /// <summary>As in StartBattleRequest.</summary>
        [Key(3)] public BattleAuto?[] Auto { get; set; } = Array.Empty<BattleAuto?>();

        /// <summary>The config that the app will play with: GetConfigVersionReply.ContentHash.</summary>
        [Key(4)] public string ConfigHash { get; set; } = "";

        /// <summary>As in StartBattleRequest.</summary>
        [Key(5)] public int SimVersion { get; set; }
    }

    [MessagePackObject]
    public sealed class FinishArenaRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }

        /// <summary>ArenaFightInfo.Token.</summary>
        [Key(1)] public Guid Token { get; set; }

        /// <summary>The next four are as in FinishBattleRequest.</summary>
        [Key(2)] public BattleTap[] Taps { get; set; } = Array.Empty<BattleTap>();

        [Key(3)] public bool Won { get; set; }

        [Key(4)] public int Ticks { get; set; }

        [Key(5)] public ulong EndHash { get; set; }

        [Key(6)] public string AppVersion { get; set; } = "";
    }

    [MessagePackObject]
    public sealed class GiveUpArenaRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }

        [Key(1)] public Guid Token { get; set; }
    }

    /// <summary>The order in which a player gets there. The numbers are stored.</summary>
    public enum ArenaLeague { Beginner, Fighter, Master }

    /// <summary>One line of the list, and all that anybody learns of another player.</summary>
    [MessagePackObject]
    public sealed class ArenaOpponent
    {
        /// <summary>Of this line, not of the player. A new list has new ones.</summary>
        [Key(0)] public Guid Id { get; set; }

        /// <summary>One of our own teams, by its id in the config. Say so on the screen. Null: the team of a player.</summary>
        [Key(1)] public string? House { get; set; }

        [Key(2)] public long Power { get; set; }

        /// <summary>Only between Masters. Null: this fight moves no rating.</summary>
        [Key(3)] public int? Rating { get; set; }

        /// <summary>By their ids in the config.</summary>
        [Key(4)] public string[] Units { get; set; } = Array.Empty<string>();

        /// <summary>A house team far below the player. A win over it counts for nothing.</summary>
        [Key(5)] public bool TooWeak { get; set; }

        /// <summary>As FriendInfo.Tag. 0: a house team, or a player who is not shown. Do not say why: the reasons all look alike.</summary>
        [Key(6)] public int Tag { get; set; }

        /// <summary>As FriendInfo.Name. Always empty where Tag is 0.</summary>
        [Key(7)] public string Name { get; set; } = "";
    }

    /// <summary>All that the screen needs.</summary>
    [MessagePackObject]
    public sealed class ArenaInfo
    {
        /// <summary>By the clock of the server, as all times here: milliseconds since 1970, UTC.</summary>
        [Key(0)] public long NowMs { get; set; }

        [Key(1)] public long SeasonEndsAtMs { get; set; }

        /// <summary>
        /// The season on this screen is over and its table is not made yet, which takes some minutes. A Master waits for it: until
        /// then there is no list and no fight. Open the Arena again later.
        /// </summary>
        [Key(2)] public bool SeasonTurns { get; set; }

        [Key(3)] public ArenaLeague League { get; set; }

        /// <summary>Of a Beginner, and how many it takes to leave.</summary>
        [Key(4)] public int Wins { get; set; }

        [Key(5)] public int WinsNeeded { get; set; }

        /// <summary>Of a Fighter, by its id in the config. Empty for the others.</summary>
        [Key(6)] public string Rank { get; set; } = "";

        [Key(7)] public int Badges { get; set; }

        [Key(8)] public int BadgesNeeded { get; set; }

        /// <summary>Of a Master. Null for the others.</summary>
        [Key(9)] public int? Rating { get; set; }

        [Key(10)] public int SeasonWins { get; set; }

        /// <summary>With fewer there is no reward at the end of the season.</summary>
        [Key(11)] public int SeasonWinsNeeded { get; set; }

        [Key(12)] public int Tries { get; set; }

        [Key(13)] public int TriesCap { get; set; }

        /// <summary>0: all are there.</summary>
        [Key(14)] public long NextTryAtMs { get; set; }

        /// <summary>From which units the copy was made, by their ids in the box. Some may be gone since. Empty: none yet, and nobody fights without one.</summary>
        [Key(15)] public long[] Defense { get; set; } = Array.Empty<long>();

        /// <summary>Of the copy, not of the units as they are now.</summary>
        [Key(16)] public long DefensePower { get; set; }

        [Key(17)] public ArenaOpponent[] Opponents { get; set; } = Array.Empty<ArenaOpponent>();

        /// <summary>When a new list can be asked for. In the past: now.</summary>
        [Key(18)] public long NewListAtMs { get; set; }

        /// <summary>Null: no fight is open. Else GetArenaFight has it, and this is when it is lost.</summary>
        [Key(19)] public long? FightEndsAtMs { get; set; }

        /// <summary>The last season that this player fought in and that was paid.</summary>
        [Key(20)] public ArenaSeasonResult? LastSeason { get; set; }

        /// <summary>
        /// Why StartArena would be refused at NowMs, whoever is chosen: SeasonTurns, FightOpen, NoDefense, SeasonCloses or NoTries
        /// of ArenaErrorCodes. Null: a fight can begin. NoTries ends at NextTryAtMs. SeasonCloses can come while the
        /// screen is open, so open the Arena again when it has been there for long.
        /// </summary>
        [Key(21)] public string? Refused { get; set; }
    }

    [MessagePackObject]
    public sealed class ArenaSeasonResult
    {
        /// <summary>The month in which it began.</summary>
        [Key(0)] public int Year { get; set; }

        [Key(1)] public int Month { get; set; }

        [Key(2)] public ArenaLeague League { get; set; }

        [Key(3)] public string Rank { get; set; } = "";

        [Key(4)] public int? Rating { get; set; }

        /// <summary>In the table of the Masters. 0: not in it.</summary>
        [Key(5)] public int Place { get; set; }

        /// <summary>It is in the mailbox, or was. Empty: too few wins for a reward.</summary>
        [Key(6)] public ItemCount[] Gives { get; set; } = Array.Empty<ItemCount>();
    }

    [MessagePackObject]
    public sealed class ArenaReply
    {
        [Key(0)] public ArenaInfo Now { get; set; } = new ArenaInfo();

        /// <summary>An older fight that nobody finished in time and that this call has ended as lost. Tell the player.</summary>
        [Key(1)] public ArenaExpired? Expired { get; set; }
    }

    [MessagePackObject]
    public sealed class ArenaExpired
    {
        [Key(0)] public Guid Token { get; set; }

        /// <summary>0 or less.</summary>
        [Key(1)] public int RatingMoved { get; set; }
    }

    [MessagePackObject]
    public sealed class ArenaFightInfo
    {
        /// <summary>Names this fight. Of no use to another player.</summary>
        [Key(0)] public Guid Token { get; set; }

        [Key(1)] public ulong Seed { get; set; }

        /// <summary>The fight is played and proved with this config, also when a newer one comes meanwhile.</summary>
        [Key(2)] public string ConfigHash { get; set; } = "";

        [Key(3)] public BattleUnit[] Mine { get; set; } = Array.Empty<BattleUnit>();

        /// <summary>The saved copy with the numbers that the fight needs. Id and Luck are always 0: they are nobody's business. Worn is filled, or the fight would be another one.</summary>
        [Key(4)] public BattleUnit[] Theirs { get; set; } = Array.Empty<BattleUnit>();

        /// <summary>What is left of damage and of healing in this fight, for both teams. 10000 is all of it.</summary>
        [Key(5)] public int DamageBp { get; set; }

        [Key(6)] public int HealingBp { get; set; }

        /// <summary>BattleFingerprint.Of what goes into Battle.Create. If the app gets another one, do not play: ask for the update.</summary>
        [Key(7)] public ulong StartHash { get; set; }

        /// <summary>After that it is lost. 0: it is over.</summary>
        [Key(8)] public long FinishWithinMs { get; set; }

        /// <summary>The line of the list that was chosen.</summary>
        [Key(9)] public ArenaOpponent Against { get; set; } = new ArenaOpponent();

        /// <summary>After the start, with one try less. Null from GetArenaFight.</summary>
        [Key(10)] public ArenaInfo? Now { get; set; }
    }

    [MessagePackObject]
    public sealed class GetArenaFightReply
    {
        /// <summary>Null: none is open.</summary>
        [Key(0)] public ArenaFightInfo? Fight { get; set; }
    }

    public enum ArenaResult
    {
        Won,
        Lost,
        /// <summary>The server came to another end with these taps. It counts as lost. An app that does not cheat is too old.</summary>
        Differs,
        /// <summary>Its time was over. It counts as lost.</summary>
        TooLate,
        /// <summary>A fault of ours: the server cannot play this fight, or is too slow for it, or was updated in the middle of it. Nothing moved, and the try is back.</summary>
        NotCounted,
    }

    [MessagePackObject]
    public sealed class ArenaFightReply
    {
        [Key(0)] public ArenaResult Result { get; set; }

        [Key(1)] public int RatingMoved { get; set; }

        /// <summary>Empty after a loss.</summary>
        [Key(2)] public Received Received { get; set; } = new Received();

        /// <summary>With the badge, rank or class of after the fight.</summary>
        [Key(3)] public ArenaInfo Now { get; set; } = new ArenaInfo();
    }

    /// <summary>
    /// Comes with a refused call, beside the code, in the same way as GrowthRefused. Nothing was taken and the request id is free again.
    /// </summary>
    [MessagePackObject]
    public sealed class ArenaRefused
    {
        public const string Trailer = "arena-refused-bin";

        /// <summary>Draw the screen from this.</summary>
        [Key(0)] public ArenaInfo Now { get; set; } = new ArenaInfo();

        /// <summary>Null when the refusal brings none: arena_closed, progress_feature_locked, arena_not_opened, a report that no app sends, or a busy server.</summary>
        public static ArenaRefused? Of(RpcException refusal)
        {
            foreach (var entry in refusal.Trailers)
                if (entry.Key == Trailer) return MessagePackSerializer.Deserialize<ArenaRefused>(entry.ValueBytes);
            return null;
        }
    }

    /// <summary>
    /// Beside these a call may answer with BoxErrorCodes.TeamSameUnit, and with BattleErrorCodes.BadAuto, OtherConfig and BadLog,
    /// which mean the same as there.
    /// </summary>
    public static class ArenaErrorCodes
    {
        /// <summary>For everybody: the config does not have all its numbers yet.</summary>
        public const string Closed = "arena_closed";

        /// <summary>The player rank is too low. A server of today says ProgressErrorCodes.FeatureLocked, as for every locked feature.</summary>
        public const string Locked = "arena_locked";

        /// <summary>Call OpenArena first.</summary>
        public const string NotOpened = "arena_not_opened";

        /// <summary>The season is over. OpenArena leads into the next one, for a Master as soon as the table is made.</summary>
        public const string SeasonTurns = "arena_season_turns";

        /// <summary>A fight could last longer than the season. It goes on when the next one begins.</summary>
        public const string SeasonCloses = "arena_season_closes";

        /// <summary>End the open one first: GetArenaFight. When its time is over, OpenArena ends it.</summary>
        public const string FightOpen = "arena_fight_open";

        /// <summary>This fight has ended, and was not ended by this request.</summary>
        public const string FightOver = "arena_fight_over";

        public const string NoTries = "arena_no_tries";

        /// <summary>It is too early for a new list.</summary>
        public const string ListStillGood = "arena_list_still_good";

        /// <summary>The list is another one by now.</summary>
        public const string NotOffered = "arena_not_offered";

        /// <summary>This opponent cannot be fought now. Nobody is told why. Choose another one.</summary>
        public const string OpponentGone = "arena_opponent_gone";

        /// <summary>Who cannot be attacked may not attack.</summary>
        public const string NoDefense = "arena_no_defense";

        /// <summary>No unit, or too many.</summary>
        public const string BadTeam = "arena_bad_team";

        /// <summary>The month of this ranking has ended while the player turned its pages. Begin again with page 0.</summary>
        public const string RankingOver = "arena_ranking_over";
    }
}
