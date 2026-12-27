using Game.Config.Validator;
using Newtonsoft.Json.Linq;

namespace Game.Config.Tests;

/// <summary>arena.json: the shipped rows, and one sentence for each mistake.</summary>
public class ArenaConfigTests
{
    private static readonly ArenaContent Shipped = ConfigLoader.Load(Sample.Shipped).Arena!;

    private static List<ConfigProblem> Check(ConfigFiles files) => [.. new ConfigValidator().Check(files)];

    private static readonly Dictionary<string, (string Id, string Reason, Action<JObject> Change)> Cases = new()
    {
        ["a team larger than in a battle"] = ("rules", "teamSize 5 is more than the 4 units", r => r["rules"]!["teamSize"] = 5),
        ["no time to send a fight"] = ("rules", "fightMs 779999: a fight can last 600000 and needs 180000 more", r => r["rules"]!["fightMs"] = 779_999),
        ["a rating that cannot fall"] = ("rules", "startRating 1500 is not above lowestRating 1500", r => r["rules"]!["lowestRating"] = 1_500),
        ["a season shorter than a month"] = ("-", "mostIdleDays: number too small", r => r["rules"]!["mostIdleDays"] = 30),
        ["no power"] = ("rules", "power: no stat counts", r => r["rules"]!["power"] = JObject.Parse("""{ "hpBp": 0, "atkBp": 0, "defBp": 0 }""")),
        ["a win for nothing we know"] = ("wins.fighter", "currency \"golb\", which does not exist", r => r["wins"]!["fighter"]![0]!["id"] = "golb"),
        ["a rank that gives one thing twice"] = ("ranks.h.first", "names \"arena_medal\" 2 times", r => ((JArray)r["ranks"]![0]!["first"]!).Add(r["ranks"]![0]!["first"]![0]!.DeepClone())),
        ["a place that gives what nobody knows"] = ("places", "material \"golb\", which does not exist", r => r["places"]![4]!["gives"] = JArray.Parse("""[{ "kind": "material", "id": "golb", "count": 1 }]""")),
        ["easy wins that give more"] = ("wins", "a win that is too easy gives more \"arena_medal\" than one of beginner", r => r["wins"]!["weak"] = JArray.Parse("""[{ "kind": "currency", "id": "arena_medal", "count": 5 }]""")),
        ["no ranks"] = ("-", "ranks: ", r => r["ranks"] = new JArray()),
        ["ranks upside down"] = ("g", "asks for 3 badges, less than the 4 of the rank before it", r => (r["ranks"]![0]!["badges"], r["ranks"]![1]!["badges"]) = (4, 3)),
        ["a rank that gives less than the one before it"] = ("g", "gives less \"arena_medal\" than the rank before it", r => r["ranks"]![1]!["season"]![0]!["count"] = 99),
        ["a rank that gives less for reaching it"] = ("g", "gives less \"arena_medal\" than the rank before it", r => r["ranks"]![1]!["first"]![0]!["count"] = 49),
        ["a rank twice"] = ("h", "stands 2 times in \"ranks\"", r => r["ranks"]![1]!["id"] = "h"),
        ["a better place after a worse one"] = ("places", "the line after place 10 is not for a worse place", r => r["places"]![2]!["upTo"] = 9),
        ["a place for a better rating after a worse one"] = ("places", "the line after place 1 is not for a worse place", r => r["places"]![1]!["minRating"] = 2_001),
        ["places that leave somebody out"] = ("places", "the last line is not for everybody who is left", r => ((JArray)r["places"]!).Last!.Remove()),
        ["a last place that wants a rating"] = ("places", "the last line is not for everybody who is left", r => r["places"]![4]!["minRating"] = 1_001),
        ["no places"] = ("places", "the last line is not for everybody who is left", r => r["places"] = new JArray()),
        ["tries without end"] = ("-", "tryRegenMs: number too small", r => r["rules"]!["tryRegenMs"] = 299_999),
        ["equals that are not equal"] = ("expected", "the first line is not 5000 for equals", r => r["expected"]![0]!["winsBp"] = 5_001),
        ["a better one who wins less"] = ("expected", "the line from 11 is not above the one before it", r => r["expected"]![2]!["winsBp"] = 5_100),
        ["too few house teams"] = ("house", "4 teams cannot fill a list of 5", r => r["house"] = new JArray(r["house"]!.Take(4))),
        ["a house team twice"] = ("house_01", "stands 2 times in \"house\"", r => r["house"]![1]!["id"] = "house_01"),
        ["a unit twice"] = ("house_01", "names \"u01\" 2 times", r => r["house"]![0]!["units"]![1]!["unit"] = "u01"),
        ["a unit that nobody knows"] = ("house_01", "unit \"u99\", which does not exist", r => r["house"]![0]!["units"]![1]!["unit"] = "u99"),
        ["a tier below the pulled one"] = ("house_01", "u01 is never Star4", r => r["house"]![0]!["units"]![0]!["tier"] = "star4"),
        ["a level above the cap"] = ("house_01", "u01 has level 71 and 0 breaks, but Star5 ends at 70 and 5", r => r["house"]![0]!["units"]![0]!["level"] = 71),
        ["a team too big"] = ("house_01", "has 5 units, more than teamSize 4", r => ((JArray)r["house"]![0]!["units"]!).Add(new JObject { ["unit"] = "u06", ["tier"] = "star5", ["level"] = 5, ["breaks"] = 0, ["items"] = JArray.Parse("[null, null, null]") })),
        ["breaks above the cap"] = ("house_21", "u01 has level 120 and 8 breaks, but Ascended ends at 120 and 7", r => r["house"]![20]!["units"]![0]!["breaks"] = 8),
        ["a slot too few"] = ("house_21", "u01 has 3 slots, not 2", r => r["house"]![20]!["units"]![0]!["items"]![2]!.Remove()),
        ["an item that nobody knows"] = ("house_21", "equipment \"eq_no\", which does not exist", r => r["house"]![20]!["units"]![0]!["items"]![0]!["id"] = "eq_no"),
        ["an item in a wrong slot"] = ("house_21", "u01 cannot wear \"eq_storm_glass\" there", r => r["house"]![20]!["units"]![0]!["items"]![0]!["id"] = "eq_storm_glass"),
        ["an item twice"] = ("house_21", "names \"eq_tuning_fork\" 2 times", r => r["house"]![20]!["units"]![0]!["items"]![2]!["id"] = "eq_tuning_fork"),
        ["an item with too many breaks"] = ("house_21", "\"eq_clapper_spear\" cannot have level 10 and 11 breaks", r => r["house"]![20]!["units"]![0]!["items"]![0]!["breaks"] = 11),
        ["an item above its last level"] = ("house_21", "\"eq_clapper_spear\" cannot have level 11 and 10 breaks", r => r["house"]![20]!["units"]![0]!["items"]![0]!["level"] = 11),
    };

