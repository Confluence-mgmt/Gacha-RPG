using Game.Config;
using Game.Server.Configs;
using Game.Server.Wallet;

namespace Game.Economy.Tests;

/// <summary>What the pass brings a free daily player (T-231). Whether all of his crystals stay inside 200 to 240 a month is EconomyTests.NothingNewIsWrong, with the pass in it.</summary>
public class PassIncomeTests
{
    private static readonly string Folder = Path.Combine(AppContext.BaseDirectory, "config");

    [Fact]
    public void TheToolKnowsThePass()
    {
        var config = ServerConfig.Load(Folder).Live;
        var assumptions = Assumptions.Shipped.Smaller(3, 90) with { Starts = 1, OtherVisits = [] };
        var outcome = Simulation.Run(Folder, assumptions);
        var season = config.Pass!.Steps.Where(step => step.Free.Id == WalletItems.Crystals).Sum(step => step.Free.Count);
        foreach (var life in outcome.Of(Checks.FreeDaily))
        {
            var months = Enumerable.Range(0, outcome.Months).Select(month => life.Purse.Sources(WalletItems.Crystals, month).Where(line => line.From == Player.FromThePass).Sum(line => line.Count)).ToArray();
            // 90 days from 31 December hold three whole seasons, and who plays every day reaches the last step of each.
            Assert.Equal(3 * season, months.Sum());
            Assert.All(months, crystals => Assert.InRange(crystals, 0, 20));
        }
        // The prize of the last step is for whoever comes often, not only for whoever never misses a day. Who comes every second day gets a part.
        Assert.All(outcome.Of("free_casual"), life => Assert.InRange(Enumerable.Range(0, 3).Sum(month => life.Purse.Sources(WalletItems.Crystals, month).Where(line => line.From == Player.FromThePass).Sum(line => line.Count)), 1, 3 * season));
    }
}
