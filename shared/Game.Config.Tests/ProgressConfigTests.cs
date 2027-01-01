using Game.Config.Validator;
using Newtonsoft.Json.Linq;

namespace Game.Config.Tests;

/// <summary>The story, the first session, the daily stages and the ages, as /config ships them.</summary>
public class ProgressConfigTests
{
    private static readonly GameConfig Shipped = ConfigLoader.Load(Sample.Shipped);

    private static IEnumerable<Stage> Story => Shipped.Tables.StageTable.All.Where(stage => stage.Story != null);

    private static Stage StageOf(string id) => Shipped.Tables.StageTable.FindById(id);

    /// <summary>Section 12 and the correction in docs/DESIGN_ADDON.md: three chapters of ten, with Normal and Hard, 3 goals and 3 crystals each.</summary>
    [Fact]
    public void ThreeChapters()
    {
        Assert.Equal(from hard in new[] { false, true } from chapter in new[] { 1, 2, 3 } from number in Enumerable.Range(1, 10) select (hard, chapter, number),
            Story.Select(s => (s.Story!.HardOf != null, s.Story.Chapter, s.Story.Number)).Order());
        Assert.All(Story, stage =>
        {
            var place = stage.Story!;
            Assert.Equal((place.HardOf == null ? "s" : "h") + $"{place.Chapter}_{place.Number}", stage.Id);
            Assert.Equal(place.HardOf == null ? null : $"s{place.Chapter}_{place.Number}", place.HardOf);
            Assert.Equal([("standing", BonusCount.Falls, 0), ("fast", BonusCount.TimeMs, place.Goals[1].Most), ("three", BonusCount.Units, 3)], place.Goals.Select(g => (g.Id, g.Count, g.Most)));
            Assert.All(place.Goals, goal => Assert.Equal((RewardKind.Currency, "crystals", 1), Assert.Single(goal.Gets) is var gets ? (gets.Kind, gets.Id, gets.Count) : default));
            Assert.InRange(stage.Energy, 5, 12);
        });
        // The last one of a chapter has a boss, and Hard is harder.
        Assert.All(Story.Where(s => s.Story!.Number == 10), s => Assert.NotNull(s.Waves[^1].Enemies[0].Boss));
        Assert.All(Story.Where(s => s.Story!.HardOf != null), s => Assert.True(s.Level > StageOf(s.Story!.HardOf!).Level));
        Assert.All(Story.Where(s => s.Story is { HardOf: null, Number: > 1 } or { HardOf: null, Chapter: > 1 }), s =>
            Assert.True(s.Level >= StageOf(Assert.Single(s.Story!.After)).Level));
    }

    /// <summary>Section 5.2, one row after the other. "Weekly Raid: rank 20 and an awakened unit".</summary>
    [Fact]
    public void WhatOpensWhen()
    {
        Assert.Equal(
        [
            (UnlockFeature.DailyMissions, "s1_3", null, null, null), (UnlockFeature.Shop, "s1_3", null, null, null), (UnlockFeature.EquipmentUpgrade, "s1_5", null, null, null),
            (UnlockFeature.Friends, "s1_10", null, null, null), (UnlockFeature.Coop, "s1_10", null, null, null), (UnlockFeature.GiantBosses, null, 1, null, null),
            (UnlockFeature.Arena, null, null, 10, null), (UnlockFeature.Awakening, null, 2, null, null), (UnlockFeature.Guilds, null, null, 15, null),
            (UnlockFeature.WeeklyRaid, null, null, 20, UnlockUnit.AwakenedUnit), (UnlockFeature.Ascension, null, null, null, UnlockUnit.AscendedUnitAtCap),
        ], Shipped.Story!.Unlocks.Select(row => ((UnlockFeature, string?, int?, int?, UnlockUnit?))(row.Feature, row.Stage, row.Chapter, row.Rank, row.Unit)));
        // R79: it is there and shut, and says why.
        Assert.Equal(UnlockFeature.Ascension, Assert.Single(Shipped.Story!.Unlocks, row => row.Closed != null).Feature);
    }

