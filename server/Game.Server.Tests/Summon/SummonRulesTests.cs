using System.Security.Cryptography;
using Game.Server.Summon;
using static Game.Server.Tests.Summon.SummonSamples;

namespace Game.Server.Tests.Summon;

public sealed class SummonRulesTests
{
    private const int Rolls = 1_000_000;

    /// <summary>
    /// Every number equally often, in a mixed order that is always the same. So chance has no part in it, and the million
    /// pulls must give exactly what the page says. ShownIsRolled does the other rows and the units, the next test the real source.
    /// </summary>
    [Theory]
    [MemberData(nameof(All), MemberType = typeof(SummonSamples))]
    public void MillionPulls(string id)
    {
        var banner = Named(id);
        var numbers = Enumerable.Range(0, Rolls).Select(i => i % SummonBanner.Whole).ToArray();
        new Random(1).Shuffle(numbers);
        var counts = numbers.CountBy(number => banner.Pull(SummonCounters.New, 1, limit => limit == SummonBanner.Whole ? number : 0).Results[0].Tier).ToDictionary();
        Assert.Equal(banner.Show().Rows[0].Each.ToDictionary(t => t.Tier, t => t.ChanceBp * (Rolls / SummonBanner.Whole)), counts);
    }

    /// <summary>Six standard deviations: a good source fails this less than once in ten million runs.</summary>
    [Theory]
    [MemberData(nameof(All), MemberType = typeof(SummonSamples))]
    public void RealNumbersMatchShown(string id)
    {
        var (counts, shown, variance) = Play(Named(id), RandomNumberGenerator.GetInt32);
        foreach (var (what, expected) in shown)
        {
            var limit = 6 * Math.Sqrt(variance[what]);
            Assert.InRange(counts.GetValueOrDefault(what), expected - limit, expected + limit);
        }
    }

    /// <summary>The numbers of 9.1 and 9.3, worked out from the public page alone.</summary>
    [Fact]
    public void WorstCase()
    {
        Assert.Equal((70, 140), (Limited.Show().SureAt, Limited.Show().FeaturedWithin));
        Assert.Equal((40, 80), (Gear.Show().SureAt, Gear.Show().FeaturedWithin));
        Assert.Equal((140, 140), (PullsToFeatured(Limited, Since(0), Unlucky), Spread(Limited).Count));
        Assert.Equal((80, 80), (PullsToFeatured(Gear, Since(0), Unlucky), Spread(Gear).Count));
        for (var since = 0; since < 70; since++)
        {
            Assert.Equal(140 - since, PullsToFeatured(Limited, Since(since), Unlucky));
            Assert.Equal(70 - since, PullsToFeatured(Limited, Since(since, featuredSure: true), Unlucky));
        }

        var limited = Spread(Limited);
        Assert.Equal(60, Average(limited), 0.5);
        Assert.Equal(33, Average(Spread(Gear)), 0.5);
        Assert.Equal((62, 113), (Within(limited, 0.5), Within(limited, 0.9)));
        // Every best one costs this many pulls on average.
        Assert.Equal(0.0249, 1 / Average(Best(Limited)), 0.00005);

        static double Average(List<double> chances) => chances.Select((chance, i) => chance * (i + 1)).Sum();

        static int Within(List<double> chances, double part)
        {
            var sum = 0.0;
            return chances.FindIndex(chance => (sum += chance) >= part) + 1;
        }
    }

    [Theory]
    [InlineData(1, 160, 540, 9_300)]
    [InlineData(59, 160, 540, 9_300)]
    [InlineData(60, 760, 540, 8_700)]
    [InlineData(61, 1_360, 540, 8_100)]
    [InlineData(69, 6_160, 540, 3_300)]
    [InlineData(70, 10_000, 0, 0)]
    [InlineData(71, 10_000, 0, 0)] // the guarantee was moved to an earlier pull later
    public void RisingOdds(int pull, int ascended, int star5, int star4)
    {
        Assert.Equal([ascended, star5, star4], Limited.ShowNext(Since(pull - 1)).Tiers.Select(t => t.ChanceBp));
        Assert.Equal([ascended, star5, star4], RolledTiers(Limited, Since(pull - 1), 1));
        Assert.Equal(pull >= 70, Limited.ShowNext(Since(pull - 1)).Sure);
    }

