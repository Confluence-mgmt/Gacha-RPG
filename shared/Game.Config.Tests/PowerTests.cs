using Game.Config.Validator;
using Newtonsoft.Json.Linq;

namespace Game.Config.Tests;

/// <summary>power.json against the kits (T-146, docs/POWER_PLAN.md). Here nothing goes with a change by itself: Sample.Only, not Sample.Change.</summary>
public class PowerTests
{
    private static IReadOnlyList<ConfigProblem> Check(ConfigFiles files) => new ConfigValidator().Check(files);

    private static ConfigFiles Power(Action<JObject> change, ConfigFiles? files = null) => Sample.Only(files ?? Sample.Shipped, "power", change);

    private static ConfigFiles Line(string id, Action<JObject> change, ConfigFiles? files = null) => Power(r => change(Row(r["heroes"]!, id)), files);

    private static ConfigFiles Kit(string file, string id, Action<JObject> change, ConfigFiles? files = null) => Sample.Only(files ?? Sample.Shipped, file, r => change(Row(r[file]!, id)));

    private static JObject Row(JToken rows, string id) => (JObject)rows.Single(row => (string?)row["id"] == id);

    private static JObject Budget(JObject root) => (JObject)root["rules"]!["budgets"]![0]!;

    /// <summary>One more effect, "ef_new", on a row of skills.json.</summary>
    private static ConfigFiles With(string skill, string target, string effect, string more = "", ConfigFiles? files = null)
    {
        var row = JObject.Parse(effect);
        row["id"] = "ef_new";
        row["stacks"] ??= false;
        var on = JObject.Parse($$"""{ "effect": "ef_new", "chanceBp": 10000, "target": "{{target}}"{{more}} }""");
        return Kit("skills", skill, s => ((JArray)(s["effects"] ??= new JArray())).Add(on), Sample.Only(files ?? Sample.Shipped, "effects", r => ((JArray)r["effects"]!).Add(row)));
    }

    private static void Says(ConfigFiles files, string id, params string[] words)
    {
        var problems = Check(files);
        Assert.True(problems.Any(p => p.File == "power" && p.Id == id && words.All(word => p.Reason.Contains(word, StringComparison.Ordinal))), string.Join("\n", problems));
    }

    private static (int Damage, int Break) Count(ConfigFiles files, string id = "u01")
    {
        var config = ConfigLoader.Load(files);
        var (damage, breaks, _) = new PowerCounter(config, config.Power!).Of(config.Tables.UnitTable.FindById(id));
        return (damage, breaks);
    }

    /// <summary>Done when 2. The numbers are worked out by hand here, step by step, so that the counter is held against something else than itself.</summary>
    [Fact]
    public void CountedNotTyped()
    {
        // u01 has 3,100 attack and the standard is 3,400, both along a / (a + 3,500). Gauge 3 a second: super_arts, 1,231 times, every 100 s and 5 s long; skill
        // 32 times every 13 s, 1.5 s long; the basic attack once every 2 s of the time that is left.
        const double Curve = (3100.0 / 6600) / (3400.0 / 6900), Free = 1 - (5.0 / 100) - (1.5 / 13);
        // Physical 10%, Arts 10%; ember 3% for 30 s every 13 s, so 2.31 layers on average and 3 right after the skill.
        const double Ember = .03 * 30 / 13, Fresh = .03 * 3;
        // Critical 10%, 15% always, 30% in its place for 15 of 100 s. A critical hit is worth 1.25 without the defense that lets 5/6 through, so 1.5.
        static double Hit(double critical) => 1 + (.5 * critical);
        const double Usual = .10 + (.15 * .85) + (.30 * .15), AfterSuper = .10 + .30;
        // What an ability brings comes with its last hit, and that one has it already: 60.08% of super_arts, 79.1% of the skill.
        var super = 12.31 * (1.20 + Ember) * ((.3992 * Hit(Usual)) + (.6008 * Hit(AfterSuper)));
        var skill = 32.0 / 13 * Hit(Usual) * ((.209 * (1.10 + Ember)) + (.791 * (1.10 + Fresh)));
        var basic = .5 * Free * Hit(Usual) * (1.10 + Ember);
        Assert.InRange(Curve * (super + skill + basic) / .33, 63.5, 64.4);
        // Skill 900 every 13 s, and Arts, 1,500 every 33.3 s: better for the bar than super_arts, 3,000 every 100 s.
        const double Broken = ((900 / 13.0) + (1500 / (100 / 3.0))) / 10;
        Assert.InRange(Broken, 11.4, 11.5);
        Assert.Equal((64, 11), Count(Sample.Shipped));

        // Typed is refused, one too much and one too little, and so is a kit that was changed without its line.
        foreach (var (key, right) in new[] { ("damage", 64), ("break", 11) })
            foreach (var typed in new[] { right - 1, right + 1 })
                Says(Line("u01", h => h["points"]![key] = typed), "u01", $"points.{key} says {typed}, the kit comes to {right}");
        Says(Kit("skills", "u01_super", s => s["powerBp"] = 14_000_000), "u01", "points.damage says 64, the kit comes to 71");
        Says(Kit("skills", "u01_skill", s => s["breakValue"] = 1800), "u01", "points.break says 11, the kit comes to 18");
    }

