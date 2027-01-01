using System.Text.RegularExpressions;
using Game.Config.Validator;
using Newtonsoft.Json.Linq;

namespace Game.Config.Tests;

/// <summary>
/// The config in /config, and a made-up one with a row of every kind. The made-up one holds the two examples of
/// section 17.1, read from the spec itself, so nobody can bend them to fit the code.
/// </summary>
internal static class Sample
{
    public static readonly string Root = FindRoot();
    public static readonly ConfigFiles Shipped = ConfigFiles.FromFolder(Path.Combine(Root, "config"));
    public static readonly (string Unit, string Banner) SpecExamples = ReadSpecExamples();
    public static readonly ConfigFiles Full = BuildFull();

    /// <summary>
    /// The config with four heroes as they were before T-134 (KitsBefore.json). For tests that work a number out by hand on a kit: they are about the code that counts, so they must not
    /// move whenever a hero is balanced.
    /// </summary>
    public static readonly ConfigFiles Before = WithOldKits(Shipped);

    private static ConfigFiles WithOldKits(ConfigFiles files)
    {
        var old = JObject.Parse(File.ReadAllText(Path.Combine(Root, "shared", "Game.Config.Tests", "KitsBefore.json")));
        var ids = old["units"]!.Select(row => (string)row["id"]!).ToArray();
        foreach (var (file, list, from) in new[] { ("units", "units", "units"), ("skills", "skills", "skills"), ("effects", "effects", "effects"), ("power", "heroes", "heroes") })
            files = Only(files, file, root =>
            {
                var rows = (JArray)root[list]!;
                var before = rows.ToList();
                // What a hero is worth to a player is not his kit: when he comes to the standard banner, and who begins with him.
                if (file == "units")
                    foreach (var row in old[from]!.OfType<JObject>())
                        foreach (var key in new[] { "standardFrom", "starter" })
                            if (before.Single(live => (string?)live["id"] == (string?)row["id"])[key] is { } now) row[key] = now.DeepClone(); else row.Remove(key);
                bool IsOld(JToken row) => ids.Any(id => (string?)row["id"] == id || ((string?)row["id"])?.StartsWith(id + "_", StringComparison.Ordinal) == true);
                rows.ReplaceAll(old[from]!.Concat(before.Where(row => !IsOld(row))).OrderBy(row => file is "units" or "power" ? (string?)row["id"] : null, StringComparer.Ordinal));
            });
        return files;
    }

    /// <summary>The full sample with one file changed.</summary>
    public static ConfigFiles Changed(string file, Action<JObject> change) => Change(Full, file, change);

    /// <summary>The config of the launch with the Ascended tier open, as it may be one day: u01 goes there, and players begin with her, because neither a banner nor the free draw gives a stronger class.</summary>
    public static ConfigFiles Ascension(ConfigFiles files)
    {
        files = Change(files, "units", r =>
        {
            var hero = (JObject)r["units"]!.Single(row => (string?)row["id"] == "u01");
            hero["tier"] = "ascended";
            hero.Remove("standardFrom");
            hero["starter"] = true;
        });
        // No banner sells a stronger class (ruling R83).
        files = Change(files, "banners", r => r["banners"]!.Single(row => (string?)row["id"] == "ba_limited_01").Remove());
        files = Change(files, "growth", r => ((JObject)r["materials"]!.Single(row => (string?)row["id"] == "raid_core")).Remove("unspendable"));
        return Change(files, "stages", r => ((JObject)r["rules"]!["unlocks"]!.Single(row => (string?)row["feature"] == "ascension")).Remove("closed"));
    }

    /// <summary>One file changed. When that is a kit, the lines of the heroes in power.json go with it: only PowerTests is about those.</summary>
    public static ConfigFiles Change(ConfigFiles files, string file, Action<JObject> change)
    {
        var changed = Only(files, file, change);
        return file is "units" or "skills" or "effects" or "combat" ? Weighed(changed) : changed;
    }

    /// <summary>With a line in power.json for every hero that a test made up or changed.</summary>
    public static ConfigFiles Weighed(ConfigFiles files) => PowerLines.Fitting(files, "a test wrote this kit");

