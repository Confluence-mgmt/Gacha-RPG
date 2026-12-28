using System;
using MagicOnion;
using MessagePack;

namespace Game.Contracts
{
    /// <summary>
    /// Banners: what they give, pulling, the free choice and the history. Everything here is what the server will really do:
    /// show it as it is and work nothing out again. An app that is older than the server skips what it does not know: a new key,
    /// a new kind of banner, a new tier.
    /// </summary>
    public interface ISummonService : IService<ISummonService>
    {
        /// <summary>The banners that are open now, for the list.</summary>
        UnaryResult<GetBannersReply> GetBanners();

        /// <summary>The page of one banner, with everything a player must see before paying. Ask again after a pull.</summary>
        UnaryResult<BannerPage> GetBanner(GetBannerRequest request);

        /// <summary>
        /// One pull or a multi pull. Refused with a code of SummonErrorCodes, or WalletErrorCodes.NotEnough: nothing is charged
        /// and no counter moves. Then load the page and the wallet again.
        /// </summary>
        UnaryResult<PullReply> Pull(PullRequest request);

        /// <summary>The free choice from the pool of a banner. An account has one, whatever the banner.</summary>
        UnaryResult<ChooseReply> Choose(ChooseRequest request);

        /// <summary>All pulls the player ever made, the newest first, a page at a time. Also those on banners that are gone.</summary>
        UnaryResult<GetPullsReply> GetPulls(GetPullsRequest request);
    }

    /// <summary>The same numbers as UnitInfo.Tier. 3, awakened, is missing: such a unit is pulled with 5 stars.</summary>
    public enum SummonTier { Star3 = 0, Star4 = 1, Star5 = 2, Ascended = 4 }

    public enum SummonKind { Limited = 0, Standard = 1, Equipment = 2 }

    [MessagePackObject]
    public sealed class GetBannersReply
    {
        /// <summary>The clock of the server, in milliseconds since 1970, UTC. Count down from this one, the clock of a phone may be wrong.</summary>
        [Key(0)] public long NowMs { get; set; }

        [Key(1)] public BannerInfo[] Banners { get; set; } = Array.Empty<BannerInfo>();
    }

    [MessagePackObject]
    public sealed class GetBannerRequest
    {
        [Key(0)] public string BannerId { get; set; } = "";
    }

    [MessagePackObject]
    public sealed class BannerInfo
    {
        [Key(0)] public string Id { get; set; } = "";

        /// <summary>Changes with everything that a player would want to know before paying: chances, pool, price, times. Send it with the pull.</summary>
        [Key(1)] public string Version { get; set; } = "";

        [Key(2)] public SummonKind Kind { get; set; }

        /// <summary>The unit or item that the banner is about. Null: none.</summary>
        [Key(3)] public string? Featured { get; set; }

        [Key(4)] public long StartsAtMs { get; set; }

        /// <summary>From this moment on a pull is refused, by the clock of the server. 0: no end.</summary>
        [Key(5)] public long EndsAtMs { get; set; }

        /// <summary>In crystals, for one pull.</summary>
        [Key(6)] public int PriceSingle { get; set; }

        /// <summary>In crystals, for MultiCount pulls.</summary>
        [Key(7)] public int PriceMulti { get; set; }

        /// <summary>All pulls of a multi pull: 11 for "10+1".</summary>
        [Key(8)] public int MultiCount { get; set; }

        /// <summary>This player now.</summary>
        [Key(9)] public PullCounters Counters { get; set; } = new PullCounters();

        /// <summary>What this player's next pull holds.</summary>
        [Key(10)] public NextPull Next { get; set; } = new NextPull();

        /// <summary>The best tier comes on this pull at the latest, counted from 1 after the last one. 0: never for sure.</summary>
        [Key(11)] public long SureAt { get; set; }

        /// <summary>The worst case in pulls for the featured one, from nothing. 0: never for sure.</summary>
        [Key(12)] public long FeaturedWithin { get; set; }

        /// <summary>Exact, such as "50.00": how often the best tier is the featured one, without the promise.</summary>
        [Key(13)] public string FeaturedSharePercent { get; set; } = "";

        [Key(14)] public ChoiceInfo Choice { get; set; } = new ChoiceInfo();

        /// <summary>From this moment on the featured unit is in the standard banner too. It may lie in the past. 0: nothing is said about it.</summary>
        [Key(15)] public long StandardFromMs { get; set; }

