using System;
using Grpc.Core;
using MagicOnion;
using MessagePack;

namespace Game.Contracts
{
    /// <summary>
    /// Wearing, enhancing, limit breaking and crafting. Before each step the app sends the same request to its preview, which
    /// answers with all that the step would do and why it cannot be done, by the same rules. So the app needs no rule of its own.
    /// The step takes the mark of that preview along. Every refused step brings EquipmentRefused: what is missing and how things
    /// are now. With EquipmentErrorCodes.Changed ask for the preview again and let the player decide anew, never tap for them.
    /// Previews and refusals have the form of IGrowthService (ruling R51).
    /// </summary>
    public interface IEquipmentService : IService<IEquipmentService>
    {
        /// <summary>What a unit wears, and all items that could go into one of its slots.</summary>
        UnaryResult<GetUnitEquipmentReply> GetUnitEquipment(GetUnitEquipmentRequest request);

        /// <summary>One item, and its copies.</summary>
        UnaryResult<GetItemReply> GetItem(GetItemRequest request);

        /// <summary>What can be crafted. Nothing that is still to come.</summary>
        UnaryResult<GetRecipesReply> GetRecipes();

        /// <summary>RequestId and Seen of a request mean nothing in a preview.</summary>
        UnaryResult<EquipPreview> GetEquipPreview(EquipRequest request);

        UnaryResult<ItemPreview> GetEnhancePreview(EnhanceRequest request);

        UnaryResult<ItemPreview> GetLimitBreakItemPreview(LimitBreakItemRequest request);

        UnaryResult<CraftPreview> GetCraftPreview(CraftRequest request);

        /// <summary>Puts an item into a slot, or empties the slot. What was in there is taken off.</summary>
        UnaryResult<EquipStep> Equip(EquipRequest request);

        /// <summary>Raises an item to a level and pays all levels on the way.</summary>
        UnaryResult<ItemReply> Enhance(EnhanceRequest request);

        /// <summary>With stones, or with copies that are gone afterwards. Only the cooldown gets shorter.</summary>
        UnaryResult<ItemReply> LimitBreakItem(LimitBreakItemRequest request);

        /// <summary>New items. What has no place in the box waits in the mail.</summary>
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
        [Key(1)] public ItemType Type { get; set; }
        [Key(2)] public int Stars { get; set; }
        [Key(3)] public ItemNumbersInfo Numbers { get; set; } = new ItemNumbersInfo();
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
        [Key(1)] public SlotLook[] Slots { get; set; } = Array.Empty<SlotLook>();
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

        /// <summary>For each slot what EquipPreview.Refused would be without TakeFromOther. Null: it goes in.</summary>
        [Key(1)] public string?[] Slots { get; set; } = Array.Empty<string?>();
    }

