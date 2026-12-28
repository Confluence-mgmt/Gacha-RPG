using System.Text.Json;
using Game.Config;
using Game.Server.Box;
using Game.Server.Equipment;
using Game.Server.Drops;
using Game.Server.Growth;
using Game.Server.Selling;
using Game.Server.Shops;
using Game.Server.Tests.Box;
using Newtonsoft.Json.Linq;

namespace Game.Server.Tests.Configs;

/// <summary>A number or name in the config that nobody reads would be a lie to whoever changes it. So each is changed once, and the server must notice.</summary>
public sealed class EconomyIsReadTests
{
    /// <summary>All that growing, equipment, boxes, drops, shops and events make of a config.</summary>
    private static string Made(ConfigFiles files)
    {
        var config = ConfigLoader.Load(files);
        var (drops, shops) = (DropTerms.From(config), ShopContent.From(config));
        var (growth, equipment) = (GrowthTerms.From(config), EquipmentTerms.From(config));
        return JsonSerializer.Serialize(new
        {
            growth.Rules,
            Fragments = config.Tables.UnitTable.All.Select(growth.Fragment),
            Equipment = equipment,
            Selling = SellingTerms.From(config),
            Box = BoxRules.From(config),
            drops.Luck,
            drops.MainAfterClears,
            drops.HalvedKeepsBp,
            Shops = shops,
        });
    }

    /// <summary>Only the validator reads the share of power, and only the fight the rest of an item.</summary>
    /// <param name="atLeast">Only so that a wrong filter cannot leave nothing to check. The files hold a little more.</param>
    [Theory]
    [InlineData("growth", 200)]
    [InlineData("equipment", 150)]
    [InlineData("shop", 200)]
    [InlineData("events", 11)]
    [InlineData("drops", 34)]
    public void EveryValueCounts(string file, int atLeast)
    {
        var before = Made(TestConfig.Shipped);
        var root = ConfigLoader.Parse(TestConfig.Shipped, file);
        var leaves = root.Descendants().OfType<JValue>().Where(value => value.Type is JTokenType.Integer or JTokenType.String or JTokenType.Boolean)
            .Where(value => !value.Path.StartsWith("equipment[", StringComparison.Ordinal) && NameOf(value) is not ("$schema" or "unearnable" or "unspendable" or "kind" or "powerBp"))
            // The name of a step is for people. The boss of a fragment only holds the units to it. A tier or type is a word from a list and is changed in the tests of the terms.
            .Where(value => !value.Path.StartsWith("steps[", StringComparison.Ordinal) || !value.Path.EndsWith("].id", StringComparison.Ordinal) || value.Path.Contains("osts[", StringComparison.Ordinal))
            // The event names its currency, and ShopsOfConfig refuses one that is not there.
            .Where(value => (string?)(value.Parent!.Parent as JObject)?["kind"] != "event")
            // Those of the tables have tests of their own.
            .Where(value => !value.Path.StartsWith("drops[", StringComparison.Ordinal))
            .Where(value => NameOf(value) is not ("per" or "template"))
            .Where(value => NameOf(value) is not ("tier" or "type" or "last" or "from" or "element" or "boss")).ToArray();
        Assert.InRange(leaves.Length, atLeast, 5_000);
        foreach (var leaf in leaves)
        {
            var was = leaf.Value;
            leaf.Value = was switch { long number => number + 1, bool yes => !yes, string text when Moment.TryRead(text, out var at) => at.AddYears(1).ToString("yyyy-MM-ddTHH:mm:ssZ", System.Globalization.CultureInfo.InvariantCulture), _ => was + "_x" };
            Assert.True(Made(TestConfig.Shipped.With(file, root.ToString())) != before, $"{file}.json: nobody reads {leaf.Path}");
            leaf.Value = was;
        }

        static string NameOf(JValue value) => value.Parent is JProperty property ? property.Name : "";
    }