    [Theory]
    [InlineData(32, 300, 2_000, 7_700)]
    [InlineData(33, 1_100, 2_000, 6_900)]
    [InlineData(39, 5_900, 2_000, 2_100)]
    [InlineData(40, 10_000, 0, 0)]
    public void RisingOddsOfEquipment(int pull, int star5, int star4, int star3) =>
        Assert.Equal([star5, star4, star3], RolledTiers(Gear, Since(pull - 1), 1));

    /// <summary>When the lowest tier is used up, the next one gives.</summary>
    [Fact]
    public void RiseTakesFromTheLowestFirst()
    {
        var steep = new SummonBanner(LimitedRules with { SoftFrom = 2, SoftStepBp = 9_400, HardAt = null });
        Assert.Equal([9_560, 440, 0], RolledTiers(steep, Since(1), 1));
        Assert.Equal([10_000, 0, 0], RolledTiers(steep, Since(2), 1));
        Assert.Equal(3, steep.Show().SureAt);
    }

    /// <summary>Every number the source can give, once, against the page: each row, each tier, each unit.</summary>
    [Theory]
    [MemberData(nameof(All), MemberType = typeof(SummonSamples))]
    public void ShownIsRolled(string id)
    {
        var banner = Named(id);
        foreach (var row in banner.Show().Rows)
        {
            var since = (int)row.FromPull - 1;
            Assert.Equal(row.Each.Select(t => t.ChanceBp), RolledTiers(banner, Since(since), 1));
            CheckItems(banner, Since(since), row.Each);
            CheckItems(banner, Since(since, featuredSure: true), banner.ShowNext(Since(since, featuredSure: true)).Tiers);
            if (since >= Multi - 1) Assert.Equal(row.LastOfMulti.Select(t => t.ChanceBp), RolledTiers(banner, Since(since - Multi + 1), Multi));
            foreach (var tiers in new[] { row.Each, row.LastOfMulti })
            {
                Assert.Equal(SummonBanner.Whole, tiers.Sum(t => t.ChanceBp));
                foreach (var tier in tiers) Assert.Equal(tier.ChanceBp * tier.Items[0].Of / SummonBanner.Whole, tier.Items.Sum(i => i.Chance));
            }
        }

        static void CheckItems(SummonBanner banner, SummonCounters counters, IReadOnlyList<ShownTier> shown)
        {
            var lucky = 0;
            foreach (var tier in shown.Where(t => t.ChanceBp > 0))
            {
                var ways = (int)(tier.Items[0].Of / SummonBanner.Whole);
                var rolled = Enumerable.Range(0, ways).CountBy(n => banner.Pull(counters, 1, InTurn(lucky, n)).Results[0].Id).ToDictionary();
                Assert.Equal(rolled, tier.Items.ToDictionary(i => i.Id, i => (int)(i.Chance / tier.ChanceBp)));
                lucky += tier.ChanceBp;
            }
        }
    }

    /// <summary>No number here is one of the spec, so a rule that ignores its config value shows. The best tier is in the middle of the list.</summary>
    [Fact]
    public void EveryValueComesFromTheRules()
    {
        var banner = new SummonBanner(new()
        {
            Id = "other",
            Tiers = [new(PullTier.Star4, 2_500, ["m"]), new(PullTier.Star5, 1_000, ["x", "y"]), new(PullTier.Star3, 6_500, ["l"])],
            Featured = "f",
            FeaturedShareBp = 2_000,
            SoftFrom = 4,
            SoftStepBp = 3_000,
            HardAt = 6,
            MultiCount = 5,
            MultiFloor = PullTier.Star4,
            ChoiceAfter = 7,
        });
        var page = banner.Show();
        Assert.Equal((6, 12, 5, 7, "20.00"), (page.SureAt, page.FeaturedWithin, page.MultiCount, page.ChoiceAfter, page.FeaturedSharePercent));
        Assert.Equal([1, 4, 5, 6], page.Rows.Select(r => (int)r.FromPull));
        Assert.Equal([1_000, 2_500, 6_500], RolledTiers(banner, Since(2), 1));
        Assert.Equal([4_000, 2_500, 3_500], RolledTiers(banner, Since(3), 1));
        Assert.Equal([7_000, 2_500, 500], RolledTiers(banner, Since(4), 1));
        Assert.Equal([10_000, 0, 0], RolledTiers(banner, Since(5), 1));
        Assert.Equal([7_000, 3_000, 0], RolledTiers(banner, Since(0), 5));
        // One in five is the featured one, the others share the rest.
        var best = Enumerable.Range(0, 20_000).CountBy(n => banner.Pull(Since(5), 1, limit => limit == SummonBanner.Whole ? 0 : n).Results[0].Id).ToDictionary();
        Assert.Equal(new() { ["f"] = 4_000, ["x"] = 8_000, ["y"] = 8_000 }, best);
        Assert.Equal(["40.0000", "40.0000", "20.0000"], page.Rows[^1].Each[0].Items.Select(i => i.Percent));
        Assert.Equal(12, PullsToFeatured(banner, Since(0), Unlucky));

        Assert.Throws<ArgumentOutOfRangeException>(() => banner.Pull(Since(0), Multi, Lucky));
        Assert.False(banner.CanChoose(SummonCounters.New with { Pulls = 6 }, false));
        Assert.True(banner.CanChoose(SummonCounters.New with { Pulls = 7 }, false));
    }

