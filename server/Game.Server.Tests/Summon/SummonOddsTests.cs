using System.Security.Cryptography;
using Game.Server.Summon;
using static Game.Server.Tests.Summon.HeroSamples;
using static Game.Server.Tests.Summon.SummonSamples;

namespace Game.Server.Tests.Summon;

/// <summary>T-144: what the page says is what is rolled, for each count since the last hero.</summary>
public sealed class SummonOddsTests
{
    /// <summary>
    /// First without luck: at every count each of the 10,000 numbers once. Then a million pulls with the real dice, one player
    /// after the other from nothing to the hero, and each count compared with its own line of the page.
    /// </summary>
    [Fact]
    public void AsShown()
    {
        for (var since = 0; since < 95; since++)
        {
            var shown = Banner.Rules.ShowNext(Since(since)).Tiers;
            var rolled = new Dictionary<PullTier, int>();
            for (var number = 0; number < SummonBanner.Whole; number++)
            {
                var tier = Banner.Rules.Pull(Since(since), 1, limit => limit == SummonBanner.Whole ? number : 0).Results[0].Tier;
                rolled[tier] = rolled.GetValueOrDefault(tier) + 1;
            }
            Assert.Equal(shown.Where(t => t.ChanceBp > 0).ToDictionary(t => t.Tier, t => t.ChanceBp), rolled);
        }

        const int Rolls = 1_000_000;
        var (times, came, counters) = (new int[90], new Dictionary<(int Since, string Id), int>(), SummonCounters.New);
        for (var i = 0; i < Rolls; i++)
        {
            var (results, after) = Banner.Rules.Pull(counters, 1, RandomNumberGenerator.GetInt32);
            times[counters.SinceBest]++;
            var key = (counters.SinceBest, results[0].Id);
            came[key] = came.GetValueOrDefault(key) + 1;
            counters = after;
        }
        Assert.All(times, count => Assert.NotEqual(0, count));
        for (var since = 0; since < 90; since++)
            foreach (var item in Banner.Rules.ShowNext(Since(since)).Tiers.SelectMany(t => t.Items))
            {
                var chance = item.Chance / (double)item.Of;
                // Six standard deviations and one: with 270 comparisons a good source fails this less than once in a million runs.
                var limit = (6 * Math.Sqrt(times[since] * chance * (1 - chance))) + 1;
                Assert.InRange(came.GetValueOrDefault((since, item.Id)), (times[since] * chance) - limit, (times[since] * chance) + limit);
            }
    }
}
