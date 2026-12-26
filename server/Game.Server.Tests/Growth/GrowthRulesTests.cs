using Game.Server.Growth;
using static Game.Server.Tests.Growth.GrowthSamples;

namespace Game.Server.Tests.Growth;

public sealed class GrowthRulesTests
{
    /// <summary>XP from the table in 7.2. Stats worked out apart with fractions, for the attacker of 7.4.</summary>
    [Theory]
    [InlineData(1, 0, 900, 465, 330)]
    [InlineData(20, 34_742, 1_988, 1_027, 729)]
    [InlineData(40, 217_847, 3_134, 1_619, 1_149)]
    [InlineData(60, 632_104, 4_280, 2_211, 1_569)]
    [InlineData(70, 946_706, 4_853, 2_507, 1_779)]
    [InlineData(90, 1_827_284, 6_000, 3_100, 2_200)]
    [InlineData(120, 3_874_638, 7_719, 3_988, 2_830)]
    public void SpecNumbers(int level, int xp, int hp, int atk, int def)
    {
        Assert.Equal(xp, Spec.TotalXp(level));
        Assert.Equal(new UnitStats(hp, atk, def), Spec.StatsOf(Kaeda, Unit(UnitTier.Star3, level).State));
    }

    [Fact]
    public void OtherNumbersOfTheCurve() =>
        Assert.Equal([0, 7, 16, 28, 42, 57, 74, 92, 111, 132, 154, 177], Enumerable.Range(1, 12).Select(Odd.TotalXp));

    /// <summary>7,719.10 x 1.38: everything is added first, then rounded down once. Boosts come on top as they are.</summary>
    [Theory]
    [InlineData(UnitTier.Awakened, 90, 0, 6_000, 3_100, 2_200)]
    [InlineData(UnitTier.Awakened, 90, 1, 6_240, 3_224, 2_288)]
    [InlineData(UnitTier.Awakened, 90, 5, 7_200, 3_720, 2_640)]
    [InlineData(UnitTier.Ascended, 90, 5, 7_800, 4_030, 2_860)]
    [InlineData(UnitTier.Ascended, 120, 7, 10_652, 5_503, 3_905)]
    public void BreaksAndTierRaiseStats(UnitTier tier, int level, int breaks, int hp, int atk, int def)
    {
        Assert.Equal(new UnitStats(hp, atk, def), Spec.StatsOf(Kaeda, Unit(tier, level, breaks: breaks).State));
        Assert.Equal(new UnitStats(hp + 11, atk + 12, def + 13), Spec.StatsOf(Kaeda, Unit(tier, level, breaks: breaks, boosts: new(11, 12, 13)).State));
    }

    [Theory]
    [InlineData(UnitTier.Star5, 1, 0, 303, 151, 27)]
    [InlineData(UnitTier.Awakened, 6, 2, 702, 351, 63)]
    [InlineData(UnitTier.Ascended, 11, 4, 1_170, 585, 105)]
    [InlineData(UnitTier.Ascended, 12, 0, 1_144, 572, 103)]
    public void OtherNumbersOfTheStats(UnitTier tier, int level, int breaks, int hp, int atk, int def) =>
        Assert.Equal(new UnitStats(hp, atk, def), Odd.StatsOf(OddUnit, Unit(tier, level, breaks: breaks).State));

    /// <summary>A unit from level 1 to its last form, paid by hand, with what the player has always just enough.</summary>
    [Fact]
    public void WholeLadderCostsWhatTheRulesSay()
    {
        var unit = Unit(UnitTier.Star3, 1);
        var bill = new Dictionary<string, long>();
        var xp = 0;
        foreach (var (cap, next) in new (int, Func<OwnedUnit, Func<string, long>, GrowthAnswer>?)[]
            { (40, (u, h) => Spec.Evolve(u, h)), (60, (u, h) => Spec.Evolve(u, h)), (70, (u, h) => Spec.Awaken(u, h)), (90, (u, h) => Spec.Ascend(u, h)) })
        {
            // Items worth more than needed: no more XP than to the cap may arrive.
            Pay(h => Spec.LevelUp(unit, [("xp_big", 2_000)], h));
            Assert.Equal((cap, 0), (unit.State.Level, unit.State.Xp));
            Pay(h => next!(unit, h));
            Assert.Equal(cap, unit.State.Level);
        }
        for (var i = 0; i < 7; i++) Pay(h => Spec.LimitBreakWithStone(unit, h));
        while (unit.State.Level < 120)
        {
            xp += 100_000;
            unit = unit with { State = Spec.AddBattleXp(unit, 100_000).After };
        }

        Assert.Equal(new GrowthState(UnitTier.Ascended, 120, 0, 7, 0, NoBoosts), unit.State);
        Assert.Equal(2_100_000, xp);
        // 217.847, 414.257, 314.602 and 880.578 thousand, each rounded up.
        Assert.Equal(218 + 415 + 315 + 881, bill["xp_big"]);
        bill.Remove("xp_big");
        Assert.Equal(
            new Dictionary<string, long>
            {
                ["small_fire"] = 10,
                ["medium_fire"] = 20,
                ["large_fire"] = 5,
                ["soul"] = 90,
                ["giant_fire_fragment"] = 5,
                ["raid_core"] = 10,
                ["gold"] = 780_000,
                ["break_stone"] = 7,
            },
            bill);

        void Pay(Func<Func<string, long>, GrowthAnswer> step)
        {
            var price = step(Rich).Change!.Costs;
            var change = step(Has([.. price.Select(cost => (cost.Item, cost.Count))])).Change!;
            Assert.Equal(price, change.Costs);
            foreach (var cost in change.Costs) bill[cost.Item] = bill.GetValueOrDefault(cost.Item) + cost.Count;
            unit = unit with { State = change.After };
        }
    }