    /// <summary>The highest rank that an unlock needs may be the last one of the table.</summary>
    [Fact]
    public void TheLastRankIsEnough() => Assert.Empty(new ConfigValidator().Check(Sample.Change(Sample.Shipped, "player_ranks", ranks => EndAt(ranks, 20))));

    /// <summary>Section 5.1: a choice of three, then stage 1-1, grow and wear, then 1-2 and 1-3.</summary>
    [Fact]
    public void FirstSession()
    {
        var session = Shipped.Story!.FirstSession;
        Assert.Equal((["s1_1"], ["s1_2", "s1_3"]), (session.FirstStages, session.LaterStages), new Lists());
        Assert.Equal(["u07", "u08", "u10"], Shipped.Tables.UnitTable.All.Where(unit => unit.Starter).Select(unit => unit.Id)); // ruling R83
        Assert.Equal((11, 10, Tier.Star5), (session.FreeSummon.MultiCount, session.FreeSummon.Redraws, session.FreeSummon.MultiFloor));
    }

    /// <summary>Section 12: gold, XP, items every day, and what a unit needs to grow on the day of its element. All five on the weekend.</summary>
    [Fact]
    public void DailyStages()
    {
        var daily = Shipped.Tables.StageTable.All.Where(stage => stage.Daily != null).ToList();
        Assert.Equal(3 * (3 + 5), daily.Count);
        Assert.Equal(["fire", "water", "earth", "light", "dark", "fire water earth light dark", "fire water earth light dark"],
            Shipped.Story!.Week.All().Select(day => string.Join(" ", day).ToLowerInvariant()));
        // What it is named after is what it gives.
        Assert.All(daily.Where(s => s.Daily!.Element != null), stage =>
        {
            var element = stage.Daily!.Element.ToString()!.ToLowerInvariant();
            Assert.StartsWith($"d_evolve_{element}_", stage.Id);
            var given = stage.Drops.Append(stage.LuckTable!).SelectMany(id => Shipped.Tables.DropTable.FindById(id).Entries).Where(line => line.Reward.Kind == RewardKind.Material).Select(line => line.Reward.Id!);
            Assert.Contains(given, id => id.EndsWith("_" + element, StringComparison.Ordinal));
            Assert.DoesNotContain(given, id => Enum.GetNames<Element>().Any(other => id.EndsWith("_" + other.ToLowerInvariant(), StringComparison.Ordinal) && !id.EndsWith("_" + element, StringComparison.Ordinal)));
        });
    }

    /// <summary>One stage opens the next, in the order of their numbers. A Hard one waits for its whole chapter and for the Hard one before it. Section 11.2: a daily stage costs 10.</summary>
    [Fact]
    public void OneAfterTheOther()
    {
        var normal = Story.Where(s => s.Story!.HardOf == null).OrderBy(s => s.Story!.Chapter).ThenBy(s => s.Story!.Number).ToList();
        var hard = Story.Where(s => s.Story!.HardOf != null).OrderBy(s => s.Story!.Chapter).ThenBy(s => s.Story!.Number).ToList();
        Assert.All(normal.Select((stage, i) => (stage, i)), at => Assert.Equal(at.i == 0 ? [] : [normal[at.i - 1].Id], at.stage.Story!.After));
        Assert.All(hard.Select((stage, i) => (stage, i)), at =>
        {
            string[] waits = [$"s{at.stage.Story!.Chapter}_10", .. at.i == 0 ? Array.Empty<string>() : [hard[at.i - 1].Id]];
            Assert.Equal(waits, at.stage.Story.After);
        });
        Assert.All(Shipped.Tables.StageTable.All.Where(s => s.Daily != null), stage => Assert.Equal(10, stage.Energy));
    }

