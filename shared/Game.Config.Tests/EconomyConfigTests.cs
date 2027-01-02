using Game.Config.Validator;
using Newtonsoft.Json.Linq;

namespace Game.Config.Tests;

/// <summary>XP that does not fit is given back as items, so their sizes must divide each other.</summary>
public class XpItemTests
{
    [Fact]
    public void SizesDivide()
    {
        var sizes = ConfigLoader.Load(Sample.Shipped).Growth!.Xp.Items.Where(i => i.Element == null).Select(i => i.Xp).Order().ToList();
        Assert.True(sizes.Count > 1);
        Assert.All(sizes.Zip(sizes.Skip(1)), pair => Assert.Equal(0, pair.Second % pair.First));

        IReadOnlyList<ConfigProblem> With(int small) => new ConfigValidator().Check(Sample.Change(Sample.Shipped, "growth", r => r["rules"]!["xp"]!["items"]![0]!["xp"] = small));
        Assert.Empty(With(500));
        Assert.Contains(With(501), p => p is { File: "growth", Id: "rules.xp" });
    }
}

/// <summary>What players own, how it grows and what that costs, as /config ships it.</summary>
public class EconomyConfigTests
{
    private static readonly GameConfig Shipped = ConfigLoader.Load(Sample.Shipped);

    /// <summary>Sections 7.2 to 7.5 of the spec, written down here once more. The cap of awakened units is the one of the launch: it rises to the 90 of the spec with the chapters (R82).</summary>
    [Fact]
    public void GrowthNumbers()
    {
        var rules = Shipped.Growth!;
        Assert.Equal([(Tier.Star3, 40, 5, 0), (Tier.Star4, 60, 5, 0), (Tier.Star5, 70, 5, 0), (Tier.Awakened, 75, 5, 0), (Tier.Ascended, 120, 7, 1_000)],
            rules.Tiers.Select(t => (t.Tier, t.LevelCap, t.MaxBreaks, t.StatBonusBp)));
        Assert.Equal([(Tier.Star4, Tier.Star5, 1), (Tier.Star5, Tier.Star5, 10), (Tier.Awakened, Tier.Awakened, 10), (Tier.Ascended, Tier.Ascended, 50)],
            rules.Types.Select(t => (t.Type, t.Last, t.DupeTokens)));
        Assert.Equal((40, 16, 15_000, 90), (rules.Xp.Factor, rules.Xp.PowerTenths, rules.Xp.SameElementBp, rules.Xp.ItemLevelCap));
        Assert.Equal((1_500, 90, 400), (rules.Stats.StartBp, rules.Stats.Level, rules.Stats.PerBreakBp));
        Assert.Equal((new Stats { Hp = 1_000, Atk = 375, Def = 375 }, 4_000, 1_200), (rules.Boosts.Room, rules.Boosts.StartBp, rules.Boosts.PerBreakBp));
        Assert.Equal(["boost_hp 7/0/0", "boost_atk 0/3/0", "boost_def 0/0/3", "boost_hp_king 22/0/0", "boost_atk_king 0/9/0", "boost_def_king 0/0/9"],
            rules.Boosts.Items.Select(i => $"{i.Id} {i.Adds.Hp}/{i.Adds.Atk}/{i.Adds.Def}"));

        Assert.Equal(
        [
            "Star3: 10 small_*, 5 medium_*, 20000 gold",
            "Star4: 15 medium_*, 5 large_*, 60000 gold",
            "Star5: 30 soul, 5 fragment, 200000 gold or 30 soul, 150 soul, 200000 gold",
            "Awakened: 60 soul, 10 raid_core, 500000 gold",
        ], Shipped.Tables.GrowthStepTable.All.OrderBy(s => s.From).Select(s => $"{s.From}: {string.Join(" or ", new[] { s.Costs }.Concat(s.OrCosts).Select(Show))}"));

        static string Show(IReadOnlyList<Cost> costs) => string.Join(", ", costs.Select(c => $"{c.Count} {(c.OfUnit ? "fragment" : c.ByElement == null ? c.Id : Stem(c.ByElement))}"));
        // Every element has its own.
        static string Stem(IdOfElement ids)
        {
            var stem = ids.Fire[..^"fire".Length];
            Assert.All(ids.All(), pair => Assert.Equal(stem + pair.Key.ToString().ToLowerInvariant(), pair.Value));
            return stem + "*";
        }
    }