    [Theory]
    [InlineData(UnitTier.Star3, 40)]
    [InlineData(UnitTier.Star4, 60)]
    [InlineData(UnitTier.Star5, 70)]
    [InlineData(UnitTier.Awakened, 90)]
    public void NextTierOnlyAtTheCap(UnitTier tier, int cap)
    {
        Assert.Equal(GrowthRefusal.LevelTooLow, Next(Unit(tier, cap - 1, xp: 1)).Refused);
        Assert.Null(Next(Unit(tier, cap - 1)).Change);
        foreach (var level in new[] { cap, cap + 1 }) // above it: the cap was lowered later
        {
            var before = Unit(tier, level, breaks: 3, luck: 9, boosts: new(7, 3, 6));
            var change = Next(before).Change!;
            Assert.Equal(before.State with { Tier = tier + 1 }, change.After);
            Assert.Null(change.Used);
        }

        GrowthAnswer Next(OwnedUnit unit) => tier < UnitTier.Star5 ? Spec.Evolve(unit, Rich) : tier == UnitTier.Star5 ? Spec.Awaken(unit, Rich) : Spec.Ascend(unit, Rich);
    }

    [Fact]
    public void EachCallRaisesOnlyItsOwnTier()
    {
        foreach (var tier in Enum.GetValues<UnitTier>())
        {
            var unit = Unit(tier, 120);
            Assert.Equal(tier < UnitTier.Star5 ? null : GrowthRefusal.WrongTier, Spec.Evolve(unit, Rich).Refused);
            Assert.Equal(tier == UnitTier.Star5 ? null : GrowthRefusal.WrongTier, Spec.Awaken(unit, Rich).Refused);
            Assert.Equal(tier == UnitTier.Awakened ? null : GrowthRefusal.WrongTier, Spec.Ascend(unit, Rich).Refused);
        }
    }

    [Fact]
    public void ATypeStopsAtItsLastTier()
    {
        Assert.Null(Spec.Evolve(Unit(UnitTier.Star4, 60, kind: Kaeda with { Type = UnitTier.Star4 }), Rich).Refused);
        Assert.Equal(GrowthRefusal.LastTier, Spec.Awaken(Unit(UnitTier.Star5, 70, kind: Kaeda with { Type = UnitTier.Star4 }), Rich).Refused);
        Assert.Equal(GrowthRefusal.LastTier, Spec.Ascend(Unit(UnitTier.Awakened, 90, kind: Kaeda with { Type = UnitTier.Awakened }), Rich).Refused);
        // The rules decide it, not the name of the type.
        Assert.Null(Odd.Awaken(Unit(UnitTier.Star5, 5, kind: OddUnit with { Type = UnitTier.Star4 }), Rich).Refused);
        Assert.Equal(GrowthRefusal.LastTier, Odd.Ascend(Unit(UnitTier.Awakened, 8, kind: OddUnit with { Type = UnitTier.Star4 }), Rich).Refused);
    }

    [Fact]
    public void PriceOfElementUnitAndWay()
    {
        var star5 = Unit(UnitTier.Star5, 70);
        Assert.Equal([new("soul", 30), new("giant_fire_fragment", 5), new("gold", 200_000)], Spec.Awaken(star5, Rich).Change!.Costs);
        Assert.Equal([new("soul", 180), new("gold", 200_000)], Spec.Awaken(star5, Rich, way: 1).Change!.Costs);
        Assert.Equal(GrowthRefusal.UnknownWay, Spec.Awaken(star5, Rich, way: 2).Refused);
        Assert.Equal(GrowthRefusal.UnknownWay, Spec.Awaken(star5, Rich, way: -1).Refused);
        var dark = Unit(UnitTier.Star3, 40, kind: Kaeda with { Element = UnitElement.Dark });
        Assert.Equal([new("small_dark", 10), new("medium_dark", 5), new("gold", 20_000)], Spec.Evolve(dark, Rich).Change!.Costs);
        Assert.Equal([new("scale", 3), new("odd_water", 4)], Odd.Awaken(Unit(UnitTier.Star5, 5, kind: OddUnit), Rich, way: 1).Change!.Costs);
        Assert.Equal([new("root", 9)], Odd.Ascend(Unit(UnitTier.Awakened, 8, kind: OddUnit), Rich).Change!.Costs);
    }

