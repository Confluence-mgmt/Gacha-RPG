using Game.Server.Arena;
using static Game.Server.Tests.Arena.ArenaSamples;

namespace Game.Server.Tests.Arena;

public sealed class ArenaRulesTests
{
    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, 0)]
    [InlineData(1_799_999, 0)]
    [InlineData(1_800_000, 1)]
    [InlineData(3_599_999, 1)]
    [InlineData(8_999_999, 4)]
    [InlineData(9_000_000, 5)]
    [InlineData(31_536_000_000, 5)] // a year later
    public void Tries(long laterMs, int left)
    {
        var now = Noon.AddMilliseconds(laterMs);
        var state = Player(SpecBook, ArenaClass.Beginner) with { Tries = new(0, Noon, 1_800_000, 5) };
        Assert.Equal(left, SpecBook.Tries(state, now).Left);
        state = state with { Season = 99_999 }; // a year later is another season, that is not the question here
        Assert.Equal(left == 0 ? ArenaRefusal.NoTries : null, TryStart(SpecBook, state, null, now).Refused);
        if (left > 0) Assert.Equal(left - 1, TryStart(SpecBook, state, null, now).Change!.After.Tries.Left);
    }

    [Fact]
    public void TriesGoOnFromWhereTheyWere()
    {
        // Full until the first is used, so the wait begins then. The second use loses nothing of it.
        var state = Use(SpecBook, Player(SpecBook, ArenaClass.Beginner), Noon.AddMinutes(100));
        state = Use(SpecBook, state, Noon.AddMinutes(129));
        Assert.Equal(new(3, 5, Noon.AddMinutes(130)), SpecBook.Tries(state, Noon.AddMinutes(129)));
        Assert.Equal(new(4, 5, Noon.AddMinutes(160)), SpecBook.Tries(state, Noon.AddMinutes(130)));
        Assert.Equal(new(5, 5, null), SpecBook.Tries(state, Noon.AddMinutes(160)));
        // Used in the moment one comes back: it is counted once.
        state = Use(SpecBook, state, Noon.AddMinutes(130));
        Assert.Equal(new(3, 5, Noon.AddMinutes(160)), SpecBook.Tries(state, Noon.AddMinutes(130)));
        // A clock that goes back opens nothing.
        Assert.Equal(3, SpecBook.Tries(state, Noon).Left);
        Assert.Equal(new(2, Noon.AddMinutes(130), 1_800_000, 5), Use(SpecBook, state, Noon).Tries);
    }

    /// <summary>A fight that we cannot judge: nothing of it is left but the meeting, and the try is there again.</summary>
    [Fact]
    public void AFightCanBeTakenBack()
    {
        var before = Player(SpecBook, ArenaClass.Master) with { Tries = new(2, Noon, 1_800_000, 5) };
        var begun = TryStart(SpecBook, before, null).Change!.After;
        Assert.Equal(1, SpecBook.Tries(begun, Noon).Left);
        var after = SpecBook.TakeBack(begun, Id(77), Noon.AddMinutes(1)).Change!.After;
        Assert.Equal(new(2, 5, Noon.AddMinutes(30)), SpecBook.Tries(after, Noon.AddMinutes(1)));
        Assert.Equal((null, 0, 0, 1_500), (after.Fight, after.SeasonFights, after.SeasonWins, after.Rating));
        Assert.Equal(ArenaRefusal.NoFight, SpecBook.TakeBack(after, Id(77), Noon).Refused);
        Assert.Equal(ArenaRefusal.OtherFight, SpecBook.TakeBack(begun, Id(78), Noon).Refused);
        // It came back meanwhile: then it is one above the cap, and not lost.
        Assert.Equal(6, SpecBook.TakeBack(begun, Id(77), Noon.AddDays(1)).Change!.After.Tries.Left);
    }

    [Fact]
    public void TriesWithOtherNumbers()
    {
        var state = Player(OddBook, ArenaClass.Beginner);
        Assert.Equal(new(3, 3, null), OddBook.Tries(state, Noon));
        for (var i = 0; i < 3; i++) state = Use(OddBook, state, Noon.AddMilliseconds(i * 100));
        Assert.Equal(new(0, 3, Noon.AddMilliseconds(700)), OddBook.Tries(state, Noon.AddMilliseconds(699)));
        Assert.Equal(ArenaRefusal.NoTries, TryStart(OddBook, state, null, Noon.AddMilliseconds(699)).Refused);
        Assert.Equal(new(1, 3, Noon.AddMilliseconds(1_400)), OddBook.Tries(state, Noon.AddMilliseconds(700)));
        // The config changes in the middle: what came by then stays, half a wait stays half a wait.
        var slower = new ArenaBook(Odd with { TryRegenMs = 2_000, StoredTries = 9 });
        var used = Use(slower, state, Noon.AddMilliseconds(1_050));
        Assert.Equal(new(0, 9, Noon.AddMilliseconds(2_050)), slower.Tries(used, Noon.AddMilliseconds(1_050)));
        // A lower cap takes nothing that is there already.
        var fewer = new ArenaBook(Odd with { StoredTries = 1 });
        var two = Use(fewer, Player(OddBook, ArenaClass.Beginner), Noon.AddDays(1));
        Assert.Equal(new(2, 1, null), fewer.Tries(two, Noon.AddDays(2)));
        Assert.Equal(new(1, Noon.AddDays(2), 700, 1), Use(fewer, two, Noon.AddDays(2)).Tries);
        // Both at once, seen by a server whose clock is behind: nothing moves yet.
        Assert.Equal(new(0, Noon, 700, 9), Use(slower, state with { Tries = new(1, Noon, 700, 3) }, Noon.AddMilliseconds(-300)).Tries);
    }

    [Fact]
    public void EveryRank()
    {
        var state = Player(SpecBook, ArenaClass.Beginner);
        for (var i = 0; i < 9; i++)
        {
            state = Win(state, "medal 1");
            var lost = Fight(SpecBook, state, null, won: false);
            Assert.Equal((ArenaClass.Beginner, i + 1), (lost.After.Class, lost.After.Wins));
            Assert.Empty(lost.Gives);
        }
        state = Win(state, "medal 1, key_h 1");
        string[] names = ["h", "g", "f", "e", "d", "c", "b", "a", "s", "ss"];
        int[] needs = [3, 4, 4, 5, 5, 5, 6, 6, 6, 7];
        for (var rank = 0; rank < 10; rank++)
        {
            Assert.Equal((ArenaClass.Fighter, rank, 0), (state.Class, state.Rank, state.Badges));
            // One loss goes over the edge, one win back, and the reward for getting here does not come again.
            var lost = Fight(SpecBook, state, null, won: false).After;
            Assert.Equal(rank == 0 ? (0, 0) : (rank - 1, needs[rank - 1] - 1), (lost.Rank, lost.Badges));
            if (rank > 0) Assert.Equal((rank, 0), Of(Win(lost, "medal 2")));
            for (var badge = 1; badge < needs[rank]; badge++)
            {
                state = Win(state, "medal 2");
                Assert.Equal((rank, badge), Of(state));
                Assert.Equal((rank, badge - 1), Of(Fight(SpecBook, state, null, won: false).After));
            }
            state = Win(state, rank < 9 ? $"medal 2, key_{names[rank + 1]} 1" : "medal 2, crystals 50");
        }
        Assert.Equal((ArenaClass.Master, 1_500), (state.Class, state.Rating));
        Assert.Equal(61, state.SeasonWins);
        // A Master stays one.
        Assert.Equal(ArenaClass.Master, Fight(SpecBook, state, null, won: false).After.Class);

        static (int Rank, int Badges) Of(ArenaState one) => (one.Rank, one.Badges);

        static ArenaState Win(ArenaState me, string gives)
        {
            var end = Fight(SpecBook, me with { Tries = new(5, Noon, 1_800_000, 5) }, Player(SpecBook, ArenaClass.Beginner, Friend), won: true);
            Assert.Equal((FightOutcome.Won, gives, null), (end.Outcome, Text(end.Gives), end.Rival));
            return end.After;
        }
    }

    [Fact]
    public void RanksWithOtherNumbers()
    {
        var state = Player(OddBook, ArenaClass.Beginner);
        foreach (var gives in new[] { "dust 4", "dust 4, key_low 1", "dust 4", "dust 4, key_mid 1", "dust 4, key_top 1", "dust 4", "dust 4", "dust 4, tooth 6, shell 2" })
        {
            var end = Fight(OddBook, state with { Tries = new(1, Noon, 700, 3) }, null, won: true);
            Assert.Equal(gives, Text(end.Gives));
            state = end.After;
        }
        Assert.Equal((ArenaClass.Master, 90), (state.Class, state.Rating));
        // The first way up is over: against players, every class has its own reward.
        state = state with { Tries = new(1, Noon, 700, 3) };
        Assert.Equal("shell 9, tooth 1", Text(Fight(OddBook, state, Player(OddBook, ArenaClass.Master, Friend, 90), won: true).Gives));
        Assert.Equal("shell 7", Text(Fight(OddBook, state with { Class = ArenaClass.Fighter }, Player(OddBook, ArenaClass.Master, Friend, 90), won: true).Gives));
        Assert.Equal("", Text(Fight(OddBook, state with { Class = ArenaClass.Beginner, Wins = 0 }, Player(OddBook, ArenaClass.Master, Friend, 90), won: true).Gives));
    }

    [Fact]
    public void FewerRanksInTheConfigThanBefore()
    {
        var high = Player(OddBook, ArenaClass.Fighter) with { Rank = 8, Badges = 30, RanksPaid = 9 };
        Assert.Equal((ArenaClass.Fighter, 2, 29), Of(Fight(OddBook, high, null, won: false).After));
        Assert.Equal((ArenaClass.Master, 2, 0), Of(Fight(OddBook, high, null, won: true).After));
        Assert.Equal((ArenaClass.Fighter, 1, 0), Of(OddBook.EndSeason(high, SeasonPlace.NotInTable, Noon.AddDays(30)).Change!.After));

        static (ArenaClass, int, int) Of(ArenaState one) => (one.Class, one.Rank, one.Badges);
    }

    /// <summary>Worked out by hand: 32 x (1 - expected), the expected share from the table of FIDE.</summary>
    [Theory]
    [InlineData(1_500, 1_500, 16)]
    [InlineData(1_503, 1_500, 16)]
    [InlineData(1_600, 1_500, 12)] // 64%: 11.52
    [InlineData(1_500, 1_600, 20)] // 20.48
    [InlineData(1_700, 1_500, 8)] // 76%: 7.68
    [InlineData(1_500, 1_700, 24)]
    [InlineData(1_900, 1_500, 3)] // 92%: 2.56
    [InlineData(2_235, 1_500, 0)] // 99%: 0.32
    [InlineData(2_236, 1_500, 0)]
    [InlineData(1_500, 2_236, 32)]
    [InlineData(int.MaxValue, 1_500, 0)]
    public void RatingMoves(int winner, int loser, int move)
    {
        var (me, friend) = (Player(SpecBook, ArenaClass.Master, rating: winner), Player(SpecBook, ArenaClass.Master, Friend, loser));
        var won = Fight(SpecBook, me, friend, won: true);
        Assert.Equal((winner + move, move), (won.After.Rating, won.RatingMoved));
        Assert.Equal(loser - move, (won.Rival ?? friend).Rating);
        // The same when the other one attacks and loses.
        var lost = Fight(SpecBook, friend, me, won: false);
        Assert.Equal((loser - move, -move), (lost.After.Rating, lost.RatingMoved));
        Assert.Equal(winner + move, (lost.Rival ?? me).Rating);
        Assert.Empty(lost.Gives);
    }

    [Theory]
    [InlineData(90, 90, 6)] // 5.5
    [InlineData(94, 90, 6)]
    [InlineData(95, 90, 3)] // 3.3
    [InlineData(90, 104, 8)] // 7.7
    [InlineData(90, 105, 11)]
    [InlineData(105, 90, 0)]
    [InlineData(74, 73, 3)] // only 3 are left to lose
    [InlineData(90, 70, 0)]
    [InlineData(90, 40, 0)] // the lowest rating was raised later
    public void RatingWithOtherNumbers(int winner, int loser, int move)
    {
        var (me, friend) = (Player(OddBook, ArenaClass.Master, rating: winner), Player(OddBook, ArenaClass.Master, Friend, loser));
        Assert.Equal((winner + move, move), (Fight(OddBook, me, friend, won: true).After.Rating, Fight(OddBook, me, friend, won: true).RatingMoved));
        Assert.Equal((loser - move, -move), (Fight(OddBook, friend, me, won: false).After.Rating, Fight(OddBook, friend, me, won: false).RatingMoved));
    }

    /// <summary>Two friends in turn, and then in every other pattern: together they never have more.</summary>
    [Fact]
    public void NoRatingFromNothing()
    {
        for (var seed = 0; seed < 40; seed++)
        {
            var random = new Random(seed);
            var book = seed % 2 == 0 ? SpecBook : OddBook;
            var start = seed % 2 == 0 ? 1_500 : 90;
            var a = Player(book, ArenaClass.Master, Me, start);
            var b = Player(book, ArenaClass.Master, Friend, start);
            for (var i = 0; i < 300; i++)
            {
                // Seed 0 and 1: each beats the other in turn. The rest: one attacks more, one loses on purpose.
                var attacks = seed < 2 ? i % 2 == 0 : random.Next(10) < seed % 11;
                var won = seed < 2 || random.Next(10) < seed % 7;
                a = Rested(book, a);
                b = Rested(book, b);
                var end = attacks ? Fight(book, a, b, won) : Fight(book, b, a, won);
                (a, b) = attacks ? (end.After, end.Rival ?? b) : (end.Rival ?? a, end.After);
                Assert.Equal(2 * start, a.Rating + b.Rating);
                Assert.True(a.Rating >= (seed % 2 == 0 ? 1_000 : 70) && b.Rating >= (seed % 2 == 0 ? 1_000 : 70));
                if (seed < 2) Assert.InRange(a.Rating!.Value - start, -20, 20);
            }
        }
    }

    [Fact]
    public void HouseTeamsMoveNoRating()
    {
        var me = Player(SpecBook, ArenaClass.Master, rating: 1_700);
        foreach (var won in new[] { true, false })
        {
            var end = Fight(SpecBook, me, null, won);
            Assert.Equal((1_700, 0, null), (end.After.Rating, end.RatingMoved, end.Rival));
            Assert.Equal(won ? "medal 1, gold 100" : "", Text(end.Gives));
        }
    }

    [Fact]
    public void OnlyMastersMoveRating()
    {
        // This Fighter was a Master once.
        var fighter = Player(SpecBook, ArenaClass.Fighter, rating: 1_300);
        var end = Fight(SpecBook, fighter, Player(SpecBook, ArenaClass.Master, Friend, 1_500), won: true);
        Assert.Equal((1_300, 0, null), (end.After.Rating, end.RatingMoved, end.Rival));
        Assert.Equal((0, 1), (end.After.Rank, end.After.Badges));
        var begun = TryStart(SpecBook, fighter, Player(SpecBook, ArenaClass.Master, Friend, 1_500)).Change!.After.Fight!;
        Assert.Equal((null, null), (begun.Rating, begun.AgainstRating));
    }

    [Fact]
    public void ComingBackAsMasterKeepsTheOldRating()
    {
        var end = Fight(SpecBook, Player(SpecBook, ArenaClass.Fighter, rating: 1_120) with { Rank = 9, Badges = 6, RanksPaid = 10 }, null, won: true);
        Assert.Equal((ArenaClass.Master, 1_120, "medal 1, gold 100"), (end.After.Class, end.After.Rating, Text(end.Gives)));
    }

    /// <summary>The rating that both had at the start counts, but nobody loses more than there is when it ends.</summary>
    [Fact]
    public void RatingOfTheStartCounts()
    {
        var friend = Player(SpecBook, ArenaClass.Master, Friend, 1_700);
        var begun = TryStart(SpecBook, Player(SpecBook, ArenaClass.Master), friend).Change!.After;
        Assert.Equal((1_500, 1_700), (begun.Fight!.Rating, begun.Fight.AgainstRating));
        Assert.Equal(1_524, Won(friend with { Rating = 1_100 }).After.Rating);
        var little = Won(friend with { Rating = 1_005 });
        Assert.Equal((1_505, 1_000), (little.After.Rating, little.Rival!.Rating));
        // Others won against me while I fought: I lose only what is left.
        var poor = SpecBook.Finish(begun with { Rating = 1_003 }, Id(77), won: false, friend, Noon).Change!;
        Assert.Equal((1_000, -3, 1_703), (poor.After.Rating, poor.RatingMoved, poor.Rival!.Rating));
        // Nobody is there to give points: none are made. A loss still costs.
        // But the deletion of an account takes nothing from anybody else, so a win against it counts.
        foreach (var gone in new[] { null, friend with { Class = ArenaClass.Fighter }, friend with { Season = friend.Season + 1 } })
        {
            var end = Won(gone);
            Assert.Equal(gone == null ? (1_524, 24, null, "medal 3") : (1_500, 0, null, "medal 3"), (end.After.Rating, end.RatingMoved, end.Rival, Text(end.Gives)));
            end = SpecBook.Finish(begun, Id(77), won: false, gone, Noon).Change!;
            Assert.Equal((1_492, -8, null), (end.After.Rating, end.RatingMoved, end.Rival));
        }

        FightEnd Won(ArenaState? rival) => SpecBook.Finish(begun, Id(77), won: true, rival, Noon).Change!;
    }

    [Fact]
    public void AnUnfinishedFightIsLost()
    {
        var friend = Player(SpecBook, ArenaClass.Master, Friend);
        var begun = TryStart(SpecBook, Player(SpecBook, ArenaClass.Master), friend).Change!.After;
        var end = Noon.AddMilliseconds(600_000);
        Assert.Equal(ArenaRefusal.FightRunning, SpecBook.Expire(begun, friend, end.AddTicks(-1)).Refused);
        Assert.Equal(FightOutcome.Won, SpecBook.Finish(begun, Id(77), won: true, friend, end.AddTicks(-1)).Change!.Outcome);
        foreach (var late in new[] { SpecBook.Expire(begun, friend, end), SpecBook.Finish(begun, Id(77), won: true, friend, end), SpecBook.Expire(begun, friend, end.AddYears(1)) })
        {
            Assert.Equal((FightOutcome.TooLate, 1_484, 1_516, 0), (late.Change!.Outcome, late.Change.After.Rating, late.Change.Rival!.Rating, late.Change.Gives.Count));
            Assert.Equal((null, 1, 0), (late.Change.After.Fight, late.Change.After.SeasonFights, late.Change.After.SeasonWins));
        }
        var fighter = TryStart(OddBook, Player(OddBook, ArenaClass.Fighter) with { Badges = 1 }, null).Change!.After;
        Assert.Equal(ArenaRefusal.FightRunning, OddBook.Expire(fighter, null, Noon.AddMilliseconds(89)).Refused);
        Assert.Equal(0, OddBook.Expire(fighter, null, Noon.AddMilliseconds(90)).Change!.After.Badges);
    }

    [Fact]
    public void OneFightOneReport()
    {
        var me = Player(SpecBook, ArenaClass.Fighter);
        Assert.Equal(ArenaRefusal.NoFight, SpecBook.Finish(me, Id(77), won: true, null, Noon).Refused);
        Assert.Equal(ArenaRefusal.NoFight, SpecBook.Expire(me, null, Noon).Refused);
        var begun = TryStart(SpecBook, me, null).Change!.After;
        Assert.Equal(4, begun.Tries.Left);
        Assert.Equal(ArenaRefusal.FightOpen, TryStart(SpecBook, begun, null).Refused);
        Assert.Equal(ArenaRefusal.FightOpen, TryStart(SpecBook, begun, null, Noon.AddDays(1)).Refused); // over its time, but not settled
        Assert.Equal(ArenaRefusal.OtherFight, SpecBook.Finish(begun, Id(78), won: true, null, Noon).Refused);
        var ended = SpecBook.Finish(begun, Id(77), won: true, null, Noon).Change!.After;
        Assert.Equal(ArenaRefusal.NoFight, SpecBook.Finish(ended, Id(77), won: true, null, Noon).Refused);
        // Another player's state is a fault of the caller, not a refusal.
        Assert.Throws<ArgumentException>(() => SpecBook.Finish(begun, Id(77), won: true, Player(SpecBook, ArenaClass.Master, Friend), Noon));
    }

    [Fact]
    public void StartIsRefused()
    {
        var me = Player(SpecBook, ArenaClass.Master);
        var friend = Player(SpecBook, ArenaClass.Master, Friend);
        Assert.Null(TryStart(SpecBook, me, friend).Refused);
        var other = Rival.OfPlayer(Id(3));
        Assert.Equal(ArenaRefusal.NotOffered, SpecBook.Start(me.Offering(other), Id(77), Rival.OfPlayer(Friend), friend, [1, 2], Mine, Noon).Refused);
        Assert.Equal(ArenaRefusal.NotOffered, SpecBook.Start(me, Id(77), other, null, [1, 2], Mine, Noon).Refused);
        // The list is used up by one fight.
        Assert.Empty(TryStart(SpecBook, me, friend).Change!.After.Offers);
        Assert.Equal(ArenaRefusal.NoTries, TryStart(SpecBook, me with { Tries = new(0, Noon, 1_800_000, 5) }, friend).Refused);
        Assert.Equal(ArenaRefusal.NoDefense, TryStart(SpecBook, me with { Defense = null }, friend).Refused);
        Assert.Equal(ArenaRefusal.SeasonOver, TryStart(SpecBook, me, friend, T("2026-04-01 04:00")).Refused);
        foreach (var changed in new[] { friend with { Defense = null }, friend with { Defense = [] }, friend with { Season = friend.Season - 1 }, friend with { Class = ArenaClass.Fighter } })
            Assert.Equal(ArenaRefusal.RivalNotReady, TryStart(SpecBook, me, changed).Refused);
        Assert.Equal(ArenaRefusal.RivalNotReady, SpecBook.Start(me.Offering(other), Id(77), other, null, [1, 2], Mine, Noon).Refused);
        // Only a Master needs a Master.
        Assert.Null(TryStart(SpecBook, me with { Class = ArenaClass.Beginner }, friend with { Class = ArenaClass.Fighter }).Refused);
        Assert.Throws<ArgumentException>(() => SpecBook.Start(me.Offering(other), Guid.Empty, other, null, [1, 2], Mine, Noon));
    }

    /// <summary>No fight goes over the edge of a season: the last ones begin early enough to run out in it.</summary>
    [Fact]
    public void LastMomentsOfASeason()
    {
        var me = Player(SpecBook, ArenaClass.Master);
        Assert.Null(TryStart(SpecBook, me, null, T("2026-04-01 03:50")).Refused);
        Assert.Equal(ArenaRefusal.SeasonClosing, TryStart(SpecBook, me, null, T("2026-04-01 03:50").AddTicks(1)).Refused);
        Assert.Equal(ArenaRefusal.SeasonClosing, TryStart(SpecBook, me, null, T("2026-04-01 04:00").AddTicks(-1)).Refused);
        Assert.Equal(ArenaRefusal.SeasonOver, TryStart(SpecBook, me, null, T("2026-04-01 04:00")).Refused);
        var odd = Player(OddBook, ArenaClass.Beginner, now: T("2026-12-31 12:00"));
        var last = T("2027-01-01 21:00").AddMilliseconds(-90);
        Assert.Null(TryStart(OddBook, odd, null, last).Refused);
        Assert.Equal(ArenaRefusal.SeasonClosing, TryStart(OddBook, odd, null, last.AddTicks(1)).Refused);
        // A quitter who is settled only after the end loses in the old season. The other one is in the new one already.
        var friend = Player(SpecBook, ArenaClass.Master, Friend);
        var begun = TryStart(SpecBook, me, friend, T("2026-04-01 03:50")).Change!.After;
        var late = T("2026-04-03 10:00");
        Assert.Equal(ArenaRefusal.FightOpen, SpecBook.EndSeason(begun, SeasonPlace.NotInTable, late).Refused);
        var settled = SpecBook.Finish(begun, Id(77), won: true, friend with { Season = friend.Season + 1 }, late).Change!;
        Assert.Equal((FightOutcome.TooLate, 1_484, null), (settled.Outcome, settled.After.Rating, settled.Rival));
        Assert.Equal(1_492, SpecBook.EndSeason(settled.After, SeasonPlace.NotInTable, late).Change!.After.Rating);
    }

    [Fact]
    public void Teams()
    {
        var me = Player(SpecBook, ArenaClass.Beginner) with { Defense = null };
        var house = Rival.OfHouse("house");
        foreach (var (units, refused) in new (long[], ArenaRefusal?)[]
        {
            ([1, 2, 3, 4], null), ([9], null), ([], ArenaRefusal.EmptyTeam), ([1, 2, 3, 4, 5], ArenaRefusal.TooManyUnits),
            ([1, 2, 1], ArenaRefusal.UnitTwice), ([1, 6], ArenaRefusal.UnitTwice), ([3, 10], ArenaRefusal.UnitNotOwned),
        })
        {
            var set = SpecBook.SetDefense(me, units, Mine);
            Assert.Equal(refused, set.Refused);
            Assert.Equal(refused == null, set.Change != null);
            if (set.Change != null) Assert.Equal(units.Select(id => new TeamUnit(id, $"kind{id % 5}")), set.Change.After.Defense);
            // The team that attacks follows the same rules.
            Assert.Equal(refused, SpecBook.Start(Player(SpecBook, ArenaClass.Beginner).Offering(house), Id(77), house, null, units, Mine, Noon).Refused);
        }
        Assert.Equal(ArenaRefusal.TooManyUnits, OddBook.SetDefense(me, [1, 2, 3], Mine).Refused);
        // The list that the caller keeps is not the saved one.
        long[] mine = [1, 2];
        var saved = SpecBook.SetDefense(me, mine, Mine).Change!.After;
        mine[0] = 5;
        Assert.Equal(1, saved.Defense![0].Id);
    }

    [Fact]
    public void OpensAtItsRank()
    {
        Assert.Equal((ArenaRefusal.Locked, null), Answer(SpecBook, 9));
        Assert.Equal(ArenaRefusal.Locked, OddBook.Open(Me, 2, Noon).Refused);
        Assert.NotNull(OddBook.Open(Me, 3, Noon).Change);
        var state = SpecBook.Open(Me, 10, Noon).Change!.After;
        Assert.Equal((Me, ArenaClass.Beginner, 0, null, null, null), (state.Player, state.Class, state.RanksPaid, state.Rating, state.Defense, state.Fight));
        Assert.Equal(new(5, Noon, 1_800_000, 5), state.Tries);
        Assert.Throws<ArgumentException>(() => SpecBook.Open(Guid.Empty, 10, Noon));

        static (ArenaRefusal?, ArenaChange?) Answer(ArenaBook book, int rank) => (book.Open(Me, rank, Noon).Refused, book.Open(Me, rank, Noon).Change);
    }

    [Fact]
    public void BrokenStatesAreRefused()
    {
        var good = Player(SpecBook, ArenaClass.Master);
        foreach (var bad in new[]
        {
            good with { Wins = -1 }, good with { Rank = -1 }, good with { Badges = -1 }, good with { RanksPaid = -1 }, good with { SeasonFights = -1, SeasonWins = -1 },
            good with { SeasonWins = 1 }, good with { SeasonWins = -1 }, good with { Rating = null }, good with { Class = (ArenaClass)3 }, good with { Player = Guid.Empty },
            good with { DefenseCopy = -1 }, good with { Lost = new(0, Noon) },
            good with { Tries = new(-1, Noon, 1, 1) }, good with { Tries = new(1, Noon, 0, 1) }, good with { Tries = new(1, Noon, 1, 0) },
        })
            Assert.Contains("cannot be", Assert.Throws<ArgumentException>(() => TryStart(SpecBook, bad, null)).Message, StringComparison.Ordinal);
        Assert.Throws<ArgumentException>(() => Rival.OfHouse(" "));
        Assert.Throws<ArgumentException>(() => Rival.OfPlayer(Guid.Empty));
    }

    [Fact]
    public void BrokenRulesAreNamed()
    {
        ItemAmount[] none = [new("medal", 0)];
        foreach (var (rules, problem) in new (ArenaRules, string)[]
        {
            (Spec with { UnlockRank = 0 }, "opens before rank 1"),
            (Spec with { TeamSize = 0 }, "a team without units"),
            (Spec with { StoredTries = 0 }, "no tries"),
            (Spec with { TryRegenMs = 0 }, "a try takes no time"),
            (Spec with { FightMs = 0 }, "a fight takes no time"),
            (Spec with { FightMs = 86_400_001 }, "more than a day"),
            (Spec with { BeginnerWins = 0 }, "Beginners have nothing to do"),
            (Spec with { Ranks = [] }, "no ranks"),
            (Spec with { Ranks = [Spec.Ranks[0] with { Badges = 0 }] }, "without a name or badges"),
            (Spec with { Ranks = [Spec.Ranks[0] with { Id = "" }] }, "without a name or badges"),
            (Spec with { Ranks = [Spec.Ranks[0], Spec.Ranks[0]] }, "two ranks have one name"),
            (Spec with { LowestRating = 1_500 }, "start rating"),
            (Spec with { LowestRating = -1 }, "start rating"),
            (Spec with { StartRating = 1_000_001 }, "too high to count"),
            (Spec with { SameOpponentRestMs = 315_619_200_001 }, "same opponent rests for more than ten years"),
            (Spec with { MostIdleDays = 3_654 }, "away for more than ten years"),
            (Spec with { MostLostDefenses = 0 }, "nobody could be attacked"),
            (Spec with { LostDefenseRestMs = 0 }, "forgotten at once"),
            (Spec with { WeakWinReward = none }, "a broken reward"),
            (Spec with { WeakWinReward = [new("medal", 2)] }, "too easy"),
            (Spec with { WeakWinReward = [new("gold", 1)] }, "too easy"), // only house teams give any
            (Spec with { Places = [new(5, 0, []), new(5, 0, [new("medal", 1)])] }, "two lines for the same places"),
            (Spec with { RatingStep = 0 }, "moves no rating"),
            (Spec with { Expected = [] }, "equals do not win"),
            (Spec with { Expected = [new(0, 5_100)] }, "equals do not win"),
            (Spec with { Expected = [new(1, 5_000)] }, "equals do not win"),
            (Spec with { Expected = [new(0, 5_000), new(9, 5_000)] }, "do not rise"),
            (Spec with { Expected = [new(0, 5_000), new(9, 6_000), new(9, 7_000)] }, "do not rise"),
            (Spec with { Expected = [new(0, 5_000), new(9, 10_001)] }, "more than every fight"),
            (Spec with { ListSize = 0 }, "an empty list"),
            (Spec with { ListRestMs = 0 }, "without end"),
            (Spec with { SameOpponentRestMs = 0 }, "same opponent at once"),
            (Spec with { MostIdleDays = 30 }, "hide by staying away"),
            (Spec with { LowestPowerBp = 0 }, "same power"),
            (Spec with { LowestPowerBp = 10_001 }, "same power"),
            (Spec with { HighestPowerBp = 9_999 }, "same power"),
            (Spec with { RatingRange = -1 }, "same rating"),
            (Spec with { SeasonMinWins = 0 }, "without a win"),
            (Spec with { RanksLostPerSeason = -1 }, "raises the rank"),
            (Spec with { RatingKeptBp = 10_000 }, "never pulled back"),
            (Spec with { RatingKeptBp = -1 }, "never pulled back"),
            (Spec with { DayStartsAtUtcHour = 24 }, "not an hour"),
            (Spec with { DayStartsAtUtcHour = -1 }, "not an hour"),
            (Spec with { Places = [new(0, 0, [])] }, "a place below 1"),
            (Spec with { Places = [new(1, -1, [])] }, "a place below 1"),
            (Spec with { Places = [new(5, 0, []), new(4, 0, [])] }, "after a worse one"),
            (Spec with { Places = [new(5, 0, []), new(6, 1, [])] }, "after a worse one"),
            (Spec with { BeginnerWinReward = none }, "a broken reward"),
            (Spec with { FighterWinReward = none }, "a broken reward"),
            (Spec with { MasterWinReward = none }, "a broken reward"),
            (Spec with { HouseWinReward = [new(" ", 1)] }, "a broken reward"),
            (Spec with { FirstMasterReward = [new("medal", 1L << 31)] }, "a broken reward"),
            (Spec with { BeginnerSeasonReward = none }, "a broken reward"),
            (Spec with { Places = [new(5, 0, none)] }, "a broken reward"),
            (Spec with { Ranks = [Spec.Ranks[0] with { FirstReward = none }] }, "a broken reward"),
            (Spec with { Ranks = [Spec.Ranks[0] with { SeasonReward = none }] }, "a broken reward"),
        })
            Assert.Contains(problem, Assert.Throws<ArgumentException>(() => new ArenaBook(rules)).Message, StringComparison.Ordinal);
    }

    /// <summary>The highest numbers that can be loaded are still no reason to fail.</summary>
    [Fact]
    public void NothingOverflowsAtTheLimits()
    {
        ItemAmount[] much = [new("medal", int.MaxValue)];
        var book = new ArenaBook(Spec with
        {
            StoredTries = int.MaxValue,
            TryRegenMs = int.MaxValue,
            FightMs = 86_400_000,
            BeginnerWins = int.MaxValue,
            StartRating = 1_000_000,
            RatingStep = int.MaxValue,
            ListRestMs = int.MaxValue,
            SameOpponentRestMs = 315_619_200_000,
            MostIdleDays = 3_653,
            HighestPowerBp = int.MaxValue,
            RatingRange = int.MaxValue,
            MostLostDefenses = int.MaxValue,
            LostDefenseRestMs = int.MaxValue,
            RanksLostPerSeason = int.MaxValue,
            RatingKeptBp = 9_999,
            BeginnerWinReward = much,
            HouseWinReward = much,
            FighterWinReward = [.. much, .. much],
        });
        var (me, friend) = (Player(book, ArenaClass.Master, rating: 1_000_000), Player(book, ArenaClass.Master, Friend, 1_000_000));
        var end = Fight(book, me, friend, won: true);
        Assert.Equal((1_999_000, 1_000), (end.After.Rating, end.Rival!.Rating));
        var next = book.EndSeason(end.After, SeasonPlace.At(1), Noon.AddYears(5)).Change!.After;
        Assert.Equal(5, book.MakeList(next, long.MaxValue, [new(Id(3), ArenaClass.Fighter, next.Season, long.MaxValue, null, Noon.AddYears(5), 1, end.Rival.Lost)],
            [new("a", 1), new("b", 2), new("c", long.MaxValue), new("d", 4)], Noon.AddYears(5), _ => 0).Change!.After.Offers.Count);
        Assert.Equal("medal 4294967294", Text(Fight(book, Player(book, ArenaClass.Fighter), friend, won: true).Gives));
        Assert.Equal(ArenaClass.Beginner, Fight(book, Player(book, ArenaClass.Beginner), friend, won: true).After.Class);
    }

    /// <summary>40 begin at the same moment against somebody who sleeps. The first five take rating, then no more is taken.</summary>
    [Fact]
    public void ASleepingDefenderLosesOnlySoMuch()
    {
        var friend = Player(SpecBook, ArenaClass.Master, Friend, 1_700);
        ArenaState[] begun = [.. Enumerable.Range(10, 40).Select(id => TryStart(SpecBook, Player(SpecBook, ArenaClass.Master, Id(id)), friend).Change!.After)];
        for (var i = 0; i < 40; i++)
        {
            var end = SpecBook.Finish(begun[i], Id(77), won: true, friend, Noon.AddSeconds(i)).Change!;
            Assert.Equal((i < 5 ? 24 : 0, "medal 3"), (end.RatingMoved, Text(end.Gives)));
            Assert.Equal(i < 5, end.Rival != null);
            friend = end.Rival ?? friend;
        }
        Assert.Equal((1_580, new LostDefenses(5, Noon.AddSeconds(4))), (friend.Rating, friend.Lost));
        // A lost attack on somebody who rests still costs.
        Assert.Equal((-8, 1_588), (SpecBook.Finish(begun[0], Id(77), won: false, friend, Noon).Change!.RatingMoved, SpecBook.Finish(begun[0], Id(77), won: false, friend, Noon).Change!.Rival!.Rating));

        // Nobody can begin another fight, whatever the class. The day is over 24 hours after the last lost one.
        var over = Noon.AddSeconds(4).AddDays(1);
        foreach (var kind in Enum.GetValues<ArenaClass>())
        {
            Assert.Equal(ArenaRefusal.RivalNotReady, TryStart(SpecBook, Player(SpecBook, kind), friend, over.AddTicks(-1)).Refused);
            Assert.Null(TryStart(SpecBook, Player(SpecBook, kind), friend, over).Refused);
        }
        var again = Fight(SpecBook, Player(SpecBook, ArenaClass.Master), friend, won: true, over);
        Assert.Equal(new LostDefenses(1, over), again.Rival!.Lost);

        // Coming back does the same: opening the app, asking for a list, beginning a fight.
        Assert.Null(SpecBook.ComeBack(friend).Lost);
        Assert.Null(SpecBook.MakeList(friend, 1_000, [], [], Noon, _ => 0).Change!.After.Lost);
        Assert.Null(TryStart(SpecBook, friend, null).Change!.After.Lost);
        Assert.Null(TryStart(SpecBook, Player(SpecBook, ArenaClass.Master), SpecBook.ComeBack(friend)).Refused);

        // Won defenses and fights that cost nothing do not count.
        var fresh = Player(SpecBook, ArenaClass.Master, Friend, 1_700) with { Lost = new(4, Noon) };
        Assert.Equal(4, Fight(SpecBook, Player(SpecBook, ArenaClass.Master), fresh, won: false).Rival!.Lost!.Count);
        Assert.Null(Fight(SpecBook, Player(SpecBook, ArenaClass.Master), fresh with { Rating = 1_000 }, won: true).Rival);
        // With another number.
        var two = new ArenaBook(Odd with { MostLostDefenses = 2, LostDefenseRestMs = 30 });
        var odd = Player(two, ArenaClass.Master, Friend, 90) with { Lost = new(2, Noon) };
        Assert.Equal(ArenaRefusal.RivalNotReady, TryStart(two, Player(two, ArenaClass.Master, rating: 90), odd, Noon.AddMilliseconds(29)).Refused);
        Assert.Null(TryStart(two, Player(two, ArenaClass.Master, rating: 90), odd, Noon.AddMilliseconds(30)).Refused);
        Assert.Null(TryStart(two, Player(two, ArenaClass.Master, rating: 90), odd with { Lost = new(1, Noon) }).Refused);
    }

    /// <summary>Whoever is offered a team fights that one, also when its owner has saved another since.</summary>
    [Fact]
    public void TheShownDefenseIsFought()
    {
        var friend = Player(SpecBook, ArenaClass.Fighter, Friend);
        Assert.Equal(1, friend.DefenseCopy);
        friend = SpecBook.SetDefense(friend, [3], Mine).Change!.After;
        Assert.Equal(2, friend.DefenseCopy);
        var me = SpecBook.MakeList(Player(SpecBook, ArenaClass.Fighter), 1_000, [new(Friend, ArenaClass.Fighter, friend.Season, 1_000, null, Noon, friend.DefenseCopy, null)], [], Noon, _ => 0).Change!.After;
        friend = SpecBook.SetDefense(friend, [4], Mine).Change!.After;
        Assert.Equal(3, friend.DefenseCopy);
        Assert.Equal(2, SpecBook.Start(me, Id(77), Rival.OfPlayer(Friend), friend, [1], Mine, Noon).Change!.After.Fight!.Copy);
        Assert.Null(TryStart(SpecBook, me, null).Change!.After.Fight!.Copy);
    }

    internal static string Text(IReadOnlyList<ItemAmount> gives) => string.Join(", ", gives.Select(line => $"{line.Item} {line.Count}"));

    private static ArenaState Use(ArenaBook book, ArenaState state, DateTimeOffset now) => TryStart(book, state, null, now).Change!.After with { Fight = null };

    private static ArenaState Rested(ArenaBook book, ArenaState state) => book.ComeBack(state) with { Tries = book.Open(Me, 99, Noon).Change!.After.Tries };
}
