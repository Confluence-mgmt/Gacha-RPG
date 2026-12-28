using Game.Config.Validator;

namespace Game.Config.Tests;

/// <summary>Which files there are is said by the schemas alone (ruling R65).</summary>
public class ConfigFilesTests
{
    private static readonly string Shipped = Path.Combine(Sample.Root, "config");

    /// <summary>
    /// T-134, done when 9. On every day from the first one on a limited and the standard banner are open, one hero of the three after the other, and each of the ten can be had: as a starter, from the
    /// standard banner, or from the banner of its own and later from the standard one too. What players are told keeps the promises of T-184.
    /// </summary>
    [Fact]
    public void AHeroCanBePulled()
    {
        var config = ConfigLoader.Load(Sample.Shipped);
        var banners = config.Tables.BannerTable.All.Where(banner => banner.Kind != BannerKind.Equipment).ToList();
        Assert.All(banners, banner => Assert.Null(banner.Closed));
        var standard = Assert.Single(banners, banner => banner.Kind == BannerKind.Standard);
        Assert.Equal((null, null), (standard.StartsAt, standard.EndsAt));
        var limited = banners.Where(banner => banner.Kind == BannerKind.Limited).ToList();
        Assert.Equal(["u01", "u03", "u02"], limited.Select(banner => banner.Featured)); // ruling R83
        Assert.Equal(limited.Skip(1).Select(banner => banner.StartsAt), limited.SkipLast(1).Select(banner => banner.EndsAt));
        foreach (var banner in limited)
        {
            var (from, to, joins) = (Moment.Read(banner.StartsAt!), Moment.Read(banner.EndsAt!), Moment.Read(banner.PromisedFrom!));
            Assert.Equal(TimeSpan.FromDays(28), to - from);
            Assert.Equal(TimeSpan.FromDays(config.Banners!.StandardAfterDays), joins - to);
            Assert.Equal(banner.PromisedFrom, config.Tables.UnitTable.FindById(banner.Featured!).StandardFrom);
            Assert.DoesNotContain(banner.Featured, standard.Pool);
            // On its first and its last day, and when its hero has joined, the whole config is right.
            foreach (var day in new[] { from, to.AddSeconds(-1), to, joins }) Assert.Empty(new ConfigValidator(clock: new At(day)).Check(Sample.Shipped));
        }
        var all = limited.Select(banner => banner.Featured!).Concat(standard.Pool).Order(StringComparer.Ordinal);
        Assert.Equal(["u01", "u02", "u03", "u04", "u05", "u07", "u08", "u10", "u14", "u15"], all);
        Assert.Equal(standard.Pool, config.Story!.FirstSession.FreeSummon.Pool);
        // Number eleven waits for his budget.
        Assert.NotNull(config.Tables.UnitTable.FindById("u06").Unearnable);
    }

    private sealed class At(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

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