    /// <summary>One too few of any item: refused, nothing to charge, but the screen still knows the price and the gap.</summary>
    [Fact]
    public void MissingItems()
    {
        var star3 = Unit(UnitTier.Star3, 40);
        var full = Spec.Evolve(star3, Has(("small_fire", 10), ("medium_fire", 5), ("gold", 20_000)));
        Assert.Null(full.Refused);
        Assert.Empty(full.Missing);
        foreach (var lacking in full.Change!.Costs)
        {
            var answer = Spec.Evolve(star3, item => full.Change.Costs.Single(cost => cost.Item == item).Count - (item == lacking.Item ? 1 : 0));
            Assert.Equal((GrowthRefusal.NotEnough, null), (answer.Refused, answer.Change));
            Assert.Equal([new(lacking.Item, 1)], answer.Missing);
            Assert.Equal((full.Change.After, full.Change.StatsAfter), (answer.Shown!.After, answer.Shown.StatsAfter));
            Assert.Equal(full.Change.Costs, answer.Shown.Costs);
        }
        // A debt is not more missing than nothing at all.
        Assert.Equal([new("break_stone", 1)], Spec.LimitBreakWithStone(star3, _ => -5).Missing);
        Assert.Equal(GrowthRefusal.NotEnough, Spec.LevelUp(Unit(UnitTier.Star3, 1), [("xp_big", 2)], Has(("xp_big", 1))).Refused);
        Assert.Equal(GrowthRefusal.NotEnough, Spec.Boost(star3, "boost_hp", 2, Has(("boost_hp", 1))).Refused);
        // The same item in two lines counts together.
        Assert.Equal(GrowthRefusal.NotEnough, Spec.LevelUp(Unit(UnitTier.Star3, 1), [("xp_big", 1), ("xp_big", 1)], Has(("xp_big", 1))).Refused);
        Assert.Equal([new("xp_big", 2)], Spec.LevelUp(Unit(UnitTier.Star3, 1), [("xp_big", 1), ("xp_big", 1)], Has(("xp_big", 2))).Change!.Costs);
    }

    /// <summary>Level 1 needs 40, level 2 needs 121.</summary>
    [Theory]
    [InlineData(39, 1, 39)]
    [InlineData(40, 2, 0)]
    [InlineData(160, 2, 120)]
    [InlineData(161, 3, 0)]
    public void XpRaisesLevels(int xp, int level, int rest)
    {
        var change = Spec.AddBattleXp(Unit(UnitTier.Star3, 1), xp);
        Assert.Equal((level, rest), (change.After.Level, change.After.Xp));
        // In two parts the same.
        var half = Spec.AddBattleXp(Unit(UnitTier.Star3, 1), 17).After;
        Assert.Equal(change.After, Spec.AddBattleXp(Unit(UnitTier.Star3, 1) with { State = half }, xp - 17).After);
    }

    [Fact]
    public void SameElementGivesMore()
    {
        Assert.Equal(1_500, Xp(Spec.LevelUp(Unit(UnitTier.Star3, 1), [("xp_fire", 1)], Rich)));
        Assert.Equal(1_000, Xp(Spec.LevelUp(Unit(UnitTier.Star3, 1, kind: Kaeda with { Element = UnitElement.Dark }), [("xp_fire", 1)], Rich)));
        Assert.Equal(1_000, Xp(Spec.LevelUp(Unit(UnitTier.Star3, 1), [("xp_big", 1)], Rich)));
        // 27 XP: 16 for level 3 and 11 more.
        var odd = Odd.LevelUp(Unit(UnitTier.Star5, 1, kind: OddUnit), [("wet_loaf", 1)], Rich).Change!.After;
        Assert.Equal((3, 11), (odd.Level, odd.Xp));

        static int Xp(GrowthAnswer answer) => Spec.TotalXp(answer.Change!.After.Level) + answer.Change.After.Xp;
    }

    /// <summary>Level 39 to 40 needs 14,052. Items that are not needed are not taken, the rest of the last one comes back.</summary>
    [Fact]
    public void ExtraXpComesBack()
    {
        var step = Spec.TotalXp(40) - Spec.TotalXp(39);
        Assert.Equal(14_052, step);
        var unit = Unit(UnitTier.Star3, 39);
        var one = Spec.LevelUp(unit, [("xp_big", 14)], Rich).Change!;
        Assert.Equal((39, 14_000), (one.After.Level, one.After.Xp));
        Assert.Empty(one.Gives);

        var change = Spec.LevelUp(unit, [("xp_big", 999), ("xp_small", 999)], Rich).Change!;
        Assert.Equal((40, 0), (change.After.Level, change.After.Xp));
        Assert.Equal([new("xp_big", 15)], change.Costs);
        Assert.Equal([new("xp_small", 9)], change.Gives); // 948 too much
        Assert.Equal(48, change.LostXp);

        // 10 x 1,500 is 948 too much, which is 632 without the bonus. Else XP items could be multiplied.
        var fire = Spec.LevelUp(unit, [("xp_fire", 999)], Rich).Change!;
        Assert.Equal([new("xp_fire", 10)], fire.Costs);
        Assert.Equal([new("xp_small", 6)], fire.Gives);
        Assert.Equal(32, fire.LostXp);

        // The second kind has to fill only what the first left: 4,052, so 3 x 1,500. 448 too much is 298 without the bonus.
        var two = Spec.LevelUp(unit, [("xp_big", 10), ("xp_fire", 999)], Rich).Change!;
        Assert.Equal([new("xp_big", 10), new("xp_fire", 3)], two.Costs);
        Assert.Equal([new("xp_small", 2)], two.Gives);
        Assert.Equal(98, two.LostXp);

        // Nothing is left for the second: it is not on the bill, not even with 0.
        Assert.Equal([new("xp_big", 14)], Spec.LevelUp(Unit(UnitTier.Star3, 39, xp: 52), [("xp_big", 14), ("xp_small", 5)], Rich).Change!.Costs);

        // Exactly enough.
        var exact = Spec.LevelUp(Unit(UnitTier.Star3, 39, xp: 52), [("xp_big", 14)], Rich).Change!;
        Assert.Equal((40, 0, 0), (exact.After.Level, exact.After.Xp, exact.LostXp));
        Assert.Empty(exact.Gives);
    }

