namespace Game.Server.Summon;

/// <summary>
/// Rolls pulls and shows their chances, both from <see cref="Chances"/> and <see cref="Tier.Lots"/>. No database in here.
/// Random numbers come from outside, as "a number from 0 up to below the limit, each equally likely". The real source is
/// RandomNumberGenerator.GetInt32: cryptographic, and it draws again instead of taking a remainder, so no number is favoured.
/// Two for each pull: the tier, then which one of it.
/// </summary>
public sealed class SummonBanner
{
    /// <summary>All chances together, as the validator of the config has it.</summary>
    public const int Whole = 10_000;

    private readonly SummonRules rules;
    private readonly Tier[] tiers; // the best last
    private readonly int floor;
    private readonly long? sureAt;

    /// <exception cref="ArgumentException">The rules do not fit together. Such a banner must never open.</exception>
    public SummonBanner(SummonRules rules)
    {
        this.rules = rules;
        var lines = rules.Tiers.OrderBy(line => line.Tier).ToArray();
        Need(lines.Length > 0, "has no tiers");
        Need(Array.TrueForAll(lines, line => Enum.IsDefined(line.Tier)), "has an unknown tier");
        Need(lines.DistinctBy(line => line.Tier).Count() == lines.Length, "has a tier twice");
        Need(Array.TrueForAll(lines, line => line.ChanceBp > 0), "a chance is not above 0");
        var sum = lines.Sum(line => (long)line.ChanceBp);
        Need(sum == Whole, $"the chances add up to {sum}, not {Whole}");

        Need(Array.TrueForAll(lines, line => line.Pool.Count <= int.MaxValue / Whole), "a pool is too large to roll in whole numbers");

        var share = rules.FeaturedShareBp;
        Need(rules.Featured == null ? share == 0 : share is > 0 and <= Whole, $"a featured share of {share} does not fit");
        tiers = [.. lines.Select((line, i) => new Tier(line, i == lines.Length - 1 ? rules.Featured : null, share))];
        Need(lines[^1].Tier != PullTier.Hero || share == Whole, "has a line for its hero that somebody else could come from");
        // With a share of 100% nothing else can come, so a pool would be a false promise.
        Need(Array.TrueForAll(tiers, tier => tier.Pool.Length > 0 != (tier.Featured != null && share == Whole)), "a tier has no pool, or one that can never come");
        string[] all = [.. tiers.SelectMany(tier => tier.Pool), .. rules.Featured == null ? [] : new[] { rules.Featured }];
        Need(!string.IsNullOrWhiteSpace(rules.Id) && !Array.Exists(all, string.IsNullOrWhiteSpace), "an id is empty");
        Need(all.Distinct(StringComparer.Ordinal).Count() == all.Length, "has something twice, so its chance would not be the one shown");

        Need(rules.SoftStepBp >= 0, "the chance would fall");
        Need(rules.SoftFrom >= (rules.SoftStepBp == 0 ? 0 : 1), "pulls count from 1");
        Need(rules.HardAt is null or >= 1, "pulls count from 1");
        Need(rules.SoftStepBp == 0 || rules.HardAt is null || rules.SoftFrom <= rules.HardAt, "the rise comes after the guarantee");
        Need(rules.MultiCount >= 2, "a multi pull is more than one");
        floor = Array.FindIndex(tiers, tier => tier.Name == rules.MultiFloor);
        Need(floor >= 0, $"cannot promise {rules.MultiFloor}, which it does not have");
        Need(rules.ChoiceAfter is null or >= 1, "the choice needs at least one pull");
        sureAt = FindSureAt();

        void Need(bool good, string problem)
        {
            if (!good) throw new ArgumentException($"{rules.Id}: {problem}", nameof(rules));
        }
    }

    public string Id => rules.Id;

