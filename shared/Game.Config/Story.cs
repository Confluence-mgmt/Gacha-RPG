using System.Collections.Generic;
using MasterMemory;
using MessagePack;

// The story, the first session and what opens later: stages.json. No default value may stand here either, see Economy.cs.
namespace Game.Config
{
    /// <summary>"rules" in stages.json, one row. Sections 5.1, 5.2 and 12.</summary>
    [MemoryTable("story_rules"), MessagePackObject(true)]
    public sealed record StoryRules
    {
        public const string OnlyId = "story";
        [PrimaryKey] public string Id { get; init; } = OnlyId;
        /// <summary>Each feature once, in the order of the screen.</summary>
        public IReadOnlyList<Unlock> Unlocks { get; init; } = new Unlock[0];
        public FirstSession FirstSession { get; init; } = new FirstSession();
        /// <summary>Which daily stages with an element are open on a day.</summary>
        public ElementsOfWeek Week { get; init; } = new ElementsOfWeek();
    }

    /// <summary>All that is not null is needed, at least one thing.</summary>
    [MessagePackObject(true)]
    public sealed record Unlock
    {
        public UnlockFeature Feature { get; init; }
        /// <summary>This stage of the story is won.</summary>
        public string? Stage { get; init; }
        /// <summary>All Normal stages of this chapter are won.</summary>
        public int? Chapter { get; init; }
        /// <summary>The player has this rank.</summary>
        public int? Rank { get; init; }
        public UnlockUnit? Unit { get; init; }
        /// <summary>Why nobody can have it yet, whatever else the row says. Null: it opens as the row says. The validator allows it only for Ascension.</summary>
        public string? Closed { get; init; }
    }

    [MessagePackObject(true)]
    public sealed record FirstSession
    {
        /// <summary>To win before the player learns to make a unit stronger.</summary>
        public IReadOnlyList<string> FirstStages { get; init; } = new string[0];
        /// <summary>To win after it.</summary>
        public IReadOnlyList<string> LaterStages { get; init; } = new string[0];
        public FreeSummon FreeSummon { get; init; } = new FreeSummon();
    }

    /// <summary>The free 10+1. No banner: nobody opens it later, it costs nothing and counts for no guarantee.</summary>
    [MessagePackObject(true)]
    public sealed record FreeSummon
    {
        /// <summary>What the page of the odds and the box history call it.</summary>
        public string Id { get; init; } = "";
        public IReadOnlyList<string> Pool { get; init; } = new string[0];
        public TierRates RatesBp { get; init; } = new TierRates();
        public int MultiCount { get; init; }
        /// <summary>The last pull is at least this.</summary>
        public Tier MultiFloor { get; init; }
        /// <summary>So often it can be drawn again after the first draw.</summary>
        public int Redraws { get; init; }
    }

    [MessagePackObject(true)]
    public sealed record ElementsOfWeek
    {
        public IReadOnlyList<Element> Monday { get; init; } = new Element[0];
        public IReadOnlyList<Element> Tuesday { get; init; } = new Element[0];
        public IReadOnlyList<Element> Wednesday { get; init; } = new Element[0];
        public IReadOnlyList<Element> Thursday { get; init; } = new Element[0];
        public IReadOnlyList<Element> Friday { get; init; } = new Element[0];
        public IReadOnlyList<Element> Saturday { get; init; } = new Element[0];
        public IReadOnlyList<Element> Sunday { get; init; } = new Element[0];

        /// <summary>Monday first.</summary>
        public IReadOnlyList<IReadOnlyList<Element>> All() => new[] { Monday, Tuesday, Wednesday, Thursday, Friday, Saturday, Sunday };
    }

    /// <summary>The place of a stage in the story.</summary>
    [MessagePackObject(true)]
    public sealed record StoryPlace
    {
        public int Chapter { get; init; }
        /// <summary>From 1. 3 in chapter 2 is stage 2-3.</summary>
        public int Number { get; init; }
        /// <summary>The Normal stage that this is the Hard one of. Null: this is a Normal one.</summary>
        public string? HardOf { get; init; }
        /// <summary>It opens when all of these are won.</summary>
        public IReadOnlyList<string> After { get; init; } = new string[0];
        public IReadOnlyList<BonusGoal> Goals { get; init; } = new BonusGoal[0];
        /// <summary>For the first win, whatever goals it met. Once for each player.</summary>
        public IReadOnlyList<Reward> First { get; init; } = new Reward[0];
    }

    /// <summary>Paid once for each player.</summary>
    [MessagePackObject(true)]
    public sealed record BonusGoal
    {
        /// <summary>Within its stage. Never used again for another goal.</summary>
        public string Id { get; init; } = "";
        public BonusCount Count { get; init; }
        /// <summary>Met with so much or less.</summary>
        public int Most { get; init; }
        public IReadOnlyList<Reward> Gets { get; init; } = new Reward[0];
    }

    [MessagePackObject(true)]
    public sealed record DailyPlace
    {
        /// <summary>Open on the days of this element. Null: every day.</summary>
        public Element? Element { get; init; }
    }

    /// <summary>"ages" in regions.json, one row: the first year of each band. Section 18.4.</summary>
    [MemoryTable("age_rules"), MessagePackObject(true)]
    public sealed record AgeRules
    {
        public const string OnlyId = "ages";
        [PrimaryKey] public string Id { get; init; } = OnlyId;
        public int YoungTeenFrom { get; init; }
        public int OldTeenFrom { get; init; }
        public int AdultFrom { get; init; }
        /// <summary>Nobody can say that he is older.</summary>
        public int Oldest { get; init; }
    }
}