    /// <summary>One file changed and nothing else.</summary>
    public static ConfigFiles Only(ConfigFiles files, string file, Action<JObject> change)
    {
        var root = ConfigLoader.Parse(files, file);
        change(root);
        return files.With(file, root.ToString());
    }

    /// <summary>The shipped rules name it, so it must be there, but nothing in the sample gives it or costs it.</summary>
    private static JToken Resting(JToken row)
    {
        row["unearnable"] = row["unspendable"] = "not in the sample";
        return row;
    }

    private static string FindRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder != null && !File.Exists(Path.Combine(folder.FullName, "Directory.Packages.props"))) folder = folder.Parent;
        return folder?.FullName ?? throw new InvalidOperationException("the project folder was not found");
    }

    private static (string, string) ReadSpecExamples()
    {
        var spec = File.ReadAllText(Path.Combine(Root, "docs", "GACHA_RPG_SPEC.md"));
        var section = spec[spec.IndexOf("### 17.1", StringComparison.Ordinal)..spec.IndexOf("### 17.2", StringComparison.Ordinal)];
        var blocks = Regex.Matches(section, "```json\n(.*?)```", RegexOptions.Singleline);
        Assert.Equal(2, blocks.Count);
        return (blocks[0].Groups[1].Value, blocks[1].Groups[1].Value);
    }

    private static string Plain(string id, int stars, string tier, string more = "") => $$"""
        { "id": "{{id}}", "stars": {{stars}}, "tier": "{{tier}}", "element": "water", "race": "spirit", "damageType": "magic", "role": "supporter", "movement": "dash",
          "stats90": { "hp": 1, "atk": 1, "def": 1 }, "skill": "s_f01", "arts": "a_f01", {{more}}"passives": ["p_f01a"], "criticalChanceBp": 500,
          "slots": [{ "type": "magic", "start": 5, "max": 5 }, { "type": "heal", "start": 3, "max": 5 }, { "type": "support", "start": 2, "max": 4 }] }
        """;

    private static ConfigFiles BuildFull()
    {
        const string Art = "\"art\": { \"placeholder\": true }";
        const string Hit = "\"durationTicks\": 30, \"area\": { \"type\": \"single\" }, \"hits\": [{ \"atTick\": 10, \"shareBp\": 4000 }, { \"atTick\": 14, \"shareBp\": 6000 }]";
        return Weighed(Shipped
            .With("units", $$"""
                { "units": [{{SpecExamples.Unit}},
                { "id": "u_gen", "stars": 5, "tier": "star5", "element": "water", "race": "spirit", "damageType": "magic", "role": "supporter", "movement": "ranged",
                  "stats90": { "hp": 1, "atk": 1, "def": 1 }, "skill": "s_f01", "arts": "a_f01", "passives": ["p_gen"], "gauge": "no_ailment", "criticalChanceBp": 500,
                  "slots": [{ "type": "magic", "start": 5, "max": 5 }, { "type": "heal", "start": 3, "max": 5 }, { "type": "support", "start": 2, "max": 4 }] },
                {{Plain("u_other", 5, "ascended", "\"trueArts\": \"t_f01\", \"superArts\": \"x_f01\", ")}}, {{Plain("u_four", 4, "star4")}}] }
                """)
            .With("banners", $$"""
                { "banners": [{{SpecExamples.Banner.TrimEnd()[..^1]}}, "pool": ["u_other", "u_gen", "u_four"], "endsAt": "2027-04-01T04:00:00Z" },
                { "id": "ba_02", "kind": "standard", "pool": ["u_gen", "u_four"], "ratesBp": { "star5": 1000, "star4": 9000 }, "softFrom": 60, "softStepBp": 600, "hardAt": 70,
                  "featuredShareBp": 0, "carryGroup": "standard", "crystalsSingle": 5, "crystalsMulti": 50, "multiCount": 11, "multiFloor": "star4" }] }
                """)
            .With("skills", $$"""
                { "skills": [
                  { "id": "s_f01", "kind": "skill", "element": "fire", "damageType": "physical", "powerBp": 200000, "breakValue": 900, "cooldownMs": 12000, "durationTicks": 45, "area": { "type": "single" }, "hits": [{ "atTick": 10, "shareBp": 4000 }, { "atTick": 14, "shareBp": 6000 }],
                    "effects": [{ "effect": "ef_burn", "chanceBp": 5000, "target": "hit" }], {{Art}} },
                  { "id": "a_f01", "kind": "arts", "element": "fire", "damageType": "physical", "powerBp": 2000000, "breakValue": 2000, "durationTicks": 80, "area": { "type": "single" }, "hits": [{ "atTick": 10, "shareBp": 4000 }, { "atTick": 14, "shareBp": 2000 }, { "atTick": 18, "shareBp": 4000 }], {{Art}} },
                  { "id": "t_f01", "kind": "true_arts", "element": "fire", "damageType": "physical", "powerBp": 5000000, "breakValue": 3000, "durationTicks": 80, "area": { "type": "single" }, "hits": [{ "atTick": 10, "shareBp": 4000 }, { "atTick": 14, "shareBp": 6000 }], {{Art}} },
                  { "id": "x_f01", "kind": "super_arts", "element": "fire", "damageType": "physical", "powerBp": 15000000, "breakValue": 3000, "durationTicks": 150, "area": { "type": "single" }, "hits": [{ "atTick": 10, "shareBp": 4000 }, { "atTick": 14, "shareBp": 1000 }, { "atTick": 18, "shareBp": 1000 }, { "atTick": 22, "shareBp": 1000 }, { "atTick": 26, "shareBp": 1000 }, { "atTick": 30, "shareBp": 2000 }], "art": { "id": "u_fire_attacker_01_super_arts" } },
                  { "id": "p_f01a", "kind": "passive" },
                  { "id": "p_gen", "kind": "passive", "effects": [{ "effect": "ef_gauge", "chanceBp": 10000, "target": "allies" }] },
                  { "id": "p_f01b", "kind": "passive" },
                  { "id": "p_f01c", "kind": "passive" },
                  { "id": "q_01", "kind": "equipment", "cooldownMs": 30000, "durationTicks": 10, "effects": [{ "effect": "ef_barrier", "chanceBp": 10000, "target": "allies" }], {{Art}} },
                  { "id": "n_01", "kind": "enemy", "element": "neutral", "damageType": "magic", "powerBp": 10000, {{Hit}}, {{Art}} }
                ] }
                """)
            .With("effects", """
                { "effects": [
                  { "id": "ef_burn", "kind": "status", "stacks": false, "status": "burn" },
                  { "id": "ef_gauge", "kind": "gauge_per_second", "stacks": false, "gaugeMilliPerSecond": 1500, "category": "no_ailment" },
                  { "id": "ef_barrier", "kind": "barrier", "stacks": false, "durationMs": 10000, "amountBp": 1500 }
                ] }
                """)
            .With("equipment", Change(Shipped, "equipment", e =>
            {
                e["equipment"] = JArray.Parse("""[{ "id": "eq_01", "stars": 5, "type": "physical", "stats": { "hp": 0, "atk": 10, "def": 0 }, "skill": "q_01" }]""");
                e["recipes"] = JArray.Parse("""[{ "id": "re_01", "makes": "eq_01", "afterChapter": 1, "costs": [{ "kind": "material", "id": "ma_01", "count": 2 }] }]""");
            }).Text("equipment"))
            .With("enemies", """
                { "enemies": [{ "id": "en_01", "element": "neutral", "race": "beast", "movement": "melee", "halfWidthMilli": 700, "stats": { "hp": 1, "atk": 1, "def": 0 }, "skills": ["n_01"],
                  "resist": [{ "status": "poison", "bp": 2500 }] }] }
                """)
            .With("stages", """
                { "stages": [{ "id": "st_01", "energy": 1, "drops": ["dr_01"], "luckTable": "dr_01", "waves": [
                  { "enemies": [{ "enemy": "en_01", "xMilli": 15000, "depthMilli": 2000 }] },
                  { "enemies": [{ "boss": "bo_01", "xMilli": 15000, "depthMilli": 2000 }] }
                ] }] }
                """)
            .With("drops", $$"""
                { "rules": {{ConfigLoader.Parse(Shipped, "drops")["rules"]}}, "drops": [{ "id": "dr_01", "entries": [
                  { "reward": { "kind": "equipment", "id": "eq_01", "count": 1 }, "chanceBp": 1 },
                  { "reward": { "kind": "material", "id": "ma_01", "count": 2 }, "chanceBp": 2999 },
                  { "reward": { "kind": "nothing", "count": 0 }, "chanceBp": 7000 }
                ] }] }
                """)
            .With("growth", Change(Shipped, "growth", g =>
            {
                g["materials"] = new JArray(new[] { JToken.Parse("""{ "id": "ma_01", "kind": "evolution", "limit": 99 }""") }.Concat(g["materials"]!.Select(Resting)));
                g["steps"] = new JArray(new[] { "star3", "star4", "star5", "awakened" }.Select((from, i) => JToken.Parse(
                    $$"""{ "id": "gr_0{{i + 1}}", "from": "{{from}}", "costs": [{ "kind": "material", "id": "ma_01", "count": 3 }] }""")));
            }).Text("growth"))
            .With("shop", Change(Shipped, "shop", s =>
            {
                foreach (var currency in s["currencies"]!) Resting(currency);
                foreach (var key in new[] { "unearnable", "unspendable" }) ((JObject)s["currencies"]![0]!).Remove(key);
                s["shops"] = JArray.Parse(
                    """[{ "id": "sh_01", "lines": [{ "id": "li_01", "gives": [{ "kind": "material", "id": "ma_01", "count": 1 }], "price": [{ "kind": "currency", "id": "crystals", "count": 1 }] }] }]""");
            }).Text("shop"))
            .With("missions", """
                { "rules": { "dayStartsAtUtcHour": 4, "weekStartsOn": "monday", "claimableAfter": 1 },
                  "loginTracks": [{ "id": "lo_01", "repeats": true, "days": [[{ "kind": "currency", "id": "crystals", "count": 1 }]] }],
                  "missions": [
                    { "id": "mi_01", "period": "once", "counts": "login", "goal": 1, "rewards": [{ "kind": "currency", "id": "crystals", "count": 1 }] },
                    { "id": "mi_02", "members": ["mi_01"], "rewards": [{ "kind": "currency", "id": "crystals", "count": 1 }] }] }
                """)
            .With("pass", """
                { "rules": { "pointsPerMission": { "daily": 10, "weekly": 40, "once": 20 }, "pointsPerStep": 25 }, "seasons": [],
                  "steps": [{ "free": { "kind": "currency", "id": "crystals", "count": 1 }, "paid": { "kind": "material", "id": "ma_01", "count": 1 } }] }
                """)
            .With("events", Change(Shipped, "events", e => e["events"] = JArray.Parse("""[{ "id": "ev_01", "closed": "a sample", "stages": [{ "stage": "st_01" }] }]""")).Text("events"))
            .With("arena", Change(Shipped, "arena", a => a["house"] = new JArray(Enumerable.Range(1, 5).Select(i => JToken.Parse(
                $$"""{ "id": "ho_0{{i}}", "units": [{ "unit": "u_gen", "tier": "star5", "level": 1, "breaks": 0, "items": [null, null, null] }] }""")))).Text("arena"))
            .With("money", Change(Shipped, "money", m =>
            {
                foreach (var good in m["offers"]!.SelectMany(offer => offer["gives"] ?? new JArray()).Where(good => (string?)good["kind"] == "material")) good["id"] = "ma_01";
                foreach (var offer in m["offers"]!.OfType<JObject>().Where(offer => offer["choiceOf"] != null))
                {
                    offer["choiceOf"] = new JArray("u_gen");
                    ((JArray)offer["gives"]!).Last!.Remove();
                }
            }).Text("money"))
            .With("raids", """{ "raids": [{ "id": "ra_01", "stage": "st_01" }] }""")
            .With("regions", Change(Shipped, "regions", r => { r.Remove("ages"); r["regions"] = JArray.Parse("""[{ "id": "de", "paidRandomItems": false }]"""); }).Text("regions"))
            .With("flags", """{ "flags": [{ "id": "fl_01", "on": true }] }""")
            .With("bosses", Change(Shipped, "bosses", b => b["bosses"] = JArray.Parse(
                """[{ "id": "bo_01", "enemy": "en_01", "breakBar": 9000, "bigAttack": "n_01", "damageOnlyFrom": "magic" }]""")).Text("bosses")));
    }
}
