using Game.Server.Hosting;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Game.Server.Tests.Configs;

/// <summary>The server as it ships, with /config and without anything of the tests.</summary>
[Collection(ServerTests.Name)]
public sealed class ShippedServerTests(PostgresFixture postgres)
{
    /// <summary>It starts, and every feature that is built is open. What the log names is all that stays closed, and each has its reason in the config.</summary>
    [Fact]
    public async Task EverythingThatIsBuiltIsOpen()
    {
        var (log, database) = (new LogCatcher(), await postgres.NewDatabaseAsync());
        await using var app = ServerApp.Build([], builder =>
        {
            builder.Configuration.AddInMemoryCollection([new(ServerApp.DatabaseVariable, database), new("Game:ConfigFolder", TestConfig.Folder)]);
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            builder.Logging.ClearProviders();
            builder.Logging.AddProvider(log);
        });
        ServerApp.Migrate(app);
        await app.StartAsync();
        var said = log.Lines.Where(line => new[] { "Warning", "Error", "Critical" }.Any(level => line.StartsWith(level, StringComparison.Ordinal))).ToArray();
        Assert.Equal(
        [
            // Nothing can be bought with money before phase 7 (ruling R46), and in no country before a lawyer has filled the list.
            "Error Privacy:CountryHeader is not set, so the country of a connection is unknown and nothing random can be bought",
            "Error The config does not have the rows of regions.json: nothing random can be bought in any country",
            "Error The config does not have the youngest band of purchase, paidpull: closed for everybody",
            "Warning The banner ba_limited_01 stays closed: the 5-star and 4-star units of its pool do not exist yet, and its end is not known",
            "Warning The banner ba_standard_01 stays closed: the 5-star and 4-star units of its pool do not exist yet",
            // The giant for the first awakening gives what it takes for that, and no item to wait for: that one is with the stronger giant.
            "Warning fire_giant_first has a boss, but the config names no main item: no number of clears makes one sure",
        ], said.Select(line => line.TrimEnd()).Order(StringComparer.Ordinal));
    }
}