    /// <summary>Section 8 and ruling R42.</summary>
    [Fact]
    public void EquipmentNumbers()
    {
        var rules = Shipped.Equipment!;
        Assert.Equal((3, 5, false, 10, 300, 1, false), (rules.Slots, rules.SlotsFullAtBreaks, rules.SameKindTwice, rules.MaxBreaks, rules.CooldownPerBreakBp, rules.StonesPerBreak, rules.CopyBreaksCount));
        Assert.Equal([(3, 6_000, 10), (4, 8_000, 10), (5, 10_000, 10)], rules.Stars.Select(s => (s.Stars, s.PowerBp, s.Levels.Count)));
        // The numbers written at an item are those of its last level.
        Assert.All(rules.Stars, s => Assert.Equal((10_000, 10_000), (s.Levels[^1].StatBp, s.Levels[^1].StrengthBp)));
        Assert.All(rules.BreakStones.All(), pair => Assert.Equal("stone_" + pair.Key.ToString().ToLowerInvariant(), pair.Value));
        Assert.All(Shipped.Tables.EquipmentTable.All.Where(i => i.Stars < 5), i => Assert.NotNull(i.SmallerOf));
        Assert.NotEmpty(Shipped.Tables.CraftRecipeTable.All);
        Assert.All(Shipped.Tables.CraftRecipeTable.All, r => Assert.Equal(1, r.AfterChapter));
    }

    /// <summary>What is ours, by the formulas and numbers in the table of config/README.md. A slip of the finger must show.</summary>
    [Fact]
    public void OurOwnNumbers()
    {
        foreach (var line in Shipped.Equipment!.Stars)
        {
            var times = line.Stars - 2;
            Assert.Equal(
                Enumerable.Range(0, 10).Select(n => $"{5_500 + (500 * n)} {7_300 + (300 * n)}: {string.Join(", ", new[] { ("enhance_small", n), ("enhance_large", n - 5), ("gold", 500 * n) }.Where(c => c.Item2 > 0).Select(c => $"{c.Item2 * times} {c.Item1}"))}"),
                line.Levels.Select(level => $"{level.StatBp} {level.StrengthBp}: {string.Join(", ", level.Costs.Select(c => $"{c.Count} {c.Id}"))}"));
        }
        Assert.Equal(1, Shipped.Equipment.MostCraftedAtOnce);
        Assert.All(Shipped.Tables.CraftRecipeTable.All, r => Assert.Equal("10 enhance_small, 5000 gold", string.Join(", ", r.Costs.Select(c => $"{c.Count} {c.Id}"))));
        var box = Shipped.Box!;
        Assert.Equal((1_000, 1_000, 20, 10), (box.UnitPlaces, box.ItemPlaces, box.ThingsInMail, box.Teams));
        Assert.All(Shipped.Growth!.Xp.Items, i => Assert.Equal(i.Id == "xp_small" ? 100 : 1_000, i.Xp));
        Assert.All(Shipped.Tables.MaterialTable.All, m => Assert.Equal(999_999, m.Limit));
        Assert.All(Shipped.Tables.CurrencyTable.All.Where(c => c.Kind != CurrencyKind.Event), c => Assert.Equal(c.Id == "gold" ? 999_999_999 : 999_999, c.Limit));
        Assert.All(Shipped.Tables.UnitTable.All.SelectMany(u => u.Slots), s => Assert.Equal((Math.Min(s.Start + 1, s.Max), s.Max), (s.StartAwakened ?? s.Start, s.MaxAwakened ?? s.Max)));
    }

    /// <summary>Ruling R54.</summary>
    [Fact]
    public void FragmentsOfTheThreeBosses()
    {
        Assert.Equal(["giant_dark_fragment Dark", "giant_fire_fragment Fire", "giant_water_fragment Water"],
            Shipped.Tables.MaterialTable.All.Where(m => m.Kind == MaterialKind.Fragment).Select(m => $"{m.Id} {m.Boss}").Order(StringComparer.Ordinal));
        Assert.Equal(["u01 fire", "u02 water", "u03 dark", "u04 water", "u05 dark", "u06 fire", "u07 water", "u08 fire", "u10 water", "u14 dark", "u15 dark"],
            Shipped.Tables.UnitTable.All.Select(u => $"{u.Id} {u.Fragment!["giant_".Length..^"_fragment".Length]}").Order(StringComparer.Ordinal));
    }

