using Game.Config;

namespace Game.Server.Tests;

/// <summary>The shipped config with some files replaced, for tests that need rows /config does not have yet.</summary>
public static class TestConfig
{
    public static readonly ConfigFiles Shipped = ConfigFiles.FromFolder(Path.Combine(AppContext.BaseDirectory, "config"));

    /// <summary>TestServer.StartAsync(database, TestConfig.With(("growth", "{ ... }")))</summary>
    public static (string Name, string Value) With(params (string File, string Text)[] changes)
    {
        var files = changes.Aggregate(Shipped, (all, change) => all.With(change.File, change.Text));
        // Named after what is in it, so the next run uses it again and nothing piles up.
        var folder = Path.Combine(AppContext.BaseDirectory, "test-configs", files.Version);
        Directory.CreateDirectory(folder);
        foreach (var name in files.Present) File.WriteAllText(Path.Combine(folder, name + ".json"), files.Text(name));
        return ("Game:ConfigFolder", folder);
    }
}