    /// <summary>7 with the bonus is 10.5, and counts as 10. Three sizes to give back: the largest first.</summary>
    [Fact]
    public void OddSizesOfXpItems()
    {
        var growth = Of(Rules with { XpItems = [new("nine", 9, null), new("three", 3, null), new("big", 27, null), new("seven", 7, UnitElement.Fire)] });
        var exact = growth.LevelUp(Lacks(60), [("seven", 99)], Rich).Change!;
        Assert.Equal([new("seven", 6)], exact.Costs);
        Assert.Empty(exact.Gives);
        Assert.Equal((40, 0), (exact.After.Level, exact.LostXp));
        Assert.Equal((39, 14_051), Reached(growth.LevelUp(Lacks(61), [("seven", 6)], Rich)));

        var change = growth.LevelUp(Lacks(28), [("big", 99)], Rich).Change!;
        Assert.Equal([new("big", 2)], change.Costs);
        Assert.Equal([new("nine", 2), new("three", 2)], change.Gives); // 26 too much
        Assert.Equal(2, change.LostXp);

        static OwnedUnit Lacks(int xp) => Unit(UnitTier.Star3, 39, xp: 14_052 - xp);

        static (int, int) Reached(GrowthAnswer answer) => (answer.Change!.After.Level, answer.Change.After.Xp);
    }

    /// <summary>The level cap was lowered later, so the unit has XP at its cap or a level above it. Both stay, and count after the next tier.</summary>
    [Fact]
    public void LeftoverXpAtACapStays()
    {
        var unit = Unit(UnitTier.Star3, 40, xp: 500);
        var idle = Spec.AddBattleXp(unit, 100);
        Assert.Equal((unit.State, 100), (idle.After, idle.LostXp));
        var evolved = Spec.Evolve(unit, Rich).Change!.After;
        Assert.Equal(unit.State with { Tier = UnitTier.Star4 }, evolved);
        var step = Spec.TotalXp(41) - Spec.TotalXp(40);
        Assert.Equal((40, step - 1), At(Spec.AddBattleXp(unit with { State = evolved }, step - 501)));
        Assert.Equal((41, 0), At(Spec.AddBattleXp(unit with { State = evolved }, step - 500)));

        var above = Unit(UnitTier.Star3, 45, xp: 500);
        var same = Spec.AddBattleXp(above, 100);
        Assert.Equal((above.State, 100), (same.After, same.LostXp));

        static (int, int) At(GrowthChange change) => (change.After.Level, change.After.Xp);
    }

    /// <summary>Ruling R41: only used items come back. Else units at their cap would make XP items for ever.</summary>
    [Fact]
    public void BattleXpOverTheCapIsLost()
    {
        Lost(Spec.AddBattleXp(Unit(UnitTier.Star3, 40), 1_000), 40, 0, 1_000);
        Lost(Spec.AddBattleXp(Unit(UnitTier.Ascended, 120), int.MaxValue), 120, 0, int.MaxValue);
        Lost(Spec.AddBattleXp(Unit(UnitTier.Star3, 39), 14_051), 39, 14_051, 0);
        Lost(Spec.AddBattleXp(Unit(UnitTier.Star3, 39), 14_052), 40, 0, 0);
        Lost(Spec.AddBattleXp(Unit(UnitTier.Star3, 39), 14_052 + 2_345), 40, 0, 2_345);
        Lost(Odd.AddBattleXp(Unit(UnitTier.Awakened, 8, kind: OddUnit), 19), 8, 0, 19);
        // The limit of items is none for battles: below the cap of 120 nothing is lost.
        Lost(Spec.AddBattleXp(Unit(UnitTier.Ascended, 90), 1_000), 90, 1_000, 0);
        Lost(Spec.AddBattleXp(Unit(UnitTier.Ascended, 89), Spec.TotalXp(90) - Spec.TotalXp(89) + 7), 90, 7, 0);
        Assert.Throws<ArgumentOutOfRangeException>(() => Spec.AddBattleXp(Unit(UnitTier.Star3, 39), -1));

        static void Lost(GrowthChange change, int level, int xp, int lost)
        {
            Assert.Equal((level, xp, lost), (change.After.Level, change.After.Xp, change.LostXp));
            Assert.Empty(change.Gives);
            Assert.Empty(change.Costs);
        }
    }

