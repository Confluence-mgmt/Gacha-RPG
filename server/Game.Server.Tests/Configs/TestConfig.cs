using Game.Config;

namespace Game.Server.Tests;

/// <summary>The shipped config with some files replaced, for tests that need rows /config does not have yet.</summary>
public static class TestConfig
{
    public static readonly ConfigFiles Shipped = ConfigFiles.FromFolder(Path.Combine(AppContext.BaseDirectory, "config"));

    /// <summary>TestServer.StartAsync(database, TestConfig.With(("growth", "{ ... }")))</summary>
    public static (string Name, string Value) With(params (string File, string Text)[] changes)
    {
        // The enemies, bosses and stages of /config use the skills of /config. When a test brings its own skills they would point at
        // nothing, and the check would refuse the whole config. So they are emptied first. What the test brings itself stays as it is.
        var start = changes.Any(change => change.File == "skills") ? WithoutEnemies() : Shipped;
        // The same for the units: their duplicates become a currency, and a test that brings its own shop may not have it.
        if (changes.Any(change => change.File == "shop")) start = start.With("units", """{ "units": [] }""");
        var files = changes.Aggregate(start, (all, change) => all.With(change.File, change.Text));
        // Named after what is in it, so the next run uses it again and nothing piles up.
        var folder = Path.Combine(AppContext.BaseDirectory, "test-configs", files.Version);
        Directory.CreateDirectory(folder);
        foreach (var name in files.Present) File.WriteAllText(Path.Combine(folder, name + ".json"), files.Text(name));
        return ("Game:ConfigFolder", folder);
    }

    private static ConfigFiles WithoutEnemies()
    {
        var bosses = ConfigLoader.Parse(Shipped, "bosses");
        bosses["bosses"] = new Newtonsoft.Json.Linq.JArray();
        return Shipped.With("bosses", bosses.ToString()).With("enemies", """{ "enemies": [] }""").With("stages", """{ "stages": [] }""");
    }
}
