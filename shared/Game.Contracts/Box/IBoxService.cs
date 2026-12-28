using System;
using MagicOnion;
using MessagePack;

namespace Game.Contracts
{
    /// <summary>Units, pieces of equipment, teams and mail of the player. An id is never used twice, also not for another kind.</summary>
    public interface IBoxService : IService<IBoxService>
    {
        /// <summary>All of it as it was at one moment. The mail itself: GetMail.</summary>
        UnaryResult<GetBoxReply> GetBox();

        /// <summary>Mail that waits, the newest first, a page at a time.</summary>
        UnaryResult<GetMailReply> GetMail(GetMailRequest request);

        /// <summary>Each mail comes whole or stays. What stays is in Left with a reason, the others are claimed all the same.</summary>
        UnaryResult<ClaimMailReply> ClaimMail(ClaimMailRequest request);

        /// <summary>A locked unit is never used up. Only that: it can be grown, worn and put into teams.</summary>
        UnaryResult<LockReply> LockUnit(LockUnitRequest request);

        UnaryResult<LockReply> LockItem(LockItemRequest request);

        /// <summary>The whole team, in the place of the one with this number.</summary>
        UnaryResult<TeamInfo> SaveTeam(SaveTeamRequest request);
    }

    [MessagePackObject]
    public sealed class UnitInfo
    {
        [Key(0)] public long Id { get; set; }

        /// <summary>The id in the config, such as u01.</summary>
        [Key(1)] public string Unit { get; set; } = "";

        /// <summary>What it is now, not how far it can go. 0 is 3 stars, 2 is 5 stars, 3 is awakened, 4 is Ascended.</summary>
        [Key(2)] public int Tier { get; set; }

        [Key(3)] public int Level { get; set; }

        /// <summary>Since the last level.</summary>
        [Key(4)] public int Xp { get; set; }

        [Key(5)] public int Breaks { get; set; }

        [Key(6)] public int Luck { get; set; }

        [Key(7)] public int BoostHp { get; set; }

        [Key(8)] public int BoostAtk { get; set; }

        [Key(9)] public int BoostDef { get; set; }

        [Key(10)] public bool Locked { get; set; }
    }

    [MessagePackObject]
    public sealed class ItemInfo
    {
        [Key(0)] public long Id { get; set; }

        /// <summary>The id in the config.</summary>
        [Key(1)] public string Item { get; set; } = "";

        [Key(2)] public int Level { get; set; }

        [Key(3)] public int Breaks { get; set; }

        [Key(4)] public bool Locked { get; set; }

        /// <summary>The unit that wears it. 0: nobody.</summary>
        [Key(5)] public long WornBy { get; set; }

        /// <summary>From 0. Means nothing while nobody wears it.</summary>
        [Key(6)] public int Slot { get; set; }
    }

    [MessagePackObject]
    public sealed class TeamInfo
    {
        /// <summary>From 1.</summary>
        [Key(0)] public int Number { get; set; }

        /// <summary>One for each place, in order. 0: the place is empty.</summary>
        [Key(1)] public long[] Units { get; set; } = Array.Empty<long>();
    }

    [MessagePackObject]
    public sealed class GetBoxReply
    {
        [Key(0)] public UnitInfo[] Units { get; set; } = Array.Empty<UnitInfo>();

        [Key(1)] public ItemInfo[] Items { get; set; } = Array.Empty<ItemInfo>();

        /// <summary>Those that have a unit in them.</summary>
        [Key(2)] public TeamInfo[] Teams { get; set; } = Array.Empty<TeamInfo>();

        /// <summary>With those that were bought.</summary>
        [Key(3)] public int UnitPlaces { get; set; }

        [Key(4)] public int ItemPlaces { get; set; }

        [Key(5)] public int MailWaiting { get; set; }
    }

    public enum ReceivedAs
    {
        /// <summary>Counted, such as gold. How much there is now: Received.Balances.</summary>
        Goods,
        /// <summary>In the box: see Unit.</summary>
        Unit,
        /// <summary>In the box: see Item.</summary>
        Item,
        /// <summary>The unit box was full, so it waits in the mail.</summary>
        UnitInMail,
        ItemInMail,
        /// <summary>A duplicate of a unit that has all its breaks. Count is how many tokens it became.</summary>
        UnitAsTokens,
        /// <summary>Counted goods that were sent by mail.</summary>
        GoodsInMail,
    }

    [MessagePackObject]
    public sealed class ReceivedLine
    {
        [Key(0)] public ReceivedAs As { get; set; }

        /// <summary>What it is, by its id in the config. For UnitAsTokens the unit, not the token.</summary>
        [Key(1)] public string Id { get; set; } = "";

        [Key(2)] public long Count { get; set; }

        [Key(3)] public UnitInfo? Unit { get; set; }

        [Key(4)] public ItemInfo? Item { get; set; }

        /// <summary>The mail that it waits in. 0: none.</summary>
        [Key(5)] public long MailId { get; set; }
    }

