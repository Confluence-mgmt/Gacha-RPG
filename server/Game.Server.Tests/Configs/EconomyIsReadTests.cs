using System.Text.Json;
using Game.Config;
using Game.Server.Box;
using Game.Server.Equipment;
using Game.Server.Growth;
using Game.Server.Shops;
using Game.Server.Tests.Box;
using Newtonsoft.Json.Linq;

namespace Game.Server.Tests.Configs;

/// <summary>A number or name in the config that nobody reads would be a lie to whoever changes it. So each is changed once, and the server must notice.</summary>
public sealed class EconomyIsReadTests
{
    /// <summary>All that growing, equipment, boxes and shops make of a config.</summary>
    private static string Made(ConfigFiles files)
    {
        var config = ConfigLoader.Load(files);
        var (growth, equipment) = (GrowthTerms.From(config), EquipmentTerms.From(config));
        return JsonSerializer.Serialize(new
        {
            growth.Rules,
            Fragments = config.Tables.UnitTable.All.Select(growth.Fragment),
            Equipment = equipment,
            Box = BoxRules.From(config),
            ShopContent.From(config).Rules.MostHeld,
        });
    }

    /// <summary>Only the validator reads the share of power, and only the fight the rest of an item.</summary>
    /// <param name="atLeast">Only so that a wrong filter cannot leave nothing to check. The files hold a little more.</param>
    [Theory]
    [InlineData("growth", 200)]
    [InlineData("equipment", 150)]
    [InlineData("shop", 6)]
    public void EveryValueCounts(string file, int atLeast)
    {
        var before = Made(TestConfig.Shipped);
        var root = ConfigLoader.Parse(TestConfig.Shipped, file);
        var leaves = root.Descendants().OfType<JValue>().Where(value => value.Type is JTokenType.Integer or JTokenType.String or JTokenType.Boolean)
            .Where(value => !value.Path.StartsWith("equipment[", StringComparison.Ordinal) && NameOf(value) is not ("$schema" or "unearnable" or "unspendable" or "kind" or "powerBp"))
            // The name of a step is for people. A tier or type is a word from a list and is changed in the tests of the terms.
            .Where(value => !value.Path.StartsWith("steps[", StringComparison.Ordinal) || !value.Path.EndsWith("].id", StringComparison.Ordinal) || value.Path.Contains("osts[", StringComparison.Ordinal))
            .Where(value => NameOf(value) is not ("tier" or "type" or "last" or "from" or "element")).ToArray();
        Assert.InRange(leaves.Length, atLeast, 5_000);
        foreach (var leaf in leaves)
        {
            var was = leaf.Value;
            leaf.Value = was switch { long number => number + 1, bool yes => !yes, _ => was + "_x" };
            Assert.True(Made(TestConfig.Shipped.With(file, root.ToString())) != before, $"{file}.json: nobody reads {leaf.Path}");
            leaf.Value = was;
        }

        static string NameOf(JValue value) => value.Parent is JProperty property ? property.Name : "";
    }

    [Fact]
    public void AVersionFromBeforeTheRulesSaysSo()
    {
        var growth = ConfigLoader.Parse(TestConfig.Shipped, "growth");
        growth.Remove("rules");
        var equipment = ConfigLoader.Parse(TestConfig.Shipped, "equipment");
        equipment.Remove("rules");
        var old = ConfigLoader.Load(TestConfig.Shipped.With("growth", growth.ToString()).With("equipment", equipment.ToString()));
        Assert.Contains("growth.json", Assert.Throws<InvalidOperationException>(() => GrowthTerms.From(old)).Message);
        Assert.Contains("growth.json", Assert.Throws<InvalidOperationException>(() => BoxRules.From(old)).Message);
        Assert.Contains("equipment.json", Assert.Throws<InvalidOperationException>(() => EquipmentTerms.From(old)).Message);
    }

    [Fact]
    public void ARecipeStartsWhenTheConfigSays()
    {
        var root = ConfigLoader.Parse(TestConfig.Shipped, "equipment");
        root["recipes"]![1]!["startsAt"] = "2027-03-01T07:00:00Z";
        var start = Assert.Single(EquipmentTerms.From(ConfigLoader.Load(TestConfig.Shipped.With("equipment", root.ToString()))).RecipeStarts);
        Assert.Equal(((string?)root["recipes"]![1]!["id"], new DateTimeOffset(2027, 3, 1, 7, 0, 0, TimeSpan.Zero)), (start.Key, start.Value));
    }

    /// <summary>"Better slots" of spec 7.2: from awakening on the other two numbers count, before that they do not.</summary>
    [Fact]
    public void SlotsGetBetterByAwakening()
    {
        var root = ConfigLoader.Parse(TestConfig.Shipped, "units");
        var slot = root["units"]![0]!["slots"]![2]!;
        (slot["start"], slot["max"], slot["startAwakened"], slot["maxAwakened"]) = (1, 3, 2, 5);
        var book = EquipmentBook.Of(ConfigLoader.Load(TestConfig.Shipped.With("units", root.ToString())));
        (int, int) At(UnitTier tier, int breaks)
        {
            var unit = book.Unit(new BoxUnit(1, "u01", new(tier, 1, 0, breaks, 1, new(0, 0, 0)), false, false, false));
            return (book.Rules.StarsOf(unit.Slots[2], unit.Breaks), unit.Slots[2].Max);
        }
        Assert.Equal((1, 3), At(UnitTier.Star5, 0));
        Assert.Equal((3, 3), At(UnitTier.Star5, 5));
        Assert.Equal((2, 5), At(UnitTier.Awakened, 0));
        Assert.Equal((5, 5), At(UnitTier.Ascended, 5));
        // Where the config says nothing more, nothing changes.
        Assert.Equal(book.Unit(new BoxUnit(1, "u01", new(UnitTier.Star5, 1, 0, 0, 1, new(0, 0, 0)), false, false, false)).Slots[0], new UnitSlot(EquipType.Physical, 5, 5));
    }
}