    [Fact]
    public void PageOfTheLimitedBanner()
    {
        var page = Limited.Show();
        Assert.Equal([1, .. Enumerable.Range(60, 11)], page.Rows.Select(r => (int)r.FromPull));
        Assert.Equal(["1.60", "5.40", "93.00"], page.Rows[0].Each.Select(t => t.Percent));
        Assert.Equal(["1.60", "98.40", "0.00"], page.Rows[0].LastOfMulti.Select(t => t.Percent));
        Assert.Equal(["7.60", "13.60", "19.60"], page.Rows.Skip(1).Take(3).Select(r => r.Each[0].Percent));
        Assert.Equal(["100.00", "0.00", "0.00"], page.Rows[^1].LastOfMulti.Select(t => t.Percent));
        Assert.Equal(Limited.Id, page.Id);
        Assert.Equal((Star, "50.00", Multi), (page.Featured, page.FeaturedSharePercent, page.MultiCount));
        // 1.6% halved, the other half by three. 5.4% by seven.
        Assert.Equal(["0.2667", "0.2667", "0.2667", "0.8000"], page.Rows[0].Each[0].Items.Select(i => i.Percent));
        Assert.All(page.Rows[0].Each[1].Items, i => Assert.Equal("0.7714", i.Percent));

        var next = Limited.ShowNext(Since(59, featuredSure: true));
        Assert.Equal((60, false, true), (next.Pull, next.Sure, next.FeaturedSure));
        Assert.Equal((Star, "7.6000"), Assert.Single(next.Tiers[0].Items) is var only ? (only.Id, only.Percent) : default);
    }

    /// <summary>Guarantee and rise in every combination: the page, the roller and the player's own line say the same.</summary>
    [Theory]
    [InlineData(160, 0, 0, 5, 5, new[] { 1, 5 })] // no rise, the guarantee alone
    [InlineData(160, 1, 4_920, 9, 2, new[] { 1, 2 })] // the rise gets there first, and exactly
    [InlineData(160, 3, 4_920, null, 4, new[] { 1, 3, 4 })]
    [InlineData(160, 3, 4_919, null, 5, new[] { 1, 3, 4, 5 })] // just not enough
    [InlineData(160, 2, 1, 3, 3, new[] { 1, 2, 3 })]
    [InlineData(160, 0, 0, 1, 1, new[] { 1 })]
    [InlineData(10_000, 0, 0, null, 1, new[] { 1 })] // always the best tier
    [InlineData(10_000, 0, 0, 5, 1, new[] { 1 })]
    public void GuaranteeOnThePage(int best, int softFrom, int softStep, int? hardAt, int sureAt, int[] rows)
    {
        TierLine[] tiers = [new(PullTier.Ascended, best, ["a"]), new(PullTier.Star5, 10_000 - best, ["b"])];
        var banner = new SummonBanner(LimitedRules with
        {
            Tiers = best == SummonBanner.Whole ? tiers[..1] : tiers,
            SoftFrom = softFrom,
            SoftStepBp = softStep,
            HardAt = hardAt,
            MultiFloor = PullTier.Ascended,
        });
        var page = banner.Show();
        Assert.Equal((sureAt, 2 * sureAt), (page.SureAt, page.FeaturedWithin));
        Assert.Equal(rows, page.Rows.Select(r => (int)r.FromPull));
        Assert.Equal(2 * sureAt, PullsToFeatured(banner, Since(0), Unlucky));
        for (var pull = 1; pull <= sureAt + 2; pull++)
        {
            var next = banner.ShowNext(Since(pull - 1));
            Assert.Equal(pull >= sureAt, next.Sure);
            Assert.Equal(pull >= sureAt, next.Tiers[0].ChanceBp == SummonBanner.Whole);
            Assert.Equal(next.Tiers.Select(t => t.ChanceBp), page.Rows.Last(r => r.FromPull <= pull).Each.Select(t => t.ChanceBp));
        }
    }