    /// <summary>In the answer of every call that gives something.</summary>
    [MessagePackObject]
    public sealed class Received
    {
        /// <summary>In the order it was given. Each unit and piece of equipment has a line of its own.</summary>
        [Key(0)] public ReceivedLine[] Lines { get; set; } = Array.Empty<ReceivedLine>();

        /// <summary>How much there is now of all counted things that were paid or given.</summary>
        [Key(1)] public Balances Balances { get; set; } = new Balances();
    }

    [MessagePackObject]
    public sealed class GetMailRequest
    {
        /// <summary>Only mail older than this one: the last of the page before. 0: from the newest.</summary>
        [Key(0)] public long Before { get; set; }
    }

    [MessagePackObject]
    public sealed class GetMailReply
    {
        [Key(0)] public MailInfo[] Mail { get; set; } = Array.Empty<MailInfo>();

        /// <summary>There is older mail.</summary>
        [Key(1)] public bool More { get; set; }
    }

    [MessagePackObject]
    public sealed class MailInfo
    {
        [Key(0)] public long Id { get; set; }

        /// <summary>A fixed name, such as "Summon.Pull". The text for it is in the strings file.</summary>
        [Key(1)] public string Reason { get; set; } = "";

        /// <summary>In milliseconds since 1970, UTC.</summary>
        [Key(2)] public long SentAtMs { get; set; }

        /// <summary>Empty when the server cannot read it, then it cannot be claimed either.</summary>
        [Key(3)] public MailThing[] Things { get; set; } = Array.Empty<MailThing>();

        /// <summary>The numbers for the places in the text of the reason. Empty: it has none.</summary>
        [Key(4)] public MailFact[] Facts { get; set; } = Array.Empty<MailFact>();
    }

    [MessagePackObject]
    public sealed class MailFact
    {
        /// <summary>What the text calls it, such as "owed".</summary>
        [Key(0)] public string Name { get; set; } = "";

        [Key(1)] public long Count { get; set; }
    }

    [MessagePackObject]
    public sealed class MailThing
    {
        /// <summary>Goods, Unit or Item.</summary>
        [Key(0)] public ReceivedAs Kind { get; set; }

        [Key(1)] public string Id { get; set; } = "";

        [Key(2)] public long Count { get; set; }
    }

    [MessagePackObject]
    public sealed class ClaimMailRequest : IChangeRequest
    {
        public const int Most = 50;

        [Key(0)] public Guid RequestId { get; set; }

        /// <summary>1 to 50, each once. What there is room for is decided in this order.</summary>
        [Key(1)] public long[] MailIds { get; set; } = Array.Empty<long>();
    }

    [MessagePackObject]
    public sealed class ClaimMailReply
    {
        [Key(0)] public Received Received { get; set; } = new Received();

        [Key(1)] public MailLeft[] Left { get; set; } = Array.Empty<MailLeft>();
    }

    [MessagePackObject]
    public sealed class MailLeft
    {
        [Key(0)] public long MailId { get; set; }

        /// <summary>BoxErrorCodes.Full, MailClaimed or MailBroken.</summary>
        [Key(1)] public string Why { get; set; } = "";
    }

    [MessagePackObject]
    public sealed class LockUnitRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }
        [Key(1)] public long UnitId { get; set; }
        [Key(2)] public bool Locked { get; set; }
    }

    [MessagePackObject]
    public sealed class LockItemRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }
        [Key(1)] public long ItemId { get; set; }
        [Key(2)] public bool Locked { get; set; }
    }

    [MessagePackObject]
    public sealed class LockReply
    {
        [Key(0)] public long Id { get; set; }
        [Key(1)] public bool Locked { get; set; }
    }

    [MessagePackObject]
    public sealed class SaveTeamRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }

        /// <summary>From 1.</summary>
        [Key(1)] public int Number { get; set; }

        /// <summary>One for each place, in order. 0 leaves it empty.</summary>
        [Key(2)] public long[] Units { get; set; } = Array.Empty<long>();
    }

    /// <summary>
    /// The first five may come from every call that uses up units or equipment. Nothing changed then. Something that is not
    /// there, or belongs to somebody else, is ErrorCodes.NotFound.
    /// </summary>
    public static class BoxErrorCodes
    {
        public const string UnitLocked = "box_unit_locked";

        /// <summary>It wears something.</summary>
        public const string UnitEquipped = "box_unit_equipped";

        public const string UnitInTeam = "box_unit_in_team";

        public const string ItemLocked = "box_item_locked";

        /// <summary>A unit wears it.</summary>
        public const string ItemWorn = "box_item_worn";

        /// <summary>Something else is worn there. Nothing changed. Ask for the state again.</summary>
        public const string SlotTaken = "box_slot_taken";

        /// <summary>The mail stays: what is in it does not fit into the box, or there is more of its goods than can be counted. Make room, then claim it with a new request id.</summary>
        public const string Full = "box_full";

        public const string MailClaimed = "box_mail_claimed";

        /// <summary>The server cannot give what this mail says. It stays for us to look at.</summary>
        public const string MailBroken = "box_mail_broken";

        /// <summary>Two copies of one unit in a team.</summary>
        public const string TeamSameUnit = "box_team_same_unit";
    }
}
