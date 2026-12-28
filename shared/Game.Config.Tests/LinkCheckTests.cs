using System.Reflection;
using System.Text.RegularExpressions;
using Game.Config.Validator;
using Newtonsoft.Json.Linq;

namespace Game.Config.Tests;

/// <summary>A check of the validator is found by itself. One that is forgotten would never say anything, so this says it.</summary>
public class LinkCheckTests
{
    [Fact]
    public void EveryCheckRuns()
    {
        var check = typeof(ConfigValidator).Assembly.GetType("Game.Config.Validator.LinkCheck", throwOnError: true)!;
        var found = ((IReadOnlyList<MethodInfo>)check.GetProperty("Found", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!).Select(method => method.Name).ToList();
        Assert.Equal(found.Order(StringComparer.Ordinal), found);

        var files = Directory.GetFiles(Path.Combine(Sample.Root, "tools", "validator"), "*.cs").ToDictionary(path => Path.GetFileName(path), File.ReadAllText);
        var all = string.Concat(files.Values);
        foreach (var (file, text) in files.Where(file => file.Key.EndsWith("Check.cs", StringComparison.Ordinal) && file.Key != "LinkCheck.cs"))
        {
            var own = Regex.Matches(text, @"\bvoid (\w+)\(\)").Select(match => match.Groups[1].Value).ToList();
            Assert.True(own.Any(found.Contains), $"{file} has no check that is found: put [Check] on it");
            // What is not found must at least be called by one that is.
            foreach (var name in own.Except(found)) Assert.True(Regex.IsMatch(all, $@"(?<!void ){name}\(\)"), $"{name} in {file} is never run: put [Check] on it");
        }
    }

    /// <summary>The config with the four kits of before (Sample.Before) and one more effect, "ef_slip", on one row of skills.json.</summary>
    private static IReadOnlyList<ConfigProblem> Slip(string skill, string target, string effect)
    {
        var row = JObject.Parse(effect);
        (row["id"], row["stacks"]) = ("ef_slip", false);
        return new ConfigValidator().Check(Sample.Change(Sample.Change(Sample.Before, "effects", r => ((JArray)r["effects"]!).Add(row)), "skills", r =>
        {
            var on = (JObject)r["skills"]!.Single(s => (string?)s["id"] == skill);
            on["effects"] ??= new JArray();
            ((JArray)on["effects"]!).Add(new JObject { ["effect"] = "ef_slip", ["chanceBp"] = 10_000, ["target"] = target });
        }));
    }

    private static void Says(IReadOnlyList<ConfigProblem> problems, string file, string id, params string[] words) =>
        Assert.True(problems.Any(p => p.File == file && p.Id == id && words.All(word => p.Reason.Contains(word, StringComparison.Ordinal))), string.Join("\n", problems));

    /// <summary>T-176: whose skill, which effect on which row, and how much would be right. The skill of u05 takes 16 s, that of u01 13 s.</summary>
    [Fact]
    public void CooldownCutHasALimit()
    {
        // As long as the cooldown itself: the skill would never stop.
        Says(Slip("u05_skill", "self", """{ "kind": "cooldown_cut", "cooldownMs": 16000 }"""), "units", "u05", "u05_skill (ef_slip)", "16000 ms come off", "At most 8000 ms");
        // Alone a small part of it, but four of them do it.
        Says(Slip("u05_skill", "allies", """{ "kind": "cooldown_cut", "cooldownMs": 2100 }"""), "units", "u05", "u05_skill (ef_slip)", "8400 ms come off", "At most 8000 ms");
        // The one it hurts is another one than the one who brings it.
        Says(Slip("u05_skill", "other_allies", """{ "kind": "cooldown_cut", "cooldownMs": 2200 }"""), "units", "u01", "u05_skill (ef_slip)", "6600 ms come off", "At most 6500 ms");
        Assert.DoesNotContain(Slip("u05_skill", "allies", """{ "kind": "cooldown_cut", "cooldownMs": 2000 }"""), p => p.Id is "u01" or "u05");
        // Right for everybody, also for who has the shortest one.
        Assert.Empty(Slip("u05_skill", "allies", """{ "kind": "cooldown_cut", "cooldownMs": 1200 }"""));
    }

    /// <summary>T-176: refused by the whole validator, with who has it, on which row, and where it may stand.</summary>
    [Theory]
    [InlineData("u05_skill", "self", "break_damage_taken_up", "u05 (u05_skill)", "\"hit\" or \"enemies\"")]
    [InlineData("u05_skill", "allies", "break_damage_taken_up", "u05 (u05_skill)", "\"hit\" or \"enemies\"")]
    [InlineData("u05_super", "enemies", "break_damage_up", "u05 (u05_super)", "\"self\", \"ally\", \"allies\" or \"other_allies\"")]
    [InlineData("u05_arts", "enemies", "healing_up", "u05 (u05_arts)", "\"self\", \"ally\", \"allies\" or \"other_allies\"")]
    [InlineData("en_ember_hound_bite", "hit", "break_damage", "en_ember_hound (en_ember_hound_bite)", "only units and items")]
    [InlineData("en_ember_hound_bite", "self", "break_damage_up", "en_ember_hound (en_ember_hound_bite)", "only units and items")]
    [InlineData("en_ember_hound_bite", "enemies", "healing_up", "en_ember_hound (en_ember_hound_bite)", "\"self\", \"ally\", \"allies\" or \"other_allies\"")]
    [InlineData("eq_yoke_hammer_use", "enemies", "healing_up", "eq_yoke_hammer (eq_yoke_hammer_use)", "\"self\", \"ally\", \"allies\" or \"other_allies\"")]
    [InlineData("u05_skill", "enemies", "heal", "u05 (u05_skill)", "\"self\", \"ally\", \"allies\" or \"other_allies\"")]
    [InlineData("u01_skill", "hit", "atk_up", "u01 (u01_skill)", "\"self\", \"ally\", \"allies\" or \"other_allies\"")]
    [InlineData("eq_yoke_hammer_use", "enemies", "atk_up", "eq_yoke_hammer (eq_yoke_hammer_use)", "\"self\", \"ally\", \"allies\" or \"other_allies\"")]
    [InlineData("en_ember_hound_bite", "hit", "heal", "en_ember_hound (en_ember_hound_bite)", "\"self\", \"ally\", \"allies\" or \"other_allies\"")]
    [InlineData("en_ember_hound_bite", "enemies", "atk_up", "en_ember_hound (en_ember_hound_bite)", "\"self\", \"ally\", \"allies\" or \"other_allies\"")]
    public void TheWrongSide(string skill, string target, string kind, string who, string allowed)
    {
        var size = kind == "break_damage" ? "\"breakValue\": 100" : "\"amountBp\": 100, \"durationMs\": 5000";
        Says(Slip(skill, target, $$"""{ "kind": "{{kind}}", {{size}} }"""), "effects", "ef_slip", who, allowed);
    }

    [Theory]
    [InlineData("enemies", "break_damage_taken_up")]
    [InlineData("allies", "break_damage_up")]
    [InlineData("other_allies", "healing_up")]
    [InlineData("allies", "heal")]
    [InlineData("self", "atk_up")]
    public void TheRightSide(string target, string kind) =>
        Assert.Empty(Slip("u05_skill", target, $$"""{ "kind": "{{kind}}", "amountBp": 100, "durationMs": 5000 }"""));

    /// <summary>T-133: a slip in a row that nobody has yet is named too, or it would wait for the hero who gets it.</summary>
    [Theory]
    [InlineData("""{ "kind": "atk_up", "amountBp": 100, "maxStacks": 2 }""", "\"maxStacks\" needs \"stacks\"")]
    [InlineData("""{ "kind": "heal", "amountBp": 1000, "mostAtHealthBp": 3000 }""", "\"mostAtHealthBp\" is for a bonus")]
    [InlineData("""{ "kind": "critical_up", "amountBp": 100, "durationMs": 5000, "thisAction": true }""", "\"durationMs\" says nothing")]
    [InlineData("""{ "kind": "spend_health", "amountBp": 200, "durationMs": 500 }""", "never paid")]
    public void ASlipThatNobodyHas(string row, string reason) =>
        Says(new ConfigValidator().Check(Sample.Change(Sample.Shipped, "effects", r =>
        {
            var slip = JObject.Parse(row);
            (slip["id"], slip["stacks"]) = ("ef_slip", false);
            ((JArray)r["effects"]!).Add(slip);
        })), "effects", "ef_slip", reason);

    /// <summary>What the kits of docs/tickets/first-ten.md need from T-133, on abilities of today, is let through.</summary>
    [Theory]
    [InlineData("u05_super", "self", """{ "kind": "critical_up", "amountBp": 10000, "thisAction": true }""")]
    [InlineData("u05_super", "self", """{ "kind": "atk_up", "amountBp": 7500, "mostAtHealthBp": 3000, "durationMs": 25000 }""")]
    [InlineData("u05_super", "self", """{ "kind": "spend_health", "amountBp": 200, "durationMs": 25000 }""")]
    [InlineData("u05_p1", "self", """{ "kind": "damage_up", "amountBp": 6000, "mostAtHealthBp": 3000 }""")]
    [InlineData("u05_p1", "self", """{ "kind": "heal_by_damage", "amountBp": 100 }""")]
    public void TheKitsOfT133(string skill, string target, string row) => Assert.Empty(Slip(skill, target, row));

    /// <summary>T-176: without a length on a passive it pays each second for the whole fight, so half of the health is no heal at once there.</summary>
    [Fact]
    public void HealThatNeverEnds()
    {
        Says(Slip("u05_p1", "allies", """{ "kind": "heal", "amountBp": 5000 }"""), "effects", "ef_slip", "a heal of 5000 each second is outside 10 to 200", "u05 (u05_p1)");
        Assert.Empty(Slip("u05_p1", "allies", """{ "kind": "heal", "amountBp": 200 }"""));
        // The same row on an ability comes at once.
        Assert.Empty(Slip("u05_skill", "allies", """{ "kind": "heal", "amountBp": 5000 }"""));
        Says(Slip("u05_skill", "allies", """{ "kind": "heal", "amountBp": 200 }"""), "effects", "ef_slip", "a heal of 200 is outside 500 to 5000", "u05 (u05_skill)");
    }

    /// <summary>The great blow of a boss stands in no list of skills. And one row in many hands does not fill the screen.</summary>
    [Fact]
    public void WhoHasTheEffect()
    {
        const string Slipped = """{ "kind": "break_damage", "breakValue": 100 }""";
        Says(Slip("en_fire_giant_eruption", "hit", Slipped), "effects", "ef_slip", "fire_giant_advanced (en_fire_giant_eruption)");
        // Today's row on all abilities of u05, and wrong on each.
        var many = new ConfigValidator().Check(Sample.Change(Sample.Change(Sample.Shipped, "effects", r => ((JArray)r["effects"]!).Add(JObject.Parse(
            """{ "id": "ef_slip", "kind": "healing_up", "stacks": false, "amountBp": 100, "durationMs": 5000 }"""))), "skills", r =>
        {
            foreach (var id in new[] { "u05_skill", "u05_arts", "u05_true", "u05_super" })
            {
                var on = (JObject)r["skills"]!.Single(s => (string?)s["id"] == id);
                on["effects"] ??= new JArray();
                ((JArray)on["effects"]!).Add(new JObject { ["effect"] = "ef_slip", ["chanceBp"] = 10_000, ["target"] = "enemies" });
            }
        }));
        Says(many, "effects", "ef_slip", "It is on u05 (u05_skill), u05 (u05_arts), u05 (u05_true) and 1 more");
    }

    /// <summary>T-176: the smallest bar of a boss today has 24,000 points. No single effect may take all of it.</summary>
    [Fact]
    public void NoEffectBreaksABossAlone()
    {
        Assert.Equal(24_000, ConfigLoader.Load(Sample.Shipped).Tables.BossTable.All.Min(boss => boss.BreakBar));
        Says(Slip("u04_skill", "hit", """{ "kind": "break_damage", "breakValue": 24000 }"""), "effects", "ef_slip", "breakValue 24000", "At most 23999", "u04 (u04_skill)");
        Assert.Empty(Slip("u04_skill", "hit", """{ "kind": "break_damage", "breakValue": 23999 }"""));
    }
}