    /// <summary>Whoever holds the promise sees their own chances for each unit, for the next pull and for the eleventh.</summary>
    [Theory]
    [InlineData(0, "1.6000", "1.6000")]
    [InlineData(55, "1.6000", "43.6000")]
    [InlineData(59, "7.6000", "100.0000")]
    public void PromiseIsOnThePlayersPage(int since, string now, string eleventh)
    {
        var next = Limited.ShowNext(Since(since, featuredSure: true));
        Assert.Equal((Star, now), Assert.Single(next.Tiers[0].Items) is var one ? (one.Id, one.Percent) : default);
        Assert.Equal((Star, eleventh), Assert.Single(next.LastOfMulti[0].Items) is var last ? (last.Id, last.Percent) : default);
        foreach (var counters in new[] { Since(since, featuredSure: true), Since(since) })
            Assert.Equal(Limited.ShowNext(counters).LastOfMulti.Select(t => t.ChanceBp), RolledTiers(Limited, counters, Multi));
        // Without the promise it is half of it, and the others are there.
        Assert.Equal(4, Limited.ShowNext(Since(since)).Tiers[0].Items.Count);
        Assert.Equal(4, Limited.ShowNext(Since(since)).LastOfMulti[0].Items.Count);
    }

    /// <summary>"100%" for the last one would be read as if the sure one came last.</summary>
    [Fact]
    public void NothingIsSaidOfTheLastWhenTheSureOneComesBefore()
    {
        Assert.Equal(100 * 100, Limited.ShowNext(Since(59)).LastOfMulti[0].ChanceBp);
        foreach (var since in new[] { 60, 65, 69, 70, 500 }) Assert.Empty(Limited.ShowNext(Since(since)).LastOfMulti);
        Assert.Equal(2, Standard.ShowNext(Since(500)).LastOfMulti.Count); // never sure, so there is always a last one
    }

    [Fact]
    public void PageOfTheStandardBanner()
    {
        var page = Standard.Show();
        Assert.Equal((null, null, null, 60), (page.Featured, page.SureAt, page.FeaturedWithin, page.ChoiceAfter));
        Assert.Equal(["100.00", "0.00"], Assert.Single(page.Rows).LastOfMulti.Select(t => t.Percent));
        Assert.False(Standard.ShowNext(Since(500, featuredSure: true)).FeaturedSure);
    }

    /// <summary>Eleven pulls over the guarantee: it comes in the middle, and the counter starts again right after it.</summary>
    [Fact]
    public void MultiCrossesTheGuarantee()
    {
        var (results, after) = Limited.Pull(Since(65), Multi, Unlucky);
        Assert.Equal(Multi, results.Count);
        Assert.Equal([4], results.Index().Where(r => r.Item.Tier == PullTier.Ascended).Select(r => r.Index));
        Assert.Equal([65, 66, 67, 68, 69, 0, 1, 2, 3, 4, 5], results.Select(r => r.Before.SinceBest));
        Assert.Equal(PullTier.Star5, results[^1].Tier);
        Assert.Equal((6, true, 11), (after.SinceBest, after.FeaturedSure, after.Pulls));
    }

    /// <summary>The guarantee on the very pull that has the floor: it stays Ascended.</summary>
    [Fact]
    public void GuaranteeOnTheLastOfAMulti()
    {
        var (results, after) = Limited.Pull(Since(59, featuredSure: true), Multi, Unlucky);
        Assert.Equal((Star, PullTier.Ascended, true), (results[^1].Id, results[^1].Tier, results[^1].Featured));
        Assert.All(results.SkipLast(1), r => Assert.Equal(PullTier.Star4, r.Tier));
        Assert.Equal((0, false), (after.SinceBest, after.FeaturedSure));
    }

