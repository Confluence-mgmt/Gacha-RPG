using System.Security.Cryptography;
using System.Text;
using Game.Config;
using Game.Sim;
using Newtonsoft.Json.Linq;
using Element = Game.Config.Element;

namespace Game.Balance.Tests;

/// <summary>The ruler of docs/POWER_PLAN.md, part 3. A small part of `--heroes`: the same way, with fewer fights for the search and for the numbers.</summary>
public sealed class HeroTests
{
    private const int From = 70;
    private static readonly Search Small = new(2, 4);
    private static readonly string[] Eight = ["fight_usual", "fight_short", "fight_long", "fight_waves", "fight_no_bar", "fight_only_broken", "fight_hard_hits", "fight_wall"];

    private static Heroes Bench(ConfigFiles files, int fights = 10, Search? search = null) => new(files, Ruler.Shipped, From, fights, search ?? Small);

    private static HeroReport Measure(ConfigFiles files, string hero, string fight, int fights = 40, Search? search = null)
    {
        var bench = Bench(files, fights, search);
        return bench.Measure(bench.Live.Single(unit => unit.Id == hero), [fight]);
    }

    private static ConfigFiles With(params (string File, Action<JObject> Change)[] changes)
    {
        var files = Kit.Shipped;
        foreach (var (file, change) in changes)
        {
            var root = ConfigLoader.Parse(files, file);
            change(root);
            files = files.With(file, root.ToString());
        }

        return files;
    }

    private static void Add(JObject root, string list, string row) => ((JArray)root[list]!).Add(JObject.Parse(row));

    private static void Gives(JObject skills, string skill, string effect, string target) =>
        ((JArray)(Kit.Row(skills, "skills", skill)["effects"] ??= new JArray())).Add(new JObject { ["effect"] = effect, ["chanceBp"] = 10_000, ["target"] = target });

    [Fact]
    public void TableOfAll()
    {
        var bench = Bench(Kit.Shipped, 4, new(1, 1));
        Assert.Equal(Kit.Config.Tables.UnitTable.All.Select(unit => unit.Id), bench.Live.Select(unit => unit.Id));
        var u06 = bench.Measure(bench.Live.Single(unit => unit.Id == "u06"));
        // A supporter stands where Maren does, with what she wears as far as he can wear it, and the first physical item of the copy.
        Assert.Equal(("u06", "u02", 1), (u06.Hero, u06.InPlaceOf, u06.Place));
        Assert.Equal(Eight, u06.Fights.Select(fight => fight.Fight.Stage));

        var lines = Heroes.Table([u06]).Split('\n');
        Assert.Contains(lines, line => new[] { "pace", "wins", "falls", "breaks", "gauge", "ailments", "items a minute" }.All(line.Contains));
        Assert.All(Ruler.Shipped.Fights, fight => Assert.Single(lines, line => line.Contains($"u06 for u02, {fight.Name} ")));

        // Whoever is what the copy is has 100 in everything, or the search or the copy would favour somebody.
        foreach (var hero in Ruler.Shipped.Heroes.Where(hero => Same(hero.Unit)))
        {
            var report = bench.Measure(bench.Live.Single(unit => unit.Id == hero.Unit), ["fight_short"]);
            Assert.Equal(100, report.PaceOf(0)!.Value, 9);
            Assert.Equal(report.Reference[0].Plans, report.Fights[0].Plans);
        }
    }

    /// <summary>Is the live kit still the one of the copy? After T-134 it need not be, and then there is nothing to compare.</summary>
    private static bool Same(string hero)
    {
        var now = Ruler.Shipped.Copied(With(("power", r => ((JObject)r["rules"]!).Remove("launchedAt"))), Ruler.Shipped.Date).Written().Split('\n');
        return Ruler.Shipped.Written().Split('\n').Where(line => line.Contains($"\"id\":\"{hero}") || line.Contains("\"id\":\"eq_")).All(now.Contains);
    }

