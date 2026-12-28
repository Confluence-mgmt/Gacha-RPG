using System;
using MagicOnion;
using MessagePack;

namespace Game.Contracts
{
    /// <summary>
    /// Pulls that were bought directly with money. They are bought like everything else for money (IPurchasesService): StartPurchase with the
    /// offer out of BannerInfo.Direct and with what the page of the banner said. The server rolls when it books the payment, whether the app is
    /// open or not, and the result waits here until the app says that it was shown.
    /// </summary>
    public interface IDirectPullService : IService<IDirectPullService>
    {
        /// <summary>
        /// What was rolled and not shown yet, the oldest first, some at a time. Ask at every start of the app and after a PurchaseReceipt for such an
        /// offer. Asked again it is the same.
        /// </summary>
        UnaryResult<DirectPullsInfo> GetDirectPulls();

        /// <summary>The player has seen it. Again is no mistake. The answer is what still waits. ErrorCodes.NotFound: nothing was rolled for it.</summary>
        UnaryResult<DirectPullsInfo> SayDirectPullSeen(SayDirectPullSeenRequest request);
    }

    [MessagePackObject]
    public sealed class DirectPullsInfo
    {
        [Key(0)] public DirectPullResult[] Waiting { get; set; } = Array.Empty<DirectPullResult>();
    }

    [MessagePackObject]
    public sealed class DirectPullResult
    {
        /// <summary>PurchaseStarted.PurchaseId.</summary>
        [Key(0)] public Guid PurchaseId { get; set; }

        [Key(1)] public string BannerId { get; set; } = "";

        /// <summary>When it was rolled.</summary>
        [Key(2)] public long AtMs { get; set; }

        /// <summary>
        /// The same as after a pull for crystals. Received.Balances and the counters are those of that moment: ask the wallet and the page again.
        /// </summary>
        [Key(3)] public PullReply Result { get; set; } = new PullReply();
    }

    [MessagePackObject]
    public sealed class SayDirectPullSeenRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }

        [Key(1)] public Guid PurchaseId { get; set; }
    }

    /// <summary>What the page of a banner says about money.</summary>
    [MessagePackObject]
    public sealed class DirectPullInfo
    {
        /// <summary>The smallest first. Whether this player may buy them says IPurchasesService.GetPurchases.</summary>
        [Key(0)] public DirectPullOffer[] Offers { get; set; } = Array.Empty<DirectPullOffer>();

        /// <summary>
        /// The most pulls that it can take from nothing until the featured one comes, or until the best tier comes on a banner without a featured
        /// one. 0: it never comes for sure. Then say that.
        /// </summary>
        [Key(1)] public long WorstCasePulls { get; set; }

        /// <summary>The most that somebody can pay in US cents until then, in any mix of the offers. 0 with WorstCasePulls.</summary>
        [Key(2)] public long WorstCaseCents { get; set; }
    }

    [MessagePackObject]
    public sealed class DirectPullOffer
    {
        /// <summary>For StartPurchase. The price in the player's money comes from the store, by the product of this offer.</summary>
        [Key(0)] public string Id { get; set; } = "";

        [Key(1)] public int Pulls { get; set; }

        /// <summary>The price in the US.</summary>
        [Key(2)] public long UsCents { get; set; }
    }
}