    /// <summary>Every key with a value of its own, so that two swapped wires show. EveryValueCounts only sees that somebody reads them.</summary>
    [Fact]
    public void EachValueGoesWhereItBelongs()
    {
        var equipment = ConfigLoader.Parse(TestConfig.Shipped, "equipment");
        equipment["rules"] = JObject.Parse(
            """
            {
              "slots": 11, "slotsFullAtBreaks": 12, "sameKindTwice": true, "maxBreaks": 13, "cooldownPerBreakBp": 14, "stonesPerBreak": 15, "copyBreaksCount": false, "mostCraftedAtOnce": 16,
              "breakStones": { "physical": "bp", "magic": "bm", "defense": "bd", "heal": "bh", "support": "bs" },
              "stars": [
                { "stars": 4, "powerBp": 17, "sellGold": 44, "levels": [
                  { "statBp": 18, "strengthBp": 19, "costs": [] },
                  { "statBp": 20, "strengthBp": 21, "costs": [
                    { "kind": "currency", "id": "gold", "count": 22 },
                    { "kind": "material", "count": 23, "byType": { "physical": "cp", "magic": "cm", "defense": "cd", "heal": "ch", "support": "cs" } }] }] },
                { "stars": 5, "powerBp": 24, "sellGold": 45, "levels": [{ "statBp": 25, "strengthBp": 26, "costs": [] }] }]
            }
            """);
        equipment["recipes"] = JArray.Parse("""[{ "id": "re", "makes": "it", "afterChapter": 27, "startsAt": "2027-03-01T07:00:00Z", "costs": [{ "kind": "material", "id": "ma", "count": 28 }] }]""");
        var growth = ConfigLoader.Parse(TestConfig.Shipped, "growth");
        growth["box"] = JObject.Parse("""{ "unitPlaces": 31, "itemPlaces": 32, "thingsInMail": 33, "teams": 34 }""");
        growth["rules"]!["dupeToken"] = "tok";
        growth["rules"]!["tiers"] = JArray.Parse("""[{ "tier": "star5", "levelCap": 35, "maxBreaks": 36, "statBonusBp": 37 }, { "tier": "ascended", "levelCap": 38, "maxBreaks": 39, "statBonusBp": 40 }]""");
        growth["rules"]!["types"] = JArray.Parse("""[{ "type": "star4", "last": "ascended", "dupeTokens": 41 }, { "type": "awakened", "last": "star5", "dupeTokens": 42 }]""");
        var combat = ConfigLoader.Parse(TestConfig.Shipped, "combat");
        combat["rules"]!["battle"]!["unitsPerParty"] = 43;
        var config = ConfigLoader.Load(TestConfig.Shipped.With("equipment", equipment.ToString()).With("growth", growth.ToString()).With("combat", combat.ToString()));

        Dictionary<EquipType, string> ByType(string stem) => new()
        {
            [EquipType.Physical] = stem + "p",
            [EquipType.Magic] = stem + "m",
            [EquipType.Defense] = stem + "d",
            [EquipType.Heal] = stem + "h",
            [EquipType.Support] = stem + "s",
        };
        Same(new EquipmentTerms
        {
            Rules = new()
            {
                SlotCount = 11,
                SlotsFullAtBreaks = 12,
                SameKindTwice = true,
                MaxBreaks = 13,
                CooldownPerBreakBp = 14,
                StonesPerBreak = 15,
                CopyBreaksCount = false,
                MostCraftedAtOnce = 16,
                BreakStones = ByType("b"),
                Stars = [new(4, [new(1, StatBp: 18, StrengthBp: 19, []), new(2, StatBp: 20, StrengthBp: 21, [new(22, "gold"), new(23, ByType: ByType("c"))])]), new(5, [new(1, StatBp: 25, StrengthBp: 26, [])])],
                Recipes = [new("re", "it", 27, [new(28, "ma")])],
            },
            RecipeStarts = new Dictionary<string, DateTimeOffset> { ["re"] = new(2027, 3, 1, 7, 0, 0, TimeSpan.Zero) },
        }, EquipmentTerms.From(config));
        Same(new Dictionary<int, int> { [4] = 44, [5] = 45 }, SellingTerms.From(config).GoldByStars);
        Same(new BoxRules
        {
            UnitPlaces = 31,
            ItemPlaces = 32,
            ThingsInMail = 33,
            Teams = 34,
            TeamPlaces = 43,
            DupeToken = "tok",
            Duplicates = [new(Tier.Star4, LastBreak: 39, Tokens: 41), new(Tier.Awakened, LastBreak: 36, Tokens: 42)],
            LastBreaks = new Dictionary<Game.Server.Growth.UnitTier, int> { [Game.Server.Growth.UnitTier.Star5] = 36, [Game.Server.Growth.UnitTier.Ascended] = 39 },
        }, BoxRules.From(config));

        static void Same<T>(T wanted, T made) => Assert.Equal(JsonSerializer.Serialize(wanted), JsonSerializer.Serialize(made));
    }

    /// <summary>All of these were once good for the validator, and then the server did not start, or a player met the error.</summary>
    [Theory]
    [InlineData("growth", "rules.xp.factor", 40_000)]
    [InlineData("growth", "rules.xp.powerTenths", 100)]
    [InlineData("growth", "rules.tiers[4].levelCap", 100_000)]
    [InlineData("growth", "rules.boosts.room.hp", int.MaxValue)]
    [InlineData("equipment", "rules.stars[0].levels[9].costs[0].count", int.MaxValue)]
    [InlineData("equipment", "rules.stars[0].levels[9].strengthBp", int.MaxValue)]
    [InlineData("equipment", "recipes[0].costs[0].count", int.MaxValue)]
    [InlineData("equipment", "rules.mostCraftedAtOnce", 5_000)]
    public void NumbersTheServerCannotUseAreRefusedByTheValidator(string file, string path, int number)
    {
        var root = ConfigLoader.Parse(TestConfig.Shipped, file);
        ((JValue)root.SelectToken(path)!).Value = number;
        Assert.Contains(new Game.Config.Validator.ConfigValidator().Check(TestConfig.Shipped.With(file, root.ToString())), problem => problem.File == file);
    }

