using Game.Server.Hosting;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Game.Server.Tests.Configs;

/// <summary>The server as it ships, with /config and without anything of the tests.</summary>
[Collection(ServerTests.Name)]
public sealed class ShippedServerTests(PostgresFixture postgres)
{
    /// <summary>It starts, and every feature that is built is open. What the log names is all that stays closed, and each has its reason in the config. (Purchases and paid pulls: regions.json.)</summary>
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
        Assert.Equal("""
            Warning The banner ba_limited_01 stays closed: the 5-star and 4-star units of its pool do not exist yet, and its end is not known
            Warning The banner ba_standard_01 stays closed: the 5-star and 4-star units of its pool do not exist yet
            """, string.Join("\n", said.Select(line => line.TrimEnd())));
    }
}
