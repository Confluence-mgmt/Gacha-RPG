using Game.Server.Growth;
using Game.Units;

namespace Game.Client.ServerTests;

public sealed class BooksOfTheTeamTests
{
    /// <summary>The app proposes how to share the books and says when they help. Its curve is the server's, level for level.</summary>
    [Fact]
    public void TheAppKnowsTheCurveOfTheServer()
    {
        var config = Game.Config.ConfigLoader.Load(Game.Config.ConfigFiles.FromFolder(Path.Combine(Repo(), "config")));
        var rules = GrowthBook.Of(config).Rules;
        var last = config.Growth!.Tiers.Max(tier => tier.LevelCap);
        Assert.True(last > 100);
        Assert.All(Enumerable.Range(1, last - 1), level => Assert.Equal(rules.TotalXp(level + 1) - rules.TotalXp(level), TeamBooks.Step(config.Growth.Xp, level)));
    }

    private static string Repo()
    {
        var folder = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(folder, "AGENTS.md"))) folder = Path.GetDirectoryName(folder)!;
        return folder;
    }
}
