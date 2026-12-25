using System;
using MagicOnion;
using MessagePack;

namespace Game.Contracts
{
    /// <summary>
    /// Wearing, enhancing, limit breaking and crafting. A screen is loaded with a Get call, with everything that each step would
    /// do. A step sends back the marks ("Seen") of what the player looked at, and its answer brings the next screen.
    /// Refused with EquipmentErrorCodes.Changed: load the screen again and let the player decide anew, never tap for them.
    /// </summary>
    public interface IEquipmentService : IService<IEquipmentService>
    {
        /// <summary>What a unit wears, and all items that could go into one of its slots.</summary>
        UnaryResult<GetUnitEquipmentReply> GetUnitEquipment(GetUnitEquipmentRequest request);

        /// <summary>One item, and what each level and each break of it costs and gives.</summary>
        UnaryResult<ItemScreen> GetItem(GetItemRequest request);

        /// <summary>What can be crafted. Nothing that is still to come.</summary>
        UnaryResult<GetRecipesReply> GetRecipes();

        /// <summary>Puts an item into a slot. What was in there is taken off.</summary>
        UnaryResult<EquipReply> Equip(EquipRequest request);

        /// <summary>Empties a slot.</summary>
        UnaryResult<EquipReply> TakeOff(TakeOffRequest request);

        /// <summary>Raises an item to a level and pays all levels on the way.</summary>
        UnaryResult<ItemReply> Enhance(EnhanceRequest request);

        /// <summary>With stones, or with copies that are gone afterwards. Only the cooldown gets shorter.</summary>
        UnaryResult<ItemReply> LimitBreakItem(LimitBreakItemRequest request);

        /// <summary>New items, level 1. What has no place in the box waits in the mail.</summary>
        UnaryResult<CraftReply> Craft(CraftRequest request);
    }

    /// <summary>What an item is worth in a battle.</summary>
    [MessagePackObject]
    public sealed class ItemNumbersInfo
    {
        [Key(0)] public int Hp { get; set; }
        [Key(1)] public int Atk { get; set; }
        [Key(2)] public int Def { get; set; }

        /// <summary>What the effects of its ability have of their written strength. 10,000 is all of it.</summary>
        [Key(3)] public int StrengthBp { get; set; }

        /// <summary>The damage of its ability, with StrengthBp in it. 0: it does none.</summary>
        [Key(4)] public int PowerBp { get; set; }
        [Key(5)] public int CooldownMs { get; set; }
    }

    public enum ItemType { Physical, Magic, Defense, Heal, Support }

    [MessagePackObject]
    public sealed class ItemLook
    {
        [Key(0)] public ItemInfo Item { get; set; } = new ItemInfo();

        /// <summary>
        /// Stands for exactly this item: how far it has grown, who wears it, and what the rules and prices are. Send it back as it
        /// is with every step that touches the item. A lock is not in it: whoever may not use up an item for that is told so.
        /// </summary>
        [Key(1)] public string Seen { get; set; } = "";
        [Key(2)] public ItemType Type { get; set; }
        [Key(3)] public int Stars { get; set; }
        [Key(4)] public ItemNumbersInfo Numbers { get; set; } = new ItemNumbersInfo();
    }

    [MessagePackObject]
    public sealed class SlotLook
    {
        [Key(0)] public ItemType Type { get; set; }

        /// <summary>The most stars an item in it can have now.</summary>
        [Key(1)] public int Stars { get; set; }

        /// <summary>The same with all Limit Breaks of the unit.</summary>
        [Key(2)] public int StarsAtMost { get; set; }

        /// <summary>Null: empty.</summary>
        [Key(3)] public ItemLook? Item { get; set; }
    }

    [MessagePackObject]
    public sealed class UnitSlotsLook
    {
        [Key(0)] public long UnitId { get; set; }

        /// <summary>Stands for the slots of this unit and what is in them. Send it back with Equip and TakeOff.</summary>
        [Key(1)] public string Seen { get; set; } = "";
        [Key(2)] public SlotLook[] Slots { get; set; } = Array.Empty<SlotLook>();
    }

    [MessagePackObject]
    public sealed class GetUnitEquipmentRequest
    {
        [Key(0)] public long UnitId { get; set; }
    }