    /// <summary>What counts as a bonus of the hero himself, and for how much of the time.</summary>
    [Theory]
    // Always there: 10% more attack is 5% more damage at 3,100, along the curve.
    [InlineData("u01_p1", "self", """{ "kind": "atk_up", "amountBp": 1000 }""", "", 67)]
    // For others it stands in the column support, also when he is one of them.
    [InlineData("u01_p1", "allies", """{ "kind": "atk_up", "amountBp": 1000 }""", "", 64)]
    [InlineData("u01_skill", "hit", """{ "kind": "damage_taken_up", "amountBp": 5000, "durationMs": 13000 }""", "", 64)]
    // 13 of 13 s, then half of that; and longer than the skill waits is not more than always.
    [InlineData("u01_skill", "self", """{ "kind": "atk_up", "amountBp": 1000, "durationMs": 13000 }""", "", 67)]
    [InlineData("u01_skill", "self", """{ "kind": "atk_up", "amountBp": 1000, "durationMs": 6500 }""", "", 66)]
    [InlineData("u01_skill", "self", """{ "kind": "atk_up", "amountBp": 1000, "durationMs": 130000 }""", "", 67)]
    // Layers: two at once, and not three.
    [InlineData("u01_skill", "self", """{ "kind": "atk_up", "amountBp": 1000, "durationMs": 39000, "stacks": true, "maxStacks": 2 }""", "", 70)]
    // Those that do not stack: the larger one, never both. u01_edge has 10% already.
    [InlineData("u01_p2", "self", """{ "kind": "physical_damage_up", "amountBp": 1000 }""", "", 64)]
    [InlineData("u01_p2", "self", """{ "kind": "physical_damage_up", "amountBp": 2000 }""", "", 69)]
    // Half: it grows with lost health, or is against one race. By health of the enemy: as long as that lasts.
    [InlineData("u01_p1", "self", """{ "kind": "atk_up", "amountBp": 2000, "mostAtHealthBp": 3000 }""", "", 67)]
    [InlineData("u01_p1", "self", """{ "kind": "killer", "amountBp": 2000, "race": "god" }""", "", 69)]
    [InlineData("u01_p1", "self", """{ "kind": "atk_up", "amountBp": 2000 }""", """, "onlyIf": { "is": "enemy_health_under", "healthBp": 5000 }""", 67)]
    // Any other question counts in full. The price is a column of its own.
    [InlineData("u01_p1", "self", """{ "kind": "atk_up", "amountBp": 1000 }""", """, "onlyIf": { "is": "no_ailment" }""", 67)]
    // Of the wrong kind, element or person.
    [InlineData("u01_p1", "self", """{ "kind": "magic_damage_up", "amountBp": 5000 }""", "", 64)]
    [InlineData("u01_p1", "self", """{ "kind": "element_damage_up", "element": "water", "amountBp": 5000 }""", "", 64)]
    [InlineData("u01_p1", "self", """{ "kind": "element_damage_up", "element": "fire", "amountBp": 1000 }""", "", 69)]
    [InlineData("u01_p1", "self", """{ "kind": "atk_up", "amountBp": 5000, "onlyElement": "water" }""", "", 64)]
    // Only in its own blow: not on skill and basic attack.
    [InlineData("u01_super", "self", """{ "kind": "damage_up", "amountBp": 1000, "thisAction": true }""", "", 68)]
    // All defense gone: 6/5 on what is not critical.
    [InlineData("u01_p1", "self", """{ "kind": "ignore_def", "amountBp": 10000 }""", "", 71)]
    [InlineData("u01_p1", "self", """{ "kind": "critical_damage_up", "amountBp": 10000 }""", "", 86)]
    // 100% chance, and never more than that. On the first passive the 15% of the second one take its place: the later one counts, not the larger one (R39).
    [InlineData("u01_p1", "self", """{ "kind": "critical_up", "amountBp": 10000 }""", "", 64)]
    [InlineData("u01_p3", "self", """{ "kind": "critical_up", "amountBp": 10000 }""", "", 82)]
    [InlineData("u01_p1", "self", """{ "kind": "super_critical" }""", "", 103)]
    // A button that is not pressed brings nothing.
    [InlineData("u01_true", "self", """{ "kind": "atk_up", "amountBp": 5000, "durationMs": 60000 }""", "", 64)]
    public void BonusesOfHisOwn(string skill, string target, string effect, string more, int damage) => Assert.Equal((damage, 11), Count(With(skill, target, effect, more)));

    [Fact]
    public void WideAreaAndBreak()
    {
        // Every button on all enemies is 8 more, three of four are none.
        static void Wide(JObject r) { foreach (var id in new[] { "u01_skill", "u01_arts", "u01_true", "u01_super" }) Row(r["skills"]!, id)["area"] = new JObject { ["type"] = "all" }; }
        var wide = Sample.Only(Sample.Shipped, "skills", Wide);
        Assert.Equal((72, 11), Count(wide));
        Assert.Equal((64, 11), Count(Kit("skills", "u01_true", s => s["area"]!["type"] = "single", wide)));

        // A shorter bar at arrival: 0.45 for each percent, so 20% is 9. What an effect adds to the bar counts as the break of its row.
        Assert.Equal((64, 20), Count(With("u01_p1", "enemies", """{ "kind": "break_bar_cut", "amountBp": 2000, "raidAmountBp": 1000 }""")));
        Assert.Equal((64, 21), Count(With("u01_skill", "hit", """{ "kind": "break_damage", "breakValue": 1300 }""")));
        // The plan has no point for more break by a bonus: that is in the column support.
        Assert.Equal((64, 11), Count(With("u01_p1", "self", """{ "kind": "break_damage_up", "amountBp": 5000 }""")));
        // The table of docs/tickets/first-ten.md says 24 for the tank: skill 1,800 every 12 s, Arts 3,000.
        Assert.Equal(24, Count(Kit("skills", "u04_arts", s => s["breakValue"] = 3000, Kit("skills", "u04_skill", s => (s["breakValue"], s["cooldownMs"]) = (1800, 12_000))), "u04").Break);
    }

    /// <summary>In a state another row is on the button, and a bonus that asks for the state counts half: somebody has to light it.</summary>
    [Fact]
    public void TheStateCounts()
    {
        var files = Lit(15_000_000);
        Assert.Equal(76, Count(files).Damage);
        Assert.Equal(67, Count(With("u01_p1", "self", """{ "kind": "atk_up", "amountBp": 2000 }""", """, "stage": 1""")).Damage);
    }

