using Game.Server.Equipment;
using static Game.Server.Tests.Equipment.EquipSamples;

namespace Game.Server.Tests.Equipment;

public sealed class EquipRulesTests
{
    public static TheoryData<string> Broken => [.. BrokenRules.Keys];

    private static Dictionary<string, Func<EquipRules, EquipRules>> BrokenRules => new()
    {
        ["no slots"] = r => r with { SlotCount = 0 },
        ["slots never grow"] = r => r with { SlotsFullAtBreaks = 0 },
        ["no breaks"] = r => r with { MaxBreaks = 0 },
        ["breaks do nothing"] = r => r with { CooldownPerBreakBp = 0 },
        ["breaks leave no cooldown"] = r => r with { CooldownPerBreakBp = 1_000 },
        ["breaks beyond counting"] = r => r with { CooldownPerBreakBp = 1 << 30, MaxBreaks = 4 },
        ["break for no stone"] = r => r with { StonesPerBreak = 0 },
        ["stones below 0"] = r => r with { StonesPerBreak = -1 },
        ["a type without stone"] = r => r with { BreakStones = r.BreakStones.Skip(1).ToDictionary() },
        ["stone without name"] = r => r with { BreakStones = new Dictionary<EquipType, string>(r.BreakStones) { [EquipType.Heal] = " " } },
        ["stone twice"] = r => r with { BreakStones = new Dictionary<EquipType, string>(r.BreakStones) { [EquipType.Heal] = "stone_magic" } },
        ["stone of no type"] = r => r with { BreakStones = new Dictionary<EquipType, string>(r.BreakStones) { [(EquipType)5] = "x" } },
        ["stone of no type, shared"] = r => r with { BreakStones = new Dictionary<EquipType, string>(r.BreakStones) { [(EquipType)5] = "stone_magic" } },
        ["no stars"] = r => r with { Stars = [] },
        ["stars twice"] = r => r with { Stars = [.. r.Stars, r.Stars[0]] },
        ["0 stars"] = r => r with { Stars = [.. r.Stars, r.Stars[0] with { Stars = 0 }] },
        ["no levels"] = r => r with { Stars = [.. r.Stars, new(6, [])] },
        ["level missing"] = r => r with { Stars = [.. r.Stars, new(6, [r.Stars[0].Levels[0], r.Stars[0].Levels[2]])] },
        ["starts at level 2"] = r => r with { Stars = [.. r.Stars, new(6, [.. r.Stars[0].Levels.Skip(1)])] },
        ["level without price"] = r => Last(r, line => line with { Cost = [] }),
        ["level 1 with price"] = r => r with { Stars = [.. r.Stars, new(6, [new(1, 1, 1, [new(1, "gold")])])] },
        ["stats below 0"] = r => r with { Stars = [.. r.Stars, new(6, [new(1, -1, 1, [])])] },
        ["no strength"] = r => r with { Stars = [.. r.Stars, new(6, [new(1, 1, 0, [])])] },
        ["stats fall"] = r => Last(r, line => line with { StatBp = 17_999 }),
        ["strength falls"] = r => Last(r, line => line with { StrengthBp = 13_999 }),
        ["stats beyond counting"] = r => Last(r, line => line with { StatBp = int.MaxValue }, 5),
        ["power beyond counting"] = r => Last(r, line => line with { StrengthBp = int.MaxValue }, 5),
        ["costs 0"] = r => Price(r, new(0, "gold")),
        ["costs below 0"] = r => Price(r, new(-1, "gold")),
        ["costs nothing named"] = r => Price(r, new(1)),
        ["costs a blank"] = r => Price(r, new(1, "")),
        ["costs two named"] = r => Price(r, new(1, "gold", Each("x"))),
        ["cost without a type"] = r => Price(r, new(1, ByType: Each("x").Skip(1).ToDictionary())),
        ["cost beyond counting"] = r => Price(r, new(int.MaxValue, "gold")),
        ["recipe twice"] = r => r with { Recipes = [.. r.Recipes, r.Recipes[0]] },
        ["recipe without id"] = r => r with { Recipes = [r.Recipes[0] with { Id = " " }] },
        ["recipe for nothing"] = r => r with { Recipes = [r.Recipes[0] with { Makes = "?" }] },
        ["recipe without price"] = r => r with { Recipes = [r.Recipes[0] with { Cost = [] }] },
        ["recipe before the start"] = r => r with { Recipes = [r.Recipes[0] with { AfterChapter = -1 }] },
        ["nothing can be crafted"] = r => r with { MostCraftedAtOnce = 0 },
    };