    /// <summary>
    /// Ours: a win of the story gives one unit half of what it needs to the next level of stages, and 500 gold and 100 for each level of the stage.
    /// A Luck slot rolls half of that. Each tenth stage has the item that comes for sure.
    /// </summary>
    [Fact]
    public void WhatTheStoryGivesFitsTheLevel()
    {
        int[] levels = [.. Story.Select(s => s.Level!.Value).Distinct().Order()];
        Assert.All(Story, stage =>
        {
            var level = stage.Level!.Value;
            var next = levels.FirstOrDefault(l => l > level, level + 5);
            var need = (double)Enumerable.Range(level, next - level).Sum(XpAt);
            var (xp, gold) = (Lines(stage.Drops, Xp), Lines(stage.Drops, Gold));
            Assert.InRange(xp.MaxBy(line => line.ChanceBp).Worth, need / 2 * 0.9, need / 2 * 1.1);
            Assert.InRange(Average(xp), need / 2, need / 2 * 1.3);
            Assert.All(xp, line => Assert.InRange(line.Worth, need / 2 * 0.9, need * 1.1));
            Assert.Equal([(500 + 100 * level, 8_000), (2 * (500 + 100 * level), 2_000)], gold);

            var luck = Shipped.Tables.DropTable.FindById(stage.LuckTable!).Entries;
            Assert.Equal((500 + 100 * level) / 2, Assert.Single(Lines([stage.LuckTable!], Gold)).Worth);
            var usual = stage.Drops.SelectMany(id => Shipped.Tables.DropTable.FindById(id).Entries).Where(line => Xp(line.Reward) > 0).MaxBy(line => line.ChanceBp)!.Reward;
            Assert.Equal((usual.Id, usual.Count / 2), Assert.Single(luck, line => Xp(line.Reward) > 0).Reward is var half ? (half.Id, half.Count) : default);
            Assert.Equal(2 + level / 10, Assert.Single(luck, line => line.Reward.Id == "enhance_small").Reward.Count);
            Assert.True(stage.Story!.Number != 10 || stage.MainItem != null, $"{stage.Id} has no main item");
        });
    }

    /// <summary>Ours: with the same energy a daily stage gives between two and six times what it is for, compared with the story at its level, and the higher one always more. Its Luck slots roll a fifth of it.</summary>
    [Fact]
    public void WhatTheDailyStagesGiveFitsTheLevel()
    {
        string[] levels = ["1", "2", "3"];
        foreach (var (kind, worth, most) in new (string, Func<Reward, int>, double)[] { ("xp", Xp, 3), ("gold", Gold, 6) })
        {
            var each = levels.Select(n =>
            {
                var stage = StageOf($"d_{kind}_{n}");
                var story = Story.First(s => s.Level == stage.Level);
                var (daily, usual) = (Average(Lines(stage.Drops, worth)), Average(Lines(story.Drops, worth)));
                Assert.InRange(daily / usual, 2, most);
                Assert.Equal(Lines(stage.Drops, worth).MaxBy(line => line.ChanceBp).Worth / 5, Assert.Single(Lines([stage.LuckTable!], worth)).Worth);
                Assert.Equal([10_000], stage.Drops.Select(id => Shipped.Tables.DropTable.FindById(id).Entries.Sum(line => line.ChanceBp)).Distinct());
                return daily;
            }).ToList();
            Assert.Equal(each.Order().Distinct(), each);
        }
        foreach (var element in Enum.GetValues<Element>().Where(one => one != Element.Neutral).Select(one => one.ToString().ToLowerInvariant()))
        {
            // As much XP of its element in one item as a fifth of the XP stage, and materials that get better.
            Assert.All(levels, n => Assert.Equal(Lines(StageOf($"d_xp_{n}").Drops, Xp).Min(line => line.Worth) / 5, Assert.Single(Lines(StageOf($"d_evolve_{element}_{n}").Drops, Xp)).Worth));
            Assert.All(levels, n => Assert.InRange(StageOf($"d_evolve_{element}_{n}").Drops.SelectMany(id => Shipped.Tables.DropTable.FindById(id).Entries)
                .Where(line => MaterialOf(line.Reward) is { Kind: MaterialKind.Evolution }).Sum(line => line.Reward.Count * line.ChanceBp / 10_000.0), 3, 6));
        }
        Assert.All(levels, n => Assert.InRange(StageOf($"d_gear_{n}").Drops.SelectMany(id => Shipped.Tables.DropTable.FindById(id).Entries)
            .Where(line => MaterialOf(line.Reward) is { Kind: MaterialKind.Enhance }).Sum(line => line.Reward.Count * line.ChanceBp / 10_000.0), 6, 18));
    }

