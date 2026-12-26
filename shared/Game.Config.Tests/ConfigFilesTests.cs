using Game.Config.Validator;

namespace Game.Config.Tests;

/// <summary>Which files there are is said by the schemas alone (ruling R65).</summary>
public class ConfigFilesTests
{
    private static readonly string Shipped = Path.Combine(Sample.Root, "config");

    [Fact]
    public void ANewFileNeedsNoList()
    {
        var folder = Directory.CreateTempSubdirectory("config-").FullName;
        try
        {
            Directory.CreateDirectory(Path.Combine(folder, "schemas"));
            foreach (var name in ConfigFiles.NamesIn(Shipped).Append("a_new_one"))
            {
                File.WriteAllText(Path.Combine(folder, name + ".json"), Sample.Shipped.Text(name) ?? "{}");
                File.WriteAllText(Path.Combine(folder, "schemas", name + ".schema.json"), "{}");
            }
            Assert.Equal(ConfigFiles.NamesIn(Shipped).Append("a_new_one").Order(StringComparer.Ordinal), ConfigFiles.NamesIn(folder));
            Assert.Equal(ConfigFiles.NamesIn(folder), ConfigFiles.FromFolder(folder).Present);
        }
        finally { Directory.Delete(folder, recursive: true); }

        // The validator has them built in, all of them, and the page for people counts none.
        Assert.Equal(ConfigFiles.NamesIn(Shipped), ConfigValidator.Names);
        Assert.DoesNotMatch("[0-9]+ files", File.ReadAllText(Path.Combine(Shipped, "README.md")));
    }

    /// <summary>
    /// Those that were in the list when it went away on 26 December 2026. A new file is not added here. One of these can never go: old versions have it.
    /// The made-up version was worked out by the code from before.
    /// </summary>
    [Fact]
    public void SameVersionAsBefore()
    {
        string[] then =
        [
            "arena", "banners", "bosses", "combat", "drops", "effects", "enemies", "energy", "equipment", "events", "flags", "growth", "impact", "matching", "missions",
            "player_ranks", "raids", "regions", "rooms", "shop", "skills", "social", "stages", "status", "units",
        ];
        var names = ConfigFiles.NamesIn(Shipped);
        Assert.Equal(then, names.Intersect(then));

        // As the app does it: one file after the other, by the names.
        var app = new ConfigFiles(names.Select(name => KeyValuePair.Create(name, File.ReadAllText(Path.Combine(Shipped, name + ".json")))));
        Assert.Equal(Sample.Shipped.Present, app.Present);
        Assert.Equal(Sample.Shipped.Version, app.Version);
        Assert.Equal("0f188955969d8b72fb2e528544f10844", new ConfigFiles(then.Reverse().Select(name => KeyValuePair.Create(name, $"{{ \"{name}\": 1 }}\r\n"))).Version);
    }
}