    /// <summary>Done when 3: hero, column and number, whichever limit it is.</summary>
    [Fact]
    public void OverTheLimit()
    {
        // u05 keeps every limit without an entry: 27 + 3 + 15 + 0 + 52 = 97.
        Says(Line("u05", h => h["points"]!["price"] = 9), "u05", "Sum is 106, above the 105 of a Healer of year 0");
        Assert.Empty(Check(Line("u05", h => h["points"]!["price"] = 8)));
        Says(Line("u05", h => h["points"]!["price"] = -8), "u05", "Sum is 89, below the 90 of a Healer of year 0");
        Assert.Empty(Check(Line("u05", h => h["points"]!["price"] = -7)));

        Says(Line("u05", h => h["points"]!["survival"] = 56), "u05", "Survival is 56, above the 55 of a Healer");
        Says(Line("u05", h => h["points"]!["gauge"] = 16), "u05", "Gauge is 16, above the 15 of a Healer");
        // What the role does not name.
        Says(Line("u05", h => h["points"]!["support"] = 13), "u05", "Support is 13, above the 12 of a Healer");
        Says(Line("u05", h => h["points"]!["price"] = 13), "u05", "Price is 13, above the 12 of a Healer");
        // A drawback pays only so far, or any strength would fit under the sum.
        Says(Line("u05", h => h["points"]!["price"] = -16), "u05", "Price is -16, below the -15 of a Healer");
        Assert.DoesNotContain(Check(Line("u05", h => h["points"]!["price"] = -15)), p => p.Reason.Contains("Price is", StringComparison.Ordinal));
        // The counted ones are held to it by what the kit comes to, whatever is typed.
        Says(Kit("skills", "u05_super", s => s["powerBp"] = 13_000_000), "u05", "Damage is 34, above the 30 of a Healer");
        Says(Kit("skills", "u05_true", s => s["breakValue"] = 4000, With("u05_p1", "enemies", """{ "kind": "break_bar_cut", "amountBp": 5000, "raidAmountBp": 1 }""")), "u05", "Break is 29, above the 25 of a Healer");

        // Effects: 3 on a button, 14 in a kit.
        static ConfigFiles More(string skill, int more) => Kit("skills", skill, s =>
        {
            for (var i = 0; i < more; i++) ((JArray)s["effects"]!).Add(new JObject { ["effect"] = "u05_grace", ["chanceBp"] = 10_000, ["target"] = "allies" });
        });
        Assert.DoesNotContain(Check(More("u05_super", 1)), p => p.Reason.Contains("Effects is", StringComparison.Ordinal));
        Says(More("u05_super", 2), "u05", "SuperArtsEffects is 4, above the 3 of one button (u05_super)");
        Says(More("u05_skill", 2), "u05", "SkillEffects is 4");
        Says(More("u05_arts", 3), "u05", "ArtsEffects is 4, above the 3 of one button (u05_arts)");
        Says(More("u05_true", 2), "u05", "TrueArtsEffects is 4");
        Assert.DoesNotContain(Check(More("u05_p3", Room)), p => p.Reason.Contains("Effects is", StringComparison.Ordinal));
        Says(More("u05_p3", Room + 1), "u05", "KitEffects is 15, above the 14 of a kit of year 0");

        // A hero with 4 stars: 75 to 85 in all, and eight tenths of each column.
        var four = Sample.Only(Sample.Shipped, "units", r => (Row(r["units"]!, "u05")["stars"], Row(r["units"]!, "u05")["tier"]) = (4, "star4"));
        Says(four, "u05", "Sum is 97, above the 85 of a Healer of year 0 with 4 stars");
        Says(four, "u05", "Survival is 52, above the 44 of");
        Says(four, "u05", "Gauge is 15, above the 12 of");
    }

    /// <summary>So many effects more fit in the kit of u05, who has 10 today.</summary>
    private const int Room = 4;

    /// <summary>A limit may be passed on purpose, with an entry that says how far and why. It does not hold for the next step up, and not for ever.</summary>
    [Fact]
    public void AnEntryForWhatIsMeant()
    {
        static JObject Entry(string what, int value, string era = "awakened") => new() { ["what"] = what, ["value"] = value, ["era"] = era, ["reason"] = "he heals nobody but himself" };
        static ConfigFiles Over(int survival, params JObject[] entries) => Line("u05", h => (h["points"]!["survival"], h["over"]) = (survival, new JArray(entries)));

        Assert.Empty(Check(Over(56, Entry("survival", 56))));
        Says(Over(57, Entry("survival", 56)), "u05", "Survival is 57, above the 55", "its entry in \"over\" is for 56");
        Says(Over(56, Entry("gauge", 56)), "u05", "Survival is 56, above the 55");
        Says(Over(55, Entry("survival", 55)), "u05", "over Survival is not needed");
        Says(Over(56, Entry("survival", 56), Entry("survival", 56)), "u05", "over names Survival 2 times");
        Says(Over(56, Entry("survival", 56, "ascended")), "u05", "\"ascension\" in stages.json is closed");
        Assert.Contains(Check(Line("u01", h => h["over"]![0]!["reason"] = "")), p => p is { File: "power", Id: "u01" } && p.Reason.Contains("reason", StringComparison.Ordinal));
    }

    /// <summary>Done when 4, and part 4 of the plan: never the same best within a year.</summary>
    [Fact]
    public void NoTwins()
    {
        // u02 and u06 are supporters. Without a day both are of the launch.
        Says(Line("u06", h => h["best"] = "long"), "u06", "is a Supporter and best at Long, as u02");
        // Another role may be best at the same: u01 is, as a fighter.
        Assert.Equal(("long", "long"), ((string?)Row(ConfigLoader.Parse(Sample.Shipped, "power")["heroes"]!, "u01")["best"], (string?)Row(ConfigLoader.Parse(Sample.Shipped, "power")["heroes"]!, "u02")["best"]));

        static ConfigFiles Days(string? one, string? other) => Power(r =>
        {
            r["rules"]!["launchedAt"] = "2027-03-01T04:00:00Z";
            var (a, b) = (Row(r["heroes"]!, "u02"), Row(r["heroes"]!, "u06"));
            if (one != null) a["releasedAt"] = one;
            if (other != null) b["releasedAt"] = other;
            b["best"] = "long";
        });
        bool Twins(string? one, string? other) => Check(Days(one, other)).Any(p => p.Reason.Contains("less than a year lies between them", StringComparison.Ordinal));
        Assert.True(Twins(null, null));
        Assert.True(Twins("2027-05-01T04:00:00Z", "2028-04-30T04:00:00Z"));
        Assert.True(Twins("2028-04-30T04:00:00Z", "2027-05-01T04:00:00Z"));
        Assert.False(Twins("2027-05-01T04:00:00Z", "2028-05-01T04:00:00Z"));
        Assert.False(Twins("2028-05-01T04:00:00Z", "2027-05-01T04:00:00Z"));
        Assert.True(Twins(null, "2028-02-28T04:00:00Z"));
        Assert.False(Twins(null, "2028-03-01T04:00:00Z"));
        Says(Line("u05", h => h["poor"] = "hard_hits"), "u05", "is best and poor at the same: HardHits");
    }