        /// <summary>What one pull costs in money, and the worst case. Null: nothing is sold directly here.</summary>
        [Key(16)] public DirectPullInfo? Direct { get; set; }
    }

    [MessagePackObject]
    public sealed class BannerPage
    {
        /// <summary>As in GetBannersReply.</summary>
        [Key(0)] public long NowMs { get; set; }

        [Key(1)] public BannerInfo Info { get; set; } = new BannerInfo();

        /// <summary>
        /// The whole table, for somebody without the promise of the featured one. Who holds it (Counters.FeaturedSure) has other
        /// chances: show Info.Next to them.
        /// </summary>
        [Key(2)] public ChanceRow[] Rows { get; set; } = Array.Empty<ChanceRow>();
    }

    /// <summary>They go on to the next banner of the same group and never run out.</summary>
    [MessagePackObject]
    public sealed class PullCounters
    {
        /// <summary>Pulls since the last one of the best tier.</summary>
        [Key(0)] public int SinceBest { get; set; }

        /// <summary>The last one of the best tier was not the featured one, so the next is.</summary>
        [Key(1)] public bool FeaturedSure { get; set; }

        /// <summary>All pulls. The free choice counts them.</summary>
        [Key(2)] public int Pulls { get; set; }
    }

    [MessagePackObject]
    public sealed class ChoiceInfo
    {
        /// <summary>After so many pulls (Counters.Pulls) the player may choose. 0: this banner has no choice.</summary>
        [Key(0)] public int After { get; set; }

        /// <summary>The account has had its choice, here or on another banner.</summary>
        [Key(1)] public bool Taken { get; set; }

        /// <summary>Choose would be accepted now.</summary>
        [Key(2)] public bool Ready { get; set; }
    }

    [MessagePackObject]
    public sealed class NextPull
    {
        /// <summary>Its number, counted from 1 after the last one of the best tier.</summary>
        [Key(0)] public long Pull { get; set; }

        /// <summary>It is of the best tier for sure.</summary>
        [Key(1)] public bool Sure { get; set; }

        /// <summary>If it is of the best tier, it is the featured one for sure.</summary>
        [Key(2)] public bool FeaturedSure { get; set; }

        [Key(3)] public TierChance[] Tiers { get; set; } = Array.Empty<TierChance>();

        /// <summary>
        /// The last pull of a multi pull bought now, if none before it is of the best tier. Empty when one before it is so for
        /// sure (a guarantee inside the multi pull): then say that, and nothing of the last one.
        /// </summary>
        [Key(4)] public TierChance[] LastOfMulti { get; set; } = Array.Empty<TierChance>();
    }

    [MessagePackObject]
    public sealed class ChanceRow
    {
        /// <summary>The first pull that this holds for, up to that of the next row. The last row holds for ever.</summary>
        [Key(0)] public long FromPull { get; set; }

        [Key(1)] public TierChance[] Each { get; set; } = Array.Empty<TierChance>();

        /// <summary>The same pull when it is the last of a multi pull.</summary>
        [Key(2)] public TierChance[] LastOfMulti { get; set; } = Array.Empty<TierChance>();
    }

    [MessagePackObject]
    public sealed class TierChance
    {
        [Key(0)] public SummonTier Tier { get; set; }

        /// <summary>Exact, such as "7.60". Show this text.</summary>
        [Key(1)] public string Percent { get; set; } = "";

        [Key(2)] public ItemChance[] Items { get; set; } = Array.Empty<ItemChance>();

        /// <summary>
        /// The featured one alone. It is of this tier and no stronger, but it is the best of this banner: SinceBest, SureAt and
        /// Sure are about it, and the others of the tier have a line of their own.
        /// </summary>
        [Key(3)] public bool OfBanner { get; set; }
    }

    [MessagePackObject]
    public sealed class ItemChance
    {
        /// <summary>The id of a unit, or of a piece of equipment on such a banner.</summary>
        [Key(0)] public string Id { get; set; } = "";

        [Key(1)] public bool Featured { get; set; }

        /// <summary>With four places, rounded to the nearest. Show this text.</summary>
        [Key(2)] public string Percent { get; set; } = "";
    }