    /// <summary>The screen can warn before a grown duplicate is gone.</summary>
    [Fact]
    public void PreviewSaysWhatADuplicateLoses()
    {
        var growth = new UnitGrowth(Rules, (luck, duplicate, _, _) => Math.Min(luck + duplicate, 60));
        var other = Unit(UnitTier.Awakened, 80, xp: 12, breaks: 3, luck: 9, boosts: new(7, 6, 3), id: 2);
        Assert.Equal(new UsedUnit(2, other.State, KeptLuck: 9, LostLuck: 0), growth.LimitBreak(Unit(UnitTier.Star5, 1, luck: 51), other).Shown!.Used);
        Assert.Equal(new UsedUnit(2, other.State, 8, 1), growth.LimitBreak(Unit(UnitTier.Star5, 1, luck: 52), other).Shown!.Used);
        Assert.Equal(new UsedUnit(2, other.State, 0, 9), growth.LimitBreak(Unit(UnitTier.Star5, 1, luck: 60), other).Shown!.Used);
        // Its own breaks count for nothing, neither as breaks nor as tokens.
        var unit = Unit(UnitTier.Star5, 1, breaks: 1, luck: 51);
        Assert.Equal(unit.State with { Breaks = 2, Luck = 60 }, growth.LimitBreak(unit, other).Change!.After);
        var trade = growth.TradeDuplicate(Unit(UnitTier.Ascended, 1, breaks: 7, luck: 5), other).Change!;
        Assert.Equal(new UsedUnit(2, other.State, 0, 9), trade.Used);
        Assert.Equal([new("dupe_token", 50)], trade.Gives);
    }

    [Fact]
    public void XpItemsHelpOnlyToTheirCap()
    {
        Assert.Equal(90, Spec.LevelUp(Unit(UnitTier.Ascended, 89), [("xp_big", 9_999)], Rich).Change!.After.Level);
        Assert.Equal(GrowthRefusal.OnlyBattles, Spec.LevelUp(Unit(UnitTier.Ascended, 90), [("xp_big", 1)], Rich).Refused);
        Assert.Equal(91, Spec.AddBattleXp(Unit(UnitTier.Ascended, 90), 60_000).After.Level);
        Assert.Equal(GrowthRefusal.LevelCap, Spec.LevelUp(Unit(UnitTier.Awakened, 90), [("xp_big", 1)], Rich).Refused);
        Assert.Equal(GrowthRefusal.LevelCap, Spec.LevelUp(Unit(UnitTier.Ascended, 120), [("xp_big", 1)], Rich).Refused);
        Assert.Equal(9, Odd.LevelUp(Unit(UnitTier.Ascended, 1, kind: OddUnit), [("loaf", 99)], Rich).Change!.After.Level);
        Assert.Equal(GrowthRefusal.OnlyBattles, Odd.LevelUp(Unit(UnitTier.Ascended, 9, kind: OddUnit), [("loaf", 99)], Rich).Refused);
    }

    [Fact]
    public void NonsenseIsRefused()
    {
        var unit = Unit(UnitTier.Star3, 1);
        Assert.Equal(GrowthRefusal.BadCount, Spec.LevelUp(unit, [], Rich).Refused);
        Assert.Equal(GrowthRefusal.BadCount, Spec.LevelUp(unit, [("xp_big", 1), ("xp_big", 0)], Rich).Refused);
        Assert.Equal(GrowthRefusal.BadCount, Spec.LevelUp(unit, [("xp_big", int.MinValue)], Rich).Refused);
        Assert.Equal(GrowthRefusal.UnknownItem, Spec.LevelUp(unit, [("gold", 1)], Rich).Refused);
        Assert.Equal(GrowthRefusal.UnknownItem, Spec.LevelUp(unit, [("XP_BIG", 1)], Rich).Refused);
        Assert.Equal(GrowthRefusal.UnknownItem, Spec.Boost(unit, "xp_big", 1, Rich).Refused);
        Assert.Equal(GrowthRefusal.BadCount, Spec.Boost(unit, "boost_hp", 0, Rich).Refused);
        Assert.Equal(GrowthRefusal.BadCount, Spec.Boost(unit, "boost_hp", -1, Rich).Refused);
        foreach (var broken in new[]
        {
            unit.State with { Level = 0 }, unit.State with { Xp = -1 }, unit.State with { Breaks = -1 }, unit.State with { Luck = -1 },
            unit.State with { Boosts = new(0, 0, -1) }, unit.State with { Tier = (UnitTier)9 },
        })
        {
            Assert.ThrowsAny<ArgumentException>(() => Spec.LimitBreakWithStone(unit with { State = broken }, Rich));
        }
    }

    [Theory]
    [InlineData(UnitTier.Star3, 5)]
    [InlineData(UnitTier.Awakened, 5)]
    [InlineData(UnitTier.Ascended, 7)]
    public void BreaksEndAtTheMost(UnitTier tier, int most)
    {
        var last = Unit(tier, 1, breaks: most - 1, luck: 4);
        var other = Unit(UnitTier.Star5, 1, luck: 3, id: 2);
        var stone = Spec.LimitBreakWithStone(last, Has(("break_stone", 1))).Change!;
        Assert.Equal(last.State with { Breaks = most }, stone.After);
        Assert.Equal([new("break_stone", 1)], stone.Costs);
        var change = Spec.LimitBreak(last, other).Change!;
        Assert.Equal(last.State with { Breaks = most, Luck = 7 }, change.After);
        Assert.Equal(new UsedUnit(2, other.State, KeptLuck: 3, LostLuck: 0), change.Used);
        Assert.Empty(change.Costs);
        foreach (var breaks in new[] { most, most + 1 })
        {
            var full = last with { State = last.State with { Breaks = breaks } };
            Assert.Equal(GrowthRefusal.MaxBreaks, Spec.LimitBreakWithStone(full, Rich).Refused);
            Assert.Equal(GrowthRefusal.MaxBreaks, Spec.LimitBreak(full, other).Refused);
        }
    }

