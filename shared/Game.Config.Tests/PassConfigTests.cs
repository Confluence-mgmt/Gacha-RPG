using Game.Config.Validator;
using Newtonsoft.Json.Linq;

namespace Game.Config.Tests;

/// <summary>pass.json (T-231): one sentence for each mistake, and the promises about money.</summary>
public class PassConfigTests
{
    private static readonly GameConfig Shipped = ConfigLoader.Load(Sample.Shipped);

    private static readonly Dictionary<string, (string Id, string Reason, Action<JObject> Change)> Cases = new()
    {
        ["over before it begins"] = ("pass_01", "is not after", r => r["seasons"]![0]!["endsAt"] = "2027-01-03T04:00:00Z"),
        ["no day"] = ("pass_01", "is no date", r => r["seasons"]![0]!["endsAt"] = "2027-02-30T04:00:00Z"),
        ["two at one time"] = ("pass_02", "before the season above it is over", r => r["seasons"]![1]!["startsAt"] = "2027-01-31T04:00:00Z"),
        ["in the middle of a day"] = ("pass_04", "a day of the game begins at 4:00", r => r["seasons"]![3]!["endsAt"] = "2027-04-26T12:00:00Z"),
        ["one id twice"] = ("pass_01", "stands 2 times", r => r["seasons"]![1]!["id"] = "pass_01"),
        ["too far for whoever misses a day"] = ("pass_01", "the last step needs 810 points", r => r["rules"]!["pointsPerStep"] = 27),
        ["nobody gets points"] = ("pass_01", "of the 320", r => r["rules"]!["pointsPerMission"]!["daily"] = 0),
        ["too many crystals"] = ("pass_01", "gives 19 free crystals in 28 days", r => r["steps"]![29]!["free"]!["count"] = 14),
        ["crystals for money"] = ("step 3", "bought ones", r => r["steps"]![2]!["paid"] = JObject.Parse("""{ "kind": "currency", "id": "crystals", "count": 1 }""")),
        ["something that is not there"] = ("step 2", "does not exist", r => r["steps"]![1]!["paid"]!["id"] = "moon"),
        ["what is gone with its event"] = ("step 2", "the currency of an event", r => r["steps"]![1]!["free"] = JObject.Parse("""{ "kind": "currency", "id": "rope_strand", "count": 1 }""")),
        ["equipment"] = ("-", "kind", r => r["steps"]![1]!["free"]!["kind"] = "equipment"),
        ["a step with one row"] = ("-", "paid", r => ((JObject)r["steps"]![1]!).Remove("paid")),
        ["a price"] = ("-", "price", r => r["rules"]!["price"] = 999),
    };

    public static TheoryData<string> Names() => new(Cases.Keys);

    [Theory]
    [MemberData(nameof(Names))]
    public void EachMistakeIsNamed(string name)
    {
        var (id, reason, change) = Cases[name];
        var root = JObject.Parse(Sample.Shipped.Text("pass")!);
        change(root);
        var problems = new ConfigValidator().Check(Sample.Shipped.With("pass", root.ToString()));
        Assert.True(problems.Any(p => p.File == "pass" && p.Reason.Contains(reason, StringComparison.Ordinal) && (id == "-" || p.Id == id)), string.Join("\n", problems));
    }

    /// <summary>No power that only money gives: each thing of the paid row also comes without it. The validator finds a source for every thing that is not marked, and does not count the pass.</summary>
    [Fact]
    public void ThePaidRowGivesNothingThatMoneyAloneGives()
    {
        foreach (var step in Shipped.Pass!.Steps)
            Assert.Null(step.Paid.Kind == RewardKind.Material ? Shipped.Tables.MaterialTable.FindById(step.Paid.Id!).Unearnable : Shipped.Tables.CurrencyTable.FindById(step.Paid.Id!).Unearnable);
    }

    /// <summary>A reward that nobody can use is none.</summary>
    [Fact]
    public void EveryRewardHasAUse()
    {
        foreach (var reward in Shipped.Pass!.Steps.SelectMany(step => new[] { step.Free, step.Paid }))
            Assert.Null(reward.Kind == RewardKind.Material ? Shipped.Tables.MaterialTable.FindById(reward.Id!).Unspendable : Shipped.Tables.CurrencyTable.FindById(reward.Id!).Unspendable);
    }
}