    private static Material? MaterialOf(Reward reward) => reward is { Kind: RewardKind.Material, Id: { } id } ? Shipped.Tables.MaterialTable.FindById(id) : null;

    private static int Xp(Reward reward) => MaterialOf(reward) is { Kind: MaterialKind.Xp } item ? Shipped.Growth!.Xp.Items.Single(one => one.Id == item.Id).Xp * reward.Count : 0;

    private static int Gold(Reward reward) => reward is { Kind: RewardKind.Currency, Id: "gold" } ? reward.Count : 0;

    private static List<(int Worth, int ChanceBp)> Lines(IEnumerable<string> tables, Func<Reward, int> worth) =>
        [.. tables.SelectMany(id => Shipped.Tables.DropTable.FindById(id).Entries).Select(line => (worth(line.Reward), line.ChanceBp)).Where(line => line.Item1 > 0)];

    private static double Average(List<(int Worth, int ChanceBp)> lines) => lines.Sum(line => line.Worth * (double)line.ChanceBp) / 10_000;

    /// <summary>Section 7.2: from one level to the next.</summary>
    private static int XpAt(int level) => (int)(40 * Math.Pow(level, 1.6) + 1e-9);

    /// <summary>Section 18.4: 13, 16 and 18. Nobody is older than 120, ours.</summary>
    [Fact]
    public void Ages() => Assert.Equal((13, 16, 18, 120), Shipped.Ages is { } ages ? (ages.YoungTeenFrom, ages.OldTeenFrom, ages.AdultFrom, ages.Oldest) : default);

    /// <summary>A Hard stage has the name of its Normal one, and the sentence story.hard around it.</summary>
    [Fact]
    public void EachStageHasAName()
    {
        var (names, text) = (Strings("names.en"), Strings("text.en"));
        var ids = Story.Where(s => s.Story!.HardOf == null).Concat(Shipped.Tables.StageTable.All.Where(s => s.Daily != null)).Select(s => "stage." + s.Id)
            .Concat(Story.Select(s => $"chapter.{s.Story!.Chapter}").Distinct()).ToList();
        Assert.Equal(ids.Order(StringComparer.Ordinal), names.Properties().Select(p => p.Name).Where(name => name.StartsWith("stage.", StringComparison.Ordinal) || name.StartsWith("chapter.", StringComparison.Ordinal)).Order(StringComparer.Ordinal));
        Assert.Equal(ids.Count, ids.Select(id => (string)names[id]!).Distinct().Count());
        Assert.Contains("{stage}", (string?)text["story.hard"]);
        foreach (var (count, sentence, number) in new[] { ("falls", "goal.falls", "{count}"), ("time_ms", "goal.time_ms", "{seconds}"), ("units", "goal.units", "{count}") })
        {
            Assert.Contains(Enum.GetValues<BonusCount>(), value => value.ToString().Equals(count.Replace("_", ""), StringComparison.OrdinalIgnoreCase));
            Assert.Contains(number, (string?)text[sentence]);
        }
        Assert.Equal(3, Enum.GetValues<BonusCount>().Length);

        static JObject Strings(string file) => JObject.Parse(File.ReadAllText(Path.Combine(Sample.Root, "strings", file + ".json")));
    }

