using System;
using MagicOnion;
using MessagePack;

namespace Game.Contracts
{
    /// <summary>
    /// A player tells support that the name of another player is a bad one. Everybody may, children too. Nothing happens by itself: a person
    /// looks at it. The one who was reported never hears of it, and no answer says who reported whom.
    /// Names of guilds have a call of their own: IGuildService.ReportGuild.
    /// </summary>
    public interface INameReportService : IService<INameReportService>
    {
        /// <summary>
        /// Send the entry, the number and the name as they stood in the answer that showed them. The same name of the same player a second time
        /// changes nothing and costs nothing. After NotFound load the list again: this name is not to be seen there any more, and nothing says
        /// why. Beside that it may answer with NameReportsErrorCodes, and with PrivacyErrorCodes.Closed while the server has no rules for it.
        /// </summary>
        UnaryResult<NameReportedReply> ReportName(ReportNameRequest request);
    }

    /// <summary>In which answer the name stood.</summary>
    public enum NamePlace
    {
        None = 0,

        /// <summary>IFriendService.GetFriends, all five lists, and those who are met on the results screen (FirstBattleInfo.People). EntryId is the Id of the entry.</summary>
        Friends = 1,

        /// <summary>The page of the own guild: Members, Asking, Invited. EntryId is the Id of the entry.</summary>
        Guild = 2,

        /// <summary>The raid room this player sits in: Seats, and the owners of borrowed units in the fight (RoomFightInfo.Borrowed). No EntryId.</summary>
        Room = 3,

        /// <summary>The opponents in the Arena. EntryId is ArenaOpponent.Id, and for ArenaFightInfo.Against the Token of the fight.</summary>
        Arena = 4,

        /// <summary>The ranking of the Weekly Raid, this week or the last one. No EntryId.</summary>
        WeeklyRaid = 5,

        /// <summary>The ranking of the Arena, this season or the last one: IArenaRankingService. No EntryId.</summary>
        ArenaRanking = 6,
    }

    [MessagePackObject]
    public sealed class ReportNameRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }

        [Key(1)] public NamePlace From { get; set; }

        /// <summary>Where NamePlace asks for one.</summary>
        [Key(2)] public Guid EntryId { get; set; }

        /// <summary>The six digits beside the name.</summary>
        [Key(3)] public int Tag { get; set; }

        /// <summary>As the server sent it, and not the word "Player" that the app shows for an empty one.</summary>
        [Key(4)] public string Name { get; set; } = "";
    }

    /// <summary>Support will look at it. It never says whether anybody had reported this name before.</summary>
    [MessagePackObject]
    public sealed class NameReportedReply
    {
        [Key(0)] public bool Done { get; set; }
    }

    /// <summary>Nothing was reported.</summary>
    public static class NameReportsErrorCodes
    {
        /// <summary>This player has no name: "Player" and a number are ours. Better not to offer the button there.</summary>
        public const string NoName = "name_reports_no_name";

        /// <summary>It is the player's own name.</summary>
        public const string Self = "name_reports_self";

        /// <summary>Enough for now. Tomorrow there can be more. How many a day: player_names.json.</summary>
        public const string TooMany = "name_reports_too_many";
    }
}