    public static IEnumerable<object[]> Names => Cases.Keys.Select(name => new object[] { name });

    [Theory]
    [MemberData(nameof(Names))]
    public void EachMistakeIsNamed(string name)
    {
        var (id, reason, change) = Cases[name];
        var problems = Check(Sample.Change(Sample.Shipped, "arena", change));
        Assert.True(problems.Exists(p => p.File == "arena" && p.Id == id && p.Reason.Contains(reason, StringComparison.Ordinal)), string.Join("\n", problems));
    }

    [Fact]
    public void ThereIsARankThatOpensIt()
    {
        Assert.Contains(Check(Unlocks(row => row.Remove())), IsNamed);
        // Open after a stage is not enough: the server asks for a rank.
        Assert.Contains(Check(Unlocks(row => row.Replace(JObject.Parse("""{ "feature": "arena", "stage": "s1_3" }""")))), IsNamed);

        static ConfigFiles Unlocks(Action<JToken> change) => Sample.Change(Sample.Shipped, "stages", r => change(r["rules"]!["unlocks"]!.Single(row => (string?)row["feature"] == "arena")));

        static bool IsNamed(ConfigProblem p) => p.File == "arena" && p.Reason.Contains("from which rank", StringComparison.Ordinal);
    }

    /// <summary>The gap itself is named, and the teams that wear such an item do not stop the check.</summary>
    [Fact]
    public void ALineTooFewForTheStarsOfAnItemIsNamed()
    {
        foreach (var gone in Enumerable.Range(0, ConfigLoader.Load(Sample.Shipped).Equipment!.Stars.Count))
            Assert.Contains(Check(Sample.Change(Sample.Shipped, "equipment", r => r["rules"]!["stars"]![gone]!.Remove())), p => p.File == "equipment");
    }

