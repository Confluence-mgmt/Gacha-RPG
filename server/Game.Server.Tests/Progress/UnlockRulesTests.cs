using Game.Server.Progress;
using static Game.Server.Tests.Progress.ProgressSamples;

namespace Game.Server.Tests.Progress;

public sealed class UnlockRulesTests
{
    private static readonly StageBook Stages = new(SpecStages);
    private static readonly UnlockBook Table = new(SpecUnlocks, Stages);

    /// <summary>The table of 5.2 written out again: how many Normal stages, which rank, which unit. Just below in each, and at it.</summary>
    [Theory]
    [InlineData(Feature.DailyMissions, 3, 1, false, false)]
    [InlineData(Feature.Shop, 3, 1, false, false)]
    [InlineData(Feature.EquipmentUpgrade, 5, 1, false, false)]
    [InlineData(Feature.Friends, 10, 1, false, false)]
    [InlineData(Feature.Coop, 10, 1, false, false)]
    [InlineData(Feature.GiantBosses, 10, 1, false, false)]
    [InlineData(Feature.Arena, 0, 10, false, false)]
    [InlineData(Feature.Awakening, 20, 1, false, false)]
    [InlineData(Feature.Guilds, 0, 15, false, false)]
    [InlineData(Feature.WeeklyRaid, 0, 20, true, false)]
    [InlineData(Feature.Ascension, 0, 1, false, true)]
    public void EveryRow(Feature feature, int won, int rank, bool awakened, bool ascended)
    {
        Assert.True(IsOpen(won, rank, awakened, ascended));
        if (won > 0) Assert.False(IsOpen(won - 1, 99, true, true));
        if (rank > 1) Assert.False(IsOpen(30, rank - 1, true, true));
        if (awakened) Assert.False(IsOpen(30, 99, false, true));
        if (ascended) Assert.False(IsOpen(30, 99, true, false));

        bool IsOpen(int stages, int rank, bool awakened, bool ascended)
        {
            var state = ProgressState.New with { Story = StoryState.New with { Won = [.. Enumerable.Range(0, stages).Select(Normal)] } };
            var facts = new PlayerFacts(rank, awakened, ascended);
            var refused = Table.Check(state, facts, feature);
            Assert.True(refused is null or ProgressRefusal.FeatureLocked);
            // The door and the message on the screen say the same.
            var settled = Book().Settle(state, facts);
            Assert.Equal(refused == null, settled.Opened.Contains(feature));
            Assert.Equal(refused == null, settled.After.Features.Contains(feature));
            Assert.Empty(Book().Settle(settled.After, facts).Opened); // said once
            return refused == null;
        }
    }

    [Fact]
    public void EveryFeatureHasARow() => Assert.Equal(Enum.GetValues<Feature>(), Table.Rows.Select(row => row.Feature).Order());

    /// <summary>A chapter is its Normal stages, not its last one and not the Hard ones.</summary>
    [Fact]
    public void AllThatARowNames()
    {
        var gap = ProgressState.New with { Story = StoryState.New with { Won = [.. Enumerable.Range(0, 10).Where(n => n != 4).Select(Normal)] } };
        Assert.Equal(ProgressRefusal.FeatureLocked, Table.Check(gap, Beginner, Feature.GiantBosses));
        Assert.Null(Table.Check(gap, Beginner, Feature.Friends));

        // One row with everything: each part alone is missing once. Chapter 7 has c and d, chapter 4 a Hard one.
        var odd = new UnlockBook(OddUnlocks, new(OddStages));
        var all = new PlayerFacts(2, false, true);
        Assert.Null(Shop(["a", "c", "d"], all));
        Assert.NotNull(Shop(["c", "d"], all));
        Assert.NotNull(Shop(["a", "d"], all));
        Assert.NotNull(Shop(["a", "c"], all));
        Assert.NotNull(Shop(["a", "c", "d"], all with { Rank = 1 }));
        Assert.NotNull(Shop(["a", "c", "d"], all with { HasAscendedAtCap = false, HasAwakenedUnit = true }));
        Assert.Null(odd.Check(ProgressState.New, new(5), Feature.EquipmentUpgrade));
        Assert.NotNull(odd.Check(ProgressState.New, new(4), Feature.EquipmentUpgrade));

        ProgressRefusal? Shop(string[] won, PlayerFacts facts) => odd.Check(ProgressState.New with { Story = StoryState.New with { Won = [.. won] } }, facts, Feature.Shop);
    }