    /// <summary>The Luck cap is a rule of the Luck system: it gets the present stars and whether the unit was farmed.</summary>
    [Fact]
    public void LuckIsAskedFor()
    {
        var asked = new List<(int, int, int, bool)>();
        var growth = new UnitGrowth(Rules, (luck, duplicate, stars, farmed) =>
        {
            asked.Add((luck, duplicate, stars, farmed));
            return 42;
        });
        foreach (var tier in Enum.GetValues<UnitTier>())
        {
            var kind = Kaeda with { Farmed = tier == UnitTier.Star4 };
            Assert.Equal(42, growth.LimitBreak(Unit(tier, 1, luck: 8, kind: kind), Unit(UnitTier.Star5, 1, luck: 5, id: 2, kind: kind)).Change!.After.Luck);
        }
        Assert.Equal([(8, 5, 3, false), (8, 5, 4, true), (8, 5, 5, false), (8, 5, 5, false), (8, 5, 5, false)], asked);
    }

    [Fact]
    public void ProtectedUnitsAreNotUsedUp()
    {
        var other = Unit(UnitTier.Star5, 1, id: 2);
        foreach (var (duplicate, reason) in new[]
        {
            (other with { Id = 1 }, GrowthRefusal.SameUnit), (other with { Kind = OddUnit }, GrowthRefusal.OtherKind),
            (other with { Locked = true }, GrowthRefusal.Locked), (other with { Equipped = true }, GrowthRefusal.Equipped),
            (other with { InTeam = true }, GrowthRefusal.InTeam),
        })
        {
            foreach (var answer in new[] { Spec.LimitBreak(Unit(UnitTier.Star5, 1), duplicate), Spec.TradeDuplicate(Unit(UnitTier.Ascended, 1, breaks: 7), duplicate) })
            {
                Assert.Equal((reason, null, null), (answer.Refused, answer.Change, answer.Shown));
            }
        }
        // Only what would be used up is protected.
        var busy = Unit(UnitTier.Star5, 1) with { Locked = true, Equipped = true, InTeam = true };
        Assert.Null(Spec.LimitBreak(busy, other).Refused);
        Assert.Null(Spec.LevelUp(busy, [("xp_big", 1)], Rich).Refused);
    }

    [Theory]
    [InlineData(UnitTier.Star4, 5, 1)]
    [InlineData(UnitTier.Star5, 5, 10)]
    [InlineData(UnitTier.Awakened, 5, 10)]
    [InlineData(UnitTier.Ascended, 7, 50)]
    public void DuplicatesBecomeTokensOnlyWhenNoBreakIsLeft(UnitTier type, int most, int tokens)
    {
        var kind = Kaeda with { Type = type };
        var other = Unit(UnitTier.Star5, 1, id: 2, luck: 5, kind: kind);
        // In its first tier: a unit that can still ascend keeps the duplicate for later.
        Assert.Equal(GrowthRefusal.CanStillBreak, Spec.TradeDuplicate(Unit(UnitTier.Star5, 1, breaks: most - 1, kind: kind), other).Refused);
        var unit = Unit(UnitTier.Star5, 1, breaks: most, luck: 2, kind: kind);
        var change = Spec.TradeDuplicate(unit, other).Change!;
        Assert.Equal([new("dupe_token", tokens)], change.Gives);
        Assert.Equal((unit.State, 2L), (change.After, change.Used!.Id));
        Assert.Empty(change.Costs);
    }

    [Theory]
    [InlineData(0, 400, 150, 150)]
    [InlineData(1, 520, 195, 195)]
    [InlineData(4, 880, 330, 330)]
    [InlineData(5, 1_000, 375, 375)]
    [InlineData(7, 1_240, 465, 465)]
    public void BoostRoomGrowsWithBreaks(int breaks, int hp, int atk, int def)
    {
        var unit = Unit(UnitTier.Ascended, 1, breaks: breaks);
        Assert.Equal(new UnitStats(hp, atk, def), Spec.BoostRoom(unit.State));
        var change = Spec.Boost(unit, "boost_atk", 9_999, Rich).Change!;
        Assert.Equal(new UnitStats(0, atk, 0), change.After.Boosts);
        Assert.Equal([new("boost_atk", atk / 3)], change.Costs);
        Assert.Equal(atk, change.StatsAfter.Atk - change.StatsBefore.Atk);
        Assert.Equal(GrowthRefusal.BoostsFull, Spec.Boost(unit with { State = change.After }, "boost_atk", 1, Rich).Refused);
        Assert.Null(Spec.Boost(unit with { State = change.After }, "boost_def", 1, Rich).Refused);
    }

    [Fact]
    public void BoostsStopAtTheRoom()
    {
        // 57 x 7 is 399: the 58th fits only in part.
        var unit = Unit(UnitTier.Star3, 1);
        Assert.Equal(399, Spec.Boost(unit, "boost_hp", 57, Rich).Change!.After.Boosts.Hp);
        var full = Spec.Boost(unit, "boost_hp", int.MaxValue, Rich).Change!;
        Assert.Equal((400, 58), (full.After.Boosts.Hp, full.Costs[0].Count));
        Assert.Equal(9, Spec.Boost(unit, "boost_atk_king", 1, Rich).Change!.After.Boosts.Atk);

        // An item for two stats: it is of use while one of them has room. More than the room, because it shrank later, stays.
        var odd = Unit(UnitTier.Star5, 1, breaks: 1, boosts: new(130, 14, 60), kind: OddUnit);
        Assert.Equal(new UnitStats(120, 24, 36), Odd.BoostRoom(odd.State));
        var both = Odd.Boost(odd, "mixed", 50, Rich).Change!;
        Assert.Equal((new UnitStats(130, 24, 60), 5L), (both.After.Boosts, both.Costs[0].Count));
        Assert.Equal(GrowthRefusal.BoostsFull, Odd.Boost(odd with { State = both.After }, "mixed", 1, Rich).Refused);
    }

