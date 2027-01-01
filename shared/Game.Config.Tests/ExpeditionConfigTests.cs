using Game.Config.Validator;
using Newtonsoft.Json.Linq;

namespace Game.Config.Tests;

/// <summary>expedition.json: what the shipped rows say, and one sentence for each mistake.</summary>
public class ExpeditionConfigTests
{
    private static readonly Dictionary<string, (string Id, string Reason, Action<JObject> Change)> Cases = new()
    {
        ["crystals"] = ("gate", "only gold and material may come from an expedition", r => Reward(r)["id"] = "crystals"),
        ["a currency that nobody knows"] = ("gate", "currency \"golb\", which does not exist", r => Reward(r)["id"] = "golb"),
        ["a unit"] = ("gate", "is not one of the allowed values (is \"unit\")", r => Reward(r)["kind"] = "unit"),
        ["one thing twice"] = ("gate", "names \"gold\" 2 times", r => ((JArray)r["places"]![0]!["rewards"]!).Add(Reward(r).DeepClone())),
        ["a stage that is not there"] = ("gate", "the stage of the story \"s9_9\"", r => r["places"]![0]!["after"] = "s9_9"),
        ["a stage that is no story"] = ("gate", "the stage of the story \"d_gold_1\"", r => r["places"]![0]!["after"] = "d_gold_1"),
        ["a place twice"] = ("gate", "stands 2 times", r => r["places"]![1]!["id"] = "gate"),
        ["four heroes"] = ("gate", "heroes: number too big", r => r["places"]![0]!["heroes"] = 4),
        ["a moment"] = ("gate", "awayMs: number too small", r => r["places"]![0]!["awayMs"] = 60_000),
        ["an empty chest"] = ("gate", "rewards", r => r["places"]![0]!["rewards"] = new JArray()),
    };

    public static IEnumerable<object[]> Names => Cases.Keys.Select(name => new object[] { name });

    [Theory]
    [MemberData(nameof(Names))]
    public void EachMistakeIsNamed(string name)
    {
        var (id, reason, change) = Cases[name];
        var problems = new ConfigValidator().Check(Sample.Change(Sample.Shipped, "expedition", change)).ToList();
        Assert.True(problems.Exists(p => p.File == "expedition" && p.Id.StartsWith(id, StringComparison.Ordinal) && p.Reason.Contains(reason, StringComparison.Ordinal)), string.Join("\n", problems));
    }

    [Fact]
    public void AVersionFromBeforeTheFileIsRead() => Assert.Null(ConfigLoader.Load(Sample.Shipped.With("expedition", null)).Expedition);

    private static JToken Reward(JObject root) => root["places"]![0]!["rewards"]![0]!;
}
