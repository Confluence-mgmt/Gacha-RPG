using Game.Config;
using Game.Config.Validator;
using Newtonsoft.Json.Linq;

namespace Game.Server.Tests;

/// <summary>The shipped config with some files replaced, for tests that need rows /config does not have yet.</summary>
public static class TestConfig
{
    public static readonly string Folder = Path.Combine(AppContext.BaseDirectory, "config");

    public static readonly ConfigFiles Shipped = ConfigFiles.FromFolder(Folder);

    /// <summary>
    /// The events, hero banners and seasons of the pass of /config begin on a real day. The tests run on the real clock and must not turn red on that day, so in what
    /// servers of tests get, all of them are far away. A test of those themselves takes Shipped and a clock of its own.
    /// </summary>
    public static readonly ConfigFiles Quiet = new[] { "events", "banners", "units", "pass" }.Aggregate(Shipped, (files, name) => files.With(name, Shipped.Text(name)!.Replace("\"20", "\"29", StringComparison.Ordinal)));

    /// <summary>For the servers that name no config.</summary>
    public static readonly string QuietFolder = Write(Quiet);

    /// <summary>TestServer.StartAsync(database, TestConfig.With(("growth", "{ ... }")))</summary>
    public static (string Name, string Value) With(params (string File, string Text)[] changes)
    {
        // The enemies, bosses and stages of /config use the skills of /config. When a test brings its own skills they would point at
        // nothing, and the check would refuse the whole config. So they are emptied first. What the test brings itself stays as it is.
        var start = changes.Any(change => change.File == "skills") ? WithoutEnemies() : Quiet;
        // The story and the daily stages use units, items and goods of /config. A test that brings its own tables is not about them.
        if (changes.Any(change => change.File is "units" or "skills" or "enemies" or "bosses" or "equipment" or "shop" or "drops" or "stages")) start = WithoutStory(start);
        // The same for the units: their duplicates become a currency, and a test that brings its own shop may not have it.
        if (changes.Any(change => change.File == "shop")) start = start.With("units", """{ "units": [] }""");
        // And for what is sold and pulled: all of it is made of units, items and goods of /config.
        if (changes.Any(change => change.File is "units" or "equipment" or "skills" or "growth" or "shop")) start = WithoutGoods(start);
        return ("Game:ConfigFolder", Write(Complete(changes.Aggregate(start, (all, change) => all.With(change.File, change.Text)))));
    }

    /// <returns>The folder with these files.</returns>
    public static string Write(ConfigFiles files)
    {
        // Named after what is in it, so the next run uses it again and nothing piles up.
        var folder = Path.Combine(AppContext.BaseDirectory, "test-configs", files.Version);
        Directory.CreateDirectory(folder);
        foreach (var name in files.Present) File.WriteAllText(Path.Combine(folder, name + ".json"), files.Text(name));
        return folder;
    }

    /// <summary>
    /// A test names the few rows that it is about. Here it gets what every config must have besides: the rules, steps and goods of
    /// /config, and for its own goods a kind, a limit and marks. What it says itself stays, and a file in which nothing is missing
    /// stays as it is to the letter. Items without rules get one level only, so that they have the numbers that the test wrote.
    /// </summary>
    public static ConfigFiles Complete(ConfigFiles files) => WithPower(WithArena(WithRules(WithoutOffers(WithoutPass(files)))));

    /// <summary>The steps of the pass are as far apart as the missions of /config let them be. A test with its own missions has no pass, unless it brings that too.</summary>
    private static ConfigFiles WithoutPass(ConfigFiles files)
    {
        if (files.Text("missions") == Shipped.Text("missions") || (files.Text("pass") != Shipped.Text("pass") && files.Text("pass") != Quiet.Text("pass"))) return files;
        var pass = ConfigLoader.Parse(Shipped, "pass");
        pass["seasons"] = new JArray();
        return files.With("pass", pass.ToString());
    }

    /// <summary>A test that brings heroes of its own is not about their budget (T-146): each gets a line that fits.</summary>
    public static ConfigFiles WithPower(ConfigFiles files) => PowerLines.Fitting(files, "a test wrote this kit");