    [Fact]
    public void OtherNumbersOfTheRest()
    {
        var unit = Unit(UnitTier.Ascended, 1, breaks: 3, kind: OddUnit);
        var other = Unit(UnitTier.Star5, 1, id: 2, kind: OddUnit);
        Assert.Equal([new("odd_stone", 1)], Odd.LimitBreakWithStone(unit, Rich).Change!.Costs);
        Assert.Equal(GrowthRefusal.CanStillBreak, Odd.TradeDuplicate(unit, other).Refused);
        var full = unit with { State = unit.State with { Breaks = 4 } };
        Assert.Equal(GrowthRefusal.MaxBreaks, Odd.LimitBreakWithStone(full, Rich).Refused);
        Assert.Equal([new("odd_token", 13)], Odd.TradeDuplicate(full, other).Change!.Gives);
        // 14 are needed: 10 from the first, then 27 from the one with the bonus.
        var cap = Odd.LevelUp(Unit(UnitTier.Star5, 4, kind: OddUnit), [("loaf", 1), ("wet_loaf", 8)], Rich).Change!;
        Assert.Equal([new("loaf", 1), new("wet_loaf", 1)], cap.Costs);
        Assert.Equal([new("crumb", 1)], cap.Gives); // 23 too much is 8 without the bonus
        Assert.Equal(3, cap.LostXp);
    }

    /// <summary>The curve got flatter while the unit had more XP than a level now needs.</summary>
    [Fact]
    public void ACurveThatWasLoweredLater()
    {
        var unit = Unit(UnitTier.Star5, 4, xp: 500, kind: OddUnit);
        var change = Odd.LevelUp(unit, [("crumb", 5)], Rich).Change!;
        Assert.Equal((5, 0), (change.After.Level, change.After.Xp));
        Assert.Equal([new("crumb", 1)], change.Costs);
    }

    [Fact]
    public void LargestNumbers()
    {
        var most = int.MaxValue;
        var growth = Of(Rules with { XpItems = [new("one", 1, null), new("all", most, UnitElement.Fire)], SameElementBp = most, BoostItems = [new("much", new(most, most, most))] });
        var change = growth.LevelUp(Unit(UnitTier.Star3, 1), [("all", most)], Rich).Change!;
        Assert.Equal((40, 0), (change.After.Level, change.After.Xp));
        Assert.Equal([new("all", 1)], change.Costs);
        // 217,847 of 461,168,601,413,242 are used, so no whole point of the item's own.
        Assert.Equal([new("one", most - 2)], change.Gives);
        Assert.Equal(new UnitStats(400, 150, 150), growth.Boost(Unit(UnitTier.Star3, 1), "much", most, Rich).Change!.After.Boosts);
        var giant = Kaeda with { Stats = new(1_500_000_000, 1, 0) };
        Assert.Equal(1_800_000_000, Spec.StatsOf(giant, Unit(UnitTier.Awakened, 90, breaks: 5).State).Hp);
        Assert.Throws<OverflowException>(() => Spec.StatsOf(giant, Unit(UnitTier.Ascended, 120, breaks: 7).State));
    }

    public static TheoryData<string> Broken { get; } = [.. BrokenRules.Keys];