    /// <summary>The rows between those of section 6.10: health and attack on its curve, the damage on the straight line between its neighbours.
    /// From 50 on the damage is measured instead (T-147, T-134): BalanceTests.PaceOfTheAwakened holds it.</summary>
    [Fact]
    public void LevelsBetweenThoseOfTheSpec()
    {
        int[] spec = [1, 15, 30, 45, 60, 70, 80, 90];
        var points = Shipped.Combat.Difficulty!.Points;
        Assert.Equal(points.Select(p => p.Level).Order(), points.Select(p => p.Level));
        var ours = points.Where(p => !spec.Contains(p.Level)).ToList();
        Assert.Equal([5, 10, 20, 25, 35, 40, 50, 55, 65], ours.Select(p => p.Level));
        foreach (var point in ours)
        {
            var (below, above) = (points.Last(p => p.Level < point.Level && spec.Contains(p.Level)), points.First(p => p.Level > point.Level && spec.Contains(p.Level)));
            double At(double whole) => whole * (0.15 + 0.85 * (point.Level - 1) / 89);
            Assert.InRange(point.UnitAtk, At(2_900) - 1, At(2_900) + 1);
            Assert.InRange(point.UnitHp, At(6_400) - 1, At(6_400) + 1);
            Assert.Equal(below.Gauge, point.Gauge);
            if (point.Level >= 50) continue;
            var line = below.PartyDamagePerSecond + (double)(above.PartyDamagePerSecond - below.PartyDamagePerSecond) * (point.Level - below.Level) / (above.Level - below.Level);
            Assert.InRange(point.PartyDamagePerSecond, line - 5, line + 5);
        }
    }

    public static TheoryData<string> CaseNames => new(Cases.Keys);

    private static JToken S(JObject root, string id) => root["stages"]!.Single(stage => (string?)stage["id"] == id);

    private static (string, string, string, Action<JObject>) Of(string stage, string reason, Action<JToken> change) => ("stages", stage, reason, root => change(S(root, stage)));

    private static (string, string, string, Action<JObject>) Rule(string id, string reason, Action<JObject> change) => ("stages", id, reason, root => change((JObject)root["rules"]!));

    private static (string, string, string, Action<JObject>) Free(string reason, Action<JObject> change) =>
        Rule("rules.firstSession.freeSummon", reason, rules => change((JObject)rules["firstSession"]!["freeSummon"]!));

    private static JToken Row(JObject rules, string feature) => rules["unlocks"]!.Single(row => (string?)row["feature"] == feature);

    private static void EndAt(JObject ranks, int last)
    {
        var stretches = (JArray)ranks["rules"]!["stretches"]!;
        foreach (var stretch in stretches.Where(one => (int)one["from"]! >= last).ToArray()) stretch.Remove();
        stretches.Last!["to"] = last;
    }

    private static JToken Banner
    {
        get
        {
            var banner = ConfigLoader.Parse(Sample.Full, "banners")["banners"]![0]!.DeepClone();
            banner["id"] = "free_first_summon";
            return banner;
        }
    }