    [Theory]
    [InlineData(0, "wand", null)]
    [InlineData(0, "balm3", EquipRefusal.WrongType)]
    [InlineData(0, "sword", EquipRefusal.WrongType)]
    [InlineData(1, "balm3", null)]
    [InlineData(1, "balm4", EquipRefusal.TooManyStars)]
    [InlineData(1, "flag3", EquipRefusal.WrongType)]
    [InlineData(2, "flag3", EquipRefusal.TooManyStars)]
    [InlineData(2, "shield", EquipRefusal.WrongType)]
    [InlineData(-1, "wand", EquipRefusal.UnknownSlot)]
    [InlineData(3, "wand", EquipRefusal.UnknownSlot)]
    public void TypeAndStars(int slot, string kind, EquipRefusal? refused)
    {
        var item = Item(7, kind);
        var answer = Spec.Equip(Unit(), slot, item, [item]);
        Assert.Equal(refused, answer.Refused);
        Assert.Equal(refused == null ? [new ItemMove(7, null, new(1, slot))] : [], answer.Change?.Moves ?? []);
    }

    /// <summary>Magic 5, Heal 3, Support 2 at first; 5, 5, 4 at full Limit Break. More breaks, as an Ascended unit has, add nothing.</summary>
    [Theory]
    [InlineData(0, 5, 3, 2)]
    [InlineData(1, 5, 3, 2)]
    [InlineData(2, 5, 3, 2)]
    [InlineData(3, 5, 4, 3)]
    [InlineData(4, 5, 4, 3)]
    [InlineData(5, 5, 5, 4)]
    [InlineData(6, 5, 5, 4)]
    [InlineData(int.MaxValue, 5, 5, 4)]
    public void SlotsGrow(int breaks, params int[] stars)
    {
        Assert.Equal(stars, Slots.Select(slot => Spec.StarsOf(slot, breaks)));
        foreach (var (slot, kinds) in new[] { (1, new[] { "balm3", "balm4", "balm5" }), (2, ["flag3", "flag4", "flag5"]) })
        {
            for (var i = 0; i < kinds.Length; i++)
                Assert.Equal(i + 3 <= stars[slot] ? null : EquipRefusal.TooManyStars, Spec.Equip(Unit(breaks), slot, Item(1, kinds[i]), []).Refused);
        }
    }

    [Fact]
    public void OtherNumbersOfTheSlots()
    {
        Assert.Equal([1, 2, 4, 6, 6], Enumerable.Range(0, 5).Select(breaks => Odd.StarsOf(new(EquipType.Support, 1, 6), breaks)));
        Assert.Throws<ArgumentOutOfRangeException>(() => Odd.StarsOf(new(EquipType.Support, 1, 6), -1));
    }

    [Fact]
    public void WhatWasInTheSlotComesOffFirst()
    {
        var old = Item(1, "wand", worn: new(1, 0));
        var other = Item(2, "wand", worn: new(9, 0));
        Assert.Equal([new(1, new(1, 0), null), new(3, null, new(1, 0))], Spec.Equip(Unit(), 0, Item(3, "wand"), [other, old]).Change!.Moves);
    }

    [Fact]
    public void AnotherUnitsItemIsTakenOnlyWhenThePlayerAgreed()
    {
        var item = Item(1, "wand", locked: true, worn: new(9, 2));
        Assert.Equal(EquipRefusal.WornByOther, Spec.Equip(Unit(), 0, item, [item]).Refused);
        Assert.Equal([new(1, new(9, 2), new(1, 0))], Spec.Equip(Unit(), 0, item, [item], takeFromOther: true).Change!.Moves);
        // Agreed or not, the other rules hold.
        Assert.Equal(EquipRefusal.WrongType, Spec.Equip(Unit(), 1, item, [item], takeFromOther: true).Refused);
    }

