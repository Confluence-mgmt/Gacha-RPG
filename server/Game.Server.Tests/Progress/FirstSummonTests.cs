using Game.Server.Progress;
using Game.Server.Summon;
using static Game.Server.Tests.Progress.ProgressSamples;

namespace Game.Server.Tests.Progress;

public sealed class FirstSummonTests
{
    private static readonly FirstSummon Free = new(SpecSession.Summon);

    /// <summary>Every draw is what the banner of the shown page rolls for a new player with the same numbers: no second roller.</summary>
    [Fact]
    public void RollsWithTheRulesOfTheSummon()
    {
        var banner = new SummonBanner(FreeBanner);
        Assert.Equivalent(banner.Show(), Free.Show(), strict: true);
        Assert.Single(Free.Show().Rows); // the same chances on every pull and every draw, so one row says all
        var (mine, other) = (new Random(5), new Random(5));
        var state = FirstSummonState.New;
        for (var draw = 0; draw < 11; draw++)
        {
            state = Free.Draw(state, draw, mine.Next).Change!.After;
            Assert.Equal(banner.Pull(SummonCounters.New, 11, other.Next).Results.Select(unit => new DrawnUnit(unit.Id, unit.Tier)), state.Drawn);
        }
        Assert.Equal(mine.Next(), other.Next()); // and nothing of a next draw was rolled ahead
    }

    /// <summary>Every number that can come for the tier, once, in the first draw and in a redraw, against the page.</summary>
    [Fact]
    public void ShownIsRolled()
    {
        var page = Free.Show().Rows[0];
        foreach (var before in new[] { FirstSummonState.New, Free.Draw(FirstSummonState.New, 0, Unlucky).Change!.After })
        {
            var (each, last) = (new Dictionary<PullTier, int>(), new Dictionary<PullTier, int>());
            for (var number = 0; number < SummonBanner.Whole; number++)
            {
                var drawn = Free.Draw(before, before.Number, limit => limit == SummonBanner.Whole ? number : 0).Change!.After.Drawn;
                each[drawn[0].Tier] = each.GetValueOrDefault(drawn[0].Tier) + 1;
                last[drawn[10].Tier] = last.GetValueOrDefault(drawn[10].Tier) + 1;
            }
            Assert.Equal(page.Each.ToDictionary(tier => tier.Tier, tier => tier.ChanceBp), each);
            Assert.Equal(page.LastOfMulti.Where(tier => tier.ChanceBp > 0).ToDictionary(tier => tier.Tier, tier => tier.ChanceBp), last);
        }
    }

    [Fact]
    public void OneFiveStarIsSure()
    {
        var worst = Free.Draw(FirstSummonState.New, 0, Unlucky).Change!.After.Drawn;
        Assert.Equal([.. Enumerable.Repeat(PullTier.Star4, 10), PullTier.Star5], worst.Select(unit => unit.Tier));
        var random = new Random(3);
        for (var i = 0; i < 2_000; i++) Assert.Contains(Free.Draw(FirstSummonState.New, 0, random.Next).Change!.After.Drawn, unit => unit.Tier >= PullTier.Star5);
    }

    [Theory]
    [InlineData(10)]
    [InlineData(3)]
    [InlineData(0)]
    public void SoManyRedraws(int redraws)
    {
        var free = new FirstSummon(new(FreeBanner, redraws));
        var state = FirstSummonState.New;
        Assert.Equal(redraws, free.RedrawsLeft(state));
        for (var draw = 1; draw <= redraws + 1; draw++)
        {
            var change = free.Draw(state, draw - 1, _ => 0).Change!;
            Assert.Empty(change.Units); // only shown
            state = change.After;
            Assert.Equal((draw, false, redraws + 1 - draw), (state.Number, state.Kept, free.RedrawsLeft(state)));
        }
        Assert.Equal(ProgressRefusal.NoRedrawLeft, free.Draw(state, redraws + 1, _ => 0).Refused);
        // The last one can be kept, of course. And more redraws in the config later are there, fewer take the draw away from nobody.
        Assert.Equal(11, free.Keep(state, redraws + 1).Change!.Units.Count);
        Assert.NotNull(new FirstSummon(new(FreeBanner, redraws + 1)).Draw(state, redraws + 1, _ => 0).Change);
        if (redraws == 0) return;
        var fewer = new FirstSummon(new(FreeBanner, redraws - 1));
        Assert.Equal((0, ProgressRefusal.NoRedrawLeft), (fewer.RedrawsLeft(state), fewer.Draw(state, redraws + 1, _ => 0).Refused));
        Assert.NotNull(fewer.Keep(state, redraws + 1).Change);
    }

