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
        return new PowerCounter(config, config.Power!).Of(config.Tables.UnitTable.FindById(id));
    }

    /// <summary>Done when 2. The numbers are worked out by hand here, step by step, so that the counter is held against something else than itself.</summary>
    [Fact]
    public void CountedNotTyped()
    {
        // u01, attack 3,100 of the standard 3,000. Gauge 3 a second: Super Arts, 1,231 times, every 100 s; skill 32 times every 13 s; basic once every 2 s.
        // Bonuses: physical 10%, Arts 10%; ember 3% for 30 s every 13 s, so 2.31 layers. Critical 10%, 15% always, 30% in 15 of 100 s in its place: 27.25%,
        // and a critical hit is worth 1.25 without the defense that lets 5/6 through.
        const double Ember = .03 * 30 / 13, Critical = .10 + (.15 * .85) + (.30 * .15);
        var second = (12.31 * (1.20 + Ember)) + (((32.0 / 13) + .5) * (1.10 + Ember));
        var hit = 1 - Critical + (Critical * 1.25 * 6 / 5);
        var damage = second * 3100 / 3000 * hit / .33;
        Assert.InRange(damage, 67.8, 68);
        // Skill 900 every 13 s, and Arts, 1,500 every 33.3 s: better for the bar than Super Arts, 3,000 every 100 s.
        const double Broken = ((900 / 13.0) + (1500 / (100 / 3.0))) / 10;
        Assert.InRange(Broken, 11.4, 11.5);
        Assert.Equal((68, 11), Count(Sample.Shipped));

        // Typed is refused, one too much and one too little, and so is a kit that was changed without its line.
        foreach (var (key, right) in new[] { ("damage", 68), ("break", 11) })
            foreach (var typed in new[] { right - 1, right + 1 })
                Says(Line("u01", h => h["points"]![key] = typed), "u01", $"points.{key} says {typed}, the kit comes to {right}");
        Says(Kit("skills", "u01_super", s => s["powerBp"] = 14_000_000), "u01", "points.damage says 68, the kit comes to 76");
        Says(Kit("skills", "u01_skill", s => s["breakValue"] = 1800), "u01", "points.break says 11, the kit comes to 18");
    }

    /// <summary>What counts as a bonus of the hero himself, and for how much of the time.</summary>
    [Theory]
    // Always there: 10% more attack is 10% more damage.
    [InlineData("u01_p1", "self", """{ "kind": "atk_up", "amountBp": 1000 }""", "", 75)]
    // For others it stands in the column support, also when he is one of them.
    [InlineData("u01_p1", "allies", """{ "kind": "atk_up", "amountBp": 1000 }""", "", 68)]
    [InlineData("u01_skill", "hit", """{ "kind": "damage_taken_up", "amountBp": 5000, "durationMs": 13000 }""", "", 68)]
    // 13 of 13 s, then half of that; and longer than the skill waits is not more than always.
    [InlineData("u01_skill", "self", """{ "kind": "atk_up", "amountBp": 1000, "durationMs": 13000 }""", "", 75)]
    [InlineData("u01_skill", "self", """{ "kind": "atk_up", "amountBp": 1000, "durationMs": 6500 }""", "", 71)]
    [InlineData("u01_skill", "self", """{ "kind": "atk_up", "amountBp": 1000, "durationMs": 130000 }""", "", 75)]
    // Layers: two at once, and not three.
    [InlineData("u01_skill", "self", """{ "kind": "atk_up", "amountBp": 1000, "durationMs": 39000, "stacks": true, "maxStacks": 2 }""", "", 81)]
    // Those that do not stack: the larger one, never both. u01_edge has 10% already.
    [InlineData("u01_p2", "self", """{ "kind": "physical_damage_up", "amountBp": 1000 }""", "", 68)]
    [InlineData("u01_p2", "self", """{ "kind": "physical_damage_up", "amountBp": 2000 }""", "", 73)]
    // Half: it grows with lost health, or is against one race. By health of the enemy: as long as that lasts.
    [InlineData("u01_p1", "self", """{ "kind": "atk_up", "amountBp": 2000, "mostAtHealthBp": 3000 }""", "", 75)]
    [InlineData("u01_p1", "self", """{ "kind": "killer", "amountBp": 2000, "race": "god" }""", "", 73)]
    [InlineData("u01_p1", "self", """{ "kind": "atk_up", "amountBp": 2000 }""", """, "onlyIf": { "is": "enemy_health_under", "healthBp": 5000 }""", 75)]
    // Any other question counts in full. The price is a column of its own.
    [InlineData("u01_p1", "self", """{ "kind": "atk_up", "amountBp": 1000 }""", """, "onlyIf": { "is": "no_ailment" }""", 75)]
    // Of the wrong kind, element or person.
    [InlineData("u01_p1", "self", """{ "kind": "magic_damage_up", "amountBp": 5000 }""", "", 68)]
    [InlineData("u01_p1", "self", """{ "kind": "element_damage_up", "element": "water", "amountBp": 5000 }""", "", 68)]
    [InlineData("u01_p1", "self", """{ "kind": "element_damage_up", "element": "fire", "amountBp": 1000 }""", "", 73)]
    [InlineData("u01_p1", "self", """{ "kind": "atk_up", "amountBp": 5000, "onlyElement": "water" }""", "", 68)]
    // Only in its own blow: not on skill and basic attack.
    [InlineData("u01_super", "self", """{ "kind": "damage_up", "amountBp": 1000, "thisAction": true }""", "", 72)]
    // All defense gone: 6/5 on what is not critical.
    [InlineData("u01_p1", "self", """{ "kind": "ignore_def", "amountBp": 10000 }""", "", 77)]
    [InlineData("u01_p1", "self", """{ "kind": "critical_damage_up", "amountBp": 10000 }""", "", 87)]
    // 100% chance, and never more than that.
    [InlineData("u01_p1", "self", """{ "kind": "critical_up", "amountBp": 10000 }""", "", 90)]
    [InlineData("u01_p1", "self", """{ "kind": "super_critical" }""", "", 102)]
    // A button that is not pressed brings nothing.
    [InlineData("u01_true", "self", """{ "kind": "atk_up", "amountBp": 5000, "durationMs": 60000 }""", "", 68)]
    public void BonusesOfHisOwn(string skill, string target, string effect, string more, int damage) => Assert.Equal((damage, 11), Count(With(skill, target, effect, more)));

    [Fact]
    public void WideAreaAndBreak()
    {
        // Every button on all enemies is 8 more, three of four are none.
        static void Wide(JObject r) { foreach (var id in new[] { "u01_skill", "u01_arts", "u01_true", "u01_super" }) Row(r["skills"]!, id)["area"] = new JObject { ["type"] = "all" }; }
        var wide = Sample.Only(Sample.Shipped, "skills", Wide);
        Assert.Equal((76, 11), Count(wide));
        Assert.Equal((68, 11), Count(Kit("skills", "u01_true", s => s["area"]!["type"] = "single", wide)));

        // A shorter bar at arrival: 0.45 for each percent, so 20% is 9. What an effect adds to the bar counts as the break of its row.
        Assert.Equal((68, 20), Count(With("u01_p1", "enemies", """{ "kind": "break_bar_cut", "amountBp": 2000, "raidAmountBp": 1000 }""")));
        Assert.Equal((68, 21), Count(With("u01_skill", "hit", """{ "kind": "break_damage", "breakValue": 1300 }""")));
        // The plan has no point for more break by a bonus: that is in the column support.
        Assert.Equal((68, 11), Count(With("u01_p1", "self", """{ "kind": "break_damage_up", "amountBp": 5000 }""")));
        // The table of docs/tickets/first-ten.md says 24 for the tank: skill 1,800 every 12 s, Arts 3,000.
        Assert.Equal(24, Count(Kit("skills", "u04_arts", s => s["breakValue"] = 3000, Kit("skills", "u04_skill", s => (s["breakValue"], s["cooldownMs"]) = (1800, 12_000))), "u04").Break);
    }

    /// <summary>In a state another row is on the button, and a bonus that asks for the state counts half: somebody has to light it.</summary>
    [Fact]
    public void TheStateCounts()
    {
        var files = Sample.Only(Sample.Shipped, "skills", r =>
        {
            var lit = (JObject)Row(r["skills"]!, "u01_super").DeepClone();
            (lit["id"], lit["powerBp"]) = ("u01_super_lit", 15_000_000);
            Row(r["skills"]!, "u01_super")["inStance"] = "u01_super_lit";
            ((JArray)r["skills"]!).Add(lit);
        });
        Assert.Equal(80, Count(files).Damage);
        Assert.Equal(75, Count(With("u01_p1", "self", """{ "kind": "atk_up", "amountBp": 2000 }""", """, "stage": 1""")).Damage);
    }

    /// <summary>Done when 3: hero, column and number, whichever limit it is.</summary>
    [Fact]
    public void OverTheLimit()
    {
        // u05 keeps every limit without an entry: 26 + 3 + 15 + 0 + 52 = 96.
        Says(Line("u05", h => h["points"]!["price"] = 10), "u05", "Sum is 106, above the 105 of a Healer of year 0");
        Assert.Empty(Check(Line("u05", h => h["points"]!["price"] = 9)));
        Says(Line("u05", h => h["points"]!["price"] = -7), "u05", "Sum is 89, below the 90 of a Healer of year 0");
        Assert.Empty(Check(Line("u05", h => h["points"]!["price"] = -6)));

        Says(Line("u05", h => h["points"]!["survival"] = 56), "u05", "Survival is 56, above the 55 of a Healer");
        Says(Line("u05", h => h["points"]!["gauge"] = 16), "u05", "Gauge is 16, above the 15 of a Healer");
        // What the role does not name.
        Says(Line("u05", h => h["points"]!["support"] = 13), "u05", "Support is 13, above the 12 of a Healer");
        Says(Line("u05", h => h["points"]!["price"] = 13), "u05", "Price is 13, above the 12 of a Healer");
        // The counted ones are held to it by what the kit comes to, whatever is typed.
        Says(Kit("skills", "u05_super", s => s["powerBp"] = 13_000_000), "u05", "Damage is 34, above the 30 of a Healer");
        Says(Kit("skills", "u05_true", s => s["breakValue"] = 4000, With("u05_p1", "enemies", """{ "kind": "break_bar_cut", "amountBp": 5000, "raidAmountBp": 1 }""")), "u05", "Break is 29, above the 25 of a Healer");

        // Effects: 3 on a button, 14 in a kit.
        static ConfigFiles More(string skill, int more) => Kit("skills", skill, s =>
        {
            for (var i = 0; i < more; i++) ((JArray)s["effects"]!).Add(new JObject { ["effect"] = "u05_grace", ["chanceBp"] = 10_000, ["target"] = "allies" });
        });
        Assert.DoesNotContain(Check(More("u05_super", 1)), p => p.File == "power");
        Says(More("u05_super", 2), "u05", "SuperArtsEffects is 4, above the 3 of one button (u05_super)");
        Says(More("u05_skill", 2), "u05", "SkillEffects is 4");
        Says(More("u05_arts", 3), "u05", "ArtsEffects is 4, above the 3 of one button (u05_arts)");
        Says(More("u05_true", 2), "u05", "TrueArtsEffects is 4");
        Assert.DoesNotContain(Check(More("u05_p3", Room)), p => p.File == "power");
        Says(More("u05_p3", Room + 1), "u05", "KitEffects is 15, above the 14 of a kit of year 0");

        // A hero with 4 stars: 75 to 85 in all, and eight tenths of each column.
        var four = Sample.Only(Sample.Shipped, "units", r => (Row(r["units"]!, "u05")["stars"], Row(r["units"]!, "u05")["tier"]) = (4, "star4"));
        Says(four, "u05", "Sum is 96, above the 85 of a Healer of year 0 with 4 stars");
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

    /// <summary>Done when 5. Measured: 2 gauge a second for 100 s from a True Arts came to more than 20 a second.</summary>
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
        Says(At(skill, top + 1), "u01", $"{word} is {top + 1}, above the {top} of the launch", skill, "needs an entry with value, era and reason");

        // With era and reason it may be. The line of the launch does not rise with the years.
        var meant = Line("u01", h => ((JArray)h["over"]!).Add(new JObject { ["what"] = what, ["value"] = top + 1, ["era"] = "awakened", ["reason"] = "it is what she is, the player saw it in the trailer" }), At(skill, top + 1));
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
        if (reason == null) Assert.Empty(Check(files));
        else Says(files, "u05", reason);
    }

    /// <summary>As the plan counts them: a state and its second stage are one, and resistance against many ailments in one place is one.</summary>
    [Fact]
    public void WhatIsOneEffect()
    {
        static int CountOf(ConfigFiles files)
        {
            var config = ConfigLoader.Load(files);
            var (rules, hero) = (config.Power!, config.Tables.HeroPowerTable.FindById("u05"));
            return PowerCheck.MeasuresOf(config, rules, rules.Budgets[0], rules.Budgets[0].Roles[0], hero, config.Tables.UnitTable.FindById("u05")).Single(m => m.What == PowerLimit.KitEffects).Value;
        }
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

    /// <summary>"--power" writes what nobody should type, and keeps what somebody wrote. Without a reason its entries are refused.</summary>
    [Fact]
    public void TheLinesAreWritten()
    {
        Assert.Same(Sample.Shipped, PowerLines.Fitting(Sample.Shipped, ""));
        var stronger = Kit("skills", "u05_super", s => s["powerBp"] = 13_000_000);
        var hero = ConfigLoader.Load(PowerLines.Fitting(stronger, "")).Tables.HeroPowerTable.FindById("u05");
        Assert.Equal((34, 52, FightKind.HardHits), (hero.Points.Damage, hero.Points.Survival, hero.Best));
        Assert.Equal((PowerLimit.Damage, 34, ""), Assert.Single(hero.Over) is var over ? (over.What, over.Value, over.Reason) : default);
        Assert.NotEmpty(Check(PowerLines.Fitting(stronger, "")));
        Assert.Empty(Check(PowerLines.Fitting(stronger, "a reason that somebody wrote")));
        // Old reasons stay, new heroes get a line, and one who is gone loses his.
        Assert.StartsWith("The kit is from before the plan", ConfigLoader.Load(PowerLines.Fitting(Kit("skills", "u01_skill", s => s["breakValue"] = 1800), "")).Tables.HeroPowerTable.FindById("u01").Over[0].Reason, StringComparison.Ordinal);
        Assert.Equal(5, ConfigLoader.Load(PowerLines.Fitting(Power(r => r["heroes"] = new JArray()), "none")).Tables.HeroPowerTable.Count);
        Assert.False(ConfigLoader.Load(PowerLines.Fitting(Line("u05", h => h["id"] = "u99"), "none")).Tables.HeroPowerTable.TryFindById("u99", out _));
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
