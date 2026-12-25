using System;
using Grpc.Core;
using MagicOnion;
using MessagePack;

namespace Game.Contracts
{
    /// <summary>
    /// All shops that take something the player earned, and the events. Everything here is what the server will really do: show it
    /// as it is and work nothing out again. All times are the server's, in milliseconds since 1970, UTC. Count down from NowMs,
    /// never from the phone's clock. An end that is shown is the real one.
    /// </summary>
    public interface IShopsService : IService<IShopsService>
    {
        /// <summary>The shops that are open now, for the list.</summary>
        UnaryResult<GetShopsReply> GetShops();

        /// <summary>ErrorCodes.NotFound when there is no such shop, ShopsErrorCodes.Closed when it was there and is over.</summary>
        UnaryResult<ShopPageInfo> GetShop(GetShopRequest request);

        /// <summary>Some pieces of one line. A refusal charges nothing and says more in ShopsRefused.</summary>
        UnaryResult<BuyReply> Buy(BuyRequest request);

        /// <summary>The events that are on, and those whose shop is still open.</summary>
        UnaryResult<GetEventsReply> GetEvents();

        /// <summary>What of the player's event currency was turned into gold when a shop closed, the newest first. The gold itself is in the mail.</summary>
        UnaryResult<GetLeftoversReply> GetLeftovers();
    }

    /// <summary>Two things that a line can give and that are not in the config. All others are ids of a currency, a material, a unit or a piece of equipment.</summary>
    public static class ShopsItems
    {
        /// <summary>One more place in the box for a unit.</summary>
        public const string UnitPlaces = "unit_places";

        /// <summary>One more place in the box for a piece of equipment.</summary>
        public const string ItemPlaces = "item_places";
    }

    /// <summary>How often the stock of a line is new. It is one for each player, not for all together.</summary>
    public enum StockEvery
    {
        Day = 0,
        Week = 1,
        Month = 2,
        /// <summary>Once for the whole event.</summary>
        Event = 3,
        /// <summary>Once for ever.</summary>
        Ever = 4,
    }

    [MessagePackObject]
    public sealed class GetShopsReply
    {
        [Key(0)] public long NowMs { get; set; }

        [Key(1)] public ShopInfo[] Shops { get; set; } = Array.Empty<ShopInfo>();
    }

    [MessagePackObject]
    public sealed class ShopInfo
    {
        /// <summary>The id in the config. The name is in the strings file.</summary>
        [Key(0)] public string Id { get; set; } = "";

        /// <summary>From this moment on nothing is sold any more. 0: no end.</summary>
        [Key(1)] public long ClosesAtMs { get; set; }
    }

    [MessagePackObject]
    public sealed class GetShopRequest
    {
        [Key(0)] public string Shop { get; set; } = "";
    }

    [MessagePackObject]
    public sealed class ShopPageInfo
    {
        [Key(0)] public long NowMs { get; set; }

        [Key(1)] public ShopInfo Shop { get; set; } = new ShopInfo();

        /// <summary>In the order of the screen.</summary>
        [Key(2)] public ShopLineInfo[] Lines { get; set; } = Array.Empty<ShopLineInfo>();

        /// <summary>The most pieces in one purchase.</summary>
        [Key(3)] public int MostAtOnce { get; set; }
    }

    [MessagePackObject]
    public sealed class ShopLineInfo
    {
        /// <summary>The id in the config.</summary>
        [Key(0)] public string Id { get; set; } = "";

        /// <summary>
        /// Stands for what the player sees here: goods, price, stock and what they bought. Send it back with Buy as it is. It
        /// is another one after each purchase, so a second tap buys nothing.
        /// </summary>
        [Key(1)] public string Seen { get; set; } = "";

        /// <summary>What one piece gives.</summary>
        [Key(2)] public ItemCount[] Gives { get; set; } = Array.Empty<ItemCount>();

        /// <summary>What one piece costs, all of it together.</summary>
        [Key(3)] public ItemCount[] Price { get; set; } = Array.Empty<ItemCount>();

        /// <summary>The whole stock of this player. 0: without end, then the next three mean nothing.</summary>
        [Key(4)] public int Stock { get; set; }