    [Fact]
    public void OnlyTheKeptDrawEntersTheBox()
    {
        var state = At(FirstStep.FreeSummon);
        var first = Good(Spec.Draw(state, Beginner, 0, _ => 0));
        var second = Good(Spec.Draw(first.After, Beginner, 1, Unlucky));
        Assert.Empty(first.Units.Concat(second.Units));
        Assert.All(first.After.Session.Summon.Drawn, unit => Assert.Equal("u_asc_2", unit.Id));
        Refused(ProgressRefusal.OldDraw, Spec.Keep(second.After, Beginner, 1)); // the better one from before
        var kept = Good(Spec.Keep(Saved(second.After), Beginner, 2));
        Assert.Equal([.. Enumerable.Repeat("u_four_1", 10), "u_five_1"], kept.Units);
        Assert.Equal(second.After.Session.Summon.Drawn.Select(unit => unit.Id), kept.Units);
        Assert.Empty(kept.Gets);
    }

    /// <summary>What the player saw is kept, also if the units, the count and the redraws are others in the meantime.</summary>
    [Fact]
    public void AnotherConfigBetweenDrawAndKeep()
    {
        var drawn = Free.Draw(FirstSummonState.New, 0, Unlucky).Change!.After;
        Assert.Equal([.. Enumerable.Repeat("u_four_1", 10), "u_five_1"], new FirstSummon(OddSummon).Keep(drawn, 1).Change!.Units);
    }

    /// <summary>Two configs, each without a unit of the other. Only the newer one can lose a draw, and only once.</summary>
    [Theory]
    [InlineData(3, 4, true, null, null)] // newer, and knows all
    [InlineData(3, 4, false, null, ProgressRefusal.DrawLost)]
    [InlineData(3, 3, true, null, null)]
    [InlineData(3, 3, false, ProgressRefusal.OldDraw, ProgressRefusal.OldDraw)]
    [InlineData(3, 2, true, ProgressRefusal.OldDraw, null)] // older: it gives what it knows, but replaces nothing
    [InlineData(3, 2, false, ProgressRefusal.OldDraw, ProgressRefusal.OldDraw)]
    public void OnlyANewerConfigCanLoseADraw(int drawnWith, int asked, bool known, ProgressRefusal? draw, ProgressRefusal? keep)
    {
        var state = Free.Draw(FirstSummonState.New, 0, Unlucky, drawnWith).Change!.After;
        Assert.Equal((1, 1, drawnWith), (state.Number, state.Roll, state.Config));
        Assert.Equal((draw, keep), (Free.Draw(state, 1, Unlucky, asked, known).Refused, Free.Keep(state, 1, asked, known).Refused));
        var lost = asked > drawnWith && !known;
        Assert.Equal(lost, state.IsLost(asked, known));
        if (draw is not null) return;
        var next = Free.Draw(state, 1, Unlucky, asked, known).Change!.After;
        Assert.Equal((lost ? 1 : 2, 2, asked), (next.Number, next.Roll, next.Config));
        Assert.Equal(lost ? 10 : 9, Free.RedrawsLeft(next));
        Assert.False(next.IsLost(asked, false)); // the new one is from this very config
        Assert.False(Free.Keep(next, next.Number, asked).Change!.After.IsLost(asked + 1, false)); // and what is in the box is not lost
    }