    /// <summary>u_gen ends at 5 stars, so the step from there on is none of its business. The other sample unit ends higher.</summary>
    [Fact]
    public void AUnitNeedsNoFragmentForAStepItNeverTakes()
    {
        var problems = new ConfigValidator().Check(Sample.Changed("growth", r => r["steps"]![2]!["costs"]![0] = JToken.Parse("""{ "kind": "material", "count": 5, "ofUnit": true }""")));
        Assert.Equal(["u_fire_attacker_01", "u_other"], problems.Where(p => p.Reason.Contains("has no fragment", StringComparison.Ordinal)).Select(p => p.Id));
    }

    /// <summary>A mark that is not true any more would hide the day on which the last source goes away.</summary>
    [Fact]
    public void EveryMarkIsTrue()
    {
        var marks = 0;
        foreach (var (file, list) in new[] { ("shop", "currencies"), ("growth", "materials"), ("units", "units"), ("equipment", "equipment") })
            foreach (var row in ConfigLoader.Parse(Sample.Shipped, file)[list]!)
                foreach (var (key, reason) in new[] { ("unearnable", "nobody can earn it"), ("unspendable", "nobody can use it") })
                {
                    if (row[key] == null) continue;
                    marks++;
                    var id = (string)row["id"]!;
                    var without = Sample.Change(Sample.Shipped, file, r => ((JObject)r[list]!.Single(x => (string?)x["id"] == id)).Remove(key));
                    Assert.Contains(new ConfigValidator().Check(without), p => p.File == file && p.Id == id && p.Reason.StartsWith(reason, StringComparison.Ordinal));
                }
        Assert.NotEqual(0, marks);
    }

    /// <summary>Everything that can be counted, worn or pulled has a name in /strings.</summary>
    [Fact]
    public void EverythingHasAName()
    {
        // The common file and those of the features: the same that the app reads. A name in two files is refused by StringTable.
        var folder = Path.Combine(Sample.Root, "strings");
        var names = new JObject(Directory.GetFiles(Path.Combine(folder, "names"), "*.en.json").Append(Path.Combine(folder, "names.en.json")).SelectMany(file => JObject.Parse(File.ReadAllText(file)).Properties()));
        var ids = Shipped.Tables.CurrencyTable.All.Select(c => c.Id).Concat(Shipped.Tables.MaterialTable.All.Select(m => m.Id)).Concat(Shipped.Tables.EquipmentTable.All.Select(e => e.Id)).ToList();
        Assert.Equal([], ids.Where(id => string.IsNullOrWhiteSpace((string?)names["item." + id])));
        Assert.Equal([], names.Properties().Select(p => p.Name).Where(name => name.StartsWith("item.", StringComparison.Ordinal) && !ids.Contains(name["item.".Length..])));
        Assert.Equal(ids.Count, ids.Select(id => (string)names["item." + id]!).Distinct().Count());
        // Else the app shows the id of an event, and no name over its shop.
        Assert.All(Shipped.Tables.GameEventTable.All.Select(it => "event." + it.Id).Concat(Shipped.Tables.ShopRowTable.All.Select(shop => "shop." + shop.Id)), id => Assert.False(string.IsNullOrWhiteSpace((string?)names[id]), id));
    }

    /// <summary>A battle can be older than these keys, and its config must still load.</summary>
    [Fact]
    public void VersionsFromBeforeTheRulesStayReadable()
    {
        var old = Sample.Change(Sample.Shipped, "growth", r => { r.Remove("rules"); r.Remove("box"); r["materials"] = JArray.Parse("""[{ "id": "ma_01" }]"""); r["steps"] = new JArray(); });
        old = Sample.Change(old, "equipment", r => { r.Remove("rules"); r.Remove("recipes"); });
        old = old.With("shop", """{ "currencies": [{ "id": "crystals" }], "items": [] }""");
        var config = ConfigLoader.Load(old);
        Assert.Equal((null, null, null), (config.Growth, config.Box, config.Equipment));
        Assert.Equal((null, null), (config.Tables.MaterialTable.FindById("ma_01").Kind, config.Tables.CurrencyTable.FindById("crystals").Limit));
        Assert.Empty(config.Tables.CraftRecipeTable.All);
        // Uploaded today it would be refused.
        var problems = new ConfigValidator().Check(old);
        Assert.Contains(problems, p => p.File == "growth" && p.Reason.Contains("rules: is missing"));
        Assert.Contains(problems, p => p.File == "equipment" && p.Reason.Contains("recipes: is missing"));
    }
}