    /// <summary>What a unit can be stands in units.json, and a house team has no more than a player could have.</summary>
    [Fact]
    public void AHouseTeamIsWhatAPlayerCouldHave()
    {
        Named("house_21", "u01 is never Ascended", unit => { unit["tier"] = "awakened"; unit.Remove("superArts"); });
        Named("house_21", "u01 cannot wear \"eq_clapper_spear\" there", unit => (unit["slots"]![0]!["start"], unit["slots"]![0]!["max"]) = (4, 4));

        static void Named(string team, string reason, Action<JObject> change)
        {
            var problems = Check(Sample.Change(Sample.Shipped, "units", r => change(r["units"]!.OfType<JObject>().Single(unit => (string?)unit["id"] == "u01"))));
            Assert.True(problems.Exists(p => p.File == "arena" && p.Id == team && p.Reason.Contains(reason, StringComparison.Ordinal)), string.Join("\n", problems));
        }
    }

    /// <summary>12.1 of the spec. The table is the one of FIDE (handbook.fide.com/chapter/B022024, 8.1.2). The others are ours: config/README.md.</summary>
    [Fact]
    public void ArenaNumbers()
    {
        var rules = Shipped.Rules;
        // 2.5% damage and not the 60% beside the 40 to 90 seconds of 12.1: ruling R63, held by ShippedArenaTests of the server.
        Assert.Equal((4, 5, 30 * 60_000, 10, 250, 8_000), (rules.TeamSize, rules.StoredTries, rules.TryRegenMs, rules.BeginnerWins, rules.DamageBp, rules.HealingBp));
        Assert.Equal(["h", "g", "f", "e", "d", "c", "b", "a", "s", "ss"], Shipped.Ranks.Select(rank => rank.Id));
        Assert.Equal((51, 26, 5_400, 736, 10_000), (Shipped.Expected.Count, Shipped.Expected[4].From, Shipped.Expected[4].WinsBp, Shipped.Expected[^1].From, Shipped.Expected[^1].WinsBp));
        Assert.Empty(Shipped.Wins.Weak);
    }

    /// <summary>11.3: about 20 crystals a month. Better places never give less.</summary>
    [Fact]
    public void TwentyCrystalsAMonth()
    {
        int[] seasons = [.. Shipped.Ranks.Select(rank => rank.Season).Concat(Shipped.Places.Reverse().Select(place => place.Gives)).Select(gives => gives.Single(good => good.Id == "crystals").Count)];
        Assert.Equal(seasons.Order(), seasons);
        Assert.InRange(seasons.Average(), 18, 22);
        Assert.InRange(seasons[^1], 20, 30);
    }

    /// <summary>The app calls a fight of the Arena so, where every other one has the id of its stage.</summary>
    [Fact]
    public void NoStageIsCalledArena()
    {
        var problems = Check(Sample.Change(Sample.Shipped, "stages", r => r["stages"]!.Last!.AddAfterSelf(Named(r["stages"]!.Last!))));
        Assert.Contains(problems, p => p.File == "stages" && p.Id == "arena" && p.Reason.Contains("no stage can have this id", StringComparison.Ordinal));
        Assert.DoesNotContain(Check(Sample.Shipped), p => p.Id == "arena");

        static JToken Named(JToken stage)
        {
            var copy = stage.DeepClone();
            copy["id"] = "arena";
            return copy;
        }
    }

    [Fact]
    public void AnOldVersionIsRead() => Assert.Null(ConfigLoader.Load(Sample.Shipped.With("arena", """{ "ranks": [] }""")).Arena);
}