    [MessagePackObject]
    public sealed class GetUnitEquipmentReply
    {
        [Key(0)] public UnitSlotsLook Unit { get; set; } = new UnitSlotsLook();

        /// <summary>The player's items that have the type of one of the slots, in the order of their ids.</summary>
        [Key(1)] public WearChoice[] Choices { get; set; } = Array.Empty<WearChoice>();
    }

    [MessagePackObject]
    public sealed class WearChoice
    {
        [Key(0)] public ItemLook Item { get; set; } = new ItemLook();

        /// <summary>
        /// For each slot what Equip would answer. Empty: it goes in. EquipmentErrorCodes.WornByOther: it goes in with TakeFromOther.
        /// </summary>
        [Key(1)] public string[] Slots { get; set; } = Array.Empty<string>();
    }

    [MessagePackObject]
    public sealed class EquipRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }
        [Key(1)] public long UnitId { get; set; }

        /// <summary>UnitSlotsLook.Seen of the unit.</summary>
        [Key(2)] public string UnitSeen { get; set; } = "";

        /// <summary>From 0.</summary>
        [Key(3)] public int Slot { get; set; }
        [Key(4)] public long ItemId { get; set; }

        /// <summary>ItemLook.Seen of the item.</summary>
        [Key(5)] public string ItemSeen { get; set; } = "";

        /// <summary>The player was told that the unit in ItemInfo.WornBy loses it, and said yes.</summary>
        [Key(6)] public bool TakeFromOther { get; set; }
    }

    [MessagePackObject]
    public sealed class TakeOffRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }
        [Key(1)] public long UnitId { get; set; }

        /// <summary>UnitSlotsLook.Seen of the unit.</summary>
        [Key(2)] public string UnitSeen { get; set; } = "";

        /// <summary>From 0.</summary>
        [Key(3)] public int Slot { get; set; }
    }

    [MessagePackObject]
    public sealed class EquipReply
    {
        [Key(0)] public UnitSlotsLook Now { get; set; } = new UnitSlotsLook();

        /// <summary>The items that moved, as they are now: first the one that was taken off, if there was one.</summary>
        [Key(1)] public ItemLook[] Moved { get; set; } = Array.Empty<ItemLook>();

        /// <summary>The unit that lost the item, as it is now. Null: it was taken from none.</summary>
        [Key(2)] public UnitSlotsLook? TakenFrom { get; set; }
    }

    /// <summary>One line of a price.</summary>
    [MessagePackObject]
    public sealed class ItemNeed
    {
        /// <summary>The id of a currency or a material in the config.</summary>
        [Key(0)] public string Item { get; set; } = "";
        [Key(1)] public long Count { get; set; }

        /// <summary>How much of it the player has.</summary>
        [Key(2)] public long Have { get; set; }

        /// <summary>0: enough.</summary>
        [Key(3)] public long Missing { get; set; }
    }

    [MessagePackObject]
    public sealed class ItemLevelStep
    {
        [Key(0)] public int Level { get; set; }

        /// <summary>From the level that the item has now up to this one.</summary>
        [Key(1)] public ItemNeed[] Needs { get; set; } = Array.Empty<ItemNeed>();
        [Key(2)] public ItemNumbersInfo After { get; set; } = new ItemNumbersInfo();
    }

    [MessagePackObject]
    public sealed class ItemBreakStep
    {
        /// <summary>So many breaks the item has then.</summary>
        [Key(0)] public int Breaks { get; set; }

        /// <summary>With stones, from now up to here. Empty: stones cannot be used yet.</summary>
        [Key(1)] public ItemNeed[] Stones { get; set; } = Array.Empty<ItemNeed>();

        /// <summary>With stones and with copies alike.</summary>
        [Key(2)] public ItemNumbersInfo After { get; set; } = new ItemNumbersInfo();
    }

    /// <summary>
    /// Several copies in one step give the sum of Gives, up to the last break. What is over that is lost too. A step in which
    /// one of them would be for nothing is refused with EquipmentErrorCodes.MaxBreaks.
    /// </summary>
    [MessagePackObject]
    public sealed class ItemCopy
    {
        [Key(0)] public ItemLook Item { get; set; } = new ItemLook();

        /// <summary>Empty: it can be used up. Else the code that LimitBreakItem would answer.</summary>
        [Key(1)] public string Why { get; set; } = "";

        /// <summary>So many breaks the item gets from it alone.</summary>
        [Key(2)] public int Gives { get; set; }

        /// <summary>Breaks of its own that are lost with it, when it is used alone. Its level is lost in any case.</summary>
        [Key(3)] public int LostBreaks { get; set; }
    }

    [MessagePackObject]
    public sealed class GetItemRequest
    {
        [Key(0)] public long ItemId { get; set; }
    }

    [MessagePackObject]
    public sealed class ItemScreen
    {
        public const int MostCopies = 50;

        [Key(0)] public ItemLook Item { get; set; } = new ItemLook();

        /// <summary>1: enhancing is not open yet.</summary>
        [Key(1)] public int MaxLevel { get; set; }

        /// <summary>One for each level above the one it has. Empty: it has the last.</summary>
        [Key(2)] public ItemLevelStep[] Levels { get; set; } = Array.Empty<ItemLevelStep>();
        [Key(3)] public int MaxBreaks { get; set; }

        /// <summary>One for each break that it does not have. Empty: it has all.</summary>
        [Key(4)] public ItemBreakStep[] Breaks { get; set; } = Array.Empty<ItemBreakStep>();

        /// <summary>Other items of the same kind, at most MostCopies: first those that can be used up, and the least grown of them first.</summary>
        [Key(5)] public ItemCopy[] Copies { get; set; } = Array.Empty<ItemCopy>();

        /// <summary>There are more copies than these.</summary>
        [Key(6)] public bool MoreCopies { get; set; }
    }

    [MessagePackObject]
    public sealed class EnhanceRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }
        [Key(1)] public long ItemId { get; set; }

        /// <summary>ItemLook.Seen of the item.</summary>
        [Key(2)] public string Seen { get; set; } = "";
        [Key(3)] public int ToLevel { get; set; }
    }

    [MessagePackObject]
    public sealed class SeenItem
    {
        [Key(0)] public long ItemId { get; set; }

        /// <summary>ItemLook.Seen of it.</summary>
        [Key(1)] public string Seen { get; set; } = "";
    }

    /// <summary>Either Stones or Copies.</summary>
    [MessagePackObject]
    public sealed class LimitBreakItemRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }
        [Key(1)] public long ItemId { get; set; }

        /// <summary>ItemLook.Seen of the item.</summary>
        [Key(2)] public string Seen { get; set; } = "";

        /// <summary>So many breaks with stones. How many stones that takes is in ItemBreakStep.</summary>
        [Key(3)] public int Stones { get; set; }

        /// <summary>These are used up. At most ItemScreen.MostCopies.</summary>
        [Key(4)] public SeenItem[] Copies { get; set; } = Array.Empty<SeenItem>();
    }

    /// <summary>A copy that was used up.</summary>
    [MessagePackObject]
    public sealed class UsedCopy
    {
        /// <summary>As it was. It is gone now.</summary>
        [Key(0)] public ItemInfo Item { get; set; } = new ItemInfo();

        /// <summary>Breaks of its own that did not go into the other item.</summary>
        [Key(1)] public int LostBreaks { get; set; }
    }

    [MessagePackObject]
    public sealed class ItemReply
    {
        /// <summary>The item after the step, and what the next one would be.</summary>
        [Key(0)] public ItemScreen Now { get; set; } = new ItemScreen();
        [Key(1)] public ItemNumbersInfo Before { get; set; } = new ItemNumbersInfo();
        [Key(2)] public ItemCount[] Paid { get; set; } = Array.Empty<ItemCount>();

        /// <summary>In the order of their ids.</summary>
        [Key(3)] public UsedCopy[] Used { get; set; } = Array.Empty<UsedCopy>();

        /// <summary>What is left of everything paid.</summary>
        [Key(4)] public Balances Balances { get; set; } = new Balances();
    }

    [MessagePackObject]
    public sealed class RecipeLook
    {
        [Key(0)] public string Recipe { get; set; } = "";

        /// <summary>Stands for this recipe, its price, and how often the player used it. So a second tap makes no second item.</summary>
        [Key(1)] public string Seen { get; set; } = "";

        /// <summary>The id of the item that comes out.</summary>
        [Key(2)] public string Makes { get; set; } = "";
        [Key(3)] public ItemType Type { get; set; }
        [Key(4)] public int Stars { get; set; }

        /// <summary>Of the new item.</summary>
        [Key(5)] public ItemNumbersInfo Numbers { get; set; } = new ItemNumbersInfo();

        /// <summary>This chapter of the story must be won. 0: none.</summary>
        [Key(6)] public int AfterChapter { get; set; }

        /// <summary>That is so.</summary>
        [Key(7)] public bool Open { get; set; }

        /// <summary>For one. So many times as much for more.</summary>
        [Key(8)] public ItemNeed[] Needs { get; set; } = Array.Empty<ItemNeed>();

        /// <summary>How many can be made at once now. 0: none, it is not open or something is missing.</summary>
        [Key(9)] public int Most { get; set; }
    }

    [MessagePackObject]
    public sealed class GetRecipesReply
    {
        [Key(0)] public RecipeLook[] Recipes { get; set; } = Array.Empty<RecipeLook>();
    }

    [MessagePackObject]
    public sealed class CraftRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }
        [Key(1)] public string Recipe { get; set; } = "";

        /// <summary>RecipeLook.Seen of the recipe.</summary>
        [Key(2)] public string Seen { get; set; } = "";
        [Key(3)] public int Count { get; set; }
    }

    [MessagePackObject]
    public sealed class CraftReply
    {
        /// <summary>A line for each item: in the box, or in the mail because the box is full. Its Balances hold what is left of everything paid.</summary>
        [Key(0)] public Received Received { get; set; } = new Received();
        [Key(1)] public ItemCount[] Paid { get; set; } = Array.Empty<ItemCount>();

        /// <summary>The recipe as it is now. Of the other recipes only Have, Missing and Most may be different.</summary>
        [Key(2)] public RecipeLook Now { get; set; } = new RecipeLook();
    }

    /// <summary>
    /// Nothing changed. Beside these a step may answer with WalletErrorCodes.NotEnough, and with BoxErrorCodes.ItemLocked or
    /// ItemWorn when that holds for a copy.
    /// </summary>
    public static class EquipmentErrorCodes
    {
        /// <summary>Something is not what the player saw. Load the screen again and let the player decide anew.</summary>
        public const string Changed = "equipment_changed";

        /// <summary>Not open yet for anybody.</summary>
        public const string Closed = "equipment_closed";

        public const string UnknownSlot = "equipment_unknown_slot";

        public const string WrongType = "equipment_wrong_type";

        /// <summary>More stars than the slot takes now. Limit Breaks of the unit may help.</summary>
        public const string TooManyStars = "equipment_too_many_stars";

        /// <summary>Ask the player, then send a new request with TakeFromOther.</summary>
        public const string WornByOther = "equipment_worn_by_other";

        /// <summary>It is in this slot.</summary>
        public const string AlreadyThere = "equipment_already_there";

        /// <summary>The unit wears another item of the same kind.</summary>
        public const string SameKindTwice = "equipment_same_kind_twice";

        public const string SlotEmpty = "equipment_slot_empty";

        /// <summary>The item has this level already, or more.</summary>
        public const string LevelReached = "equipment_level_reached";

        public const string MaxLevel = "equipment_max_level";

        /// <summary>It has all breaks, or fewer would be enough.</summary>
        public const string MaxBreaks = "equipment_max_breaks";

        /// <summary>None, or more than can be done at once.</summary>
        public const string BadCount = "equipment_bad_count";

        /// <summary>An item cannot be used up for itself, nor a copy twice.</summary>
        public const string SameItem = "equipment_same_item";

        /// <summary>It is no copy.</summary>
        public const string OtherKind = "equipment_other_kind";

        public const string UnknownRecipe = "equipment_unknown_recipe";

        /// <summary>Win the chapter first.</summary>
        public const string ChapterNotWon = "equipment_chapter_not_won";
    }
}
