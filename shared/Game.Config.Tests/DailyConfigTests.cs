using Game.Config.Validator;
using Newtonsoft.Json.Linq;

namespace Game.Config.Tests;

/// <summary>energy.json and missions.json: what the shipped rows say, and one sentence for each mistake.</summary>
public class DailyConfigTests
{
    private static readonly GameConfig Shipped = ConfigLoader.Load(Sample.Shipped);

    private static List<ConfigProblem> Check(ConfigFiles files) => [.. new ConfigValidator().Check(files)];

    private static readonly Dictionary<string, (string File, string Id, string Reason, Action<JObject> Change)> Cases = new()
    {
        ["a cap that falls"] = ("energy", "rules", "highestCap 59 is below capAtRankOne 60", r => r["rules"]!["highestCap"] = 59),
        ["a refill for nothing we know"] = ("energy", "rules.refillPrice", "currency \"shell\", which does not exist", r => r["rules"]!["refillPrice"]![0]!["id"] = "shell"),
        ["a price twice"] = ("energy", "rules.refillPrice", "names \"crystals\" 2 times", r => ((JArray)r["rules"]!["refillPrice"]!).Add(r["rules"]!["refillPrice"]![0]!.DeepClone())),
        ["an energy number too few"] = ("energy", "-", "capPerRank: is missing", r => ((JObject)r["rules"]!).Remove("capPerRank")),
        ["a login reward that nobody knows"] = ("missions", "week", "currency \"golb\", which does not exist", r => r["loginTracks"]![1]!["days"]![3]![0]!["id"] = "golb"),
        ["a mission reward that nobody knows"] = ("missions", "day_login", "currency \"golb\", which does not exist", r => Of(r, "day_login")["rewards"]![0]!["id"] = "golb"),
        ["too much equipment"] = ("missions", "day_login", "gives more than 5 pieces of equipment at once", r => Of(r, "day_login")["rewards"] = JArray.Parse("""[{ "kind": "equipment", "id": "eq_clapper_spear", "count": 6 }]""")),
        ["a unit as a reward"] = ("missions", "day_login", "is not one of the allowed values (is \"unit\")", r => Of(r, "day_login")["rewards"]![0]!["kind"] = "unit"),
        ["logins that end one day"] = ("missions", "loginTracks", "no track repeats, so one day a login gives nothing", r => r["loginTracks"]![1]!["repeats"] = false),
        ["a login track twice"] = ("missions", "week", "stands 2 times", r => r["loginTracks"]![0]!["id"] = "week"),
        ["a mission twice"] = ("missions", "day_login", "stands 2 times", r => Of(r, "day_stages")["id"] = "day_login"),
        ["a mission without a goal"] = ("missions", "day_login", "needs period, counts and goal, or members", r => Of(r, "day_login").Remove("goal")),
        ["two logins in one day"] = ("missions", "day_login", "wants 2 logins, and a day has 1", r => Of(r, "day_login")["goal"] = 2),
        ["eight logins in one week"] = ("missions", "week_login", "wants 8 logins, and a week has 7", r => Of(r, "week_login")["goal"] = 8),
        ["a mission that gives one thing twice"] = ("missions", "day_login", "names \"gold\" 2 times", r => Twice(Of(r, "day_login")["rewards"]!)),
        ["a login that gives one thing twice"] = ("missions", "week", "names \"crystals\" 2 times", r => Twice(r["loginTracks"]![1]!["days"]![3]!)),
        ["a mission without a period"] = ("missions", "day_login", "needs period, counts and goal, or members", r => Of(r, "day_login").Remove("period")),
        ["a mission that counts nothing"] = ("missions", "day_login", "needs period, counts and goal, or members", r => Of(r, "day_login").Remove("counts")),
        ["a kind that nobody reports"] = ("missions", "day_login", "is not one of the allowed values (is \"slept\")", r => Of(r, "day_login")["counts"] = "slept"),
        ["a list with a goal"] = ("missions", "day_login", "has members, so it can have no period, counts or goal", r => Of(r, "day_login")["members"] = new JArray("first_stages")),
        ["a daily member"] = ("missions", "all", "the member \"day_login\" is not a mission with the period once", r => List(r, "first_stages", "day_login")),
        ["a member that is not there"] = ("missions", "all", "the member \"nope\" is not a mission with the period once", r => List(r, "first_stages", "nope")),
        ["a list in itself"] = ("missions", "all", "the member \"all\" is not a mission with the period once", r => List(r, "first_stages", "all")),
        ["a member twice"] = ("missions", "all", "names \"first_stages\" 2 times", r => List(r, "first_stages", "first_stages")),
        ["a list of retired ones"] = ("missions", "all", "all of its members are retired", r => { List(r, "first_stages"); Of(r, "first_stages")["retired"] = true; }
        ),
        ["claimable for ever"] = ("missions", "-", "claimableAfter: number too big", r => r["rules"]!["claimableAfter"] = 5),
        ["a day of 25 hours"] = ("missions", "-", "dayStartsAtUtcHour: number too big", r => r["rules"]!["dayStartsAtUtcHour"] = 24),
        ["no missions file worth the name"] = ("missions", "-", "rules: is missing", r => r.Remove("rules")),
    };