    [MessagePackObject]
    public sealed class EquipRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }

        /// <summary>EquipPreview.Seen.</summary>
        [Key(1)] public string Seen { get; set; } = "";
        [Key(2)] public long UnitId { get; set; }

        /// <summary>From 0.</summary>
        [Key(3)] public int Slot { get; set; }

        /// <summary>0: only empty the slot.</summary>
        [Key(4)] public long ItemId { get; set; }

        /// <summary>Also when another unit wears it. The player was shown EquipStep.TakenFrom and said yes.</summary>
        [Key(5)] public bool TakeFromOther { get; set; }
    }

    [MessagePackObject]
    public sealed class EquipPreview
    {
        /// <summary>
        /// Stands for this step and for all that it touches, as it is now. Send it back with the step as it is. Once anything is
        /// different the step is refused, so nothing happens that the player did not see.
        /// </summary>
        [Key(0)] public string Seen { get; set; } = "";

        /// <summary>The code that the step would be refused with. Null: it can be done.</summary>
        [Key(1)] public string? Refused { get; set; }

        /// <summary>What the step will answer. Null when it cannot be done.</summary>
        [Key(2)] public EquipStep? Step { get; set; }
    }

    [MessagePackObject]
    public sealed class EquipStep
    {
        /// <summary>The unit afterwards.</summary>
        [Key(0)] public UnitSlotsLook Unit { get; set; } = new UnitSlotsLook();

        /// <summary>The items that move, as they are afterwards: first the one that is taken off, if there is one.</summary>
        [Key(1)] public ItemLook[] Moved { get; set; } = Array.Empty<ItemLook>();

        /// <summary>The unit that loses the item, as it is afterwards. Null: none does.</summary>
        [Key(2)] public UnitSlotsLook? TakenFrom { get; set; }
    }

    [MessagePackObject]
    public sealed class GetItemRequest
    {
        [Key(0)] public long ItemId { get; set; }
    }

    [MessagePackObject]
    public sealed class GetItemReply
    {
        public const int MostCopies = 50;

        [Key(0)] public ItemLook Item { get; set; } = new ItemLook();

        /// <summary>1: enhancing is not open yet.</summary>
        [Key(1)] public int MaxLevel { get; set; }
        [Key(2)] public int MaxBreaks { get; set; }

        /// <summary>Other items of the same kind, at most MostCopies: first those that can be used up, and the least grown of them first.</summary>
        [Key(3)] public ItemCopy[] Copies { get; set; } = Array.Empty<ItemCopy>();

        /// <summary>There are more copies than these.</summary>
        [Key(4)] public bool MoreCopies { get; set; }
    }

    [MessagePackObject]
    public sealed class ItemCopy
    {
        [Key(0)] public ItemLook Item { get; set; } = new ItemLook();

        /// <summary>Why it cannot be used up, one of the codes that LimitBreakItem answers. Null: it can.</summary>
        [Key(1)] public string? Refused { get; set; }
    }

    [MessagePackObject]
    public sealed class EnhanceRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }

        /// <summary>ItemPreview.Seen.</summary>
        [Key(1)] public string Seen { get; set; } = "";
        [Key(2)] public long ItemId { get; set; }
        [Key(3)] public int ToLevel { get; set; }
    }

    /// <summary>Either Breaks or Copies.</summary>
    [MessagePackObject]
    public sealed class LimitBreakItemRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }

        /// <summary>ItemPreview.Seen.</summary>
        [Key(1)] public string Seen { get; set; } = "";
        [Key(2)] public long ItemId { get; set; }

        /// <summary>So many breaks with stones. How many stones that takes is in the preview.</summary>
        [Key(3)] public int Breaks { get; set; }

        /// <summary>The ids of items that are used up. At most GetItemReply.MostCopies.</summary>
        [Key(4)] public long[] Copies { get; set; } = Array.Empty<long>();
    }

    /// <summary>Before Enhance and LimitBreakItem.</summary>
    [MessagePackObject]
    public sealed class ItemPreview
    {
        /// <summary>As EquipPreview.Seen.</summary>
        [Key(0)] public string Seen { get; set; } = "";

        /// <summary>The code that the step would be refused with. Null: it can be done.</summary>
        [Key(1)] public string? Refused { get; set; }

        /// <summary>How many more are needed. Only with WalletErrorCodes.NotEnough.</summary>
        [Key(2)] public ItemCount[] Missing { get; set; } = Array.Empty<ItemCount>();

        /// <summary>What the step will answer. Also there when only goods are missing, else null when it cannot be done.</summary>
        [Key(3)] public ItemStep? Step { get; set; }

        /// <summary>Those of the copies that cannot be used up, each with its own reason.</summary>
        [Key(4)] public BlockedCopy[] Blocked { get; set; } = Array.Empty<BlockedCopy>();
    }

    [MessagePackObject]
    public sealed class BlockedCopy
    {
        [Key(0)] public long ItemId { get; set; }
        [Key(1)] public string Refused { get; set; } = "";
    }

    [MessagePackObject]
    public sealed class ItemStep
    {
        [Key(0)] public ItemNumbersInfo Before { get; set; } = new ItemNumbersInfo();
        [Key(1)] public ItemLook After { get; set; } = new ItemLook();
        [Key(2)] public NeedInfo[] Price { get; set; } = Array.Empty<NeedInfo>();

        /// <summary>In the order of their ids.</summary>
        [Key(3)] public UsedCopy[] Used { get; set; } = Array.Empty<UsedCopy>();
    }

    /// <summary>A copy that is gone afterwards.</summary>
    [MessagePackObject]
    public sealed class UsedCopy
    {
        /// <summary>As it is before the step. Its level is lost in any case.</summary>
        [Key(0)] public ItemInfo Item { get; set; } = new ItemInfo();

        /// <summary>So many breaks the other item gets from it.</summary>
        [Key(1)] public int Gives { get; set; }

        /// <summary>Breaks of its own that are lost with it.</summary>
        [Key(2)] public int LostBreaks { get; set; }
    }

    [MessagePackObject]
    public sealed class ItemReply
    {
        /// <summary>The same as in the preview.</summary>
        [Key(0)] public ItemStep Step { get; set; } = new ItemStep();

        /// <summary>What is left of everything paid.</summary>
        [Key(1)] public Balances Balances { get; set; } = new Balances();
    }

    [MessagePackObject]
    public sealed class GetRecipesReply
    {
        [Key(0)] public RecipeLook[] Recipes { get; set; } = Array.Empty<RecipeLook>();
    }

    [MessagePackObject]
    public sealed class RecipeLook
    {
        [Key(0)] public string Recipe { get; set; } = "";

        /// <summary>The id of the item that comes out.</summary>
        [Key(1)] public string Makes { get; set; } = "";
        [Key(2)] public ItemType Type { get; set; }
        [Key(3)] public int Stars { get; set; }

        /// <summary>Of the new item.</summary>
        [Key(4)] public ItemNumbersInfo Numbers { get; set; } = new ItemNumbersInfo();

        /// <summary>This chapter of the story must be won. 0: none.</summary>
        [Key(5)] public int AfterChapter { get; set; }

        /// <summary>That is so.</summary>
        [Key(6)] public bool Open { get; set; }

        /// <summary>For one.</summary>
        [Key(7)] public NeedInfo[] Price { get; set; } = Array.Empty<NeedInfo>();

        /// <summary>How many can be made at once now. 0: none, it is not open or something is missing.</summary>
        [Key(8)] public int Most { get; set; }
    }

    [MessagePackObject]
    public sealed class CraftRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }

        /// <summary>CraftPreview.Seen.</summary>
        [Key(1)] public string Seen { get; set; } = "";
        [Key(2)] public string Recipe { get; set; } = "";
        [Key(3)] public int Count { get; set; }
    }

    [MessagePackObject]
    public sealed class CraftPreview
    {
        /// <summary>As EquipPreview.Seen. A step makes it old, so a second tap makes no second item.</summary>
        [Key(0)] public string Seen { get; set; } = "";

        /// <summary>The code that the step would be refused with. Null: it can be done.</summary>
        [Key(1)] public string? Refused { get; set; }

        /// <summary>How many more are needed. Only with WalletErrorCodes.NotEnough.</summary>
        [Key(2)] public ItemCount[] Missing { get; set; } = Array.Empty<ItemCount>();

        /// <summary>What the step will answer. Also there when only goods are missing, else null when it cannot be done.</summary>
        [Key(3)] public CraftStep? Step { get; set; }
    }

    [MessagePackObject]
    public sealed class CraftStep
    {
        /// <summary>The id of the item that comes out.</summary>
        [Key(0)] public string Makes { get; set; } = "";
        [Key(1)] public int Count { get; set; }

        /// <summary>So many of them have no place in the box and wait in the mail.</summary>
        [Key(2)] public int ToMail { get; set; }

        /// <summary>For all of them.</summary>
        [Key(3)] public NeedInfo[] Price { get; set; } = Array.Empty<NeedInfo>();
    }

    [MessagePackObject]
    public sealed class CraftReply
    {
        /// <summary>The same as in the preview.</summary>
        [Key(0)] public CraftStep Step { get; set; } = new CraftStep();

        /// <summary>A line for each item. Its Balances hold what is left of everything paid.</summary>
        [Key(1)] public Received Received { get; set; } = new Received();
    }

    /// <summary>
    /// Comes with a refused step, beside the code, as GrowthRefused does. Nothing was charged and the request id is free again.
    /// Draw from it what the step was about. It holds no new mark: that comes with the next preview.
    /// </summary>
    [MessagePackObject]
    public sealed class EquipmentRefused
    {
        public const string Trailer = "equipment-refused-bin";

        /// <summary>How many more are needed for what was asked. Only with WalletErrorCodes.NotEnough.</summary>
        [Key(0)] public ItemCount[] Missing { get; set; } = Array.Empty<ItemCount>();

        /// <summary>With Equip: the unit as it is now.</summary>
        [Key(1)] public UnitSlotsLook? Unit { get; set; }

        /// <summary>
        /// With Equip: the line of the item asked for, as GetUnitEquipment has it now. Null: it is gone, or no slot takes its
        /// type. The other lines are too many for here.
        /// </summary>
        [Key(2)] public WearChoice? Choice { get; set; }

        /// <summary>With Enhance and LimitBreakItem: the screen of the item, as GetItem has it now.</summary>
        [Key(3)] public GetItemReply? Item { get; set; }

        /// <summary>With Craft: the recipe as it is now.</summary>
        [Key(4)] public RecipeLook? Recipe { get; set; }

        /// <summary>Null when the refusal brings none, such as not_found, bad_request or a recipe that is not there.</summary>
        public static EquipmentRefused? Of(RpcException refusal)
        {
            foreach (var entry in refusal.Trailers)
                if (entry.Key == Trailer) return MessagePackSerializer.Deserialize<EquipmentRefused>(entry.ValueBytes);
            return null;
        }
    }

    /// <summary>
    /// Nothing changed. Beside these a step may answer with WalletErrorCodes.NotEnough, and with BoxErrorCodes.ItemLocked or
    /// ItemWorn when that holds for a copy.
    /// </summary>
    public static class EquipmentErrorCodes
    {
        /// <summary>Something is not as in the preview, or is gone. Ask for the preview again and let the player decide anew.</summary>
        public const string Changed = "equipment_changed";

        /// <summary>Not open yet for anybody.</summary>
        public const string Closed = "equipment_closed";

        public const string UnknownSlot = "equipment_unknown_slot";

        public const string WrongType = "equipment_wrong_type";

        /// <summary>More stars than the slot takes now. Limit Breaks of the unit may help.</summary>
        public const string TooManyStars = "equipment_too_many_stars";

        /// <summary>Ask for the preview with TakeFromOther. It shows the unit that would lose the item.</summary>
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