    [Fact]
    public void MovesWithinAUnit()
    {
        var unit = Unit(breaks: 5, Fighter);
        var sword = Item(1, "sword", worn: new(1, 0));
        var axe = Item(2, "axe", worn: new(1, 1));
        Assert.Equal(EquipRefusal.AlreadyThere, Spec.Equip(unit, 0, sword, [sword, axe]).Refused);
        Assert.Equal([new(2, new(1, 1), null), new(1, new(1, 0), new(1, 1))], Spec.Equip(unit, 1, sword, [sword, axe]).Change!.Moves);
    }

    [Fact]
    public void SameKindTwice()
    {
        var unit = Unit(breaks: 5, Fighter);
        var worn = Item(1, "sword", worn: new(1, 0));
        var second = Item(2, "sword");
        Assert.Equal(EquipRefusal.SameKindTwice, Spec.Equip(unit, 1, second, [worn, second]).Refused);
        Assert.Null(Spec.Equip(unit, 0, second, [worn, second]).Refused); // in its place
        Assert.Equal([new(3, null, new(1, 1))], Spec.Equip(unit, 1, Item(3, "axe"), [worn]).Change!.Moves); // another kind beside it
        Assert.Null(Spec.Equip(unit, 1, second, [worn with { Worn = new(9, 0) }]).Refused); // on another unit
        Assert.Null(new ItemWorkshop(Rules with { SameKindTwice = true }, Kinds).Equip(unit, 1, second, [worn, second]).Refused);
    }

    [Fact]
    public void TakesOff()
    {
        var item = Item(1, "wand", locked: true, worn: new(1, 0));
        Assert.Equal([new(1, new(1, 0), null)], Spec.TakeOff(Unit(), 0, [Item(2, "wand", worn: new(9, 0)), item]).Change!.Moves);
        Assert.Equal(EquipRefusal.SlotEmpty, Spec.TakeOff(Unit(), 1, [item, Item(2, "balm3", worn: new(9, 1)), Item(3, "balm3")]).Refused);
        Assert.Equal(EquipRefusal.UnknownSlot, Spec.TakeOff(Unit(), 3, [item]).Refused);
        Assert.Equal(EquipRefusal.UnknownSlot, Spec.TakeOff(Unit(), -1, [item]).Refused);
    }

    /// <summary>Many random moves, each saved as the answer says: at every moment one item is in one place and one slot has one item.</summary>
    [Fact]
    public void NeverInTwoPlaces()
    {
        var random = new Random(1);
        var rules = new ItemWorkshop(Rules with { SameKindTwice = true }, Kinds);
        var units = Enumerable.Range(1, 3).Select(id => Unit(5, Fighter, id)).ToArray();
        var items = Enumerable.Range(1, 8).ToDictionary(id => (long)id, id => Item(id, new[] { "sword", "axe", "wand" }[id % 3]));
        var done = 0;
        for (var i = 0; i < 3_000; i++)
        {
            var (unit, slot) = (units[random.Next(3)], random.Next(3));
            var answer = random.Next(4) == 0
                ? rules.TakeOff(unit, slot, items.Values)
                : rules.Equip(unit, slot, items[random.Next(1, 9)], items.Values, takeFromOther: random.Next(2) == 0);
            foreach (var move in answer.Change?.Moves ?? [])
            {
                Assert.Equal(items[move.Item].Worn, move.From);
                items[move.Item] = items[move.Item] with { Worn = move.To };
                var places = items.Values.Select(item => item.Worn).OfType<WornAt>().ToArray();
                Assert.Equal(places.Distinct().Count(), places.Length);
                done++;
            }
        }
        Assert.InRange(done, 1_000, 6_000);
    }

    [Theory]
    [InlineData(1, 0, 100, 250, 33, 10_000, 75_000, 40_000)]
    [InlineData(2, 1, 110, 275, 36, 10_500, 78_750, 38_800)]
    [InlineData(9, 9, 180, 450, 59, 14_000, 105_000, 29_200)]
    [InlineData(10, 10, 190, 475, 62, 14_500, 108_750, 28_000)]
    [InlineData(11, 11, 190, 475, 62, 14_500, 108_750, 28_000)] // the limits were lowered later
    [InlineData(int.MaxValue, int.MaxValue, 190, 475, 62, 14_500, 108_750, 28_000)]
    public void Numbers(int level, int breaks, int hp, int atk, int def, int strength, int power, int cooldown) =>
        Assert.Equal(new ItemNumbers(new(hp, atk, def), strength, power, cooldown), Spec.NumbersOf("sword", new(level, breaks)));

