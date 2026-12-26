using System;
using Grpc.Core;
using MagicOnion;
using MessagePack;

namespace Game.Contracts
{
    /// <summary>
    /// Items for gold (rulings R51, R61). The app shows GetSellPreview, asks the player, puts the Seen of it into the same request and
    /// sends that to Sell. All of the list is sold or nothing. A refused sale brings SellingRefused. Nothing brings a sold item back, so
    /// say in the question what is Grown, LastOfKind or has 5 stars.
    /// </summary>
    public interface ISellingService : IService<ISellingService>
    {
        /// <summary>What items sell for, and what is sold by itself.</summary>
        UnaryResult<GetSellingReply> GetSelling();

        /// <summary>RequestId and Seen of the request mean nothing here.</summary>
        UnaryResult<SellPreview> GetSellPreview(SellRequest request);

        UnaryResult<SellReply> Sell(SellRequest request);

        /// <summary>What is sold by itself from now on. The answer is what holds now.</summary>
        UnaryResult<AutoSell> ChooseAutoSell(ChooseAutoSellRequest request);
    }

    /// <summary>
    /// Which copies are sold by themselves when they drop in a battle or a room. Never the first item of its kind, one with a break, the
    /// main item of a stage, anything from a stage of an event, or a reward. There is no switch for 5 stars. Off at first.
    /// </summary>
    [MessagePackObject]
    public sealed class AutoSell
    {
        [Key(0)] public bool ThreeStars { get; set; }
        [Key(1)] public bool FourStars { get; set; }
    }

    [MessagePackObject]
    public sealed class GetSellingReply
    {
        [Key(0)] public AutoSell Auto { get; set; } = new AutoSell();

        /// <summary>The fewest stars first.</summary>
        [Key(1)] public SellPrice[] Prices { get; set; } = Array.Empty<SellPrice>();
    }

    [MessagePackObject]
    public sealed class SellPrice
    {
        [Key(0)] public int Stars { get; set; }
        [Key(1)] public int Gold { get; set; }
    }

    [MessagePackObject]
    public sealed class ChooseAutoSellRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }

        /// <summary>Both as they are to be, also the one that the player did not touch.</summary>
        [Key(1)] public AutoSell Auto { get; set; } = new AutoSell();
    }

    [MessagePackObject]
    public sealed class SellRequest : IChangeRequest
    {
        public const int Most = 100;

        [Key(0)] public Guid RequestId { get; set; }

        /// <summary>SellPreview.Seen.</summary>
        [Key(1)] public string Seen { get; set; } = "";

        /// <summary>1 to Most ids of items, each once.</summary>
        [Key(2)] public long[] Items { get; set; } = Array.Empty<long>();
    }

    [MessagePackObject]
    public sealed class SellPreview
    {
        /// <summary>
        /// Stands for this sale and for all that is shown of it. Send it back with the sale as it is. Once anything is different the sale
        /// is refused, so nothing goes that the player did not see.
        /// </summary>
        [Key(0)] public string Seen { get; set; } = "";

        /// <summary>The code that the sale would be refused with: that of the first of Blocked. Null: it can be done.</summary>
        [Key(1)] public string? Refused { get; set; }

        /// <summary>What the sale will answer. Null when it cannot be done.</summary>
        [Key(2)] public SellStep? Step { get; set; }

        /// <summary>Every item that keeps the list from being sold, once, in the order of the request. Leave them out and ask again.</summary>
        [Key(3)] public BlockedSale[] Blocked { get; set; } = Array.Empty<BlockedSale>();
    }

    [MessagePackObject]
    public sealed class BlockedSale
    {
        [Key(0)] public long ItemId { get; set; }

        /// <summary>BoxErrorCodes.ItemLocked or ItemWorn, or SellingErrorCodes.Gone or Twice.</summary>
        [Key(1)] public string Refused { get; set; } = "";
    }

    [MessagePackObject]
    public sealed class SellStep
    {
        /// <summary>In the order of the request.</summary>
        [Key(0)] public SellLine[] Items { get; set; } = Array.Empty<SellLine>();

        /// <summary>For all of them.</summary>
        [Key(1)] public long Gold { get; set; }
    }

    [MessagePackObject]
    public sealed class SellLine
    {
        [Key(0)] public ItemLook Item { get; set; } = new ItemLook();
        [Key(1)] public int Gold { get; set; }

        /// <summary>It has levels or breaks. They are lost, and nothing is paid for them.</summary>
        [Key(2)] public bool Grown { get; set; }

        /// <summary>Afterwards the box has none of this kind.</summary>
        [Key(3)] public bool LastOfKind { get; set; }
    }

    [MessagePackObject]
    public sealed class SellReply
    {
        /// <summary>The same as in the preview.</summary>
        [Key(0)] public SellStep Step { get; set; } = new SellStep();

        /// <summary>The gold there is now.</summary>
        [Key(1)] public Balances Balances { get; set; } = new Balances();
    }

    /// <summary>
    /// What a won battle sold by itself. These items never came into the box or the mail, so they have no line in Received. Its Balances
    /// already hold the gold.
    /// </summary>
    [MessagePackObject]
    public sealed class AutoSold
    {
        /// <summary>One for each kind.</summary>
        [Key(0)] public AutoSoldLine[] Items { get; set; } = Array.Empty<AutoSoldLine>();

        /// <summary>For all of them.</summary>
        [Key(1)] public long Gold { get; set; }
    }

    [MessagePackObject]
    public sealed class AutoSoldLine
    {
        /// <summary>The id in the config.</summary>
        [Key(0)] public string Item { get; set; } = "";
        [Key(1)] public int Stars { get; set; }
        [Key(2)] public int Count { get; set; }

        /// <summary>For all of this line.</summary>
        [Key(3)] public long Gold { get; set; }
    }

    /// <summary>Comes with a refused sale, beside the code, as EquipmentRefused does. Nothing was sold and the request id is free again.</summary>
    [MessagePackObject]
    public sealed class SellingRefused
    {
        public const string Trailer = "selling-refused-bin";

        /// <summary>As SellPreview.Blocked, as it is now.</summary>
        [Key(0)] public BlockedSale[] Blocked { get; set; } = Array.Empty<BlockedSale>();

        /// <summary>Those of the list that are still there, as they are now.</summary>
        [Key(1)] public ItemInfo[] Items { get; set; } = Array.Empty<ItemInfo>();

        /// <summary>Null when the refusal brings none, such as bad_request.</summary>
        public static SellingRefused? Of(RpcException refusal)
        {
            foreach (var entry in refusal.Trailers)
                if (entry.Key == Trailer) return MessagePackSerializer.Deserialize<SellingRefused>(entry.ValueBytes);
            return null;
        }
    }

    /// <summary>Nothing changed. Beside these a sale may answer with BoxErrorCodes.ItemLocked and ItemWorn.</summary>
    public static class SellingErrorCodes
    {
        /// <summary>Something is not as in the preview. Ask for the preview again and let the player decide anew.</summary>
        public const string Changed = "selling_changed";

        /// <summary>There is no such item, or it is not this player's.</summary>
        public const string Gone = "selling_item_gone";

        /// <summary>The list has it more than once.</summary>
        public const string Twice = "selling_item_twice";
    }
}