    private static Dictionary<string, Func<GrowthRules, GrowthRules>> BrokenRules => new()
    {
        ["no tiers"] = r => r with { Tiers = [] },
        ["gap"] = r => r with { Tiers = [r.Tiers[0], .. r.Tiers.Skip(2)] },
        ["tier twice"] = r => r with { Tiers = [r.Tiers[0], .. r.Tiers] },
        ["unknown tier"] = r => r with { Tiers = [.. r.Tiers.SkipLast(1), r.Tiers[3] with { Tier = UnitTier.Ascended, LevelCap = 100 }, r.Tiers[4] with { Tier = (UnitTier)5 }] },
        ["cap does not rise"] = r => Tier(r, 1, t => t with { LevelCap = 40 }),
        ["cap 0"] = r => Tier(r, 0, t => t with { LevelCap = 0 }),
        ["breaks below 0"] = r => Tier(r, 0, t => t with { MaxBreaks = -1 }),
        ["fewer breaks"] = r => Tier(r, 4, t => t with { MaxBreaks = 4 }),
        ["bonus below 0"] = r => Tier(r, 0, t => t with { StatBonusBp = -1 }),
        ["bonus falls"] = r => Tier(r, 0, t => t with { StatBonusBp = 1 }),
        ["no price"] = r => Tier(r, 2, t => t with { Ways = [] }),
        ["empty price"] = r => Tier(r, 2, t => t with { Ways = [t.Ways[0], []] }),
        ["price of the last"] = r => Tier(r, 4, t => t with { Ways = [[new(1, "gold")]] }),
        ["costs 0"] = r => Price(r, new(0, "gold")),
        ["costs less than 0"] = r => Price(r, new(-1, "gold")),
        ["costs nothing named"] = r => Price(r, new(1)),
        ["costs a blank"] = r => Price(r, new(1, " ")),
        ["costs two named"] = r => Price(r, new(1, "gold", OfUnit: true)),
        ["costs two named 2"] = r => Price(r, new(1, "gold", Each("x"))),
        ["an element is missing"] = r => Price(r, new(1, ByElement: new Dictionary<UnitElement, string> { [UnitElement.Fire] = "x" })),
        ["no types"] = r => r with { Types = [] },
        ["type twice"] = r => r with { Types = [r.Types[0], .. r.Types] },
        ["type unknown"] = r => r with { Types = [r.Types[0] with { Type = (UnitTier)7 }] },
        ["last not there"] = r => r with { Types = [r.Types[0] with { Last = (UnitTier)5 }] },
        ["last not there 2"] = r => r with { Types = [r.Types[0] with { Last = (UnitTier)(-1) }] },
        ["no tokens"] = r => r with { Types = [r.Types[0] with { DupeTokens = 0 }] },
        ["XP item gives 0"] = r => r with { XpItems = [r.XpItems[0], new("x", 0, null)] },
        ["XP item of no element"] = r => r with { XpItems = [r.XpItems[0], new("x", 1, (UnitElement)9)] },
        ["no XP item to give back"] = r => r with { XpItems = [new("x", 1, UnitElement.Fire)] },
        ["sizes do not divide"] = r => r with { XpItems = [new("x", 3, null), new("y", 10, null)] },
        ["sizes do not divide 2"] = r => r with { XpItems = [new("x", 2, null), new("y", 3, null), new("z", 12, null)] },
        ["item without id"] = r => r with { XpItems = [new("", 1, null)] },
        ["item twice"] = r => r with { XpItems = [r.XpItems[0], new("break_stone", 1, null)] },
        ["same element gives less"] = r => r with { SameElementBp = 9_999 },
        ["XP items never help"] = r => r with { ItemLevelCap = 1 },
        ["boost gives nothing"] = r => r with { BoostItems = [new("x", NoBoosts)] },
        ["boost takes"] = r => r with { BoostItems = [new("x", new(5, -1, 0))] },
        ["room below 0"] = r => r with { BoostRoom = new(1, 1, -1) },
        ["room starts below 0"] = r => r with { BoostStartBp = -1 },
        ["room falls"] = r => r with { BoostPerBreakBp = -1 },
        ["stat level 1"] = r => r with { StatLevel = 1 },
        ["stats fall"] = r => r with { StatStartBp = 10_001 },
        ["stats start below 0"] = r => r with { StatStartBp = -1 },
        ["breaks take stats"] = r => r with { StatPerBreakBp = -1 },
        ["no break at once"] = r => r with { MostBreaksAtOnce = 0 },
        ["more at once than a request holds"] = r => r with { MostBreaksAtOnce = 21 },
        ["no stone"] = r => r with { BreakStone = "" },
        ["no token"] = r => r with { DupeToken = " " },
        ["levels for nothing"] = r => r with { XpFactor = 0 },
        ["curve falls"] = r => r with { XpPowerTenths = -1 },
        ["curve too steep"] = r => r with { XpPowerTenths = 101 },
        ["too much XP"] = r => r with { XpFactor = 40_000 },
        ["endless levels"] = r => Tier(r, 4, t => t with { LevelCap = int.MaxValue }),
    };

    [Theory]
    [MemberData(nameof(Broken))]
    public void BrokenRulesAreRefusedWhenLoading(string what) =>
        Assert.Equal("rules", Assert.Throws<ArgumentException>(() => Of(BrokenRules[what](Rules))).ParamName);

    [Fact]
    public void BrokenUnitsAreRefusedWhenLoading()
    {
        Spec.Check(Kaeda);
        // It never awakens, so nobody misses the fragment.
        Spec.Check(Kaeda with { Type = UnitTier.Star4, Fragment = null });
        foreach (var kind in new[]
        {
            Kaeda with { Id = "" }, Kaeda with { Type = UnitTier.Star3 }, Kaeda with { Element = (UnitElement)5 }, Kaeda with { Fragment = null },
            Kaeda with { Type = UnitTier.Awakened, Fragment = " " }, Kaeda with { Stats = new(0, 1, 1) }, Kaeda with { Stats = new(1, 0, 1) }, Kaeda with { Stats = new(1, 1, -1) },
        })
        {
            Assert.Throws<ArgumentException>(() => Spec.Check(kind));
            Assert.Throws<ArgumentException>(() => Spec.LimitBreakWithStone(Unit(UnitTier.Star5, 1, kind: kind), Rich));
        }
    }

    [Fact]
    public void LaterChangesToTheListsDoNotReachIn()
    {
        var way = new List<CostLine> { new(1, "gold") };
        var growth = Of(Tier(Rules, 0, t => t with { Ways = [way] }));
        way.Clear();
        Assert.Equal([new("gold", 1)], growth.Evolve(Unit(UnitTier.Star3, 40), Rich).Change!.Costs);
    }

    private static GrowthRules Tier(GrowthRules rules, int index, Func<TierLine, TierLine> change) =>
        rules with { Tiers = [.. rules.Tiers.Select((tier, i) => i == index ? change(tier) : tier)] };

    private static GrowthRules Price(GrowthRules rules, CostLine line) => Tier(rules, 2, t => t with { Ways = [[new(1, "gold"), line]] });
}