    [Fact]
    public void NumbersOfAStrongItem()
    {
        var strong = new ItemWorkshop(Rules with { Recipes = [] }, [Sword with { PowerBp = 900_000, Stats = new(900_000, 900_000, 900_000), CooldownMs = 900_000 }]);
        Assert.Equal(new ItemNumbers(new(1_710_000, 1_710_000, 1_710_000), 14_500, 1_305_000, 630_000), strong.NumbersOf("sword", new(10, 10)));
    }

    /// <summary>1,001 ms x 0.8889 = 889.8 and 1,001 x 0.5556 = 556.2: up, so never shorter than promised.</summary>
    [Theory]
    [InlineData(1, 0, 700, 4, 9_000, 299, 1_001)]
    [InlineData(2, 1, 700, 4, 9_500, 316, 890)]
    [InlineData(3, 4, 1_111, 7, 12_345, 411, 557)]
    [InlineData(4, 5, 1_111, 7, 12_345, 411, 557)]
    public void OtherNumbers(int level, int breaks, int hp, int atk, int strength, int power, int cooldown) =>
        Assert.Equal(new ItemNumbers(new(hp, atk, 0), strength, power, cooldown), Odd.NumbersOf("horn", new(level, breaks)));

    [Fact]
    public void EnhanceCostsEveryLevelOnTheWay()
    {
        var item = Item(1, "sword", level: 3, breaks: 2, locked: true, worn: new(1, 0));
        var change = Spec.Enhance(item, 5, Rich).Change!;
        Assert.Equal(new ItemState(5, 2), change.After);
        Assert.Equal([new("ore_physical", (3 * 4) + (3 * 5)), new("gold", 1_000)], change.Costs);
        Assert.Equal((Spec.NumbersOf("sword", new(3, 2)), Spec.NumbersOf("sword", new(5, 2))), (change.NumbersBefore, change.NumbersAfter));
        Assert.Empty(change.Used);
        // The price of its own stars and type.
        Assert.Equal([new("ore_heal", 2 * 2), new("gold", 200)], Spec.Enhance(Item(1, "balm4"), 2, Rich).Change!.Costs);
        Assert.Equal([new("dust", 9), new("shard_support", 9)], Odd.Enhance(Item(1, "horn"), 3, Rich).Change!.Costs);
    }

    [Fact]
    public void OneByOneCostsTheSameAsAtOnce()
    {
        var item = Item(1, "sword");
        var bill = new Dictionary<string, long>();
        for (var level = 2; level <= 10; level++)
        {
            var change = Spec.Enhance(item, level, Rich).Change!;
            foreach (var cost in change.Costs) bill[cost.Item] = bill.GetValueOrDefault(cost.Item) + cost.Count;
            item = item with { State = change.After };
        }
        Assert.Equal(new Dictionary<string, long> { ["ore_physical"] = 3 * 54, ["gold"] = 4_500 }, bill);
        Assert.Equal(bill, Spec.Enhance(Item(1, "sword"), 10, Rich).Change!.Costs.ToDictionary(cost => cost.Item, cost => cost.Count));
    }

    [Theory]
    [InlineData(1, 1, EquipRefusal.LevelReached)]
    [InlineData(1, 0, EquipRefusal.LevelReached)]
    [InlineData(5, 4, EquipRefusal.LevelReached)]
    [InlineData(5, int.MinValue, EquipRefusal.LevelReached)]
    [InlineData(9, 10, null)]
    [InlineData(9, 11, EquipRefusal.MaxLevel)]
    [InlineData(1, int.MaxValue, EquipRefusal.MaxLevel)]
    [InlineData(10, 10, EquipRefusal.MaxLevel)]
    [InlineData(11, 12, EquipRefusal.MaxLevel)]
    public void EnhanceLimits(int level, int to, EquipRefusal? refused) => Assert.Equal(refused, Spec.Enhance(Item(1, "sword", level), to, Rich).Refused);