    /// <summary>A lucky number on the guaranteed pull gives one, not two, and leaves nothing behind.</summary>
    [Fact]
    public void LuckyOnTheGuaranteedPull()
    {
        foreach (var sure in new[] { false, true })
        {
            var (results, after) = Limited.Pull(Since(69, sure), 1, Lucky);
            Assert.Equal(Star, Assert.Single(results).Id);
            Assert.Equal(new(0, false, 1), after);
        }
    }

    /// <summary>Lost, then for sure, then an open half again. All in one multi pull.</summary>
    [Fact]
    public void PromiseIsUsedOnce()
    {
        // For each pull: the tier, then which one. With the promise there is one left to pick from.
        var (results, after) = Limited.Pull(Since(0), Multi, InTurn([0, 29_999, 0, 0, 0, 29_999, .. Enumerable.Repeat(new[] { 9_999, 0 }, 8).SelectMany(n => n)]));
        Assert.Equal([false, true, false], results.Take(3).Select(r => r.Featured));
        Assert.Equal([false, true, false], results.Take(3).Select(r => r.Before.FeaturedSure));
        Assert.Equal((8, true), (after.SinceBest, after.FeaturedSure));
    }

    [Fact]
    public void LastOfMultiIsStar5OrBetter()
    {
        Assert.Equal([160, 9_840, 0], RolledTiers(Limited, Since(0), Multi));
        Assert.Equal([10_000, 0], RolledTiers(Standard, Since(0), Multi));
        Assert.Equal([300, 2_000, 7_700], RolledTiers(Gear, Since(0), Multi));
        // Eleven single pulls have no such promise.
        var counters = Since(0);
        for (var i = 0; i < Multi; i++)
        {
            var (results, after) = Limited.Pull(counters, 1, Unlucky);
            Assert.Equal(PullTier.Star4, results[0].Tier);
            counters = after;
        }
        Assert.Equal(new(11, false, 11), counters);
    }

    /// <summary>The next banner of the group goes on with the same counters. One without a featured unit leaves the promise alone.</summary>
    [Fact]
    public void CountersGoOnToTheNextBanner()
    {
        var lost = Limited.Pull(Since(69), 1, Unlucky).After;
        var next = new SummonBanner(LimitedRules with { Id = "next", Featured = "u_new" });
        Assert.Equal("u_new", next.Pull(lost, 1, Lucky).Results[0].Id);

        var without = new SummonBanner(LimitedRules with { Id = "without", Featured = null, FeaturedShareBp = 0 });
        Assert.True(without.Pull(lost, 1, Lucky).After.FeaturedSure);
        Assert.False(without.Pull(Since(5), 1, Lucky).After.FeaturedSure);
    }

    [Fact]
    public void CountersAtTheirLimit()
    {
        var full = new SummonCounters(int.MaxValue, false, int.MaxValue);
        Assert.Equal(full, Standard.Pull(full, 1, Unlucky).After);
        Assert.Equal(PullTier.Ascended, Limited.Pull(full, 1, Unlucky).Results[0].Tier);
        Assert.Equal(new(0, true, int.MaxValue), Limited.Pull(full, 1, Unlucky).After);
        Assert.Equal(int.MaxValue + 1L, Limited.ShowNext(full).Pull);
        // Numbers far out: no overflow, and the page does not become endless.
        var far = new SummonBanner(LimitedRules with { SoftFrom = int.MaxValue, SoftStepBp = int.MaxValue, HardAt = int.MaxValue });
        Assert.Equal([1, int.MaxValue], far.Show().Rows.Select(r => r.FromPull));
        Assert.Equal(2L * int.MaxValue, far.Show().FeaturedWithin);
        Assert.Equal([10_000, 0, 0], RolledTiers(far, Since(int.MaxValue), 1));
    }

