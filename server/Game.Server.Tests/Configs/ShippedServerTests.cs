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
            // Open, but not ready for real players: T-091.
            "Error The list of bad words is only a sample, so nearly every name passes: made-up words only, so that the filter can be tried. The real list for each language is T-091, before the first real player",
            "Warning The banner ba_limited_01 stays closed: the 5-star and 4-star units of its pool do not exist yet, and its end is not known",
            "Warning The banner ba_standard_01 stays closed: the 5-star and 4-star units of its pool do not exist yet",
        ], said.Select(line => line.TrimEnd()).Order(StringComparer.Ordinal));
    }
}
