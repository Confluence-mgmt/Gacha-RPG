using System;
using MagicOnion;
using MessagePack;

namespace Game.Contracts
{
    /// <summary>
    /// What is left of the Monthly Card and the Starter Pack after they were bought with IPurchasesService. All times are the server's, in
    /// milliseconds since 1970, UTC.
    /// </summary>
    public interface IPacksService : IService<IPacksService>
    {
        /// <summary>Also before the purchase: the ticket then shows what it will offer.</summary>
        UnaryResult<PacksInfo> GetPacks();

        /// <summary>
        /// The crystals of all days of the card that have come and were not taken, those of missed days too. Call it at every start and after a
        /// card was bought. If there are none it says 0 and is no error.
        /// </summary>
        UnaryResult<CardDaysReply> TakeCardDays(TakeCardDaysRequest request);

        /// <summary>One unit for the ticket. A refusal (PacksErrorCodes) brings PacksRefused in a trailer.</summary>
        UnaryResult<UseTicketReply> UseTicket(UseTicketRequest request);
    }

    [MessagePackObject]
    public sealed class PacksInfo
    {
        [Key(0)] public long NowMs { get; set; }

        /// <summary>Then the next day of the game begins, and with it the next one of a card.</summary>
        [Key(1)] public long DayEndsAtMs { get; set; }

        [Key(2)] public CardInfo Card { get; set; } = new CardInfo();

        [Key(3)] public TicketInfo Ticket { get; set; } = new TicketInfo();
    }

    /// <summary>All cards of the player together. They run one after the other.</summary>
    [MessagePackObject]
    public sealed class CardInfo
    {
        /// <summary>What TakeCardDays would give now. They count as bought.</summary>
        [Key(0)] public long CrystalsReady { get; set; }

        /// <summary>Of so many days.</summary>
        [Key(1)] public int DaysReady { get; set; }

        /// <summary>After today, without those that are ready.</summary>
        [Key(2)] public int DaysToCome { get; set; }
    }

    public enum TicketState
    {
        /// <summary>The Starter Pack was not bought.</summary>
        None = 0,
        /// <summary>It can be used now.</summary>
        Ready = 1,
        Used = 2,
        /// <summary>The money for the pack went back before the ticket was used.</summary>
        TakenBack = 3,
    }

    [MessagePackObject]
    public sealed class TicketInfo
    {
        [Key(0)] public TicketState State { get; set; }

        /// <summary>The Starter Pack that it came with, or with which it can be bought. Empty: there is none for sale.</summary>
        [Key(1)] public string Offer { get; set; } = "";

        /// <summary>The ids of the units to choose from.</summary>
        [Key(2)] public string[] Units { get; set; } = Array.Empty<string>();

        /// <summary>What it was used for. Null: nothing yet.</summary>
        [Key(3)] public string? Chosen { get; set; }

        /// <summary>The first Luck of the unit, whichever it is. No chance is in it: say it before the purchase.</summary>
        [Key(4)] public int Luck { get; set; }

        /// <summary>Of Units those that this player has with every break already. One more comes as so many tokens: say it before the purchase and before the choice.</summary>
        [Key(5)] public TicketTokens[] AsTokens { get; set; } = Array.Empty<TicketTokens>();
    }

    [MessagePackObject]
    public sealed class TicketTokens
    {
        [Key(0)] public string Unit { get; set; } = "";

        [Key(1)] public int Count { get; set; }
    }

    [MessagePackObject]
    public sealed class TakeCardDaysRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }
    }

    [MessagePackObject]
    public sealed class CardDaysReply
    {
        /// <summary>What came now. A debt after a refund is paid with it first: see Balances.CrystalsOwed.</summary>
        [Key(0)] public long Crystals { get; set; }

        /// <summary>For so many days.</summary>
        [Key(1)] public int Days { get; set; }

        /// <summary>Null: nothing came, so nothing changed.</summary>
        [Key(2)] public Balances? Balances { get; set; }

        [Key(3)] public PacksInfo Now { get; set; } = new PacksInfo();
    }

    [MessagePackObject]
    public sealed class UseTicketRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }

        /// <summary>One of TicketInfo.Units.</summary>
        [Key(1)] public string Unit { get; set; } = "";
    }

    [MessagePackObject]
    public sealed class UseTicketReply
    {
        [Key(0)] public Received Received { get; set; } = new Received();

        [Key(1)] public PacksInfo Now { get; set; } = new PacksInfo();
    }

    /// <summary>In the trailer of a refused UseTicket.</summary>
    [MessagePackObject]
    public sealed class PacksRefused
    {
        public const string Trailer = "packs-refused-bin";

        [Key(0)] public PacksInfo Now { get; set; } = new PacksInfo();
    }

    public static class PacksErrorCodes
    {
        /// <summary>There is no ticket, or it went when the money went back.</summary>
        public const string NoTicket = "packs_no_ticket";

        /// <summary>It was used.</summary>
        public const string TicketUsed = "packs_ticket_used";

        /// <summary>The ticket does not offer this unit.</summary>
        public const string NotOffered = "packs_not_offered";
    }
}