    [Fact]
    public void OtherLimits()
    {
        Assert.Equal((10, 3, 1), (Spec.MaxLevelOf("twig"), Odd.MaxLevelOf("horn"), Odd.MaxLevelOf("reed")));
        Assert.Equal(EquipRefusal.MaxLevel, Odd.Enhance(Item(1, "horn", 3), 4, Rich).Refused);
        Assert.Equal(EquipRefusal.MaxLevel, Odd.Enhance(Item(1, "reed"), 2, Rich).Refused);
        Assert.Null(Odd.LimitBreakWithStones(Item(1, "horn", breaks: 3), 1, Rich).Refused);
        Assert.Equal(EquipRefusal.MaxBreaks, Odd.LimitBreakWithStones(Item(1, "horn", breaks: 4), 1, Rich).Refused);
    }

    /// <summary>Just enough is enough. One less of any material refuses, and says how much is missing.</summary>
    [Fact]
    public void NotEnoughChargesNothing()
    {
        Try(held => Spec.Enhance(Item(1, "sword"), 4, held), change => change.Costs);
        Try(held => Spec.LimitBreakWithStones(Item(1, "sword"), 3, held), change => change.Costs);
        Try(held => Spec.Craft("craft_sword", 4, 1, held), change => change.Costs);

        static void Try<T>(Func<Func<string, long>, EquipAnswer<T>> call, Func<T, IReadOnlyList<ItemAmount>> costsOf)
            where T : class
        {
            var shown = call(Rich).Change!;
            var costs = costsOf(shown);
            Assert.NotEmpty(costs);
            Assert.Equal(costs, costsOf(call(Has([.. costs])).Change!));
            foreach (var cost in costs)
            {
                var poor = call(item => item == cost.Item ? cost.Count - 1 : long.MaxValue);
                Assert.Equal((EquipRefusal.NotEnough, null), (poor.Refused, poor.Change));
                Assert.Equal([new(cost.Item, 1)], poor.Missing);
                Assert.Equal(costs, costsOf(poor.Shown!)); // the preview still shows the price
            }
            Assert.Equal(costs, call(_ => 0).Missing);
            Assert.Equal(costs, call(_ => long.MinValue).Missing);
        }
    }

    [Fact]
    public void CopiesBreakAnItem()
    {
        var item = Item(1, "sword", level: 4, breaks: 7);
        var change = Spec.LimitBreak(item, [Item(2, "sword", level: 9, breaks: 5), Item(3, "sword")]).Change!;
        Assert.Equal(new ItemState(4, 9), change.After);
        Assert.Equal([new(2, LostBreaks: 5), new(3, LostBreaks: 0)], change.Used);
        Assert.Empty(change.Costs);
        Assert.Equal((31_600, 29_200), (change.NumbersBefore.CooldownMs, change.NumbersAfter.CooldownMs));
        Assert.Equal(change.NumbersBefore with { CooldownMs = 29_200 }, change.NumbersAfter); // only the cooldown
        // Itself locked or worn: that protects it from being used up, not from getting better.
        Assert.Null(Spec.LimitBreak(item with { Locked = true, Worn = new(1, 0) }, [Item(2, "sword")]).Refused);
    }

    [Fact]
    public void BreaksOfACopyCountWhenTheRulesSaySo()
    {
        Assert.Equal(3, Odd.LimitBreak(Item(1, "horn"), [Item(2, "horn", breaks: 2)]).Change!.After.Breaks);
        Assert.Equal(4, Odd.LimitBreak(Item(1, "horn", breaks: 3), [Item(2, "horn", breaks: int.MaxValue)]).Change!.After.Breaks);
        Assert.Equal(EquipRefusal.MaxBreaks, Odd.LimitBreak(Item(1, "horn"), [Item(2, "horn", breaks: 3), Item(3, "horn")]).Refused);
    }

