using Game.Server.Wallet;

namespace Game.Economy.Tests;

/// <summary>T-232, done when 3: the economy tool knows the expedition, and in no life does it give nearly as much as playing.</summary>
public class ExpeditionTests
{
    [Fact]
    public void GivesLessThanPlaying()
    {
        // Two months are enough to see every place, and a few players of each type: their chests hang on their visits alone.
        var assumptions = Assumptions.Shipped with { Days = 60, Starts = 0, OtherVisits = [], Types = [.. Assumptions.Shipped.Types.Select(type => type with { Players = 10 })] };
        var outcome = Simulation.Run(Path.Combine(AppContext.BaseDirectory, "config"), assumptions);
        foreach (var type in outcome.Assumptions.Types)
            for (var month = 0; month < outcome.Months; month++)
                foreach (var item in new[] { WalletItems.Gold, "xp_big" })
                {
                    var lives = outcome.Of(type.Id).ToArray();
                    var (all, here) = (lives.Sum(life => life.Purse.Came(item, month)), lives.Sum(life => life.Purse.Sources(item, month).Where(line => line.From == Player.Expedition).Sum(line => line.Count)));
                    Assert.True(here > 0 && here * 10 < all - here, $"{type.Id}, month {month + 1}: {here} of {all} {item}");
                }
        Assert.All(outcome.Lives, life => Assert.DoesNotContain(life.Purse.Sources(WalletItems.Crystals, 0).Concat(life.Purse.Sources(WalletItems.Crystals, 1)), line => line.From == Player.Expedition));
        Assert.All(outcome.Of(Checks.FreeDaily), life => Assert.True(life.FirstDay["expedition gate"] <= 2));
    }
}