    /// <summary>One thing wrong in the shipped files, and the row and the words that must come.</summary>
    private static readonly Dictionary<string, (string File, string Id, string Reason, Action<JObject> Change)> Cases = new()
    {
        ["of the story and daily"] = Of("s1_2", "is of the story and a daily stage", s => s["daily"] = new JObject()),
        ["of the story and of an event"] = ("events", "s1_2", "and of the event ev_x", r => r["events"] = JArray.Parse("""[{ "id": "ev_x", "closed": "a test", "stages": [{ "stage": "s1_2" }] }]""")),
        ["daily and of a raid"] = ("raids", "d_xp_1", "and of the raid ra_x", r => r["raids"] = JArray.Parse("""[{ "id": "ra_x", "stage": "d_xp_1" }]""")),
        ["a story without rules"] = ("stages", "rules", "is missing, but there are stages of the story", r => r.Remove("rules")),
        ["rules without a story"] = ("stages", "rules", "has nothing to open", r => { foreach (var stage in r["stages"]!) ((JObject)stage).Remove("story"); }
        ),
        ["a story without ages"] = ("regions", "ages", "Without it nobody can answer the age question", r => r.Remove("ages")),
        ["younger than the law"] = ("regions", "ages", "are below 13, 16 and 18", r => r["ages"]!["youngTeenFrom"] = 12),
        ["bands that do not rise"] = ("regions", "ages", "do not rise from band to band", r => r["ages"]!["oldTeenFrom"] = 18),
        ["the youngest as old as the next"] = ("regions", "ages", "do not rise from band to band", r => r["ages"]!["youngTeenFrom"] = 16),
        ["nobody is grown up"] = ("regions", "ages", "do not rise from band to band", r => r["ages"]!["oldest"] = 18),
        ["the same place twice"] = Of("s1_5", "is one more stage 1-4", s => s["story"]!["number"] = 4),
        ["a hole in a chapter"] = Of("s1_10", "is number 11 of chapter 1, but there is a hole before it", s => s["story"]!["number"] = 11),
        ["a hole between chapters"] = ("stages", "s3_1", "is in chapter 4, but the story has 3 chapters", r => { foreach (var stage in r["stages"]!.Where(s => (int?)s["story"]?["chapter"] == 3)) stage["story"]!["chapter"] = 4; }
        ),
        ["after a stage that is not there"] = Of("s1_2", "s9_9", s => s["story"]!["after"] = new JArray("s9_9")),
        ["Normal after Hard"] = Of("s2_1", "waits for the Hard stage h1_1", s => s["story"]!["after"] = new JArray("s1_10", "h1_1")),
        ["Hard of nothing"] = Of("h1_2", "hardOf", s => s["story"]!["hardOf"] = "s9_9"),
        ["Hard of a Hard one"] = Of("h1_2", "which is a Hard one itself", s => s["story"]!["hardOf"] = "h1_1"),
        ["Hard of another number"] = Of("h1_2", "has another chapter or number", s => s["story"]!["hardOf"] = "s1_3"),
        ["Hard of another chapter"] = Of("h1_2", "has another chapter or number", s => s["story"]!["hardOf"] = "s2_2"),
        ["Hard before its Normal"] = Of("h1_2", "opens without its Normal stage s1_2", s => s["story"]!["after"] = new JArray("s1_1")),
        ["two goals with one id"] = Of("s1_1", "has 2 goals with the id standing", s => s["story"]!["goals"]![1]!["id"] = "standing"),
        ["a goal for nobody"] = Of("s1_1", "nobody can meet the goal three", s => s["story"]!["goals"]![2]!["most"] = 0),
        ["a goal for everybody"] = Of("s1_1", "everybody meets the goal three", s => s["story"]!["goals"]![2]!["most"] = 4),
        ["a goal that gives what is not there"] = Of("s1_1", "rubies", s => s["story"]!["goals"]![0]!["gets"]![0]!["id"] = "rubies"),
        ["a first win that gives what is not there"] = Of("s1_5", "rubies", s => s["story"]!["first"]![0]!["id"] = "rubies"),
        ["a time goal for nobody"] = Of("s1_1", "nobody can meet the goal fast", s => s["story"]!["goals"]![1]!["most"] = 0),
        ["after itself twice"] = Of("s1_3", "names \"s1_2\" 2 times", s => s["story"]!["after"] = new JArray("s1_2", "s1_2")),
        ["another order than the numbers"] = ("stages", "s1_7", "waits for s1_8, which comes after it in the story", r =>
        {
            foreach (var (stage, after) in new[] { ("s1_7", "s1_8"), ("s1_8", "s1_6"), ("s1_9", "s1_7") }) S(r, stage)["story"]!["after"] = new JArray(after);
        }
        ),
        ["another order than the chapters"] = ("stages", "h1_1", "waits for h2_10, which comes after it in the story", r => (S(r, "h1_1")["story"]!["after"], S(r, "h2_1")["story"]!["after"]) = (new JArray("s1_10", "h2_10"), new JArray("s2_10"))),
        ["a circle"] = Of("s1_1", "nobody can reach it", s => s["story"]!["after"] = new JArray("s1_2")),
        ["a feature without a row"] = Rule("rules.unlocks", "has 0 rows for Shop", r => r["unlocks"]!.Single(row => (string?)row["feature"] == "shop").Remove()),
        ["a feature with two rows"] = Rule("rules.unlocks", "has 2 rows for Arena", r => ((JArray)r["unlocks"]!).Add(JObject.Parse("""{ "feature": "arena", "rank": 9 }"""))),
        ["a feature that needs nothing"] = Rule("rules.unlocks", "Arena needs nothing", r => ((JObject)r["unlocks"]!.Single(row => (string?)row["feature"] == "arena")).Remove("rank")),
        ["a feature after no stage"] = Rule("rules.unlocks", "Shop: the stage of the story", r => r["unlocks"]!.Single(row => (string?)row["feature"] == "shop")["stage"] = "d_xp_1"),
        ["a feature after no chapter"] = Rule("rules.unlocks", "the story has no chapter 4", r => r["unlocks"]!.Single(row => (string?)row["feature"] == "awakening")["chapter"] = 4),
        ["a feature after the last rank"] = ("player_ranks", "rules.unlocks", "WeeklyRaid never opens: it needs rank 20, and player_ranks.json ends at rank 19", r => EndAt(r, 19)),
        ["a feature for a unit that nobody can have"] = ("growth", "rules.unlocks", "WeeklyRaid never opens: no unit of the config gets so far", r => r["rules"]!["types"]!.Single(line => (string?)line["type"] == "awakened")["last"] = "star5"),
        ["ascension open, and nobody can have it"] = Rule("rules.unlocks", "Ascension never opens: no unit of the config gets so far", r => ((JObject)Row(r, "ascension")).Remove("closed")),
        ["friends that are closed only on paper"] = Rule("rules.unlocks", "Friends has to name a stage and nothing else", r => Row(r, "friends")["closed"] = "why"),
        ["another feature that is closed"] = Rule("rules.unlocks", "Arena may not be closed, only Ascension", r => Row(r, "arena")["closed"] = "why"),
        ["closed without a reason"] = Rule("rules.unlocks[10].closed", "", r => Row(r, "ascension")["closed"] = "") with { Item2 = "-" },
        ["a feature that waits for itself"] = Rule("rules.unlocks", "Awakening never opens: it needs an awakened unit, and nobody can awaken one before it", r => Row(r, "awakening").Replace(JObject.Parse("""{ "feature": "awakening", "unit": "awakened_unit" }"""))),
        ["friends without a stage"] = Rule("rules.unlocks", "Friends has to name a stage and nothing else", r => Row(r, "friends").Replace(JObject.Parse("""{ "feature": "friends", "chapter": 1 }"""))),
        ["friends with a stage and a rank"] = Rule("rules.unlocks", "Friends has to name a stage and nothing else", r => Row(r, "friends")["rank"] = 2),
        ["a first stage that is closed"] = Rule("rules.firstSession", "s1_3 is not open when it is its turn", r => r["firstSession"]!["laterStages"] = new JArray("s1_3")),
        ["a first stage of nowhere"] = Rule("rules.firstSession", "d_xp_1", r => r["firstSession"]!["laterStages"] = new JArray("d_xp_1")),
        ["a first stage twice"] = Rule("rules.firstSession", "names s1_1 twice", r => r["firstSession"]!["laterStages"] = new JArray("s1_1")),
        ["no choice"] = ("units", "rules.firstSession", "a choice needs two", r => { foreach (var unit in r["units"]!.Where(u => (string?)u["id"] != "u07")) ((JObject)unit).Remove("starter"); }
        ),
        ["nothing to grow with"] = Of("s1_1", "", s => ((JArray)s["drops"]!).RemoveAt(0)) with { Item2 = "rules.firstSession", Item3 = "gives an XP item for sure" },
        ["perhaps nothing to grow with"] = ("drops", "rules.firstSession", "gives an XP item for sure", r => r["drops"]!.Single(d => (string?)d["id"] == "dr_l01_xp")["entries"]![2]!["reward"]!["id"] = "enhance_small"),
        ["nothing to wear"] = ("units", "rules.firstSession", "what the starter u10 can wear", r => r["units"]!.Single(u => (string?)u["id"] == "u10")["slots"]![0]!["start"] = 1),
        ["odds of the free draw"] = Free("rates add up to 9999", r => r["ratesBp"]!["star5"] = 9_999),
        ["more than all of the free draw"] = Free("rates add up to 10001", r => r["ratesBp"]!["star3"] = 1),
        ["one draw that is called many"] = Free("rules.firstSession.freeSummon.multiCount", r => r["multiCount"] = 1) with { Item2 = "-" },
        ["a promise nobody can keep"] = Free("promises Star5, which has no chance", r => r["ratesBp"] = JObject.Parse("""{ "ascended": 0, "star5": 0, "star4": 10000, "star3": 0 }""")),
        ["a free unit of nowhere"] = Free("u99", r => ((JArray)r["pool"]!).Add("u99")),
        ["a banner with the id of the free draw"] = ("banners", "rules.firstSession.freeSummon", "has the id of the banner free_first_summon", r => ((JArray)r["banners"]!).Add(Banner)),
        ["a free unit twice"] = Free("u04", r => ((JArray)r["pool"]!).Add("u04")),
        ["a free unit without a chance"] = Free("is in the pool, but Star5 has no chance", r => r["ratesBp"] = JObject.Parse("""{ "ascended": 0, "star5": 0, "star4": 10000, "star3": 0 }""")),
        ["a chance without a unit"] = Free("Star4 has a chance of 100, but no unit in the pool", r => r["ratesBp"] = JObject.Parse("""{ "ascended": 0, "star5": 9900, "star4": 100, "star3": 0 }""")),
        ["an element without a day"] = ("stages", "d_evolve_fire_1", "no day of rules.week has Fire", r => { foreach (var day in r["rules"]!["week"]!) foreach (var fire in day.First!.Where(e => (string?)e == "fire").ToList()) fire.Remove(); }
        ),
        ["a day of an element without a stage"] = ("stages", "rules.week", "has Earth, but no daily stage does", r => { foreach (var stage in r["stages"]!.Where(s => (string?)s["daily"]?["element"] == "earth").ToList()) stage.Remove(); }
        ),
        ["a day with nothing"] = ("stages", "rules.week", "has a day without any open stage", r =>
        {
            foreach (var stage in r["stages"]!.Where(s => s["daily"] is JObject { HasValues: false }).ToList()) stage.Remove();
            r["rules"]!["week"]!["monday"] = new JArray();
        }
        ),
        ["a Luck table of nowhere"] = Of("s1_1", "dr_none", s => s["luckTable"] = "dr_none"),
        ["drops without a Luck table"] = Of("s1_1", "has drops, but no luckTable", s => ((JObject)s).Remove("luckTable")),
        ["a Luck table without drops"] = Of("s1_1", "but no drops", s => s["drops"] = new JArray()),
        ["a main item that never drops"] = Of("s1_10", "is on 0 lines of its drops", s => s["mainItem"] = "eq_yoke_hammer"),
        ["a main item on two lines"] = Of("s1_10", "is on 2 lines of its drops", s => ((JArray)s["drops"]!).Add(s["drops"]!.Last!)),
    };