    /// <summary>What only the books of the features work out is a problem of the config too, with its file. The validator lets both pass.</summary>
    [Fact]
    public void WhatTheBooksRefuseIsAProblemOfTheConfig()
    {
        Assert.Contains("the server cannot use it", Refused("growth", root => (root["rules"]!["xp"]!["factor"], root["rules"]!["xp"]!["powerTenths"], root["rules"]!["tiers"]![4]!["levelCap"]) = (1_000, 30, 999)));
        // 50 tokens for a stone, and 60 for giving it back.
        Assert.Contains("the server cannot use it", Refused("shop", root => ((JArray)root["shops"]![0]!["lines"]!).Add(JObject.Parse(
            """{ "id": "tokens_loop", "gives": [{ "kind": "currency", "id": "dupe_token", "count": 60 }], "price": [{ "kind": "material", "id": "break_stone", "count": 1 }] }"""))));
        // R61: a medal line gives an item, the item sells for gold, and gold buys the medals again.
        Assert.Contains("selling eq_worn_storm_glass", Refused("shop", root =>
        {
            var lines = (JArray)root["shops"]!.Single(shop => (string?)shop["id"] == "sh_arena")["lines"]!;
            lines.Add(JObject.Parse("""{ "id": "arena_glass", "gives": [{ "kind": "equipment", "id": "eq_worn_storm_glass", "count": 1 }], "price": [{ "kind": "currency", "id": "arena_medal", "count": 1 }] }"""));
            lines.Add(JObject.Parse("""{ "id": "arena_medals", "gives": [{ "kind": "currency", "id": "arena_medal", "count": 1 }], "price": [{ "kind": "currency", "id": "gold", "count": 1 }] }"""));
        }));

        static string Refused(string file, Action<JObject> change)
        {
            var root = ConfigLoader.Parse(TestConfig.Shipped, file);
            change(root);
            Assert.Empty(new Game.Config.Validator.ConfigValidator().Check(TestConfig.Shipped.With(file, root.ToString())));
            var folder = TestConfig.Write(TestConfig.Shipped.With(file, root.ToString()));
            var message = Assert.Throws<InvalidOperationException>(() => Game.Server.Configs.ServerConfig.Load(folder)).Message;
            Assert.Contains($"{file}.json", message);
            return message;
        }
    }

    /// <summary>Banners and drops are proved before a config goes live too, not only at the next start. The validator refuses these as well.</summary>
    [Theory]
    [InlineData("banners", "banners[?(@.id == 'ba_equipment_01')].featuredShareBp", 10_000, "one that can never come")]
    [InlineData("drops", "drops[0].entries[0].reward.count", 1_001, "more than the 1000")]
    public void BannersAndDropsAreProvedToo(string file, string path, int number, string says)
    {
        var root = ConfigLoader.Parse(TestConfig.Shipped, file);
        ((JValue)root.SelectToken(path)!).Value = number;
        if (file == "drops") (root.SelectToken("drops[0].entries[0].reward")!["kind"], root.SelectToken("drops[0].entries[0].reward")!["id"]) = ("equipment", "eq_worn_storm_glass");
        var problem = Assert.Single(Game.Server.Configs.ServerConfig.Usable(ConfigLoader.Load(TestConfig.Shipped.With(file, root.ToString()))));
        Assert.Equal(file, problem.File);
        Assert.Contains(says, problem.Reason);
    }

    /// <summary>The validator refuses these too. Should it miss one like them, the server still says no before players are on it.</summary>
    [Fact]
    public void AStoryThatDoesNotFitTogetherIsRefusedToo()
    {
        Assert.Empty(Game.Server.Configs.ServerConfig.Usable(ConfigLoader.Load(TestConfig.Shipped)));
        var root = ConfigLoader.Parse(TestConfig.Shipped, "stages");
        root["stages"]!.Single(stage => (string?)stage["id"] == "s1_7")["story"]!["after"] = new JArray("s1_8");
        var problem = Assert.Single(Game.Server.Configs.ServerConfig.Usable(ConfigLoader.Load(TestConfig.Shipped.With("stages", root.ToString()))));
        Assert.Equal("stages", problem.File);
        Assert.Contains("s1_8 does not come before it", problem.Reason);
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