    [Fact]
    public void KeepOnce()
    {
        var state = Good(Spec.Draw(At(FirstStep.FreeSummon), Beginner, 0, Unlucky)).After;
        Refused(ProgressRefusal.OldDraw, Spec.Keep(state, Beginner, 0));
        Refused(ProgressRefusal.OldDraw, Spec.Keep(state, Beginner, 2));
        // Two phones, one after the other under the lock of the player: the second gets nothing, whichever draw it shows.
        var kept = Good(Spec.Keep(state, Beginner, 1)).After;
        for (var seen = 0; seen < 4; seen++)
        {
            Refused(ProgressRefusal.AlreadyKept, Spec.Keep(kept, Beginner, seen));
            Refused(ProgressRefusal.AlreadyKept, Spec.Draw(kept, Beginner, seen, _ => 0));
            Refused(ProgressRefusal.AlreadyKept, Spec.Draw(Through(), Beginner, seen, _ => 0));
        }
        Assert.Equal(0, Free.RedrawsLeft(kept.Session.Summon));
        // One phone keeps while the other draws again: the draw that the first one saw is gone, so it keeps nothing unseen.
        var redrawn = Good(Spec.Draw(state, Beginner, 1, _ => 0)).After;
        Refused(ProgressRefusal.OldDraw, Spec.Keep(redrawn, Beginner, 1));
        // Both draw again: only one redraw is used, and no draw is lost that nobody saw.
        Refused(ProgressRefusal.OldDraw, Spec.Draw(redrawn, Beginner, 1, _ => 0));
        Refused(ProgressRefusal.OldDraw, Spec.Draw(redrawn, Beginner, 3, _ => 0));
        Refused(ProgressRefusal.NothingDrawn, Spec.Keep(At(FirstStep.FreeSummon), Beginner, 0));
        Refused(ProgressRefusal.NothingDrawn, Spec.Keep(At(FirstStep.FreeSummon), Beginner, 1));
    }

    [Fact]
    public void AsTheConfigSays()
    {
        var odd = new FirstSummon(OddSummon);
        Assert.Equal((3, "25.00"), (odd.Show().MultiCount, odd.Show().Rows[0].Each[0].Percent));
        Assert.Equal([new("y", PullTier.Star3), new("y", PullTier.Star3), new("x", PullTier.Ascended)], odd.Draw(FirstSummonState.New, 0, Unlucky).Change!.After.Drawn);
    }

    [Fact]
    public void NonsenseIsRefused()
    {
        const string counted = "has a promise over many pulls";
        Load("does not promise a 5-star", FreeBanner with { MultiFloor = PullTier.Star4 });
        Load(counted, FreeBanner with { Featured = "f", FeaturedShareBp = 5_000 });
        Load(counted, FreeBanner with { SoftFrom = 5, SoftStepBp = 100 });
        Load(counted, FreeBanner with { HardAt = 10 });
        Load(counted, FreeBanner with { ChoiceAfter = 10 });
        Load("less than no redraws", FreeBanner, -1);
        Load("the chances add up to", FreeBanner with { Tiers = [.. FreeBanner.Tiers.Skip(1)] }); // the banner checks the rest

        IReadOnlyList<DrawnUnit> units = [new("a", PullTier.Star5)];
        foreach (var state in new FirstSummonState[]
        {
            new(-1, units, false, 0, 0), new(0, units, false, 0, 0), new(1, [], false, 1, 0), new(0, [], true, 0, 0), new(2, units, false, 1, 0), new(0, [], false, 1, 0), new(1, units, false, 1, -1),
        })
        {
            Broken("cannot be", () => Free.Draw(state, state.Number, _ => 0));
            Broken("cannot be", () => Free.Keep(state, state.Number));
        }

        static void Load(string reason, SummonRules banner, int redraws = 10) => Broken(reason, () => new FirstSummon(new(banner, redraws)));
    }

    private static int Unlucky(int limit) => limit - 1;
}