    /// <param name="count">1, or the whole multi pull. Nothing else is for sale.</param>
    public SummonResult Pull(SummonCounters counters, int count, Func<int, int> below)
    {
        Check(counters);
        if (count != 1 && count != rules.MultiCount) throw new ArgumentOutOfRangeException(nameof(count), count, "neither one pull nor a multi pull");
        var results = new Pulled[count];
        for (var i = 0; i < count; i++)
        {
            results[i] = PullOne(counters, lastOfMulti: i == rules.MultiCount - 1, below);
            counters = After(results[i]);
        }
        return new(results, counters);
    }

    public ShownBanner Show()
    {
        // Without a rise only the guarantee itself differs from pull 1.
        var rows = new List<ShownRow> { Row(1) };
        for (var pull = Math.Max(2, rules.SoftStepBp > 0 ? rules.SoftFrom : sureAt ?? 0); pull <= sureAt; pull++) rows.Add(Row(pull));
        long? within = rules.Featured == null ? null : rules.FeaturedShareBp == Whole ? sureAt : 2 * sureAt;
        return new(Id, rows, rules.Featured, Percent(rules.FeaturedShareBp, Whole, 2), sureAt, within, rules.MultiCount, rules.ChoiceAfter);

        ShownRow Row(long pull) => new(pull, ShowTiers(pull, false, false), ShowTiers(pull, true, false));
    }

    public ShownNext ShowNext(SummonCounters counters)
    {
        Check(counters);
        var pull = counters.SinceBest + 1L;
        var featuredSure = rules.Featured != null && (counters.FeaturedSure || rules.FeaturedShareBp == Whole);
        var last = pull + rules.MultiCount - 1;
        // With the guarantee on an earlier one, nobody ever gets to a last one that has had no best tier before it.
        var toTheLast = last > sureAt ? [] : ShowTiers(last, true, counters.FeaturedSure);
        return new(pull, pull >= sureAt, featuredSure, ShowTiers(pull, false, counters.FeaturedSure), toTheLast);
    }

    /// <param name="alreadyChosen">A fact of the account, whatever banner or carry group the choice was taken on.</param>
    public bool CanChoose(SummonCounters counters, bool alreadyChosen) => !alreadyChosen && counters.Pulls >= rules.ChoiceAfter;

    /// <summary>The player takes one from the pool, of any tier. Throws if that is not allowed.</summary>
    /// <returns>Its tier. Save that the account has chosen in the same change that gives the unit.</returns>
    public PullTier Choose(SummonCounters counters, bool alreadyChosen, string id)
    {
        if (!CanChoose(counters, alreadyChosen)) throw new InvalidOperationException($"{Id}: no choice to take");
        var tier = Array.Find(tiers, tier => tier.Pool.Contains(id, StringComparer.Ordinal));
        return tier?.Name ?? throw new ArgumentException($"{Id} has no {id} in its pool", nameof(id));
    }

    private Pulled PullOne(SummonCounters before, bool lastOfMulti, Func<int, int> below)
    {
        var tier = tiers[Pick(Chances(before.SinceBest + 1L, lastOfMulti), Whole, below)];
        var lots = tier.Lots(before.FeaturedSure);
        var lot = lots[Pick(Array.ConvertAll(lots, l => l.Weight), lots.Sum(l => l.Weight), below)];
        return new(lot.Id, tier.Name, lot.Featured, before);
    }

    private SummonCounters After(Pulled pulled)
    {
        var before = pulled.Before;
        var best = pulled.Tier == tiers[^1].Name;
        return before with
        {
            SinceBest = best ? 0 : OneMore(before.SinceBest),
            // A banner without a featured one neither uses up the promise of its group nor makes one.
            FeaturedSure = best && rules.Featured != null ? !pulled.Featured : before.FeaturedSure,
            Pulls = OneMore(before.Pulls),
        };

        static int OneMore(int count) => count == int.MaxValue ? count : count + 1;
    }