    public static IEnumerable<object[]> Names => Cases.Keys.Select(name => new object[] { name });

    [Theory]
    [MemberData(nameof(Names))]
    public void EachMistakeIsNamed(string name)
    {
        var (file, id, reason, change) = Cases[name];
        var problems = Check(Sample.Change(Sample.Shipped, file, change));
        Assert.True(problems.Exists(p => p.File == file && p.Id.StartsWith(id, StringComparison.Ordinal) && p.Reason.Contains(reason, StringComparison.Ordinal)), string.Join("\n", problems));
    }

    [Fact]
    public void AListOfMissionsIsFine() => Assert.Empty(Check(Sample.Change(Sample.Shipped, "missions", r => List(r, "first_stages", "first_summon"))));

    /// <summary>Retired missions give nothing new, so they are no source.</summary>
    [Fact]
    public void WhereGoodsComeFrom()
    {
        const string Nobody = "nobody can earn it";
        var with = Sample.Shipped.With("shop", Sample.Change(Sample.Shipped, "shop", r => ((JArray)r["currencies"]!).Add(JObject.Parse("""{ "id": "badge", "kind": "event", "unspendable": "a test" }"""))).Text("shop")!);
        Assert.Contains(Check(with), p => p.Id == "badge" && p.Reason.StartsWith(Nobody, StringComparison.Ordinal));
        Assert.DoesNotContain(Check(Sample.Change(with, "missions", r => Of(r, "day_login")["rewards"]![0]!["id"] = "badge")), p => p.Id == "badge");
        Assert.DoesNotContain(Check(Sample.Change(with, "missions", r => r["loginTracks"]![0]!["days"]![0]![0]!["id"] = "badge")), p => p.Id == "badge");
        Assert.Contains(Check(Sample.Change(with, "missions", r => (Of(r, "day_login")["rewards"]![0]!["id"], Of(r, "day_login")["retired"]) = ("badge", true))), p => p.Id == "badge");
    }

    /// <summary>Spec 5.3, 11.2, 11.3 and 23, written down here once more. The goals and the gold are ours: config/README.md.</summary>
    [Fact]
    public void DailyNumbers()
    {
        var energy = Shipped.Energy;
        Assert.Equal((180_000, 60, 1, 160, 60, 3, 7), (energy.RegenMs, energy.CapAtRankOne, energy.CapPerRank, energy.HighestCap, energy.RefillPoints, energy.RefillsPerDay, energy.FreeStoryDays));
        Assert.Equal((RewardKind.Currency, "crystals", 3), energy.RefillPrice.Select(cost => (cost.Kind, cost.Id, cost.Count)).Single());
        var daily = Shipped.Daily!;
        Assert.Equal((4, WeekDay.Monday, 1), (daily.Rules.DayStartsAtUtcHour, daily.Rules.WeekStartsOn, daily.Rules.ClaimableAfter));
        // 11.3: about 30 a month for daily missions, 34 for logins and 21 for weekly missions. 21 more for logins stand in for the 25 of new story and
        // mail, 5 on day 7 of the week. When those exist, day 7 goes back to 2 crystals and the 55 here to 34 (T-095).
        long logins = Crystals(daily.LoginTracks.Single(track => track.Repeats).Days.SelectMany(day => day));
        long Missions(MissionTime period) => Crystals(daily.Missions.Where(mission => mission.Period == period && !mission.Retired).SelectMany(mission => mission.Rewards));
        Assert.Equal((30, 55, 21), (Missions(MissionTime.Daily) * 30, logins * 30 / 7, Missions(MissionTime.Weekly) * 30 / 7));
        Assert.Equal(30, Crystals(daily.LoginTracks.Single(track => !track.Repeats).Days[6]));
        // Once for a new account, in the second and fourth week: they bring its first month to the 600 of 11.3.
        Assert.Equal([(14, 30L), (28, 30L)], daily.Missions.Where(mission => mission.Period == MissionTime.Once && Crystals(mission.Rewards) > 0).Select(mission => (mission.Goal, Crystals(mission.Rewards))));

        static long Crystals(IEnumerable<Reward> rewards) => rewards.Where(reward => reward.Id == "crystals").Sum(reward => (long)reward.Count);
    }

    /// <summary>As many days as there are, and once in all is never too many.</summary>
    [Fact]
    public void AsManyLoginsAsThereAreDaysAreFine() => Assert.Empty(Check(Sample.Change(Sample.Shipped, "missions", r => (Of(r, "week_login")["goal"], Of(r, "first_return")["goal"]) = (7, 30))));

    private static void Twice(JToken goods) => ((JArray)goods).Add(goods[0]!.DeepClone());

    private static JObject Of(JObject root, string id) => root["missions"]!.OfType<JObject>().First(row => (string?)row["id"] == id);

    private static void List(JObject root, params string[] members) =>
        ((JArray)root["missions"]!).Add(new JObject { ["id"] = "all", ["members"] = new JArray(members), ["rewards"] = JArray.Parse("""[{ "kind": "currency", "id": "gold", "count": 1 }]""") });
}