    /// <summary>Done when 5. Measured: 2 gauge a second for 100 s from a true_arts came to more than 20 a second.</summary>
    [Theory]
    [InlineData("u01_true", "u01 (u01_true)")]
    [InlineData("u01_skill", "u01 (u01_skill)")]
    [InlineData("eq_yoke_hammer_use", "eq_yoke_hammer (eq_yoke_hammer_use)")]
    public void NoEndlessGauge(string skill, string who)
    {
        static ConfigFiles Of(string on, string category, string more = "") =>
            With(on, "self", $$"""{ "kind": "gauge_per_second", "gaugeMilliPerSecond": 2000, "category": "{{category}}"{{more}} }""");
        bool Endless(ConfigFiles files, string on) => Check(files).Any(p => p.File == "skills" && p.Id == on && p.Reason.Contains("is a generator of the kind independent", StringComparison.Ordinal));

        const string Lasts = """, "durationMs": 100000""";
        Assert.Contains(Check(Of(skill, "independent", Lasts)), p => p.File == "skills" && p.Id == skill && p.Reason.Contains(who, StringComparison.Ordinal));
        Assert.False(Endless(Of(skill, "dark", Lasts), skill));
        Assert.False(Endless(Of(skill, "independent", Lasts + """, "stacks": true, "maxStacks": 2"""), skill));

        // On a passive that is always there it comes once. One with a moment comes again and again, unless it is once in a fight.
        Assert.False(Endless(Of("u01_p1", "independent"), "u01_p1"));
        Assert.True(Endless(Kit("skills", "u01_p1", s => s["when"] = "was_hit", Of("u01_p1", "independent", Lasts)), "u01_p1"));
        Assert.False(Endless(Kit("skills", "u01_p1", s => (s["when"], s["oncePerFight"]) = ("was_hit", true), Of("u01_p1", "independent", Lasts)), "u01_p1"));
    }

    /// <summary>Done when 6: 25,000%, 60,000% and 150,000% are the line of the launch, the spans go on above it.</summary>
    [Theory]
    [InlineData("u01_arts", "arts_power", 2_500_000, "ArtsPower")]
    [InlineData("u01_true", "true_arts_power", 6_000_000, "TrueArtsPower")]
    [InlineData("u01_super", "super_arts_power", 15_000_000, "SuperArtsPower")]
    public void TopOfTheSpanIsKept(string skill, string what, int top, string word)
    {
        static ConfigFiles At(string skill, int power) => Kit("skills", skill, s => s["powerBp"] = power);
        Assert.DoesNotContain(Check(At(skill, top)), p => p.Reason.Contains(word + " is", StringComparison.Ordinal));
        Says(At(skill, top + 1), "u01", $"{word} is {top + 1}, above the {top} of the launch", skill, $"needs an entry with row \"{skill}\", value, era and reason");

        // With era and reason it may be. The line of the launch does not rise with the years.
        var meant = Line("u01", h => ((JArray)h["over"]!).Add(new JObject { ["what"] = what, ["row"] = skill, ["value"] = top + 1, ["era"] = "awakened", ["reason"] = "it is what she is, the player saw it in the trailer" }), At(skill, top + 1));
        Assert.DoesNotContain(Check(meant), p => p.Reason.Contains(word + " is", StringComparison.Ordinal));
        foreach (var key in new[] { "era", "reason" })
            Assert.Contains(Check(Line("u01", h => ((JObject)h["over"]!.Last!).Remove(key), meant)), p => p is { File: "power", Id: "u01" } && p.Reason.Contains(key, StringComparison.Ordinal));
        Says(Power(r => (r["rules"]!["launchedAt"], Row(r["heroes"]!, "u01")["releasedAt"]) = ("2027-03-01T04:00:00Z", "2030-03-01T04:00:00Z"), At(skill, top + 1)), "u01", $"{word} is {top + 1}, above the {top}");
    }

    /// <summary>The line of the year: 3% of year 0 more each year, one effect more, and never more than 20.</summary>
    [Theory]
    [InlineData("2028-02-29T03:59:59Z", null, 105, 14, 0)]
    [InlineData("2028-03-01T04:00:00Z", null, 108, 15, 1)]
    [InlineData("2030-03-01T04:00:00Z", null, 114, 17, 3)]
    [InlineData("2037-03-01T04:00:00Z", null, 136, 20, 10)]
    // An old hero who is raised comes up to the line of that year.
    [InlineData("2027-04-01T04:00:00Z", "2029-03-01T04:00:00Z", 111, 16, 2)]
    public void TheLineOfTheYear(string released, string? raised, int sum, int effects, int year)
    {
        var files = Power(r =>
        {
            r["rules"]!["launchedAt"] = "2027-03-01T04:00:00Z";
            var hero = Row(r["heroes"]!, "u05");
            hero["releasedAt"] = released;
            if (raised != null) hero["raisedAt"] = raised;
        });
        var config = ConfigLoader.Load(files);
        var (rules, hero) = (config.Power!, config.Tables.HeroPowerTable.FindById("u05"));
        Assert.Equal(year, PowerCheck.YearOf(rules, hero));
        var measures = PowerCheck.MeasuresOf(config, rules, rules.Budgets[0], rules.Budgets[0].Roles.Single(r => r.Role == PowerRole.Healer), hero, config.Tables.UnitTable.FindById("u05"));
        Assert.Equal((sum, effects), (measures.Single(m => m.What == PowerLimit.Sum).Max, measures.Single(m => m.What == PowerLimit.KitEffects).Max));
        Assert.Equal(55 * (100 + (3 * year)) / 100, measures.Single(m => m.What == PowerLimit.Survival).Max);
    }

    /// <summary>A bonus that adds to itself: two layers at most.</summary>
    [Theory]
    [InlineData(""", "stacks": true, "maxStacks": 2""", null)]
    [InlineData(""", "stacks": true, "maxStacks": 3""", "Layers is 3, above the 2 of one bonus (ef_new)")]
    [InlineData(""", "stacks": true""", "Layers is 100, above the 2 of one bonus (ef_new, without an end)")]
    [InlineData("", null)]
    public void TwoLayersAtMost(string layers, string? reason)
    {
        var files = With("u05_skill", "allies", $$"""{ "kind": "def_up", "amountBp": 100, "durationMs": 5000{{layers}} }""");
        if (reason == null) Assert.DoesNotContain(Check(files), p => p.Reason.Contains("Layers is", StringComparison.Ordinal));
        else Says(files, "u05", reason);
    }