    /// <summary>The chance of each tier on this pull. The only place that knows about rise, guarantee and floor.</summary>
    private int[] Chances(long pull, bool lastOfMulti)
    {
        var chances = Array.ConvertAll(tiers, tier => tier.ChanceBp);
        // What the best tier gains is taken from the lowest one first.
        var extra = BestChance(pull) - chances[^1];
        chances[^1] += extra;
        for (var i = 0; extra > 0; i++)
        {
            var taken = Math.Min(extra, chances[i]);
            chances[i] -= taken;
            extra -= taken;
        }
        // What is below the floor becomes the floor. So a 10+1 makes the best tier neither likelier nor rarer.
        for (var i = 0; lastOfMulti && i < floor; i++)
        {
            chances[floor] += chances[i];
            chances[i] = 0;
        }
        return chances;
    }

    private int BestChance(long pull)
    {
        if (pull >= rules.HardAt) return Whole;
        var steps = rules.SoftStepBp > 0 ? Math.Max(0, pull - rules.SoftFrom + 1) : 0;
        return (int)Math.Min(Whole, tiers[^1].ChanceBp + steps * rules.SoftStepBp);
    }

    private long? FindSureAt()
    {
        if (tiers[^1].ChanceBp == Whole) return 1;
        if (rules.SoftStepBp == 0) return rules.HardAt;
        var steps = (Whole - tiers[^1].ChanceBp + (long)rules.SoftStepBp - 1) / rules.SoftStepBp;
        return Math.Min(rules.SoftFrom + steps - 1, rules.HardAt ?? long.MaxValue);
    }

    private ShownTier[] ShowTiers(long pull, bool lastOfMulti, bool featuredSure) =>
        [.. tiers.Zip(Chances(pull, lastOfMulti), (tier, bp) => new ShownTier(tier.Name, bp, Percent(bp, Whole, 2), ShowItems(tier.Lots(featuredSure), bp))).Reverse()];

    private static ShownItem[] ShowItems(Lot[] lots, int bp)
    {
        var of = (long)Whole * lots.Sum(l => l.Weight);
        return Array.ConvertAll(lots, l => new ShownItem(l.Id, l.Featured, (long)bp * l.Weight, of, Percent((long)bp * l.Weight, of, 4)));
    }

    private static int Pick(int[] weights, int whole, Func<int, int> below)
    {
        var number = below(whole);
        ArgumentOutOfRangeException.ThrowIfNegative(number);
        // From the best down, so that 0 is always the luckiest number.
        for (var i = weights.Length - 1; i >= 0; i--)
        {
            if (number < weights[i]) return i;
            number -= weights[i];
        }
        throw new ArgumentOutOfRangeException(nameof(below), "the source gave a number that is not below the limit");
    }

    private static string Percent(long chance, long of, int places)
    {
        var one = places == 2 ? 100 : 10_000;
        var parts = (long)(((Int128)chance * 100 * one * 2 + of) / ((Int128)of * 2));
        return FormattableString.Invariant($"{parts / one}.{(parts % one).ToString("D" + places)}");
    }

    private static void Check(SummonCounters counters)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(counters.SinceBest);
        ArgumentOutOfRangeException.ThrowIfNegative(counters.Pulls);
    }

    private readonly record struct Lot(string Id, bool Featured, int Weight);

    /// <summary>One tier with its own copy of the pool, and who gets which part of it.</summary>
    private sealed class Tier
    {
        private readonly Lot[] normal;
        private readonly Lot[] sure;

        public Tier(TierLine line, string? featured, int shareBp)
        {
            Name = line.Tier;
            ChanceBp = line.ChanceBp;
            Pool = [.. line.Pool];
            Featured = featured;
            // The others share what the featured one leaves. Times the size of the pool, so that every part is a whole number.
            var others = featured == null ? 1 : Whole - shareBp;
            normal = Array.ConvertAll(Pool, id => new Lot(id, false, others));
            sure = normal;
            if (featured == null) return;
            sure = [new(featured, true, 1)];
            normal = Pool.Length == 0 ? sure : [.. normal, new(featured, true, shareBp * Pool.Length)];
        }

        public PullTier Name { get; }

        public int ChanceBp { get; }

        public string[] Pool { get; }

        public string? Featured { get; }

        public Lot[] Lots(bool featuredSure) => featuredSure ? sure : normal;
    }
}