    [Fact]
    public void ChoiceOnce()
    {
        var ready = SummonCounters.New with { Pulls = 60 };
        Assert.False(Standard.CanChoose(ready with { Pulls = 59 }, false));
        Assert.True(Standard.CanChoose(ready, false));
        // Any one of the pool, not only of the best tier.
        Assert.Equal(PullTier.Star5, Standard.Choose(ready, false, "u_five_2"));
        Assert.Equal(PullTier.Star4, Standard.Choose(ready, false, "u_four_1"));
        Assert.Throws<ArgumentException>(() => Standard.Choose(ready, false, "u_asc_1"));
        Assert.Throws<InvalidOperationException>(() => Standard.Choose(ready with { Pulls = 59 }, false, "u_five_2"));
        // Once for the account: no other banner, group or number of pulls brings it back.
        var other = new SummonBanner(StandardRules with { Id = "standard_other" });
        foreach (var banner in new[] { Standard, other })
        {
            Assert.False(banner.CanChoose(ready with { Pulls = 120 }, true));
            Assert.Throws<InvalidOperationException>(() => banner.Choose(ready with { Pulls = 120 }, true, "u_five_2"));
        }
        Assert.False(Limited.CanChoose(ready, false));
        Assert.Throws<InvalidOperationException>(() => Limited.Choose(ready, false, "u_five_2"));
    }

