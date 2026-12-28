using System;
using MagicOnion;
using MessagePack;

namespace Game.Contracts
{
    /// <summary>
    /// The Masters of a month, the best first. In it stands who has enough wins for the reward of a Master, as in the table that the end of the
    /// month makes. Everybody may look, also who has never opened the Arena. It only reads: server/Game.Server/Arena/README.md, "The ranking".
    /// </summary>
    public interface IArenaRankingService : IService<IArenaRankingService>
    {
        /// <summary>
        /// May be refused with ArenaErrorCodes.Closed and RankingOver, with ErrorCodes.BadRequest for a page that there never is, and with
        /// ErrorCodes.TryAgain when very many look at once: ask again after a pause.
        /// </summary>
        UnaryResult<ArenaRanking> GetArenaRanking(GetArenaRankingRequest request);
    }

    [MessagePackObject]
    public sealed class GetArenaRankingRequest
    {
        /// <summary>The month before the one that runs.</summary>
        [Key(0)] public bool LastSeason { get; set; }

        /// <summary>From 0 on, below MostPages.</summary>
        [Key(1)] public int Page { get; set; }

        /// <summary>
        /// ArenaRanking.Season of the first page, for all others. If the month has ended since, the answer is ArenaErrorCodes.RankingOver, and
        /// no list is ever put together from two months. 0: whichever it is now.
        /// </summary>
        [Key(2)] public int Season { get; set; }

        /// <summary>
        /// ArenaRanking.Next of the page before this one: the page then goes on exactly behind its last line, wherever others have moved to
        /// meanwhile. Empty: it begins at line Page x 50 of this moment, so when points moved in between, somebody can stand on both pages or on
        /// none. With another page or another player than it was made for the answer is ErrorCodes.BadRequest.
        /// </summary>
        [Key(3)] public byte[] After { get; set; } = Array.Empty<byte>();

        /// <summary>Nobody can turn the pages further. Whoever stands behind them sees the own place with the neighbours.</summary>
        public const int MostPages = 20;
    }

    [MessagePackObject]
    public sealed class ArenaRanking
    {
        /// <summary>For the next page. Do not show it.</summary>
        [Key(0)] public int Season { get; set; }

        /// <summary>The month in which it began.</summary>
        [Key(1)] public int Year { get; set; }

        [Key(2)] public int Month { get; set; }

        /// <summary>Milliseconds since 1970, UTC. In the past: that season is over.</summary>
        [Key(3)] public long EndsAtMs { get; set; }

        /// <summary>The season is over, and its table is being made. That takes some minutes. There are no places until then. A season that had no Masters is empty, and not this.</summary>
        [Key(4)] public bool NotReady { get; set; }

        [Key(5)] public ArenaRankingPlace[] Places { get; set; } = Array.Empty<ArenaRankingPlace>();

        /// <summary>There is a page after this one.</summary>
        [Key(6)] public bool More { get; set; }

        /// <summary>The own place among all. Null: not in it. With page 0 only, as Near.</summary>
        [Key(7)] public ArenaRankingPlace? Me { get; set; }

        /// <summary>The player with the five above and the five below, the best first. Empty where Me is null.</summary>
        [Key(8)] public ArenaRankingPlace[] Near { get; set; } = Array.Empty<ArenaRankingPlace>();

        /// <summary>How many are in it. Some seconds old.</summary>
        [Key(9)] public int Masters { get; set; }

        /// <summary>So many wins in the season it takes to be in it, and to be a Master. ArenaInfo has the own ones.</summary>
        [Key(10)] public int WinsNeeded { get; set; }

        /// <summary>
        /// The start of the week with which PlaceBefore compares. 0: there is nothing to compare with, so show no arrows. That is so for last season,
        /// in the week in which a season begins, and for some minutes when a week begins.
        /// </summary>
        [Key(11)] public long MovesSinceMs { get; set; }

        /// <summary>For GetArenaRankingRequest.After of the next page. It says nothing. Empty where More is false.</summary>
        [Key(12)] public byte[] Next { get; set; } = Array.Empty<byte>();
    }

    /// <summary>One line, and all that anybody learns of another player.</summary>
    [MessagePackObject]
    public sealed class ArenaRankingPlace
    {
        /// <summary>From 1 on. Equal ratings share the better place, and the next one is left out. A place far behind can be some seconds old.</summary>
        [Key(0)] public int Place { get; set; }

        [Key(1)] public int Rating { get; set; }

        [Key(2)] public bool IsMe { get; set; }

        /// <summary>As FriendInfo.Tag. 0: a player who is not shown. Do not say why: the reasons all look alike.</summary>
        [Key(3)] public int Tag { get; set; }

        /// <summary>As FriendInfo.Name. Always empty where Tag is 0. It can be reported: NamePlace.ArenaRanking.</summary>
        [Key(4)] public string Name { get; set; } = "";

        /// <summary>The first unit of the defense team, by its id in the config. Empty where Tag is 0: show the same picture for all of those.</summary>
        [Key(5)] public string Portrait { get; set; } = "";

        /// <summary>The place at ArenaRanking.MovesSinceMs. 0: was not in the ranking then, or there is nothing to compare with.</summary>
        [Key(6)] public int PlaceBefore { get; set; }
    }
}
