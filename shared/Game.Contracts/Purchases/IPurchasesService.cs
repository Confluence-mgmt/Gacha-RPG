using System;
using MagicOnion;
using MessagePack;

namespace Game.Contracts
{
    /// <summary>
    /// What is bought with money. The order is always: StartPurchase, then the window of the store with our id in the purchase, then
    /// DeliverPurchase, and only when that says Finish the app finishes the purchase at the store. At every start the app delivers
    /// everything that the store still has unfinished. All times are the server's, in milliseconds since 1970, UTC.
    /// </summary>
    public interface IPurchasesService : IService<IPurchasesService>
    {
        /// <summary>What can be bought, and why not.</summary>
        UnaryResult<PurchasesInfo> GetPurchases(GetPurchasesRequest request);

        /// <summary>
        /// Before the store is asked. A refusal (PrivacyErrorCodes or PurchasesErrorCodes) brings PurchasesRefused in a trailer, and
        /// then the window of the store must not open. An older start of the same offer goes on, and counts for the limit until it is cancelled or over.
        /// </summary>
        UnaryResult<PurchaseStarted> StartPurchase(StartPurchaseRequest request);

        /// <summary>The window of the store closed and nothing was paid. Money that comes all the same is still booked.</summary>
        UnaryResult<PurchasesInfo> CancelPurchase(CancelPurchaseRequest request);

        /// <summary>
        /// The window of Apple closed with "pending": a parent still has to say yes. Apple gives nothing then that could be delivered, so the app
        /// says it itself. The start holds its part of the limit for longer, once, and cannot be cancelled. Nothing is given. A start that is over
        /// or paid stays so: the answer shows it. At Google deliver the purchase instead, which proves it.
        /// </summary>
        UnaryResult<PurchasesInfo> SayPurchaseWaits(SayPurchaseWaitsRequest request);

        /// <summary>
        /// The store says that something was paid, or at Google also that it waits. As often as wanted, from any phone: it counts once and has the same answer.
        /// ErrorCodes.TryAgain or PurchasesErrorCodes.StoreAway: keep it and send it again. PurchasesErrorCodes.NotGood: it proves nothing.
        /// </summary>
        UnaryResult<PurchaseReceipt> DeliverPurchase(DeliverPurchaseRequest request);

        /// <summary>What the player bought so far and how each of it stands now, the newest first, one page at a time. It changes nothing and asks no store.</summary>
        UnaryResult<MyPurchasesInfo> GetMyPurchases(GetMyPurchasesRequest request);
    }

    /// <summary>Where the money is paid. Stored: never change a number.</summary>
    public enum PurchaseStore
    {
        None = 0,
        Apple = 1,
        Google = 2,
    }

    public enum PurchaseOutcome
    {
        None = 0,
        /// <summary>Everything arrived. Ask for the wallet again.</summary>
        Given = 1,
        /// <summary>For cash or for a parent. Nothing arrived yet, and nobody knows when it will.</summary>
        Waiting = 2,
        /// <summary>It was declined, ran out, or the money went back. Nothing was given.</summary>
        NotPaid = 3,
        /// <summary>Paid, but it cannot be given now. Support has it. Send it again at the next start.</summary>
        Held = 4,
        /// <summary>This account may not have it, and the money goes back. The app must not finish it: what is finished the store no longer gives back by itself.</summary>
        MoneyBack = 5,
        /// <summary>It was started with another account, and that one got it.</summary>
        OtherAccount = 6,
    }

    [MessagePackObject]
    public sealed class GetPurchasesRequest
    {
        /// <summary>The store of this phone.</summary>
        [Key(0)] public PurchaseStore Store { get; set; }
    }

    [MessagePackObject]
    public sealed class PurchasesInfo
    {
        [Key(0)] public long NowMs { get; set; }

        /// <summary>By id, not in the order of a screen.</summary>
        [Key(1)] public PurchaseOfferInfo[] Offers { get; set; } = Array.Empty<PurchaseOfferInfo>();

        /// <summary>Buying is paused until then, because money went back for too many purchases (PurchasesErrorCodes.Paused). Null: it is not.</summary>
        [Key(2)] public long? PausedUntilMs { get; set; }
    }

    [MessagePackObject]
    public sealed class PurchaseOfferInfo
    {
        /// <summary>The id in money.json. What it gives stands there, the price comes from the store.</summary>
        [Key(0)] public string Id { get; set; } = "";