        [Key(5)] public StockEvery StockEvery { get; set; }

        /// <summary>How many the player can still buy.</summary>
        [Key(6)] public long Left { get; set; }

        /// <summary>When the stock is new. 0: never, or not before the shop closes.</summary>
        [Key(7)] public long NewStockAtMs { get; set; }

        /// <summary>The code with which Buy would refuse one piece now. Null: it can be bought.</summary>
        [Key(8)] public string? Refused { get; set; }

        /// <summary>How many more are needed for one piece. Only with WalletErrorCodes.NotEnough.</summary>
        [Key(9)] public ItemCount[] Missing { get; set; } = Array.Empty<ItemCount>();

        /// <summary>
        /// Which units in Gives come as Dupe Tokens, because the player has a copy with every break it can have. Say so before
        /// they buy.
        /// </summary>
        [Key(10)] public BecomesInfo[] Becomes { get; set; } = Array.Empty<BecomesInfo>();
    }

    [MessagePackObject]
    public sealed class BecomesInfo
    {
        [Key(0)] public string Unit { get; set; } = "";

        /// <summary>For all of this unit in one piece.</summary>
        [Key(1)] public ItemCount Gives { get; set; } = new ItemCount();
    }

    [MessagePackObject]
    public sealed class BuyRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }

        [Key(1)] public string Shop { get; set; } = "";

        [Key(2)] public string Line { get; set; } = "";

        /// <summary>How many pieces, from 1 to ShopPageInfo.MostAtOnce.</summary>
        [Key(3)] public int Count { get; set; }

        /// <summary>ShopLineInfo.Seen, as the player saw it.</summary>
        [Key(4)] public string Seen { get; set; } = "";
    }

    [MessagePackObject]
    public sealed class BuyReply
    {
        /// <summary>What came and where it is: in the box or in the mail. Its Balances also hold what was paid. Places of the box are not in it.</summary>
        [Key(0)] public Received Received { get; set; } = new Received();

        /// <summary>The shop after this purchase.</summary>
        [Key(1)] public ShopPageInfo Shop { get; set; } = new ShopPageInfo();

        /// <summary>All places in the box now, as in GetBoxReply.</summary>
        [Key(2)] public int UnitPlaces { get; set; }

        [Key(3)] public int ItemPlaces { get; set; }
    }

    public enum EventKind
    {
        /// <summary>Stages of its own, and copies of one unit in its shop.</summary>
        Unit = 0,
        /// <summary>Currency from every stage that costs energy. The last line of its shop is gold without end.</summary>
        Collection = 1,
    }

    [MessagePackObject]
    public sealed class GetEventsReply
    {
        [Key(0)] public long NowMs { get; set; }

        [Key(1)] public EventInfo[] Events { get; set; } = Array.Empty<EventInfo>();
    }

    [MessagePackObject]
    public sealed class EventInfo
    {
        /// <summary>The id in the config.</summary>
        [Key(0)] public string Id { get; set; } = "";

        [Key(1)] public EventKind Kind { get; set; }

        [Key(2)] public long StartsAtMs { get; set; }

        /// <summary>A battle that begins before this moment still gives its currency, however long it takes.</summary>
        [Key(3)] public long EndsAtMs { get; set; }

        /// <summary>At this moment the shop closes, and what is left of the currency turns into gold.</summary>
        [Key(4)] public long ShopClosesAtMs { get; set; }

        /// <summary>False: over, only the shop is still open.</summary>
        [Key(5)] public bool Earning { get; set; }

        /// <summary>For GetShop.</summary>
        [Key(6)] public string Shop { get; set; } = "";

        [Key(7)] public string Currency { get; set; } = "";

        /// <summary>How much of it the player has.</summary>
        [Key(8)] public long Held { get; set; }

        /// <summary>Gold for each piece that is left when the shop closes.</summary>
        [Key(9)] public int LeftoverGold { get; set; }

        /// <summary>Collection: currency of a won stage for each point of energy that it costs. Else 0.</summary>
        [Key(10)] public int CurrencyPerEnergy { get; set; }

        /// <summary>Unit: the id of the unit. Else null.</summary>
        [Key(11)] public string? Unit { get; set; }

        /// <summary>Unit: its stages. Else empty.</summary>
        [Key(12)] public EventStageInfo[] Stages { get; set; } = Array.Empty<EventStageInfo>();
    }

    [MessagePackObject]
    public sealed class EventStageInfo
    {
        [Key(0)] public string Stage { get; set; } = "";

        /// <summary>What one win gives.</summary>
        [Key(1)] public int Currency { get; set; }

        [Key(2)] public bool CoopBoss { get; set; }
    }

    [MessagePackObject]
    public sealed class GetLeftoversReply
    {
        /// <summary>The last 50.</summary>
        [Key(0)] public LeftoverInfo[] Leftovers { get; set; } = Array.Empty<LeftoverInfo>();
    }

    [MessagePackObject]
    public sealed class LeftoverInfo
    {
        [Key(0)] public string Event { get; set; } = "";

        /// <summary>So much of its currency is gone.</summary>
        [Key(1)] public ItemCount Took { get; set; } = new ItemCount();

        /// <summary>So much came for it.</summary>
        [Key(2)] public ItemCount Gave { get; set; } = new ItemCount();

        /// <summary>The mail that brought it: MailInfo.Id. Its reason is "Shops.Leftovers".</summary>
        [Key(3)] public long MailId { get; set; }

        [Key(4)] public long AtMs { get; set; }
    }

    /// <summary>
    /// Comes with a refused purchase, beside the code. gRPC's own way to say more than a code: a binary trailer (grpc.io/docs/guides/error,
    /// "Richer error model"). Nothing was charged and the request id is free again. Only the one line and not the whole shop, because
    /// some phones take no more than 16 KB of trailers.
    /// </summary>
    [MessagePackObject]
    public sealed class ShopsRefused
    {
        public const string Trailer = "shops-refused-bin";

        [Key(0)] public long NowMs { get; set; }

        /// <summary>The line as it is now. Draw it again and let the player tap again, never tap for them. Null: it is gone, or the shop is.</summary>
        [Key(1)] public ShopLineInfo? Line { get; set; }

        /// <summary>How many more are needed for all pieces that were asked for. Only with WalletErrorCodes.NotEnough.</summary>
        [Key(2)] public ItemCount[] Missing { get; set; } = Array.Empty<ItemCount>();

        /// <summary>Of this it would be more than anybody can have. Only with ShopsErrorCodes.NoRoom.</summary>
        [Key(3)] public string? Full { get; set; }

        /// <summary>Null when the refusal brings none, such as not_found or bad_request.</summary>
        public static ShopsRefused? Of(RpcException refusal)
        {
            foreach (var entry in refusal.Trailers)
                if (entry.Key == Trailer) return MessagePackSerializer.Deserialize<ShopsRefused>(entry.ValueBytes);
            return null;
        }
    }

    /// <summary>Nothing changed. Beside these Buy may answer with WalletErrorCodes.NotEnough.</summary>
    public static class ShopsErrorCodes
    {
        /// <summary>It was open and is over.</summary>
        public const string Closed = "shops_closed";

        /// <summary>This shop does not have the line, or not any more. Load the shop again.</summary>
        public const string LineGone = "shops_line_gone";

        /// <summary>Price, goods or stock are not what the player saw, or they bought of it meanwhile.</summary>
        public const string Changed = "shops_changed";

        /// <summary>Fewer than one piece.</summary>
        public const string BadCount = "shops_bad_count";

        public const string TooManyAtOnce = "shops_too_many_at_once";

        public const string SoldOut = "shops_sold_out";

        /// <summary>Something is left, but not that many.</summary>
        public const string NotEnoughLeft = "shops_not_enough_left";

        /// <summary>The player could not hold it all, so they would pay for nothing.</summary>
        public const string NoRoom = "shops_no_room";
    }

    /// <summary>From calls that begin or end a fight.</summary>
    public static class EventsErrorCodes
    {
        /// <summary>The stage belongs to an event that is over.</summary>
        public const string Over = "events_over";

        /// <summary>What this fight earned was given before.</summary>
        public const string AlreadyPaid = "events_already_paid";
    }
}