    [Fact]
    public void RulerIsFrozen()
    {
        // Whoever changes the file changes what every hero of every year is measured with. It is copied once more on launch day, and then never again.
        var text = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ruler.json")).Replace("\r\n", "\n");
        Assert.Equal("2026-12-28", Ruler.Shipped.Date);
        Assert.Equal("4ccfcd466dc3250bd3f384375fe8d60a5ce0bd9c2e022c112c9400f3db162dc6", Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text))));
        Assert.Equal(text, Ruler.Shipped.Written());

        // Every kit, item, boss and enemy of the live config is three times as strong. The four do not notice.
        var changed = With(
            ("units", r => { foreach (var unit in r["units"]!) unit["stats90"]!["atk"] = 3 * (int)unit["stats90"]!["atk"]!; }
        ),
            ("skills", r => { foreach (var skill in r["skills"]!.Where(s => s["powerBp"] != null)) skill["powerBp"] = 3 * (int)skill["powerBp"]!; }
        ),
            ("effects", r => { foreach (var effect in r["effects"]!.Where(e => (string?)e["kind"] == "heal")) effect["amountBp"] = 1; }
        ),
            ("equipment", r => { foreach (var item in r["equipment"]!) item["stats"]!["atk"] = 3 * (int)item["stats"]!["atk"]!; }
        ),
            ("enemies", r => { foreach (var enemy in r["enemies"]!) (enemy["stats"]!["hp"], enemy["stats"]!["atk"]) = (3 * (int)enemy["stats"]!["hp"]!, 3 * (int)enemy["stats"]!["atk"]!); }
        ),
            ("bosses", r => { foreach (var boss in r["bosses"]!) (boss["breakBar"], boss["orbMs"]) = (3 * (int)boss["breakBar"]!, 3 * (int)boss["orbMs"]!); }
        ));
        HeroFight Four(ConfigFiles files) => Bench(files, 20).Reference(Ruler.Shipped.Fights[0], 0);
        Assert.Equal(Four(Kit.Shipped).Fights.Select(f => f.Ticks), Four(changed).Fights.Select(f => f.Ticks));
        Assert.True(Measure(changed, "u01", "fight_usual", 20).PaceOf(0) > 130);
    }

    /// <summary>After the launch there is no new copy: the tool asks power.json. Before it, a copy takes the kits of the day and leaves the fights.</summary>
    [Fact]
    public void ACopyOfTheDay()
    {
        var copy = Ruler.Shipped.Copied(With(("skills", r => Kit.Row(r, "skills", "u01_arts")["powerBp"] = 1_600_000)), "2027-01-31");
        Assert.Equal(("2027-01-31", 90), (copy.Date, copy.Level));
        var lines = copy.Written().Split('\n');
        Assert.Contains("\"powerBp\":1600000", Assert.Single(lines, line => line.Contains("\"id\":\"u01_arts\"")));
        Assert.Equal(Eight, copy.Fights.Select(fight => fight.Stage));
        // Nobody else than the four, and nothing that they do not need.
        Assert.DoesNotContain(lines, line => line.Contains("\"id\":\"u06") || line.Contains("worn"));

        var launched = With(("power", r => r["rules"]!["launchedAt"] = "2027-02-01T00:00:00Z"));
        Assert.Contains("The ruler of 2026-12-28 stays", Assert.Throws<InvalidOperationException>(() => Ruler.Shipped.Copied(launched, "2027-03-01")).Message);
    }

    /// <summary>T-134: whoever makes the copy of the day once more gets the same file. Two plans that are equally good took turns before, and each copy was another one.</summary>
    [Fact]
    public void ACopyIsMadeOnce() => Assert.Equal(Ruler.Shipped.Written(), Pace.Fitted(Ruler.Shipped, Kit.Shipped, ["fight_short", "fight_waves"]).Written());

    /// <summary>A kit in which one thing pays, and the player has to find it: one button, or two together.</summary>
    [Theory]
    [InlineData(InputAction.Arts)]
    [InlineData(InputAction.TrueArts)]
    [InlineData(InputAction.SuperArts)]
    public void BestButton(InputAction pays)
    {
        var strong = new Dictionary<InputAction, string> { [InputAction.Arts] = "u06_arts", [InputAction.TrueArts] = "u06_true", [InputAction.SuperArts] = "u06_super" };
        var files = With(("skills", r =>
        {
            foreach (var (button, id) in strong)
            {
                Kit.Row(r, "skills", id)["powerBp"] = button == pays ? 18_000_000 : 1;
                Kit.Row(r, "skills", id)["effects"] = new JArray();
            }
        }
        ));
        var plan = Measure(files, "u06", "fight_usual", 10, new(4, 12)).Fights[0].Plans[1];
        Assert.Equal((pays, pays), (plan.First, plan.Then));
    }

    /// <summary>True Arts do no damage and make the Arts three times as strong for 20 s: neither button is worth anything alone.</summary>
    [Fact]
    public void BestPair()
    {
        var files = With(
            ("effects", r => Add(r, "effects", """{ "id": "u06_test_up", "kind": "damage_up", "stacks": false, "durationMs": 20000, "amountBp": 60000 }""")),
            ("skills", r =>
            {
                foreach (var id in new[] { "u06_arts", "u06_true", "u06_super" }) Kit.Row(r, "skills", id)["effects"] = new JArray();
                Kit.Row(r, "skills", "u06_true")["powerBp"] = 1;
                Kit.Row(r, "skills", "u06_super")["powerBp"] = 1;
                Gives(r, "u06_true", "u06_test_up", "self");
            }
        ));
        var report = Measure(files, "u06", "fight_usual", 40);
        var plan = report.Fights[0].Plans[1];
        Assert.Equal([InputAction.Arts, InputAction.TrueArts], new[] { plan.First, plan.Then }.Order());

        // And it is quicker than each of the three alone.
        var pace = new Pace(ConfigLoader.Load(Ruler.Shipped.Into(files)), Party.Shipped, 90);
        var team = Ruler.Shipped.Party(From);
        team = team with { Units = [team.Units[0], new("u06", [Ruler.Mark + "eq_clapper_spear", Ruler.Mark + "eq_tuning_fork", Ruler.Mark + "eq_warding_bell"]), .. team.Units[2..]] };
        var setup = pace.Setup(Ruler.Mark + "fight_usual", team);
        double Cost(Plan one) => Pace.Cost(pace.Play(setup, [.. report.Fights[0].Plans.Select((old, i) => i == 1 ? one : old)], 40, Pace.FirstMeasured));
        foreach (var button in new[] { InputAction.Arts, InputAction.TrueArts, InputAction.SuperArts }) Assert.True(Cost(plan) < 0.95 * Cost(Plan.One(button)), $"{plan} is no better than {button}");
    }

    /// <summary>A boss that is only hurt while Broken: who spends before is wasting it. And a hero with a state goes into it when that pays.</summary>
    [Fact]
    public void BestMoment()
    {
        Assert.True(Measure(Kit.Shipped, "u01", "fight_only_broken", 10, new(4, 12)).Fights[0].Plans[0].ForBroken);

        // On somebody who has no state of his own: u01 has one.
        ConfigFiles State(int amountBp) => With(
            ("effects", r =>
            {
                Add(r, "effects", """{ "id": "u06_test_state", "kind": "stance", "stacks": false, "durationMs": 180000 }""");
                Add(r, "effects", $$"""{ "id": "u06_test_heat", "kind": "damage_up", "stacks": false, "amountBp": {{amountBp}} }""");
            }
        ),
            ("skills", r =>
            {
                Kit.Row(r, "skills", "u06_arts")["effects"] = new JArray();
                Gives(r, "u06_arts", "u06_test_state", "self");
                Kit.Row(r, "skills", "u06_arts")["powerBp"] = 1;
                Gives(r, "u06_p3", "u06_test_heat", "self");
                Kit.Row(r, "skills", "u06_p3")["effects"]!.Last!["stage"] = 1;
            }
        ));
        Assert.Contains(Lit(State(30_000)), new[] { true });
        Assert.DoesNotContain(Lit(State(1)), new[] { true });

        static bool[] Lit(ConfigFiles files)
        {
            var plan = Measure(files, "u06", "fight_usual", 10, new(4, 12)).Fights[0].Plans[1];
            return [plan.Lights || plan.First == InputAction.Arts || plan.Then == InputAction.Arts];
        }
    }

    /// <summary>
    /// What no hit shows: burns, and items that come round faster. Both make a hero quicker, and the table says from what. A burn of the rules of today is about
    /// 1.5% of what a team does, too little to see in 40 fights, so here it burns 20 times as hot.
    /// </summary>
    [Fact]
    public void CountsAilmentsAndItems()
    {
        var plain = Measure(Kit.Shipped, "u01", "fight_usual");
        Assert.Equal(0, plain.Fights[0].AilmentBp);
        var burns = Measure(With(
            ("status", r => Kit.Row(r, "effects", "burn")["casterAttackPerSecondBp"] = 300_000),
            ("effects", r => Add(r, "effects", """{ "id": "u01_test_burn", "kind": "status", "stacks": false, "status": "burn" }""")),
            ("skills", r => Gives(r, "u01_skill", "u01_test_burn", "hit"))), "u01", "fight_usual");
        Assert.InRange(burns.Fights[0].AilmentBp, 1_000, 4_000);
        Assert.True(burns.PaceOf(0) > plain.PaceOf(0) + 5, $"{burns.PaceOf(0)}");

        var faster = Measure(With(
            ("effects", r => Add(r, "effects", """{ "id": "u01_test_haste", "kind": "equipment_speed_up", "stacks": false, "amountBp": 10000 }""")),
            ("skills", r => Gives(r, "u01_p3", "u01_test_haste", "allies"))), "u01", "fight_usual");
        Assert.InRange(faster.Fights[0].ItemsAMinute / plain.Fights[0].ItemsAMinute, 1.3, 2.1);
        Assert.True(faster.PaceOf(0) > plain.PaceOf(0) + 3, $"{faster.PaceOf(0)}");
    }

    [Fact]
    public void EightFights()
    {
        var ruler = Ruler.Shipped;
        Assert.Equal(Eight, ruler.Fights.Select(fight => fight.Stage));
        Assert.Equal(["usual boss", "short", "long", "waves", "no break bar", "only while Broken", "hard hits", "wall"], ruler.Fights.Select(fight => fight.Name));
        Assert.Equal([PowerRole.Fighter, PowerRole.Supporter, PowerRole.Breaker, PowerRole.Healer], ruler.Heroes.Select(hero => hero.Roles[0]));
        Assert.All(Enum.GetValues<PowerRole>(), role => Assert.InRange(ruler.PlaceOf(role), 0, 3));
        // The tank is held against the healer too.
        Assert.Equal(ruler.PlaceOf(PowerRole.Healer), ruler.PlaceOf(PowerRole.Tank));

        var config = ConfigLoader.Load(ruler.Into(Kit.Shipped));
        Stage Of(string fight) => config.Tables.StageTable.FindById(Ruler.Mark + fight);
        Boss BossOf(string fight) => config.Tables.BossTable.FindById(Of(fight).Waves[^1].Enemies.Single().Boss!);
        int Blow(string fight) => config.Tables.SkillTable.FindById(BossOf(fight).BigAttack).HealthShareBp!.Value;
        Assert.All(Eight, fight => Assert.Equal((90, 10_000), (Of(fight).Level, Of(fight).ContentBp)));
        Assert.Equal((5, true), (Of("fight_waves").Waves.Count, Of("fight_waves").Waves.All(wave => wave.Enemies.Count == 3 && wave.Enemies.All(enemy => enemy.Boss == null))));
        Assert.Equal(["fight_no_bar"], Eight.Where(fight => fight != "fight_waves" && BossOf(fight).BreakBar == 0));
        Assert.Equal(["fight_only_broken"], Eight.Where(fight => fight != "fight_waves" && BossOf(fight).DamageOnlyWhileBroken));
        Assert.True(Blow("fight_usual") < Blow("fight_hard_hits") && Blow("fight_hard_hits") < Blow("fight_wall"));
        Assert.All(config.Tables.EnemyTable.All.Where(enemy => enemy.Id.StartsWith(Ruler.Mark, StringComparison.Ordinal)), enemy => Assert.Equal((Element.Neutral, 90), (enemy.Element, enemy.Level)));

        // The four win them in the time that stands beside each, and the wall is one that they only just hold.
        var pace = new Pace(config, ruler.Party(From), ruler.Level);
        foreach (var fight in ruler.Fights)
        {
            var tries = pace.Play(pace.Setup(Ruler.Mark + fight.Stage), fight.Plans, 100, Pace.FirstMeasured);
            Assert.InRange(tries.Where(t => t.Won).Average(t => t.Ticks) / 30.0 / fight.Seconds, 0.88, 1.12);
            Assert.InRange(tries.Count(t => t.Won), fight.Stage == "fight_wall" ? 40 : fight.Stage == "fight_hard_hits" ? 80 : 95, fight.Stage == "fight_wall" ? 85 : 100);
        }
    }

    /// <summary>A plan that is quicker and loses half of its fights is no good one. And the numbers come from fights that the search has never seen.</summary>
    [Fact]
    public void WhatAPlanCosts()
    {
        Assert.Equal(200, Pace.Cost([new(true, 100, 0), new(false, 100, 0.5)]));
        Assert.True(Pace.Cost([new(true, 150, 0), new(true, 150, 0)]) < Pace.Cost([new(true, 100, 0), new(false, 100, 0.5)]));
        // Without a win whoever came further is better, and any win is better than that.
        Assert.True(Pace.Cost([new(false, 900, 0.1)]) < Pace.Cost([new(false, 100, 0.2)]));
        Assert.True(Pace.Cost([new(true, 18_000, 0), new(false, 18_000, 1)]) < Pace.Cost([new(false, 1, 0.01)]));
        Assert.True(Pace.FirstSeed + Math.Max(Search.Usual.Few, Search.Usual.More) <= Pace.FirstMeasured);
    }

    /// <summary>The search asks for a few fights and then for more of the same plans, and keeps what it has seen. So it must have the very fights that one gets who plays all of them at once.</summary>
    [Fact]
    public void WhatIsKeptIsWhatWouldBePlayed()
    {
        var ruler = Ruler.Shipped;
        var pace = new Pace(ConfigLoader.Load(ruler.Into(Kit.Shipped)), ruler.Party(From), ruler.Level);
        var setup = pace.Setup(Ruler.Mark + "fight_short");
        IReadOnlyList<Plan> plans = ruler.Fights.Single(fight => fight.Stage == "fight_short").Plans;
        IReadOnlyList<Plan> other = [.. plans.Select((plan, i) => i == 0 ? plan with { ForBroken = !plan.ForBroken } : plan)];
        Try[] all = pace.Play(setup, plans, 32), ofTheOther = pace.Play(setup, other, 32);
        Assert.True(all.Distinct().Count() > 16, "no two fights are alike, so a wrong one is seen");
        Assert.NotEqual(all, ofTheOther);

        // Few, more, fewer again, and another plan between them.
        foreach (var fights in new[] { 8, 32, 5, 12 })
        {
            Assert.Equal(all.Take(fights), pace.Searched(setup, plans, fights));
            Assert.Equal(ofTheOther.Take(fights), pace.Searched(setup, other, fights));
        }

        // In another fight the same plans are other fights.
        var longer = pace.Setup(Ruler.Mark + "fight_long");
        Assert.Equal(pace.Play(longer, plans, 8), pace.Searched(longer, plans, 8));
    }

    [Fact]
    public void SameTwice()
    {
        static string Again()
        {
            var bench = Bench(Kit.Shipped, 6, new(1, 2));
            return Heroes.Table([bench.Measure(bench.Live.Single(unit => unit.Id == "u06"), ["fight_short", "fight_waves"])]);
        }

        Assert.Equal(Again(), Again());
    }

    /// <summary>"±" is about two averages, that of the hero and that of the four, so it is more than either alone.</summary>
    [Fact]
    public void BothMayBeOff()
    {
        static HeroFight Played(params int[] seconds) => new(Ruler.Shipped.Fights[0], [], [.. seconds.Select(s => new FightLog { Won = true, Ticks = s * 30, WaveTicks = [s * 30] })]);
        var (hero, four) = (Played(90, 100, 110), Played(80, 100, 120));
        var report = new HeroReport("x", "y", 0, [hero], [four]);
        Assert.Equal(100, report.PaceOf(0)!.Value, 9);
        Assert.Equal(100 * Math.Sqrt((hero.Off * hero.Off) + (four.Off * four.Off)), report.OffOf(0), 9);
        Assert.True(report.OffOf(0) > 100 * Math.Max(hero.Off, four.Off) && hero.Off > 0);
        // Whoever loses half of his fights plays twice as long for each win.
        Assert.Equal((100, 200), (hero.SecondsForAWin, (hero with { Fights = [.. hero.Fights, .. hero.Fights.Select(f => new FightLog { Ticks = f.Ticks, WaveTicks = [f.Ticks] })] }).SecondsForAWin));
        Assert.Equal(double.PositiveInfinity, new HeroFight(Ruler.Shipped.Fights[0], [], [new FightLog { Ticks = 1, WaveTicks = [1] }]).SecondsForAWin);
    }

    /// <summary>One hero finds his button, and then the other three look again. Here they stand with the worst one, and nobody keeps it.</summary>
    [Fact]
    public void TheOthersLookAgain()
    {
        var pace = new Pace(ConfigLoader.Load(Ruler.Shipped.Into(Kit.Shipped)), Ruler.Shipped.Party(From), Ruler.Shipped.Level, new(4, 12));
        var setup = pace.Setup(Ruler.Mark + "fight_usual");
        Plan[] idle = [.. Enumerable.Repeat(Plan.One(InputAction.Arts) with { ForBroken = true }, 4)];
        var found = pace.Beside(setup, idle, 0);
        Assert.True(found.Skip(1).Count(plan => plan != idle[1]) >= 2, string.Join(" | ", found.Select(plan => plan.ToString())));
        Assert.True(Pace.Cost(pace.Play(setup, found, 40, Pace.FirstMeasured)) < Pace.Cost(pace.Play(setup, [found[0], .. idle.Skip(1)], 40, Pace.FirstMeasured)));
    }

    [Fact]
    public void WhatCannotBeMeasured()
    {
        var files = With(("power", r => Kit.Row(r, "heroes", "u06").Remove()));
        var bench = Bench(files);
        Assert.Contains("power.json, u06", Assert.Throws<InvalidOperationException>(() => bench.Measure(bench.Live.Single(unit => unit.Id == "u06"))).Message);
    }

    /// <summary>
    /// T-134, done when 3, with what power.json names as the best and the poor kind of fight of each. Two ways to say "clearly weak": a hero in the place of a reference hero has at most 90% of his
    /// pace. The four themselves have 100 by definition, so for them somebody else of the ten in their place is so much quicker that they have at most 90% of his. What counts is the time played for
    /// each win, or a hero who is quick and loses would be good. The search of the tool itself: with half of it (4 and 12 fights for a plan) a hero often got a poor button and came out ten points lower. `--heroes --fights 2000` before somebody is refused over two points.
    /// </summary>
    [Fact]
    public void TheFirstTen()
    {
        const int Fights = 120;
        var bench = Bench(Kit.Shipped, Fights, new(8, 12));
        var heroes = Kit.Config.Tables.HeroPowerTable.All.Where(hero => hero.Id != "u06").ToList();
        Assert.Equal(["u01", "u02", "u03", "u04", "u05", "u07", "u08", "u10", "u14", "u15"], heroes.Select(hero => hero.Id));
        Unit UnitOf(string id) => bench.Live.Single(unit => unit.Id == id);
        var four = Ruler.Shipped.Heroes.Select(hero => hero.Unit).ToArray();
        Dictionary<(string, int, string), double> known = [];
        // The share of the pace of the reference hero in this place, in one fight.
        double Share(string id, int place, string fight)
        {
            if (four[place] == id) return 100;
            if (known.TryGetValue((id, place, fight), out var share)) return share;
            var report = bench.MeasureAt(UnitOf(id), place, [fight]);
            return known[(id, place, fight)] = 100 * report.Reference[0].SecondsForAWin / report.Fights[0].SecondsForAWin;
        }

        List<string> wrong = [];
        void Must(bool holds, string sentence) { if (!holds) wrong.Add(sentence); }
        foreach (var hero in heroes)
        {
            var place = Ruler.Shipped.PlaceOf(hero.Role);
            var usual = Share(hero.Id, place, "fight_usual");
            Must(usual is >= 75 and <= 105, $"{hero.Id}: {usual:0} against the usual boss, and 75 to 105 is right");

            var rivals = heroes.Where(other => other.Role == hero.Role && other != hero).ToList();
            if (FightOf(hero.Best) is { } best)
            {
                var mine = Share(hero.Id, place, best);
                Must(mine <= (hero.Best == FightKind.Waves ? 125 : 120) || !Single(hero.Best), $"{hero.Id}: {mine:0} in {best} is more than one kind of fight may bring");
                foreach (var rival in rivals) Must(Share(rival.Id, place, best) < mine, $"{hero.Id}: is best in {best} with {mine:0}, but {rival.Id} has {Share(rival.Id, place, best):0}");
            }

            var poor = FightOf(hero.Poor) ?? throw new InvalidOperationException($"{hero.Id}: {hero.Poor} is no fight of the ruler");
            if (four[place] != hero.Id) Must(Share(hero.Id, place, poor) <= 90, $"{hero.Id}: is poor in {poor}, but has {Share(hero.Id, place, poor):0}");
            else Must(OtherIn[hero.Id] is var other && 100 / Share(other, place, poor) <= .9, $"{hero.Id}: is poor in {poor}, but {OtherIn[hero.Id]} in the same place has only {Share(OtherIn[hero.Id], place, poor):0}");
        }

        // Three are at their best in a team and not in a fight: whoever comes nearest in that place is slower. The others are further behind (README.md).
        double Beside(string stage, string who, params string[] others) => bench.Team(stage, [.. others.Select(id => UnitOf(id == "?" ? who : id))]).SecondsForAWin;
        void BestBeside(string who, FightKind kind, string stage, string[] team, params string[] instead)
        {
            Assert.Equal(kind, heroes.Single(hero => hero.Id == who).Best);
            var mine = Beside(stage, who, team);
            foreach (var (other, theirs) in instead.Select(other => (other, Beside(stage, other, team)))) Must(theirs > mine, $"{who}: {mine:0.0} s for a win beside {string.Join(", ", team)} in {stage}, and {other} needs only {theirs:0.0}");
        }
        BestBeside("u08", FightKind.OneElement, "fight_usual", ["u01", "u02", "?", "u05"], "u10");
        BestBeside("u14", FightKind.OneDamageType, "fight_usual", ["u15", "u02", "?", "u05"], "u10");
        BestBeside("u07", FightKind.NoHealer, "fight_wall", ["u01", "u02", "u04", "?"], "u14");

        Assert.True(wrong.Count == 0, string.Join("\n", wrong));

        static bool Single(FightKind kind) => FightOf(kind) != null;
        static string? FightOf(FightKind kind) => kind switch
        {
            FightKind.Short => "fight_short",
            FightKind.Long => "fight_long",
            FightKind.Waves => "fight_waves",
            FightKind.NoBreakBar => "fight_no_bar",
            FightKind.OnlyWhileBroken => "fight_only_broken",
            FightKind.HardHits => "fight_hard_hits",
            FightKind.Wall => "fight_wall",
            _ => null,
        };
    }

    /// <summary>Who is the quicker one where a reference hero is poor.</summary>
    private static readonly Dictionary<string, string> OtherIn = new() { ["u01"] = "u03", ["u02"] = "u15", ["u04"] = "u15", ["u05"] = "u14" };

    /// <summary>As in tools/economy: what is known is printed, one more is red, and so is one that is gone.</summary>
    [Fact]
    public void NothingNewIsWrong()
    {
        var known = new KnownProblems("", [new("s1: too", "T-1"), new("s2, auto: too", "T-2"), new("s3: stunned", "T-3", 53)]);
        var played = new HashSet<string> { "s1" };
        Assert.Empty(known.Surprises(["s1: too slow"], played));
        // The same thing, but more of it than was known.
        Assert.Empty(known.Surprises(["s1: too slow", "s3: stunned 53% of the time, and 40% is the most"], new HashSet<string> { "s1", "s3" }));
        Assert.Equal(["s3: stunned 53.1% of the time"], known.Surprises(["s1: too slow", "s3: stunned 53.1% of the time"], new HashSet<string> { "s1", "s3" }));
        Assert.Equal(["s1: other", "repaired: \"s1: too\". Take it out of known-problems.json."], known.Surprises(["s1: other"], played));
        Assert.All(KnownProblems.Shipped.Findings, finding => Assert.True(finding.Repair.Contains("T-") && Kit.Config.Tables.StageTable.TryFindById(finding.Problem.Split(',', ':')[0], out _)));
    }
}
