using Game.Config;
using Newtonsoft.Json.Linq;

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
        var files = Complete(changes.Aggregate(start, (all, change) => all.With(change.File, change.Text)));
        // Named after what is in it, so the next run uses it again and nothing piles up.
        var folder = Path.Combine(AppContext.BaseDirectory, "test-configs", files.Version);
        Directory.CreateDirectory(folder);
        foreach (var name in files.Present) File.WriteAllText(Path.Combine(folder, name + ".json"), files.Text(name));
        return ("Game:ConfigFolder", folder);
    }

    /// <summary>
    /// A test names the few rows that it is about. Here it gets what every config must have besides: the rules, steps and goods of
    /// /config, and for its own goods a kind, a limit and marks. What it says itself stays, and a file in which nothing is missing
    /// stays as it is to the letter. Items without rules get one level only, so that they have the numbers that the test wrote.
    /// </summary>
    public static ConfigFiles Complete(ConfigFiles files)
    {
        JObject[] roots;
        try
        {
            roots = [.. new[] { "shop", "growth", "equipment", "units" }.Select(name => ConfigLoader.Parse(files, name))];
        }
        catch (ConfigFormatException)
        {
            return files; // The test is about a file that cannot be read.
        }
        var (shop, growth, equipment, units) = (roots[0], roots[1], roots[2], roots[3]);
        if (new[] { shop["currencies"], growth["materials"], growth["steps"], equipment["equipment"], units["units"] }.Any(list => list is not JArray)) return files;
        var before = Array.ConvertAll(roots, root => root.ToString());

        var (currencies, materials) = ((JArray)shop["currencies"]!, (JArray)growth["materials"]!);
        var (ourCurrencies, ourMaterials) = (Rows(ConfigLoader.Parse(Shipped, "shop")["currencies"]!), Rows(ConfigLoader.Parse(Shipped, "growth")["materials"]!));
        // Some tests write a material of /config down as a currency. The wallet makes no difference, but the rules do.
        foreach (var row in Bare(currencies).Where(row => ourMaterials.ContainsKey(IdOf(row))).ToArray()) row.Remove();
        Fill(currencies, ourCurrencies, "event");
        Fill(materials, ourMaterials, "evolution");

        if (growth["rules"] is null)
        {
            var ours = ConfigLoader.Parse(Shipped, "growth");
            (growth["rules"], growth["box"]) = (ours["rules"], ours["box"]);
            if (!growth["steps"]!.HasValues) growth["steps"] = ours["steps"];
        }
        if (equipment["rules"] is null)
        {
            var rules = ConfigLoader.Parse(Shipped, "equipment")["rules"]!;
            foreach (var line in rules["stars"]!) line["levels"] = JArray.Parse("""[{ "statBp": 10000, "strengthBp": 10000, "costs": [] }]""");
            (equipment["rules"], equipment["recipes"]) = (rules, equipment["recipes"] ?? new JArray());
        }
        foreach (var unit in units["units"]!.OfType<JObject>().Where(unit => (string?)unit["tier"] is "awakened" or "ascended")) unit["fragment"] ??= $"giant_{(string?)unit["element"] switch { "earth" => "water", "light" => "dark", var own => own }}_fragment";

        foreach (var item in equipment["equipment"]!.OfType<JObject>().Where(item => item["stars"]?.Type == JTokenType.Integer && (int)item["stars"]! < 5 && item["smallerOf"] is null)) item["ownPower"] ??= "a test wrote it";

        // Without the units, items or shops of /config some of its goods are of no use.
        if (files.Version != Shipped.Version)
            foreach (var row in currencies.Concat(materials).OfType<JObject>()) row["unspendable"] ??= "not in this test";
        return new[] { "shop", "growth", "equipment", "units" }.Select((name, i) => (name, Text: roots[i].ToString(), Before: before[i]))
            .Where(file => file.Text != file.Before).Aggregate(files, (all, file) => all.With(file.name, file.Text));

        static string IdOf(JObject row) => (string?)row["id"] ?? "";
        static Dictionary<string, JObject> Rows(JToken list) => list.OfType<JObject>().ToDictionary(IdOf, StringComparer.Ordinal);
        static IEnumerable<JObject> Bare(JArray list) => list.OfType<JObject>().Where(row => row["kind"] is null);

        void Fill(JArray list, Dictionary<string, JObject> ours, string otherwise)
        {
            var bare = Bare(list).ToArray();
            foreach (var row in bare)
            {
                row["kind"] = ours.TryGetValue(IdOf(row), out var known) ? known["kind"]!.DeepClone() : otherwise;
                row["limit"] = 1_000_000_000;
                if (known?["boss"] is { } boss) row["boss"] = boss.DeepClone();
                if (list == currencies) row["unearnable"] = "not in this test";
            }
            // Only a list that was incomplete gets the rest. One that is whole and lacks something is meant to.
            if (bare.Length == 0 && list.Count > 0) return;
            var there = list.OfType<JObject>().Select(IdOf).ToHashSet(StringComparer.Ordinal);
            foreach (var (id, row) in ours)
                if (there.Add(id)) list.Add(row.DeepClone());
        }
    }

    private static ConfigFiles WithoutEnemies()
    {
        var bosses = ConfigLoader.Parse(Shipped, "bosses");
        bosses["bosses"] = new JArray();
        return Shipped.With("bosses", bosses.ToString()).With("enemies", """{ "enemies": [] }""").With("stages", """{ "stages": [] }""");
    }
}