    /// <summary>At 4 breaks at most, by what the item has and what the copies 2, 3 and so on have.</summary>
    [Theory]
    [InlineData(0, new[] { 0, 3 }, null)] // the 3 would be enough alone
    [InlineData(1, new[] { 0, 1 }, 0)]
    [InlineData(1, new[] { 1, 1 }, 1)]
    [InlineData(1, new[] { 0, 2 }, null)]
    [InlineData(0, new[] { 1, 2 }, 1)]
    [InlineData(2, new[] { 1 }, 0)]
    [InlineData(2, new[] { 2 }, 1)]
    [InlineData(3, new[] { 5 }, 5)]
    [InlineData(4, new[] { 0 }, null)]
    [InlineData(0, new[] { 0, 0, 1 }, 0)]
    [InlineData(1, new[] { int.MaxValue, int.MaxValue }, null)]
    public void OrderOfTheCopiesMakesNoDifference(int has, int[] copies, int? lost)
    {
        OwnedItem[] list = [.. copies.Select((breaks, i) => Item(i + 2, "horn", breaks: breaks))];
        foreach (var order in new OwnedItem[][] { list, [.. list.Reverse()] })
        {
            var answer = Odd.LimitBreak(Item(1, "horn", breaks: has), order);
            Assert.Equal(lost == null ? EquipRefusal.MaxBreaks : null, answer.Refused);
            if (answer.Change is not { } change) continue;
            Assert.Equal(list.Select((copy, i) => new UsedItem(copy.Id, i == 0 ? lost!.Value : 0)), change.Used);
            // Nothing disappears without being named.
            Assert.Equal(has + copies.Sum(breaks => 1 + breaks), change.After.Breaks + lost);
        }
        // Without counting them, each copy names all it had.
        var plain = Spec.LimitBreak(Item(1, "sword"), [.. copies.Select((breaks, i) => Item(i + 2, "sword", breaks: breaks)).Reverse()]).Change!;
        Assert.Equal(copies.Select((breaks, i) => new UsedItem(i + 2, breaks)), plain.Used);
    }

    [Fact]
    public void CopiesUpToTheLimit()
    {
        var copies = Enumerable.Range(2, 11).Select(id => Item(id, "sword")).ToArray();
        Assert.Equal(10, Spec.LimitBreak(Item(1, "sword"), copies[..10]).Change!.After.Breaks);
        Assert.Equal(EquipRefusal.MaxBreaks, Spec.LimitBreak(Item(1, "sword"), copies).Refused);
        Assert.Null(Spec.LimitBreak(Item(1, "sword", breaks: 9), copies[..1]).Refused);
        Assert.Equal(EquipRefusal.MaxBreaks, Spec.LimitBreak(Item(1, "sword", breaks: 10), copies[..1]).Refused);
        Assert.Equal(EquipRefusal.MaxBreaks, Spec.LimitBreak(Item(1, "sword", breaks: 11), copies[..1]).Refused);
        Assert.Equal(EquipRefusal.BadCount, Spec.LimitBreak(Item(1, "sword"), []).Refused);
    }

    /// <summary>Wherever in the list it is, nothing of the list is used.</summary>
    [Fact]
    public void BlockedCopiesAreNeverUsed()
    {
        var item = Item(1, "sword");
        var good = Item(2, "sword");
        foreach (var (bad, reason) in new[]
        {
            (Item(3, "sword", locked: true), EquipRefusal.Locked), (Item(3, "sword", worn: new(1, 0)), EquipRefusal.Worn), (Item(3, "sword", worn: new(0, 0)), EquipRefusal.Worn),
            (Item(3, "axe"), EquipRefusal.OtherKind), (item, EquipRefusal.SameItem), (good, EquipRefusal.SameItem),
        })
        {
            foreach (var copies in new OwnedItem[][] { [bad, good], [good, bad] })
            {
                var answer = Spec.LimitBreak(item, copies);
                Assert.Equal((reason, null), (answer.Refused, answer.Shown));
            }
        }
    }

    [Theory]
    [InlineData(0, 10, null)]
    [InlineData(0, 11, EquipRefusal.MaxBreaks)]
    [InlineData(0, int.MaxValue, EquipRefusal.MaxBreaks)]
    [InlineData(9, 1, null)]
    [InlineData(9, 2, EquipRefusal.MaxBreaks)]
    [InlineData(10, 1, EquipRefusal.MaxBreaks)]
    [InlineData(int.MaxValue, 1, EquipRefusal.MaxBreaks)]
    [InlineData(0, 0, EquipRefusal.BadCount)]
    [InlineData(0, -1, EquipRefusal.BadCount)]
    public void StonesUpToTheLimit(int has, int breaks, EquipRefusal? refused)
    {
        var answer = Spec.LimitBreakWithStones(Item(1, "sword", breaks: has), breaks, Rich);
        Assert.Equal(refused, answer.Refused);
        if (refused == null) Assert.Equal((new ItemState(1, has + breaks), new ItemAmount("stone_physical", breaks)), (answer.Change!.After, Assert.Single(answer.Change.Costs)));
    }