    private static int CountOf(ConfigFiles files, string id = "u05")
    {
        var config = ConfigLoader.Load(files);
        var (rules, hero) = (config.Power!, config.Tables.HeroPowerTable.FindById(id));
        return PowerCheck.MeasuresOf(config, rules, rules.Budgets[0], rules.Budgets[0].Roles[0], hero, config.Tables.UnitTable.FindById(id)).Single(m => m.What == PowerLimit.KitEffects).Value;
    }

    /// <summary>As the plan counts them: a state and its second stage are one, and resistance against many ailments in one place is one.</summary>
    [Fact]
    public void WhatIsOneEffect()
    {
        Assert.Equal(14 - Room, CountOf(Sample.Shipped));
        // u05_p2 has one against Burn already.
        Assert.Equal(14 - Room, CountOf(With("u05_p2", "allies", """{ "kind": "status_resistance_up", "status": "poison", "amountBp": 3000 }""")));
        Assert.Equal(15 - Room, CountOf(With("u05_p3", "allies", """{ "kind": "status_resistance_up", "status": "poison", "amountBp": 3000 }""")));
        Assert.Equal(14 - Room, CountOf(With("u05_skill", "self", """{ "kind": "stance_up" }""")));
        Assert.Equal(15 - Room, CountOf(With("u05_skill", "self", """{ "kind": "stance", "durationMs": 10000 }""")));
    }

    /// <summary>What does not fit together in the file itself.</summary>
    [Fact]
    public void TheFileFitsItself()
    {
        Says(Power(r => Row(r["heroes"]!, "u05").Remove()), "u05", "has no line in \"heroes\"", "--power");
        Says(Line("u05", h => h["id"] = "u99"), "u99", "points at unit \"u99\", which does not exist");
        Says(Line("u05", h => h["role"] = "tank"), "u05", "is a Tank, but Healer in units.json. Allowed is Defender");
        Says(Line("u05", h => h["budgetVersion"] = 2), "u05", "budgetVersion 2 is in no line");
        Says(Line("u05", h => h["releaseEra"] = "ascended"), "u05", "releaseEra is Ascended, but budget 1 is for Awakened");
        Says(Line("u05", h => h["releasedAt"] = "2027-05-01T04:00:00Z"), "u05", "has a releasedAt, but \"launchedAt\" in the rules is missing");
        Says(Power(r => (r["rules"]!["launchedAt"], Row(r["heroes"]!, "u05")["releasedAt"]) = ("2027-03-01T04:00:00Z", "2027-02-01T04:00:00Z")), "u05", "is before the launch");
        Says(Power(r => (r["rules"]!["launchedAt"], Row(r["heroes"]!, "u05")["releasedAt"], Row(r["heroes"]!, "u05")["raisedAt"]) = ("2027-03-01T04:00:00Z", "2027-05-01T04:00:00Z", "2027-05-01T04:00:00Z")), "u05", "is not after releasedAt");
        Says(Power(r => r["rules"]!["launchedAt"] = "2027-02-30T04:00:00Z"), "rules", "is no date");
        Says(Line("u05", h => h["releasedAt"] = "2027-02-30T04:00:00Z"), "u05", "releasedAt 2027-02-30T04:00:00Z is no date");
        Says(Power(r => ((JArray)r["rules"]!["budgets"]!).Add(Budget(r).DeepClone())), "rules.budgets", "has version 1 2 times");
        Says(Power(r => ((JArray)Budget(r)["roles"]!).Add(Budget(r)["roles"]![0]!.DeepClone())), "rules.budgets", "names Fighter 2 times");
        Says(Power(r => Budget(r)["roles"]!.Single(role => (string?)role["role"] == "healer").Remove()), "u05", "budget 1 has no limits for a Healer");
        Says(Power(r => Budget(r)["sum"]!["min"] = 106), "rules.budgets", "a sum whose min is above its max");
        Says(Power(r => Budget(r)["era"] = "ascended"), "rules.budgets", "\"ascension\" in stages.json is closed");

        Assert.Empty(Check(Line("u06", h => h["replaces"] = "u02")));
        Says(Line("u06", h => h["replaces"] = "u99"), "u06", "points at replaces \"u99\"");
        Says(Line("u06", h => h["replaces"] = "u06"), "u06", "replaces itself");
        Says(Line("u06", h => h["replaces"] = "u05"), "u06", "is a Supporter and replaces u05, who is a Healer");
        Says(Power(r => (r["rules"]!["launchedAt"], Row(r["heroes"]!, "u06")["replaces"], Row(r["heroes"]!, "u02")["releasedAt"]) = ("2027-03-01T04:00:00Z", "u02", "2027-05-01T04:00:00Z")), "u06", "replaces u02, who is newer");
    }

    /// <summary>T-185, done when 1: one excuse was good for every row, so an endless 50% slipped in under that of the 3%.</summary>
    [Fact]
    public void AnEntryExcusesOneRow()
    {
        var endless = With("u01_skill", "self", """{ "kind": "atk_up", "amountBp": 5000, "durationMs": 30000, "stacks": true }""");
        Says(endless, "u01", "Layers is 100, above the 2 of one bonus (ef_new, without an end)", "needs an entry with row \"ef_new\", value, era and reason");
        Assert.DoesNotContain(Check(endless), p => p.Reason.Contains("(u01_ember", StringComparison.Ordinal));

        static JObject Entry(string what, string? row, int value)
        {
            var entry = new JObject { ["what"] = what, ["value"] = value, ["era"] = "awakened", ["reason"] = "a test wrote this" };
            if (row != null) entry["row"] = row;
            return entry;
        }
        ConfigFiles Excused(string what, string? row, int value, ConfigFiles files) => Line("u01", h => ((JArray)h["over"]!).Add(Entry(what, row, value)), files);
        Assert.DoesNotContain(Check(Excused("layers", "ef_new", 100, endless)), p => p.Reason.Contains("Layers", StringComparison.Ordinal));
        Says(Excused("layers", null, 100, endless), "u01", "Layers is 100", "ef_new");
        Says(Excused("layers", "u01_edge", 100, Sample.Shipped), "u01", "over Layers of u01_edge is not needed");
        Says(Excused("layers", "u01_ember", 100, Sample.Shipped), "u01", "over names Layers of u01_ember 2 times");

        // The two of one button, usual and in the state, each stand for themselves, the weaker one too.
        var lit = Lit(15_000_002);
        lit = Kit("skills", "u01_super", s => s["powerBp"] = 15_000_001, lit);
        Says(lit, "u01", "SuperArtsPower is 15000001", "u01_super)");
        Says(lit, "u01", "SuperArtsPower is 15000002", "u01_super_lit)");
        var one = Excused("super_arts_power", "u01_super_lit", 15_000_002, lit);
        Says(one, "u01", "SuperArtsPower is 15000001");
        Assert.DoesNotContain(Check(one), p => p.Reason.Contains("SuperArtsPower is 15000002", StringComparison.Ordinal));
    }

