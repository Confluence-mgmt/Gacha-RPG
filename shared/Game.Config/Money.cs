using System.Collections.Generic;
using MasterMemory;
using MessagePack;

// What costs real money: money.json, spec 11.4 and docs/PURCHASES_AND_LINKING.md. No default value may stand here, see Economy.cs.
namespace Game.Config
{
    public enum OfferKind { CrystalPack, DirectPull, MonthlyCard, StarterPack }

    /// <summary>"rules" in money.json, one row.</summary>
    [MemoryTable("money_numbers"), MessagePackObject(true)]
    public sealed record MoneyNumbers
    {
        public const string OnlyId = "money";
        [PrimaryKey] public string Id { get; init; } = OnlyId;
        /// <summary>So long a start without a payment holds its part of the monthly limit. Money that comes later is booked all the same.</summary>
        public int StartOpenMinutes { get; init; }
        /// <summary>The same for one that waits for a parent or for cash.</summary>
        public int WaitingOpenHours { get; init; }
        /// <summary>So long after the payment the alarm rings when the store was not told yet.</summary>
        public int ClosingAlarmHours { get; init; }
        /// <summary>So many refunds within RefundPauseDays, but for those that we gave back ourselves, and buying pauses. 0: a config from before this rule, and nothing pauses.</summary>
        public int RefundPauseCount { get; init; }
        /// <summary>So long a refund counts.</summary>
        public int RefundPauseDays { get; init; }
    }

    /// <summary>Whether anybody may buy at all says regions.json. Everything here that came through money counts as paid.</summary>
    [MemoryTable("money_offer"), MessagePackObject(true)]
    public sealed record MoneyOffer
    {
        /// <summary>Purchases are kept under it, so it is never used again for something else.</summary>
        [PrimaryKey] public string Id { get; init; } = "";
        public OfferKind Kind { get; init; }
        /// <summary>The product ids at the stores.</summary>
        public string Apple { get; init; } = "";
        public string Google { get; init; } = "";
        /// <summary>For the monthly limit. The price that a player sees comes from the store, in his money.</summary>
        public int UsCents { get; init; }
        /// <summary>True: closed where paid random items are closed.</summary>
        public bool Random { get; init; }
        /// <summary>At once. Empty only at a direct pull.</summary>
        public IReadOnlyList<Reward> Gives { get; init; } = new Reward[0];
        /// <summary>The first one that a player buys gives twice as much.</summary>
        public bool FirstDouble { get; init; }
        /// <summary>Direct pulls only.</summary>
        public DirectPull? Pull { get; init; }
        /// <summary>The Monthly Card only.</summary>
        public DailyCrystals? Daily { get; init; }
        /// <summary>The Starter Pack only: the player takes one of these units.</summary>
        public IReadOnlyList<string> ChoiceOf { get; init; } = new string[0];
        /// <summary>Why nobody can buy it any more. Null: it is for sale. What arrives late still gives what stands here.</summary>
        public string? Closed { get; init; }
    }

    [MessagePackObject(true)]
    public sealed record DirectPull
    {
        public int Count { get; init; }
        /// <summary>What the same pull costs on every banner: a late one gives them, a refunded one owes them.</summary>
        public int WorthCrystals { get; init; }
    }

    [MessagePackObject(true)]
    public sealed record DailyCrystals
    {
        public int Crystals { get; init; }
        public int Days { get; init; }
    }
}