    [Fact]
    public void OtherStones()
    {
        Assert.Equal([new("odd_support", 18)], Odd.LimitBreakWithStones(Item(1, "horn"), 3, Rich).Change!.Costs);
        var dear = new ItemWorkshop(OddRules with { StonesPerBreak = int.MaxValue }, [Horn]);
        Assert.Equal([new("odd_support", 4L * int.MaxValue)], dear.LimitBreakWithStones(Item(1, "horn"), 4, Rich).Change!.Costs);
    }

    [Fact]
    public void Crafts()
    {
        var change = Spec.Craft("craft_sword", 3, 1, Rich).Change!;
        Assert.Equal(("sword", 3, new ItemState(1, 0)), (change.Kind, change.Count, change.State));
        // The core stands in two lines: one amount, or each alone could seem to be paid.
        Assert.Equal([new("ore_physical", 60), new("core", 24), new("gold", 30_000)], change.Costs);
        var most = Odd.Craft("odd_recipe", int.MaxValue, 7, Rich).Change!;
        Assert.Equal([new("dust", (long)int.MaxValue * int.MaxValue)], most.Costs);
    }

    [Theory]
    [InlineData("craft_sword", 1, 0, EquipRefusal.ChapterNotWon)]
    [InlineData("craft_sword", 1, 1, null)]
    [InlineData("craft_sword", 1, 2, null)]
    [InlineData("craft_twig", 1, 0, null)]
    [InlineData("craft_twig", 0, 0, EquipRefusal.BadCount)]
    [InlineData("craft_twig", -1, 0, EquipRefusal.BadCount)]
    [InlineData("craft_twig", 99, 0, null)]
    [InlineData("craft_twig", 100, 0, EquipRefusal.BadCount)]
    [InlineData("Craft_twig", 1, 0, EquipRefusal.UnknownRecipe)]
    [InlineData("twig", 1, 0, EquipRefusal.UnknownRecipe)]
    [InlineData(null, 1, 0, EquipRefusal.UnknownRecipe)]
    public void CraftLimits(string? recipe, int count, int chapters, EquipRefusal? refused) => Assert.Equal(refused, Spec.Craft(recipe, count, chapters, Rich).Refused);

    [Fact]
    public void OtherChapter()
    {
        Assert.Equal(EquipRefusal.ChapterNotWon, Odd.Craft("odd_recipe", 1, 6, Rich).Refused);
        Assert.Null(Odd.Craft("odd_recipe", 1, 7, Rich).Refused);
    }

    [Theory]
    [MemberData(nameof(Broken))]
    public void BrokenRulesAreRefusedWhenLoading(string what) =>
        Assert.Equal("rules", Assert.Throws<ArgumentException>(() => new ItemWorkshop(BrokenRules[what](Rules), Kinds)).ParamName);

    [Fact]
    public void BrokenItemsAreRefusedWhenLoading()
    {
        foreach (var kind in new[]
        {
            Sword with { Id = " " }, Sword with { Stars = 2 }, Sword with { Stars = 6 }, Sword with { Type = (EquipType)5 }, Sword with { CooldownMs = 0 }, Sword with { PowerBp = -1 },
            Sword with { Stats = new(-1, 0, 0) }, Sword with { Stats = new(0, -1, 0) }, Sword with { Stats = new(0, 0, -1) }, Sword with { Stats = new(0, 0, int.MaxValue) },
            Sword with { Stats = new(0, int.MaxValue, 0) }, Sword with { Stats = new(int.MaxValue, 0, 0) }, Sword with { PowerBp = int.MaxValue },
        })
        {
            Assert.Throws<ArgumentException>(() => new ItemWorkshop(Rules with { Recipes = [] }, [kind]));
        }
        Assert.Throws<ArgumentException>(() => new ItemWorkshop(Rules, [.. Kinds, Sword]));
    }