    /// <summary>u01 with another super_arts in a state.</summary>
    private static ConfigFiles Lit(int powerBp) => Sample.Only(Sample.Shipped, "skills", r =>
    {
        var lit = (JObject)Row(r["skills"]!, "u01_super").DeepClone();
        (lit["id"], lit["powerBp"]) = ("u01_super_lit", powerBp);
        Row(r["skills"]!, "u01_super")["inStance"] = "u01_super_lit";
        ((JArray)r["skills"]!).Add(lit);
    });

    /// <summary>T-185, done when 2: attack counts along a / (a + 3,500). On a straight line 100% more came to 136, and the fight gave 84.</summary>
    [Theory]
    [InlineData(1_000, 67)]
    [InlineData(3_000, 73)]
    [InlineData(10_000, 87)]
    public void AttackAsInTheFight(int amountBp, int damage)
    {
        double Curve(double attack) => attack / (attack + 3_500);
        Assert.InRange(64.1 * Curve(3_100 * (1 + (amountBp / 10_000.0))) / Curve(3_100), damage - .6, damage + .6);
        Assert.Equal(damage, Count(With("u01_p1", "self", $$"""{ "kind": "atk_up", "amountBp": {{amountBp}} }""")).Damage);
        // What stands in units.json goes along the same curve.
        Assert.Equal(damage, Count(Kit("units", "u01", u => u["stats90"]!["atk"] = 3_100 * (10_000 + amountBp) / 10_000)).Damage);
    }

    /// <summary>
    /// The distance that is allowed between counted and fought, in points: 1 for what rounding and luck with critical hits do, and 2% for what the counter leaves
    /// out, such as the moment at which two buttons meet. On 28 December 2026 the largest was 0.5 for a hero of the day and 2.2 of 105 for the kits below.
    /// </summary>
    private static double Allowed(double fought) => 1 + (.02 * fought);

    private static void AsFought(ConfigFiles files, string id)
    {
        var fought = PowerFight.Of(files, id) * 10_000 / ConfigLoader.Load(files).Power!.Count.DamagePointBp;
        var counted = Count(files, id).Damage;
        Assert.True(Math.Abs(counted - fought) <= Allowed(fought), $"{id}: counted {counted}, fought {fought:F1}, allowed is {Allowed(fought):F1}");
    }

    /// <summary>T-185, done when 4: every hero of the config, against the sim itself.</summary>
    [Fact]
    public void CountedAsFought() => Assert.All(ConfigLoader.Load(Sample.Shipped).Tables.UnitTable.All, unit => AsFought(Sample.Shipped, unit.Id));

    /// <summary>T-185, done when 2 and 5: what meets on one hero counts as the fight has it (R39), each case against the sim.</summary>
    [Theory]
    [InlineData(103, "u01_p1", """{ "kind": "super_critical" }""")]
    [InlineData(87, "u01_p1", """{ "kind": "atk_up", "amountBp": 10000 }""")]
    // Two that are always there: the later one, though it is smaller. The other way round the larger one.
    [InlineData(64, "u01_p3", """{ "kind": "critical_up", "amountBp": 8000 }""", "u01_p3", """{ "kind": "critical_up", "amountBp": 1500 }""")]
    [InlineData(80, "u01_p3", """{ "kind": "critical_up", "amountBp": 1500 }""", "u01_p3", """{ "kind": "critical_up", "amountBp": 8000 }""")]
    // Two with a time: the newest, though it is weaker. The skill comes about 7 s after super_arts and takes its 60 s away.
    [InlineData(69, "u01_skill", """{ "kind": "critical_up", "amountBp": 6000, "durationMs": 10000 }""")]
    [InlineData(80, "u01_skill", """{ "kind": "damage_up", "amountBp": 1000, "durationMs": 20000 }""", "u01_super", """{ "kind": "damage_up", "amountBp": 5000, "durationMs": 60000 }""")]
    // Two at the same moment, from one ability: the later line.
    [InlineData(69, "u01_skill", """{ "kind": "damage_up", "amountBp": 4000, "durationMs": 13000 }""", "u01_skill", """{ "kind": "damage_up", "amountBp": 1000, "durationMs": 13000 }""")]
    // Half of the uses, but each lasts for three.
    [InlineData(85, "u01_skill", """{ "kind": "atk_up", "amountBp": 10000, "durationMs": 40000, "chance": 5000 }""")]
    // The skill sooner: by itself, and by super_arts.
    [InlineData(76, "u01_skill", """{ "kind": "cooldown_cut", "cooldownMs": 6000 }""")]
    [InlineData(65, "u01_super", """{ "kind": "cooldown_cut", "cooldownMs": 6000 }""")]
    public void WhatStacks(int damage, params string[] pairs)
    {
        var files = Sample.Shipped;
        for (var i = 0; i < pairs.Length; i += 2)
        {
            var row = JObject.Parse(pairs[i + 1]);
            var on = new JObject { ["effect"] = $"ef_{i}", ["chanceBp"] = row["chance"] ?? 10_000, ["target"] = "self" };
            row.Remove("chance");
            (row["id"], row["stacks"]) = ($"ef_{i}", false);
            files = Sample.Only(files, "effects", r => ((JArray)r["effects"]!).Add(row));
            files = Kit("skills", pairs[i], s => ((JArray)s["effects"]!).Add(on), files);
        }
        Assert.Equal(damage, Count(files).Damage);
        AsFought(files, "u01");
    }