    [Theory]
    [MemberData(nameof(CaseNames))]
    public void IsRefused(string name)
    {
        var (file, id, reason, change) = Cases[name];
        var problems = new ConfigValidator().Check(Sample.Change(Sample.Shipped, file, change));
        Assert.True(problems.Any(p => p.Id == id && p.Reason.Contains(reason)), $"expected {id}: ...{reason}..., got:\n" + string.Join("\n", problems));
    }

    /// <summary>A version from before the story. The server runs with it, and the story is closed.</summary>
    [Fact]
    public void AVersionWithoutAStoryLoads()
    {
        Assert.Null(ConfigLoader.Load(Sample.Full).Story);
        Assert.Null(ConfigLoader.Load(Sample.Full).Ages);
        Assert.Empty(new ConfigValidator().Check(Sample.Full));
    }

    private sealed class Lists : IEqualityComparer<(IReadOnlyList<string>, IReadOnlyList<string>)>
    {
        public bool Equals((IReadOnlyList<string>, IReadOnlyList<string>) x, (IReadOnlyList<string>, IReadOnlyList<string>) y) => x.Item1.SequenceEqual(y.Item1) && x.Item2.SequenceEqual(y.Item2);

        public int GetHashCode((IReadOnlyList<string>, IReadOnlyList<string>) lists) => lists.Item1.Count;
    }
}