    [Fact]
    public void BrokenSlotsAreRefused()
    {
        Spec.Check(Slots);
        foreach (var slots in new UnitSlot[][]
        {
            [], Slots[..2], [.. Slots, Slots[0]], [Slots[0], Slots[1], new((EquipType)5, 1, 1)], [Slots[0], Slots[1], new(EquipType.Heal, 0, 1)],
            [Slots[0], Slots[1], new(EquipType.Heal, 3, 2)], [Slots[0], Slots[1], new(EquipType.Heal, 3, 6)],
        })
        {
            Assert.Throws<ArgumentException>(() => Spec.Check(slots));
            Assert.Throws<ArgumentException>(() => Spec.Equip(Unit(slots: slots), 0, Item(1, "wand"), []));
        }
        Odd.Check([new(EquipType.Heal, 6, 6), new(EquipType.Heal, 1, 1)]);
    }

    /// <summary>The caller read something wrong. Going on would save nonsense.</summary>
    [Fact]
    public void ABrokenCallerIsStopped()
    {
        var item = Item(1, "wand");
        Assert.Throws<ArgumentException>(() => Spec.Equip(Unit(), 0, item, [item with { Id = 2, Worn = new(1, 0) }, item with { Id = 3, Worn = new(1, 0) }]));
        Assert.Throws<ArgumentException>(() => Spec.Equip(Unit(), 0, item, [item with { Worn = new(1, 1) }]));
        // The caller says nobody wears it, but another unit does.
        Assert.Throws<ArgumentException>(() => Spec.Equip(Unit(), 0, item, [item with { Worn = new(9, 0) }]));
        Assert.Throws<ArgumentException>(() => Spec.Equip(Unit(), 0, item with { Worn = new(8, 0) }, [item with { Worn = new(9, 0) }], takeFromOther: true));
        Assert.Throws<ArgumentOutOfRangeException>(() => Spec.Equip(Unit(breaks: -1), 0, item, []));
        foreach (var bad in new[] { item with { Kind = "?" }, Item(1, "wand", level: 0), Item(1, "wand", breaks: -1) })
        {
            Assert.Throws<ArgumentException>(() => Spec.Equip(Unit(), 0, bad, []));
            Assert.Throws<ArgumentException>(() => Spec.Enhance(bad, 2, Rich));
            Assert.Throws<ArgumentException>(() => Spec.LimitBreak(bad, []));
            Assert.Throws<ArgumentException>(() => Spec.LimitBreak(item, [bad with { Id = 2 }]));
            Assert.Throws<ArgumentException>(() => Spec.LimitBreakWithStones(bad, 1, Rich));
            Assert.Throws<ArgumentException>(() => Spec.NumbersOf(bad.Kind, bad.State));
        }
        Assert.Throws<ArgumentOutOfRangeException>(() => Spec.Craft("craft_twig", 1, -1, Rich));
    }

    [Fact]
    public void LaterChangesToTheListsDoNotReachIn()
    {
        var price = new List<CostLine> { new(1, "gold") };
        var stones = Each("stone");
        var rules = new ItemWorkshop(Last(Rules, line => line with { Cost = price }, 5) with { BreakStones = stones, Recipes = [new("r", "sword", 0, price)] }, Kinds);
        var ore = Each("ore");
        List<CostLine> byType = [new(1, ByType: ore)];
        var typed = new ItemWorkshop(Last(Rules, line => line with { Cost = byType }, 5) with { Recipes = [new("r", "sword", 0, byType)] }, Kinds);
        price.Clear();
        stones.Clear();
        ore.Clear();
        Assert.Equal([new("ore_physical", 1)], typed.Enhance(Item(1, "sword", 9), 10, Rich).Change!.Costs);
        Assert.Equal([new("ore_physical", 1)], typed.Craft("r", 1, 0, Rich).Change!.Costs);
        Assert.Equal([new("gold", 1)], rules.Enhance(Item(1, "sword", 9), 10, Rich).Change!.Costs);
        Assert.Equal([new("gold", 1)], rules.Craft("r", 1, 0, Rich).Change!.Costs);
        Assert.Equal([new("stone_physical", 1)], rules.LimitBreakWithStones(Item(1, "sword"), 1, Rich).Change!.Costs);
    }

    private static EquipRules Last(EquipRules rules, Func<LevelLine, LevelLine> change, int stars = 3) =>
        rules with { Stars = [.. rules.Stars.Select(line => line.Stars == stars ? line with { Levels = [.. line.Levels.SkipLast(1), change(line.Levels[^1])] } : line)] };

    private static EquipRules Price(EquipRules rules, CostLine line) => Last(rules, level => level with { Cost = [new(1, "gold"), line] });
}