    [Fact]
    public void WrongInputIsRefused()
    {
        foreach (var count in new[] { int.MinValue, -1, 0, 2, 10, 12, int.MaxValue })
            Assert.Throws<ArgumentOutOfRangeException>(() => Limited.Pull(Since(0), count, Lucky));
        foreach (var bad in new[] { Since(-1), SummonCounters.New with { Pulls = -1 } })
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => Limited.Pull(bad, 1, Lucky));
            Assert.Throws<ArgumentOutOfRangeException>(() => Limited.ShowNext(bad));
        }
        // A source that breaks its promise must not hand out anything.
        Assert.Throws<ArgumentOutOfRangeException>(() => Limited.Pull(Since(0), 1, _ => -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Limited.Pull(Since(0), 1, limit => limit));
        Assert.Throws<ArgumentOutOfRangeException>(() => Limited.Pull(Since(69), 1, limit => limit == 10_000 ? 0 : limit));
    }

    public static TheoryData<string, string, SummonRules> WrongBanners()
    {
        static TierLine[] Chances(int ascended, int star5, int star4) =>
            [new(PullTier.Ascended, ascended, ["a"]), new(PullTier.Star5, star5, ["b"]), new(PullTier.Star4, star4, ["c"])];
        var good = LimitedRules;
        return new()
        {
            { "no tiers", "has no tiers", good with { Tiers = [] } },
            { "too little", "add up to 9999,", good with { Tiers = Chances(160, 540, 9_299) } },
            { "too much", "add up to 10001,", good with { Tiers = Chances(160, 540, 9_301) } },
            { "a chance of 0", "not above 0", good with { Tiers = Chances(0, 700, 9_300) } },
            { "a chance below 0", "not above 0", good with { Tiers = Chances(-1, 701, 9_300) } },
            { "10,000 only after an overflow", "add up to 4294977296,", good with { Tiers = Chances(int.MaxValue, int.MaxValue, 10_002) } },
            { "a tier twice", "a tier twice", good with { Tiers = [new(PullTier.Star4, 5_000, ["a"]), new(PullTier.Star4, 5_000, ["b"])], MultiFloor = PullTier.Star4 } },
            { "a tier without a pool", "has no pool", good with { Tiers = [new(PullTier.Ascended, 160, ["a"]), new(PullTier.Star5, 9_840, [])] } },
            { "nothing to lose to", "has no pool", good with { Tiers = [new(PullTier.Ascended, 160, []), new(PullTier.Star5, 9_840, ["b"])] } },
            { "a pool that never comes", "never come", good with { FeaturedShareBp = 10_000 } },
            { "featured in the pool too", "something twice", good with { Featured = "u_asc_1" } },
            { "featured in a lower pool too", "something twice", good with { Featured = "u_five_1" } },
            { "a unit twice", "something twice", good with { Tiers = [new(PullTier.Ascended, 160, ["a", "a"]), new(PullTier.Star5, 9_840, ["b"])] } },
            { "a featured unit that never comes", "share of 0 ", good with { FeaturedShareBp = 0 } },
            { "a share below 0", "share of -1 ", good with { FeaturedShareBp = -1 } },
            { "a share above all", "share of 10001 ", good with { FeaturedShareBp = 10_001 } },
            { "a share for nobody", "share of 5000 ", good with { Featured = null } },
            { "no name for the featured one", "id is empty", good with { Featured = "" } },
            { "no name in a pool", "id is empty", good with { Tiers = [new(PullTier.Ascended, 160, ["a", " "]), new(PullTier.Star5, 9_840, ["b"])] } },
            { "no name", "id is empty", good with { Id = "" } },
            { "a pull below 0", "count from 1", good with { SoftFrom = -1, SoftStepBp = 0 } },
            { "a guarantee below 0", "count from 1", good with { SoftStepBp = 0, HardAt = -1 } },
            { "a multi pull below 0", "more than one", good with { MultiCount = -1 } },
            { "a choice below 0", "at least one pull", good with { ChoiceAfter = -1 } },
            { "a falling chance", "would fall", good with { SoftStepBp = -1 } },
            { "a rise from pull 0", "count from 1", good with { SoftFrom = 0 } },
            { "a rise after the guarantee", "after the guarantee", good with { SoftFrom = 71 } },
            { "a guarantee on pull 0", "count from 1", good with { SoftStepBp = 0, HardAt = 0 } },
            { "a multi pull of one", "more than one", good with { MultiCount = 1 } },
            { "a floor that is not there", "cannot promise Star3", good with { MultiFloor = PullTier.Star3 } },
            { "an unknown tier", "unknown tier", good with { Tiers = [new((PullTier)9, 160, ["a"]), new(PullTier.Star5, 9_840, ["b"])] } },
            { "a pool too large", "too large", good with { Tiers = [new(PullTier.Ascended, 160, Many(214_749)), new(PullTier.Star5, 9_840, ["b"])] } },
            { "a choice for nothing", "at least one pull", good with { ChoiceAfter = 0 } },
        };
    }

    [Theory]
    [MemberData(nameof(WrongBanners), DisableDiscoveryEnumeration = true)]
    public void WrongBannersAreRefused(string what, string reason, SummonRules rules)
    {
        var refused = Assert.Throws<ArgumentException>(() => new SummonBanner(rules));
        Assert.True(refused.Message.StartsWith(rules.Id + ": ", StringComparison.Ordinal), what);
        Assert.Contains(reason, refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void LargestPoolStillRolls()
    {
        var banner = new SummonBanner(LimitedRules with { Tiers = [new(PullTier.Ascended, 160, Many(214_748)), new(PullTier.Star5, 9_840, ["b"])] });
        Assert.Equal(Star, banner.Pull(Since(69), 1, Lucky).Results[0].Id);
        Assert.Equal("m0", banner.Pull(Since(69), 1, Unlucky).Results[0].Id);
    }

    private static string[] Many(int count) => [.. Enumerable.Range(0, count).Select(i => $"m{i}")];

    [Fact]
    public void AlwaysFeatured()
    {
        var banner = new SummonBanner(LimitedRules with
        {
            Tiers = [new(PullTier.Ascended, 160, []), new(PullTier.Star5, 9_840, ["b"])],
            FeaturedShareBp = 10_000,
        });
        Assert.Equal((70, 70), (banner.Show().SureAt, banner.Show().FeaturedWithin));
        Assert.True(banner.ShowNext(Since(0)).FeaturedSure);
        Assert.Equal(new(0, false, 1), banner.Pull(Since(69), 1, Unlucky).After);
    }

    /// <summary>Changing the lists that a banner was made from changes nothing.</summary>
    [Fact]
    public void BannerCannotBeChangedAfterwards()
    {
        var pool = new[] { "b" };
        var tiers = new TierLine[] { new(PullTier.Ascended, 160, ["a"]), new(PullTier.Star5, 9_840, pool) };
        var banner = new SummonBanner(LimitedRules with { Tiers = tiers });
        pool[0] = "c";
        tiers[0] = new(PullTier.Ascended, 10_000, ["d"]);
        Assert.Equal(["b"], banner.Show().Rows[0].Each[1].Items.Select(i => i.Id));
        Assert.Equal([160, 9_840], RolledTiers(banner, Since(0), 1));
    }

    /// <summary>
    /// A million pulls, every other time a multi, each beginning where the last one ended. Beside what came it adds up what
    /// the page promised for each of these pulls.
    /// </summary>
    private static (Dictionary<string, int> Counts, Dictionary<string, double> Shown, Dictionary<string, double> Variance) Play(SummonBanner banner, Func<int, int> below)
    {
        var rows = banner.Show().Rows;
        var states = new Dictionary<(int Row, bool Last, bool Sure), int>();
        var counts = new Dictionary<string, int>();
        var counters = SummonCounters.New;
        for (var done = 0; done < Rolls;)
        {
            var count = done % 2 == 0 && done + Multi <= Rolls ? Multi : 1;
            var (results, after) = banner.Pull(counters, count, below);
            foreach (var (i, pulled) in results.Index())
            {
                var row = rows.Count - 1;
                while (rows[row].FromPull > pulled.Before.SinceBest + 1) row--;
                Add(states, (row, i == Multi - 1, pulled.Before.FeaturedSure));
                Add(counts, pulled.Tier.ToString());
                Add(counts, pulled.Id);
            }
            done += count;
            counters = after;
        }
        Assert.Equal(Rolls, counters.Pulls);

        var shown = new Dictionary<string, double>();
        var variance = new Dictionary<string, double>();
        foreach (var ((row, last, sure), times) in states)
        {
            foreach (var tier in last ? rows[row].LastOfMulti : rows[row].Each)
            {
                Expect(tier.Tier.ToString(), tier.ChanceBp / 10_000.0);
                var best = tier.Items.Any(i => i.Featured);
                foreach (var item in tier.Items)
                    Expect(item.Id, sure && best ? item.Featured ? tier.ChanceBp / 10_000.0 : 0 : item.Chance / (double)item.Of);
            }

            void Expect(string what, double chance)
            {
                shown[what] = shown.GetValueOrDefault(what) + times * chance;
                variance[what] = variance.GetValueOrDefault(what) + times * chance * (1 - chance);
            }
        }
        return (counts, shown, variance);

        static void Add<TKey>(Dictionary<TKey, int> to, TKey key) where TKey : notnull => to[key] = to.GetValueOrDefault(key) + 1;
    }

    /// <summary>Of the 10,000 numbers for the tier of the last pull, how many give each tier, the best first. The pulls before it are unlucky.</summary>
    private static int[] RolledTiers(SummonBanner banner, SummonCounters counters, int count)
    {
        var tiers = banner.Show().Rows[0].Each.Select(t => t.Tier).ToArray();
        var rolled = new int[tiers.Length];
        for (var number = 0; number < SummonBanner.Whole; number++)
        {
            var asked = 0;
            var results = banner.Pull(counters, count, limit => ++asked == 2 * count - 1 ? number : limit - 1).Results;
            rolled[Array.IndexOf(tiers, results[^1].Tier)]++;
        }
        return rolled;
    }

    private static int PullsToFeatured(SummonBanner banner, SummonCounters counters, Func<int, int> below)
    {
        for (var pulls = 1; pulls <= 1_000; pulls++)
        {
            var (results, after) = banner.Pull(counters, 1, below);
            if (results[0].Featured) return pulls;
            counters = after;
        }
        throw new InvalidOperationException($"{banner.Id}: no featured one in 1,000 pulls");
    }

    /// <summary>The chance that the first best one comes on pull 1, 2, 3 and so on.</summary>
    private static List<double> Best(SummonBanner banner)
    {
        var chances = new List<double>();
        for (var left = 1.0; left > 0;)
        {
            var now = left * banner.ShowNext(Since(chances.Count)).Tiers[0].ChanceBp / SummonBanner.Whole;
            chances.Add(now);
            left = banner.ShowNext(Since(chances.Count - 1)).Sure ? 0 : left - now;
        }
        return chances;
    }

    /// <summary>The same for the featured one: half the time the first best one, otherwise the second.</summary>
    private static List<double> Spread(SummonBanner banner)
    {
        var best = Best(banner);
        var spread = Enumerable.Repeat(0.0, 2 * best.Count).ToList();
        for (var i = 0; i < best.Count; i++)
        {
            spread[i] += best[i] / 2;
            for (var j = 0; j < best.Count; j++) spread[i + j + 1] += best[i] * best[j] / 2;
        }
        return spread;
    }
}