    [MessagePackObject]
    public sealed class PullRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }

        [Key(1)] public string BannerId { get; set; } = "";

        /// <summary>BannerInfo.Version of the page that the player saw. Never ask for a new one just before the pull.</summary>
        [Key(2)] public string Version { get; set; } = "";

        /// <summary>MultiCount pulls for PriceMulti. Else one for PriceSingle.</summary>
        [Key(3)] public bool Multi { get; set; }

        /// <summary>
        /// Counters.Pulls of that same page. If the player pulled meanwhile, say on another phone, the guarantee that was shown
        /// may be gone: refused with CountersMoved.
        /// </summary>
        [Key(4)] public int SeenPulls { get; set; }
    }

    [MessagePackObject]
    public sealed class PullReply
    {
        /// <summary>In the order they were pulled.</summary>
        [Key(0)] public PulledOne[] Pulls { get; set; } = Array.Empty<PulledOne>();

        /// <summary>Where each of them is now: Lines[i] belongs to Pulls[i]. With a full box it waits in the mail. And the crystals that are left.</summary>
        [Key(1)] public Received Received { get; set; } = new Received();

        /// <summary>After all of them.</summary>
        [Key(2)] public PullCounters Counters { get; set; } = new PullCounters();
    }

    [MessagePackObject]
    public sealed class PulledOne
    {
        [Key(0)] public string Id { get; set; } = "";

        /// <summary>For the colors and the bell. It is the tier of the chances.</summary>
        [Key(1)] public SummonTier Tier { get; set; }

        [Key(2)] public bool Featured { get; set; }
    }

    [MessagePackObject]
    public sealed class ChooseRequest : IChangeRequest
    {
        [Key(0)] public Guid RequestId { get; set; }

        [Key(1)] public string BannerId { get; set; } = "";

        /// <summary>One id out of the pool of this banner, of any tier.</summary>
        [Key(2)] public string Id { get; set; } = "";
    }

    [MessagePackObject]
    public sealed class ChooseReply
    {
        /// <summary>One line. With a full box it waits in the mail.</summary>
        [Key(0)] public Received Received { get; set; } = new Received();
    }

    [MessagePackObject]
    public sealed class GetPullsRequest
    {
        /// <summary>Only pulls before this one: the last of the page before. 0: from the newest.</summary>
        [Key(0)] public long Before { get; set; }
    }

    [MessagePackObject]
    public sealed class GetPullsReply
    {
        [Key(0)] public PullRecord[] Pulls { get; set; } = Array.Empty<PullRecord>();

        /// <summary>There are older ones.</summary>
        [Key(1)] public bool More { get; set; }
    }

    [MessagePackObject]
    public sealed class PullRecord
    {
        /// <summary>The player's own count: 1 is their first pull on any banner.</summary>
        [Key(0)] public long Id { get; set; }

        [Key(1)] public long AtMs { get; set; }

        [Key(2)] public string BannerId { get; set; } = "";

        [Key(3)] public string BannerVersion { get; set; } = "";

        /// <summary>What came. The unit may have left the game's content since.</summary>
        [Key(4)] public PulledOne Result { get; set; } = new PulledOne();

        /// <summary>It was this pull since the last one of the best tier.</summary>
        [Key(5)] public long Pull { get; set; }

        /// <summary>The player held the promise of the featured one.</summary>
        [Key(6)] public bool FeaturedSure { get; set; }

        /// <summary>1 for a single pull or the first of a multi pull, up to MultiCount.</summary>
        [Key(7)] public int Place { get; set; }
    }

    /// <summary>
    /// Nothing changed and nothing was charged. A banner that does not exist, no longer does or has not started is ErrorCodes.NotFound: load the
    /// list again.
    /// </summary>
    public static class SummonErrorCodes
    {
        public const string BannerClosed = "summon_banner_closed";

        /// <summary>It is no longer what the player saw. Show the page again, then a new pull with a new request id.</summary>
        public const string BannerChanged = "summon_banner_changed";

        /// <summary>The player has pulled since this page was loaded. Show it again, then a new pull with a new request id.</summary>
        public const string CountersMoved = "summon_counters_moved";

        public const string NoChoice = "summon_no_choice";

        /// <summary>Not enough pulls yet.</summary>
        public const string ChoiceTooEarly = "summon_choice_too_early";

        /// <summary>The account had its choice, here or on another banner.</summary>
        public const string ChoiceTaken = "summon_choice_taken";

        public const string NotInPool = "summon_not_in_pool";
    }
}