    /// <summary>T-185, done when 3: the columns by hand were written for one kit. Another one needs another look.</summary>
    [Fact]
    public void AChangedKitIsLookedAtAgain()
    {
        void Changed(ConfigFiles files, string id = "u05") => Says(files, id, "the kit was changed", "Look again at gauge, support, survival and price");
        // Nothing of this moves damage or break, so nothing else would say a word.
        Changed(Kit("effects", "u05_dew", e => e["amountBp"] = 1600));
        Changed(Kit("effects", "u05_breeze", e => e["gaugeMilliPerSecond"] = 1500));
        Changed(Kit("skills", "u05_arts", s => s["effects"]![0]!["target"] = "self"));
        Changed(Kit("skills", "u05_skill", s => s["cooldownMs"] = 15_000));
        Changed(Kit("units", "u05", u => u["stats90"]!["hp"] = 6_801));
        Changed(Kit("units", "u05", u => ((JArray)u["passives"]!).Last!.Remove()));
        Changed(Line("u05", h => h["kit"] = "0123456789ab"));

        // Not the pictures, the hits and lengths of an ability, a key at its usual value, and not the kit of somebody else.
        Assert.Empty(Check(Kit("skills", "u05_skill", s => (s["art"], s["effects"]![0]!["chanceBp"]) = (JObject.Parse("""{ "id": "u05_skill_picture" }"""), 10_000))));
        Assert.DoesNotContain(Check(Kit("skills", "u05_super", s => s["hits"]![0]!["atTick"] = 1)), p => p.File == "power");
        Assert.DoesNotContain(Check(Kit("effects", "u01_ember", e => e["amountBp"] = 301)), p => p is { File: "power", Id: "u05" });
        Assert.DoesNotContain(Check(Kit("effects", "u05_dew", e => e["onlyElement"] = null)), p => p.Id == "u05" && p.Reason.Contains("the kit was changed", StringComparison.Ordinal));
        Assert.Contains(Check(Line("u05", h => h.Remove("kit"))), p => p is { File: "power", Id: "u05" } && p.Reason.Contains("kit: is missing", StringComparison.Ordinal));
    }