    /// <summary>What is sold for money is made of units, goods and banners of /config. A test with its own ones sells nothing, unless it brings its own money.json.</summary>
    private static ConfigFiles WithoutOffers(ConfigFiles files)
    {
        if (files.Text("money") != Shipped.Text("money") || new[] { "units", "growth", "shop", "banners" }.All(name => files.Text(name) == Shipped.Text(name) || files.Text(name) == Quiet.Text(name))) return files;
        var money = ConfigLoader.Parse(Shipped, "money");
        money["offers"] = new JArray();
        return files.With("money", money.ToString());
    }

    /// <summary>The house teams of /config have units and items of /config, and it gives goods of /config. Units of the test take their places, and what is not there is not given.</summary>
    private static ConfigFiles WithArena(ConfigFiles files)
    {
        if (files.Version == Shipped.Version) return files;
        JObject Of(string name) => ConfigLoader.Parse(files, name);
        try
        {
            // A test that brings its own house teams means them. Those from here are made anew when the units change once more.
            if (Of("arena")["house"] is var house && !JToken.DeepEquals(house, ConfigLoader.Parse(Shipped, "arena")["house"])
                && (house is not JArray { Count: > 0 } || !house.All(team => ((string?)team["id"])?.StartsWith("made_house_", StringComparison.Ordinal) == true))) return files;
            var (arena, units, shop) = (Of("arena"), Of("units")["units"], Of("shop")["currencies"]);
            if (units is not JArray || shop is not JArray || Of("stages")["stages"] is not JArray stages) return files;
            var known = shop.Concat(Of("growth")["materials"] as JArray ?? []).OfType<JObject>().Select(row => (string?)row["id"]).ToHashSet();
            foreach (var good in arena.Descendants().OfType<JObject>().Where(good => good["kind"] is not null && !known.Contains((string?)good["id"])).ToArray()) good.Remove();
            // A fight needs a field, so without a stage there is no Arena either.
            if ((!JToken.DeepEquals(units, ConfigLoader.Parse(Shipped, "units")["units"]) && !JToken.DeepEquals(units, ConfigLoader.Parse(Quiet, "units")["units"])) || !JToken.DeepEquals(Of("equipment")["equipment"], ConfigLoader.Parse(Shipped, "equipment")["equipment"]) || stages.Count == 0)
                arena["house"] = units.FirstOrDefault() is not JObject { } unit || stages.Count == 0 ? new JArray() : new JArray(Enumerable.Range(1, 5).Select(i => new JObject
                {
                    ["id"] = $"made_house_{i}",
                    ["units"] = new JArray(new JObject { ["unit"] = unit["id"], ["tier"] = unit["tier"], ["level"] = 1, ["breaks"] = 0, ["items"] = new JArray((unit["slots"] as JArray ?? []).Select(_ => JValue.CreateNull())) }),
                }));
            var text = arena.ToString();
            return files.With("arena", text);
        }
        catch (ConfigFormatException)
        {
            return files; // The test is about a file that cannot be read.
        }
    }