    [Fact]
    public void TheWinThatOpensSaysSo()
    {
        var state = At(FirstStep.FirstStages);
        state = Good(Spec.Win(state, Beginner, "s1_1", [], Noon)).After;
        state = Spec.Report(Spec.Report(state, Beginner, GrowthDeed.LeveledUp).After, Beginner, GrowthDeed.Equipped).After;
        Assert.Empty(Good(Spec.Win(state, Beginner, "s1_2", [], Noon)).Opened);
        var won = Good(Spec.Win(Win(Spec, state, Beginner, "s1_2"), new(10), "s1_3", [], Noon)); // with the rank of this battle
        Assert.Equal([Feature.DailyMissions, Feature.Shop, Feature.Arena], won.Opened);
    }

    /// <summary>The unit is used up, the condition is harder, the chapter got longer: still open. For a new player the new rule counts.</summary>
    [Fact]
    public void WhatIsOpenStaysOpen()
    {
        var facts = new PlayerFacts(20, true, true);
        var state = Win(Spec, Through(facts: facts), facts, [.. Enumerable.Range(3, 17).Select(Normal)]);
        Assert.Equal(Enum.GetValues<Feature>().Length, state.Features.Count);
        StoryStage[] longer = [.. SpecStages, new("s1_11", 1, null, ["s1_10"], []), new("s2_11", 2, null, [], [])];
        var harder = new UnlockBook([.. SpecUnlocks.Select(row => row.Rank == null ? row : row with { Rank = 50 })], new(longer));
        foreach (var feature in Enum.GetValues<Feature>()) Assert.Null(harder.Check(Saved(state), Beginner, feature));
        var fresh = state with { Features = [] };
        foreach (var feature in new[] { Feature.GiantBosses, Feature.Awakening, Feature.Arena, Feature.Guilds, Feature.WeeklyRaid })
            Assert.Equal(ProgressRefusal.FeatureLocked, harder.Check(fresh, facts, feature));
        // Easier: open at once, before anything is saved.
        var easier = new UnlockBook([.. SpecUnlocks.Select(row => new UnlockRow(row.Feature, Rank: 1))], Stages);
        foreach (var feature in Enum.GetValues<Feature>()) Assert.Null(easier.Check(ProgressState.New, Beginner, feature));
    }

    /// <summary>Whoever was let in once is let in again: the answer and what is written down come together.</summary>
    [Fact]
    public void LetInIsWrittenDown()
    {
        var before = Through();
        Refused(ProgressRefusal.FeatureLocked, Spec.Use(before, Beginner, Feature.Arena));
        Refused(ProgressRefusal.FeatureLocked, Spec.Use(before, new(20), Feature.WeeklyRaid));

        // The awakened unit is gone the next moment.
        var raid = Good(Spec.Use(before, new(20, HasAwakenedUnit: true), Feature.WeeklyRaid));
        Assert.Equal([Feature.Arena, Feature.Guilds, Feature.WeeklyRaid], raid.Opened);
        Good(Spec.Use(Saved(raid.After), new(20), Feature.WeeklyRaid));

        // The rule was easier for a moment.
        var easier = Book(unlocks: [.. SpecUnlocks.Select(row => row.Feature == Feature.Arena ? row with { Rank = 1 } : row)]);
        var arena = Good(easier.Use(before, Beginner, Feature.Arena));
        Assert.Empty(arena.Gets);
        Assert.Empty(Good(Spec.Use(Saved(arena.After), Beginner, Feature.Arena)).Opened);
        Assert.Throws<ArgumentOutOfRangeException>(() => Spec.Use(before, Beginner, (Feature)77));
    }

    [Fact]
    public void NonsenseIsRefused()
    {
        Load("a row is empty or for an unknown feature", [.. SpecUnlocks, null!]);
        Load("a row is empty or for an unknown feature", [.. SpecUnlocks, new((Feature)77, Rank: 2)]);
        Load("DailyMissions is not there exactly once", [.. SpecUnlocks.Skip(1)]);
        Load("Arena is not there exactly once", [.. SpecUnlocks, new(Feature.Arena, Rank: 2)]);
        Load("Arena needs nothing", Arena(new(Feature.Arena)));
        Load("Arena: there is no stage s9_9", Arena(new(Feature.Arena, Stage: "s9_9")));
        Load("Arena: there is no chapter 4", Arena(new(Feature.Arena, Chapter: 4)));
        Load("Arena: ranks count from 1", Arena(new(Feature.Arena, Rank: 0)));
        Load("Arena: no such need for a unit", Arena(new(Feature.Arena, Unit: (UnitNeed)5)));
        Assert.Throws<ArgumentOutOfRangeException>(() => Table.Check(ProgressState.New, Beginner, (Feature)77));

        static UnlockRow[] Arena(UnlockRow row) => [.. SpecUnlocks.Where(other => other.Feature != Feature.Arena), row];
        static void Load(string reason, UnlockRow[] rows) => Broken(reason, () => new UnlockBook(rows, Stages));
    }
}