    private static (bool Good, List<string> Lines) Print(ConfigFiles files)
    {
        using var text = new StringWriter();
        var good = PowerLines.Print(files, text);
        return (good, [.. text.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => line.TrimEnd('\r'))]);
    }

    /// <summary>T-185, done when 6: "--power" for a person. It never fills in what only a person can say, and a broken file has a name.</summary>
    [Fact]
    public void SaysWhatIsWrong()
    {
        foreach (var file in new[] { "units", "skills", "power", "banners" })
        {
            foreach (var (text, word) in new[] { (null, "missing"), ("{ \"", "not readable as JSON"), ("{}", "is missing") })
            {
                var (good, said) = Print(Sample.Shipped.With(file, text));
                Assert.False(good);
                Assert.True(said is [var only] && only.StartsWith($"config: FAILED, {file}.json: ", StringComparison.Ordinal) && only.Contains(word, StringComparison.Ordinal), string.Join('\n', said));
            }
        }
        Assert.False(Print(Power(r => r["rules"]!["budgets"] = new JArray())).Good);

        // As it stands: the lines of the file, word for word, and what is in neither number beneath each.
        var (_, today) = Print(Sample.Shipped);
        var lines = ConfigLoader.Parse(Sample.Shipped, "power")["heroes"]!;
        Assert.True(JToken.DeepEquals(lines, new JArray(today.Where(line => line.StartsWith('{')).Select(JObject.Parse))), string.Join('\n', today));
        Assert.Contains("  not counted: u01_crack (def_down, u01_arts), u01_split (def_down, u01_true), u01_split (def_down, u01_super)", today);
        Assert.DoesNotContain(today, line => line.Contains("Before:", StringComparison.Ordinal));

        // A stronger kit: the counted ones are new, the others are empty, and the reason for the old sum is gone. Copied as it is, the check refuses it.
        var stronger = Kit("skills", "u01_super", s => s["powerBp"] = 13_000_000);
        var printed = Print(stronger).Lines;
        var hero = JObject.Parse(printed[0]);
        Assert.Equal((67, 11), ((int)hero["points"]!["damage"]!, (int)hero["points"]!["break"]!));
        foreach (var key in new[] { "gauge", "support", "survival", "price" }) Assert.Equal(JTokenType.Null, hero["points"]![key]!.Type);
        Assert.Equal("  the kit was changed. Before: gauge 0, support 1, survival 0, price 0", printed[1]);
        Assert.Equal(("sum", 79, ""), ((string?)hero["over"]![0]!["what"], (int)hero["over"]![0]!["value"]!, (string?)hero["over"]![0]!["reason"]));
        Assert.StartsWith("u01_ember has no end", (string?)hero["over"]![1]!["reason"], StringComparison.Ordinal);
        Assert.Contains(Check(Power(r => Row(r["heroes"]!, "u01").Replace(hero), stronger)), p => p.File == "power");

        // Nobody: a new hero gets a line, empty too, and one who is gone loses his.
        var all = Print(Power(r => r["heroes"] = new JArray())).Lines.Where(line => line.StartsWith('{')).Select(JObject.Parse).ToList();
        Assert.Equal(["u01", "u02", "u04", "u05", "u06"], all.Select(line => (string?)line["id"]));
        Assert.All(all, line => Assert.Equal(JTokenType.Null, line["points"]!["support"]!.Type));
        Assert.DoesNotContain(Print(Line("u05", h => h["id"] = "u99")).Lines, line => line.Contains("u99", StringComparison.Ordinal));
        // Those of one role are not best at the same: u01, u02 and u06, by their roles.
        Assert.Equal(all.Count, all.Select(line => $"{line["role"]} {line["best"]}").Distinct().Count());
        Assert.All(all, line => Assert.NotEqual((string?)line["best"], (string?)line["poor"]));
    }

    /// <summary>For made-up kits of other tests: the line fits, what was written by hand stays, and nothing changes where nothing has to.</summary>
    [Fact]
    public void TheLinesFit()
    {
        Assert.Same(Sample.Shipped, PowerLines.Fitting(Sample.Shipped, "none"));
        var stronger = PowerLines.Fitting(Kit("skills", "u05_super", s => s["powerBp"] = 13_000_000), "a test wrote this kit");
        var hero = ConfigLoader.Load(stronger).Tables.HeroPowerTable.FindById("u05");
        Assert.Equal((34, 52, FightKind.HardHits), (hero.Points.Damage, hero.Points.Survival, hero.Best));
        Assert.Equal((PowerLimit.Damage, null, 34, "a test wrote this kit"), Assert.Single(hero.Over) is var over ? (over.What, over.Row, over.Value, over.Reason) : default);
        Assert.Empty(Check(stronger));
        Assert.Empty(Check(PowerLines.Fitting(Power(r => r["heroes"] = new JArray()), "a test wrote this kit")));
    }

    /// <summary>T-185, done when 7: what the review of PR 233 broke and no test noticed.</summary>
    [Fact]
    public void WhatNobodyNoticed()
    {
        static ConfigFiles Combat(Action<JObject> damage, ConfigFiles? files = null) => Sample.Only(files ?? Sample.Shipped, "combat", r => damage((JObject)r["rules"]!["damage"]!));
        static ConfigFiles Chance(ConfigFiles files, string skill) => Kit("skills", skill, s => s["effects"]!.Last!["chanceBp"] = 5_000, files);

        // The chance of a bonus: 10% are 5 points, half of the time not quite 3. That of break_damage: half of 1,300 every 13 s is 5 points.
        Assert.Equal(67, Count(Chance(With("u01_skill", "self", """{ "kind": "damage_up", "amountBp": 1000, "durationMs": 13000 }"""), "u01_skill")).Damage);
        Assert.Equal(69, Count(With("u01_skill", "self", """{ "kind": "damage_up", "amountBp": 1000, "durationMs": 13000 }""")).Damage);
        Assert.Equal(16, Count(Chance(With("u01_skill", "hit", """{ "kind": "break_damage", "breakValue": 1300 }"""), "u01_skill")).Break);

        // A passive with a moment that comes again and again has all its layers, once in a fight has one.
        ConfigFiles Moment(bool once) => Kit("skills", "u01_p1", s => { s["when"] = "was_hit"; if (once) s["oncePerFight"] = true; s["effects"]!.First!.Remove(); },
            With("u01_p1", "self", """{ "kind": "atk_up", "amountBp": 1000, "durationMs": 5000, "stacks": true, "maxStacks": 2 }"""));
        var without = Count(Kit("skills", "u01_p1", s => s["effects"] = new JArray())).Damage;
        Assert.Equal((59, 62, 65), (without, Count(Moment(true)).Damage, Count(Moment(false)).Damage));

        // Only for a race: his own, and another one.
        Assert.Equal(67, Count(With("u01_p1", "self", """{ "kind": "atk_up", "amountBp": 1000, "onlyRace": "human" }""")).Damage);
        Assert.Equal(64, Count(With("u01_p1", "self", """{ "kind": "atk_up", "amountBp": 1000, "onlyRace": "spirit" }""")).Damage);

        // Two that do not stack: one of them counts, but one with a question stands beside one without.
        var one = With("u01_p1", "self", """{ "kind": "atk_up", "amountBp": 1000 }""");
        ConfigFiles Twice(string? question) => Kit("skills", "u01_p1", s =>
        {
            var again = (JObject)s["effects"]!.Last!.DeepClone();
            if (question != null) again["onlyIf"] = new JObject { ["is"] = question };
            ((JArray)s["effects"]!).Add(again);
        }, one);
        Assert.Equal((67, 70), (Count(Twice(null)).Damage, Count(Twice("no_ailment")).Damage));

        // For which Arts "Arts damage up" counts, and whether critical damage up counts for a super critical. Without the keys: for all.
        Assert.Equal(60, Count(Combat(d => d["artsDamageUpOn"] = new JArray("arts", "true_arts"))).Damage);
        Assert.Equal(64, Count(Combat(d => d.Remove("artsDamageUpOn"))).Damage);
        var super = Kit("skills", "u01_p1", s => ((JArray)s["effects"]!).Add(JObject.Parse("""{ "effect": "u01_more", "chanceBp": 10000, "target": "self" }""")),
            Sample.Only(With("u01_p1", "self", """{ "kind": "super_critical" }"""), "effects", r => ((JArray)r["effects"]!).Add(JObject.Parse("""{ "id": "u01_more", "kind": "critical_damage_up", "stacks": false, "amountBp": 10000 }"""))));
        Assert.Equal((125, 103, 125), (Count(super).Damage, Count(Combat(d => d["criticalDamageUpOnSuper"] = false, super)).Damage, Count(Combat(d => d.Remove("criticalDamageUpOnSuper"), super)).Damage));

        // Never above 1,000: that is where the schema ends.
        Assert.Equal((1000, 1000), Count(Kit("skills", "u01_skill", s => (s["powerBp"], s["breakValue"]) = (900_000_000, 90_000), With("u01_skill", "hit", """{ "kind": "break_damage", "breakValue": 100000 }"""))));

        // What stands only in the row of a state belongs to the kit.
        Assert.Equal(CountOf(Sample.Shipped, "u01") + 2, CountOf(Lit(15_000_000), "u01"));

        // Something without an amount has no layers, such as gauge.
        Assert.DoesNotContain(Check(With("u05_skill", "allies", """{ "kind": "gauge_gift", "gauge": 5, "stacks": true }""")), p => p.Reason.Contains("Layers", StringComparison.Ordinal));

        // An entry from before the hero was there. He is of the second era, and that one is open.
        var later = Sample.Only(Sample.Ascension(Sample.Shipped), "power", r =>
        {
            var second = (JObject)Budget(r).DeepClone();
            (second["version"], second["era"]) = (2, "ascended");
            ((JArray)r["rules"]!["budgets"]!).Add(second);
            var hero = Row(r["heroes"]!, "u05");
            (hero["budgetVersion"], hero["releaseEra"], hero["points"]!["survival"]) = (2, "ascended", 56);
            hero["over"] = JArray.Parse("""[{ "what": "survival", "value": 56, "era": "ascended", "reason": "a test wrote this" }]""");
        });
        Assert.Empty(Check(later));
        Says(Line("u05", h => h["over"]![0]!["era"] = "awakened", later), "u05", "over Survival is from Awakened, before he was there");
    }

    /// <summary>A version from before this file stays readable, for its battles.</summary>
    [Fact]
    public void AnOldVersionIsReadable()
    {
        var old = ConfigLoader.Load(Sample.Shipped.With("power", null));
        Assert.Null(old.Power);
        Assert.Empty(old.Tables.HeroPowerTable.All);
        Assert.Contains(Check(Sample.Shipped.With("power", null)), p => p.File == "power" && p.Reason.Contains("missing", StringComparison.Ordinal));
    }
}