    private static ConfigFiles WithRules(ConfigFiles files)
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
        foreach (var name in new[] { "drops", "events" })
        {
            var root = ConfigLoader.Parse(files, name);
            if (root["rules"] is not null) continue;
            root["rules"] = ConfigLoader.Parse(Shipped, name)["rules"];
            files = files.With(name, root.ToString());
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

        shop["rules"] ??= ConfigLoader.Parse(Shipped, "shop")["rules"];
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
        var sold = ConfigLoader.Parse(files, "money").SelectTokens("offers[*].gives[*].id").Select(id => (string?)id).ToHashSet();
        if (files.Version != Shipped.Version)
            foreach (var row in currencies.Concat(materials).OfType<JObject>().Where(row => !sold.Contains(IdOf(row)))) row["unspendable"] ??= "not in this test";
        // And without its story, or its shops and banners, some have no source any more.
        var hasStory = files.Text("stages")!.Contains("\"unlocks\"", StringComparison.Ordinal);
        if (files.Version != Shipped.Version && (!hasStory || shop["shops"] is not JArray { Count: > 0 }))
            foreach (var row in currencies.Concat(materials).Concat(equipment["equipment"]!).Concat(hasStory ? [] : units["units"]!).OfType<JObject>().Where(row => IsOurs(IdOf(row)))) row["unearnable"] ??= "not in this test";
        bool IsOurs(string id) => ourCurrencies.ContainsKey(id) || ourMaterials.ContainsKey(id) || OurOwn.Contains(id);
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
                if ((string?)row["kind"] != "event") row["limit"] = 1_000_000_000;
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

    /// <summary>The config of the launch with the Ascended tier open, as it may be one day: u01 goes there.</summary>
    public static ConfigFiles WithAscension(ConfigFiles files)
    {
        var (units, growth, stages) = (ConfigLoader.Parse(files, "units"), ConfigLoader.Parse(files, "growth"), ConfigLoader.Parse(files, "stages"));
        // Players begin with her: neither a banner nor the free draw gives a stronger class.
        var hero = (JObject)units["units"]!.Single(row => (string?)row["id"] == "u01");
        (hero["tier"], hero["starter"]) = ("ascended", true);
        hero.Remove("standardFrom");
        // No banner sells a stronger class (ruling R83).
        var banners = ConfigLoader.Parse(files, "banners");
        banners["banners"]!.Single(row => (string?)row["id"] == "ba_limited_01").Remove();
        ((JObject)growth["materials"]!.Single(row => (string?)row["id"] == "raid_core")).Remove("unspendable");
        ((JObject)stages["rules"]!["unlocks"]!.Single(row => (string?)row["feature"] == "ascension")).Remove("closed");
        return files.With("units", units.ToString()).With("growth", growth.ToString()).With("stages", stages.ToString()).With("banners", banners.ToString());
    }

    /// <summary>As a version from before the story.</summary>
    public static ConfigFiles WithoutStory(ConfigFiles files)
    {
        var stages = ConfigLoader.Parse(files, "stages");
        stages.Remove("rules");
        // The Weekly Raid needs an unlock, and that is a part of the story.
        var weekly = ConfigLoader.Parse(files, "raids")["raids"]!.Where(raid => raid["always"] is not null).Select(raid => (string?)raid["stage"]).ToHashSet(StringComparer.Ordinal);
        stages["stages"] = new JArray(stages["stages"]!.Where(stage => stage["story"] is null && stage["daily"] is null && !weekly.Contains((string?)stage["id"])));
        foreach (var stage in stages["stages"]!.OfType<JObject>())
            foreach (var key in new[] { "drops", "luckTable", "mainItem" }) stage.Remove(key);
        return files.With("stages", stages.ToString()).With("drops", """{ "drops": [] }""").With("raids", """{ "raids": [] }""");
    }

    private static ConfigFiles WithoutGoods(ConfigFiles files)
    {
        var shop = ConfigLoader.Parse(files, "shop");
        shop["shops"] = new JArray();
        // A hero who comes only from a banner of his own has no source then.
        var units = ConfigLoader.Parse(files, "units");
        if (units["units"] is JArray heroes)
            foreach (var unit in heroes.OfType<JObject>().Where(unit => unit["standardFrom"] is not null && OurOwn.Contains((string?)unit["id"] ?? ""))) unit["unearnable"] ??= "not in this test";
        return files.With("units", units.ToString()).With("shop", shop.ToString()).With("events", """{ "events": [] }""").With("banners", """{ "banners": [] }""");
    }

    /// <summary>The units and items of /config.</summary>
    private static readonly HashSet<string> OurOwn =
        [.. new[] { "units", "equipment" }.SelectMany(file => ConfigLoader.Parse(Shipped, file)[file]!).Select(row => (string)row["id"]!)];

    private static ConfigFiles WithoutEnemies()
    {
        var bosses = ConfigLoader.Parse(Shipped, "bosses");
        bosses["bosses"] = new JArray();
        return Quiet.With("bosses", bosses.ToString()).With("enemies", """{ "enemies": [] }""").With("stages", """{ "stages": [] }""");
    }
}