        /// <summary>The next one gives double, because it is the first of this size.</summary>
        [Key(1)] public bool IsDouble { get; set; }

        /// <summary>One is paid for and waits for cash or for a parent.</summary>
        [Key(2)] public bool Waits { get; set; }

        /// <summary>The code with which StartPurchase would refuse it now. Null: it can be bought.</summary>
        [Key(3)] public string? Refused { get; set; }

        /// <summary>So much it counts for the monthly limit, whatever money the store takes. It is no price: that comes from the store.</summary>
        [Key(4)] public long UsCents { get; set; }
    }

    [MessagePackObject]
    public sealed class StartPurchaseRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }

        [Key(1)] public PurchaseStore Store { get; set; }

        [Key(2)] public string Offer { get; set; } = "";

        /// <summary>
        /// Only for an offer out of BannerInfo.Direct, and then all three as in PullRequest, from the page that the player saw. Refused with the same
        /// codes as a pull: not found, SummonErrorCodes.BannerClosed, BannerChanged and CountersMoved.
        /// </summary>
        [Key(3)] public string Banner { get; set; } = "";

        /// <summary>BannerInfo.Version.</summary>
        [Key(4)] public string BannerVersion { get; set; } = "";

        /// <summary>BannerInfo.Counters.Pulls.</summary>
        [Key(5)] public int SeenPulls { get; set; }
    }

    [MessagePackObject]
    public sealed class PurchaseStarted
    {
        /// <summary>Without any meaning. Give it to the store with the purchase: Apple's appAccountToken, Google's obfuscated account id.</summary>
        [Key(0)] public Guid PurchaseId { get; set; }

        /// <summary>So long it holds its part of the monthly limit.</summary>
        [Key(1)] public long HeldUntilMs { get; set; }
    }

    [MessagePackObject]
    public sealed class CancelPurchaseRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }

        [Key(1)] public Guid PurchaseId { get; set; }

        /// <summary>For the answer.</summary>
        [Key(2)] public PurchaseStore Store { get; set; }
    }

    [MessagePackObject]
    public sealed class SayPurchaseWaitsRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }

        [Key(1)] public Guid PurchaseId { get; set; }

        /// <summary>For the answer.</summary>
        [Key(2)] public PurchaseStore Store { get; set; }
    }

    [MessagePackObject]
    public sealed class DeliverPurchaseRequest : IChangeRequest
    {
        /// <summary>
        /// The same one only while no answer came. After an answer a new one for the next try: else what waited or was held yesterday gets
        /// yesterday's answer, though it was paid meanwhile.
        /// </summary>
        [Key(0)] public Guid RequestId { get; set; }

        [Key(1)] public PurchaseStore Store { get; set; }

        /// <summary>Apple: the signed transaction. Google: the purchase token.</summary>
        [Key(2)] public string Proof { get; set; } = "";
    }

    [MessagePackObject]
    public sealed class PurchaseReceipt
    {
        [Key(0)] public PurchaseOutcome Outcome { get; set; }

        /// <summary>The id in money.json. Empty when it is not known.</summary>
        [Key(1)] public string Offer { get; set; } = "";

        /// <summary>
        /// What this account got, with the doubling. They count as bought. For a direct pull 0: the result waits in IDirectPullService. More than 0
        /// there: the banner was over or no longer as shown when the money came, so its price came in crystals, and a mail says so.
        /// </summary>
        [Key(2)] public long Crystals { get; set; }

        [Key(3)] public bool WasDouble { get; set; }

        /// <summary>It arrived, here or at the account that started it, and the app may finish it at the store. Else it must not, also with MoneyBack: the store would think that all is well.</summary>
        [Key(4)] public bool Finish { get; set; }
    }

    [MessagePackObject]
    public sealed class GetMyPurchasesRequest
    {
        /// <summary>MyPurchasesInfo.More of the page before. Null: the first page.</summary>
        [Key(0)] public MyPurchasesPlace? After { get; set; }
    }

    /// <summary>Where the next page begins. Give it back as it came.</summary>
    [MessagePackObject]
    public sealed class MyPurchasesPlace
    {
        [Key(0)] public long AtMicroseconds { get; set; }

        /// <summary>So many of that very moment were shown.</summary>
        [Key(1)] public int Skip { get; set; }
    }

    [MessagePackObject]
    public sealed class MyPurchasesInfo
    {
        [Key(0)] public long NowMs { get; set; }

        [Key(1)] public MyPurchaseInfo[] Purchases { get; set; } = Array.Empty<MyPurchaseInfo>();

        /// <summary>Null: these are the last ones.</summary>
        [Key(2)] public MyPurchasesPlace? More { get; set; }
    }

    /// <summary>What we know of it. An app that does not know a number says only that it does not.</summary>
    public enum MyPurchaseState
    {
        None = 0,
        /// <summary>The store may have been opened, and we have heard of no payment. After UntilMs it is no longer in the list.</summary>
        Begun = 1,
        /// <summary>For cash or for a parent, until UntilMs.</summary>
        Waiting = 2,
        /// <summary>It waited, and no payment came. If one still comes it is booked.</summary>
        NotPaid = 3,
        /// <summary>Paid, and everything arrived. Refund says what became of it since.</summary>
        Given = 4,
        /// <summary>Paid, and nothing was given. Support has it.</summary>
        Held = 5,
        /// <summary>This account may not have it. Nothing was given, and the store was or will be told to pay back.</summary>
        MoneyBack = 6,
        /// <summary>It could not be given, and by now the store does not know it any more. Nobody has said that money went back. Support has put it away.</summary>
        Forgotten = 7,
    }

    /// <summary>How much of the money the store has paid back, by its newest word.</summary>
    public enum MyRefund { None = 0, Part = 1, All = 2 }

    [MessagePackObject]
    public sealed class MyPurchaseInfo
    {
        /// <summary>When it was paid. If it was not: when it was begun.</summary>
        [Key(0)] public long AtMs { get; set; }

        /// <summary>The id in money.json. Empty when it is not known.</summary>
        [Key(1)] public string Offer { get; set; } = "";

        [Key(2)] public int Pieces { get; set; }

        /// <summary>Who took the money. None: nobody did, as far as we know.</summary>
        [Key(3)] public PurchaseStore Store { get; set; }

        [Key(4)] public MyPurchaseState State { get; set; }

        /// <summary>With Begun and Waiting.</summary>
        [Key(5)] public long? UntilMs { get; set; }

        /// <summary>What arrived then, with the doubling. 0 for what gives no crystals.</summary>
        [Key(6)] public long Crystals { get; set; }

        [Key(7)] public bool WasDouble { get; set; }

        [Key(8)] public MyRefund Refund { get; set; }

        /// <summary>So many crystals went back for the refund. Those that were spent already went into the debt instead.</summary>
        [Key(9)] public long RefundedCrystals { get; set; }

        /// <summary>The store has said something new about the refund, and RefundedCrystals will follow in a moment.</summary>
        [Key(10)] public bool RefundSettles { get; set; }

        /// <summary>It was only a test, and nobody paid anything.</summary>
        [Key(11)] public bool IsTest { get; set; }
    }

    /// <summary>In the trailer of a refused StartPurchase or CancelPurchase.</summary>
    [MessagePackObject]
    public sealed class PurchasesRefused
    {
        public const string Trailer = "purchases-refused-bin";

        [Key(0)] public PurchasesInfo Now { get; set; } = new PurchasesInfo();
    }

    public static class PurchasesErrorCodes
    {
        /// <summary>The server does not work with this store.</summary>
        public const string StoreOff = "purchases_store_off";

        /// <summary>The store does not answer. What was paid is not lost: send it again later.</summary>
        public const string StoreAway = "purchases_store_away";

        /// <summary>It proves no purchase in this app. Never says why.</summary>
        public const string NotGood = "purchases_not_good";

        /// <summary>There is no such offer, or it is no longer for sale.</summary>
        public const string NotForSale = "purchases_not_for_sale";

        /// <summary>One of these is waiting for cash or for a parent.</summary>
        public const string Waits = "purchases_waits";

        /// <summary>Too many were started today.</summary>
        public const string TooMany = "purchases_too_many";

        /// <summary>The player bought it before, and nobody gets it twice.</summary>
        public const string OnlyOnce = "purchases_only_once";

        /// <summary>
        /// A pull that was bought directly was refunded, and its price in crystals is still owed. Until that is paid, by earned or bought crystals,
        /// no other pull can be bought directly.
        /// </summary>
        public const string OwesPull = "purchases_owes_pull";

        /// <summary>
        /// The money for several purchases went back in a short time, so nothing can be bought for a while: PurchasesInfo.PausedUntilMs. What was begun
        /// before still arrives, and everything else in the game goes on. Support can end it.
        /// </summary>
        public const string Paused = "purchases_paused";
    }
}
