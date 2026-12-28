using Game.Server.Summon;
using static Game.Server.Tests.Summon.HeroSamples;
using static Game.Server.Tests.Summon.SummonSamples;

namespace Game.Server.Tests.Summon;

/// <summary>T-144: one hero on the banner (ruling R83).</summary>
public sealed class BannerRulesTests
{
    [Fact]
    public void TheHeroOfTheBanner()
    {
        var page = Banner.Rules.Show();
        Assert.Equal((90, 90, Hero, "100.00"), (page.SureAt, page.FeaturedWithin, page.Featured, page.FeaturedSharePercent));
        Assert.Equal([1, .. Enumerable.Range(80, 11)], page.Rows.Select(row => (int)row.FromPull));
        for (var pull = 1; pull <= 95; pull++)
        {
            var hero = pull >= 90 ? 10_000 : 100 + (600 * Math.Max(0, pull - 79));
            var others = pull >= 90 ? 0 : 600; // what the hero gains comes from the 4-star ones, and there are always enough of them
            var next = Banner.Rules.ShowNext(Since(pull - 1));
            Assert.Equal([(PullTier.Hero, hero), (PullTier.Star5, others), (PullTier.Star4, 10_000 - hero - others)], next.Tiers.Select(t => (t.Tier, t.ChanceBp)));
            Assert.Equal((pull >= 90, true), (next.Sure, next.FeaturedSure));
            Assert.Equal((Hero, true), Assert.Single(next.Tiers[0].Items) is var one ? (one.Id, one.Featured) : default);
            Assert.DoesNotContain(next.Tiers.Skip(1).SelectMany(t => t.Items), item => item.Featured || item.Id == Hero);
        }
        Assert.Equal(["1.00", "6.00", "93.00"], page.Rows[0].Each.Select(t => t.Percent));
        Assert.Equal(["1.00", "99.00", "0.00"], page.Rows[0].LastOfMulti.Select(t => t.Percent)); // the last of eleven has at least 5 stars
        Assert.Equal(["7.00", "13.00", "61.00", "100.00"], new[] { 1, 2, 10, 11 }.Select(i => page.Rows[i].Each[0].Percent));

        // Another 5-star hero leaves the count alone, whoever had bad luck before gets nobody else, and only the hero ends the count.
        var (one5, after) = Banner.Rules.Pull(Since(40), 1, InTurn(100, 0));
        Assert.Equal(("u5", PullTier.Star5, false, 41), (one5[0].Id, one5[0].Tier, one5[0].Featured, after.SinceBest));
        var (sure, end) = Banner.Rules.Pull(Since(89), 1, Unlucky);
        Assert.Equal((Hero, true, new SummonCounters(0, false, 1)), (sure[0].Id, sure[0].Featured, end));

        // To the player he is what he is: 5 stars, on a line of his own.
        var info = SummonReplies.Info(Banner, new(new Dictionary<(Config.BannerKind, string), SummonCounters>(), false));
        Assert.Equal([(Contracts.SummonTier.Star5, true, "1.00"), (Contracts.SummonTier.Star5, false, "6.00"), (Contracts.SummonTier.Star4, false, "93.00")],
            info.Next.Tiers.Select(t => (t.Tier, t.OfBanner, t.Percent)));
        Assert.Equal((Contracts.SummonTier.Star5, true), SummonReplies.One(sure[0]) is var seen ? (seen.Tier, seen.Featured) : default);
    }

    /// <summary>The whole spread, worked out from what the rules show for each pull. Twice: with fractions as whole numbers, so nothing is rounded.</summary>
    [Fact]
    public void ExactAverage()
    {
        // still: how many of 10,000 to the power of n get to pull n + 1 without him.
        System.Numerics.BigInteger still = 1, whole = 1, sum = 0;
        var pulls = 0;
        for (var since = 0; still > 0; since++)
        {
            Assert.InRange(since, 0, 1000);
            // The average is the sum of the chances to need each pull.
            (sum, whole, pulls) = ((sum + still) * 10_000, whole * 10_000, since + 1);
            still *= 10_000 - Banner.Rules.ShowNext(Since(since)).Tiers[0].ChanceBp;
        }
        Assert.Equal(90, pulls);
        Assert.Equal(pulls, Banner.Rules.Show().SureAt);
        var average = Math.Exp(System.Numerics.BigInteger.Log(sum) - System.Numerics.BigInteger.Log(whole));
        Assert.Equal(57, Math.Round(average));
        Assert.InRange(average, 56.5, 57.5);
        // The unluckiest player there can be gets him on that very pull, one by one and in tens and one.
        foreach (var count in new[] { 1, Multi })
        {
            var (counters, needed) = (SummonCounters.New, 0);
            for (var found = false; !found;)
            {
                var (results, after) = Banner.Rules.Pull(counters, count, Unlucky);
                found = results.Any(r => r.Id == Hero);
                needed += found ? results.TakeWhile(r => r.Id != Hero).Count() + 1 : count;
                counters = after;
            }
            Assert.Equal(90, needed);
        }
    }
}
