using Game.Server.Matching;
using static Game.Server.Tests.Matching.MatchSamples;

namespace Game.Server.Tests.Matching;

[Collection(Alone.Name)]
public sealed class MatchRulesTests
{
    private static readonly string[] Regions = ["asia", "eu", "us"];

    /// <summary>Three alike and a fourth with this power, all waiting so long.</summary>
    [Theory]
    [InlineData(1_100, 4_999, true)]
    [InlineData(1_101, 4_999, false)]
    [InlineData(1_101, 5_000, true)]
    [InlineData(1_151, 9_999, false)]
    [InlineData(1_250, 9_999, false)]
    [InlineData(1_250, 10_000, true)]
    [InlineData(1_251, 10_000, false)]
    [InlineData(1_251, 86_400_000, false)] // never wider than the last step
    [InlineData(800, 10_000, true)]
    [InlineData(799, 10_000, false)] // 25% of 1,000 would allow 750, but for 799 it is too far
    public void WhoFits(int power, int ms, bool fits) =>
        Assert.Equal(fits ? ["1,2,3,4"] : [], Line(Spec, Who(1), Who(2), Who(3), Who(4, power)).Look(Spec, ms).Groups());

    /// <summary>Where 25% is not a whole number: 1.25 times 800 is 1,000, and 1.25 times 801 is 1,001.25.</summary>
    [Theory]
    [InlineData(800, false)]
    [InlineData(801, true)]
    public void WhoFitsWithOddPower(int power, bool fits)
    {
        Assert.Equal(fits ? ["1,2,3,4"] : [], Line(Spec, Who(1, 1_001), Who(2, 1_001), Who(3, 1_001), Who(4, power)).Look(Spec, 10_000).Groups());
        Assert.Equal(fits ? ["1,2,3,4"] : [], Line(Spec, Who(1, power), Who(2, 1_001), Who(3, 1_001), Who(4, 1_001)).Look(Spec, 10_000).Groups());
    }

    [Theory]
    [InlineData(1_000, 699, true)]
    [InlineData(1_001, 699, false)]
    [InlineData(1_400, 700, true)]
    [InlineData(1_401, 700, false)]
    public void WhoFitsAsTheConfigSays(int power, int ms, bool fits) =>
        Assert.Equal(fits ? ["1,2,3"] : [], Line(Odd, Who(1), Who(2), Who(3, power)).Look(Odd, ms).Groups());

    [Fact]
    public void EverybodyFitsEverybody()
    {
        // 800 and 1,200 are each near 1,000 but not near each other. The first who fits, 800, must be given up for the others.
        var queue = Line(Spec, Who(1), Who(2, 800), Who(3, 1_200), Who(4, 1_210), Who(5, 1_220));
        var round = queue.Look(Spec, 10_000);
        Assert.Equal(["1,3,4,5"], round.Groups());
        Assert.Equal([2L], round.Queue.Waiting.Keys);
    }

    [Fact]
    public void SameBossAndLevel()
    {
        Assert.Empty(Line(Spec, Who(1), Who(2), Who(3), Who(4) with { Raid = DragonHard }).Look(Spec, 10_000).Starts);
        Assert.Empty(Line(Spec, Who(1), Who(2), Who(3), Who(4) with { Raid = Golem }).Look(Spec, 10_000).Starts);
        Seeker[] golem = [.. Enumerable.Range(1, 4).Select(i => Who(i) with { Raid = Golem })];
        var match = Assert.Single(Line(Spec, golem).Look(Spec, 0).Starts);
        Assert.Equal((Golem, "1.0", "eu", 0), (match.Raid, match.Version, match.Region, match.FreeSeats));
    }

    [Fact]
    public void SameVersion()
    {
        Seeker[] mixed = [.. Enumerable.Range(1, 8).Select(i => Who(i) with { Version = i % 2 == 0 ? "1.0" : "1.1" })];
        var round = Line(Spec, mixed).Look(Spec, 0);
        Assert.Equal(["1,3,5,7", "2,4,6,8"], round.Groups());
        Assert.Equal(["1.1", "1.0"], round.Starts.Select(match => match.Version));
        Assert.Empty(Line(Spec, mixed[..6]).Look(Spec, 60_000).Starts);
        // Not even to fill seats.
        var two = Line(Spec, mixed[..2]).Look(Spec, 20_000).Queue.Say(Spec, 1, true).Look(Spec, 21_000);
        Assert.Equal(["1"], two.Groups());
    }

    [Fact]
    public void ClosestRegion()
    {
        // The closest of whoever waited longest, when enough others can play there.
        Seeker[] four = [Who(1).From(("us", 30), ("eu", 20)), .. Enumerable.Range(2, 3).Select(i => Who(i).From(("us", 5), ("eu", 50)))];
        Assert.Equal("eu", Assert.Single(Line(Spec, four).Look(Spec, 0).Starts).Region);
        four[3] = Who(4).From(("us", 5), ("eu", 51));
        Assert.Equal("us", Assert.Single(Line(Spec, four).Look(Spec, 0).Starts).Region);
        // Later a region further away is good enough, but never one beyond the last step.
        four[0] = Who(1).From(("eu", 20), ("us", 151));
        four[3] = Who(4).From(("us", 5), ("eu", 150));
        Assert.Empty(Line(Spec, four).Look(Spec, 9_999).Starts);
        Assert.Equal("eu", Assert.Single(Line(Spec, four).Look(Spec, 10_000).Starts).Region);
        four[3] = Who(4).From(("us", 5), ("eu", 151));
        Assert.Empty(Line(Spec, four).Look(Spec, 3_600_000).Starts);
        // Whoever lives far from every region plays in the closest one, at once.
        Seeker[] far = [.. Enumerable.Range(1, 4).Select(i => Who(i).From(("asia", 900), ("us", 901)))];
        Assert.Equal("asia", Assert.Single(Line(Spec, far).Look(Spec, 0).Starts).Region);
        // The numbers come from the config: 7 ms here, after 0.7 seconds.
        Seeker[] odd = [Who(1).From(("eu", 3)), Who(2).From(("eu", 3)), Who(3).From(("us", 1), ("eu", 7))];
        Assert.Empty(Line(Odd, odd).Look(Odd, 699).Starts);
        Assert.Single(Line(Odd, odd).Look(Odd, 700).Starts);
    }

    [Fact]
    public void LongestWaitFirst()
    {
        var queue = Enumerable.Range(1, 9).Aggregate(MatchQueue.Empty, (line, i) => line.With(Spec, Who(10 - i), i));
        var round = queue.Look(Spec, 100);
        Assert.Equal(["9,8,7,6", "5,4,3,2"], round.Groups());
        Assert.Equal([1L], round.Queue.Waiting.Keys);
    }

    /// <summary>
    /// Every second four new people come who fit each other at once. Somebody at the edge of their power gets their raid as soon
    /// as their own range is wide enough: the short wait of the others does not count.
    /// </summary>
    [Theory]
    [InlineData(1_240, 10)]
    [InlineData(1_140, 5)]
    [InlineData(801, 10)]
    public void AStreamOfNewPeoplePassesNobody(int power, int seconds)
    {
        var queue = Line(Spec, Who(1, power));
        for (var second = 0; second < 60; second++)
        {
            for (var i = 0; i < 4; i++) queue = queue.With(Spec, Who(second * 4 + i + 2), second * 1_000);
            var round = queue.Look(Spec, second * 1_000);
            queue = round.Queue;
            if (queue.Waiting.ContainsKey(1)) continue;
            Assert.Equal(seconds, second);
            Assert.Equal(1, round.Starts[0].Players[0].Player);
            return;
        }
        Assert.Fail("passed over for a minute");
    }

    /// <summary>
    /// 100,000 random queues, each against the plain model: the same groups, in the same order. That the model is the rule can
    /// be read there. After it nobody waits who could have started.
    /// </summary>
    [Theory]
    [InlineData(false, 50_000)]
    [InlineData(true, 50_000)]
    public void NobodyForgotten(bool odd, int queues)
    {
        var (rules, maker) = odd ? (OddRules, Odd) : (Rules, Spec);
        int full = 0, partial = 0, inOther = 0;
        Parallel.For(0, queues, seed =>
        {
            var chance = new Random(seed);
            var queue = RandomQueue(chance, maker, rules, out var ms);
            ms += chance.Next(3) * chance.Next(rules.OfferAfterMs);
            var before = queue.At(At(ms));
            var round = maker.Round(queue, At(ms), chance.Next);
            var groups = round.Starts.Select(match => $"{match.Region}:{string.Join(',', match.Players.Select(one => one.Player))}").ToArray();
            Assert.Equal(PlainModel.Round(rules, before, Regions), groups);

            foreach (var match in round.Starts)
            {
                Waiting[] players = [.. match.Players.Select(one => before.Waiting[one.Player])];
                Assert.True(PlainModel.Good(rules, before.Clock, match.Region, players));
                Assert.True(match.FreeSeats == 0 || PlainModel.MayFill(players));
                Assert.Contains(match.Players, one => one.Player == match.Host);
                Interlocked.Increment(ref match.FreeSeats == 0 ? ref full : ref partial);
                if (match.Region != players[0].Who.Delays.MinBy(one => one.Value).Key) Interlocked.Increment(ref inOther);
            }
            var gone = round.Starts.SelectMany(match => match.Players).Select(one => one.Player).ToArray();
            Assert.Equal(before.Waiting.Keys.Order(), gone.Concat(round.Queue.Waiting.Keys).Order()); // nobody twice, nobody lost
            Assert.DoesNotContain(round.Queue.Waiting.Values, one => one.Answer == FillAnswer.Fill);
            var due = round.Queue.Waiting.Values.Where(one => (before.Clock - (before.Waiting[one.Who.Player].AskedAt ?? one.Since)).TotalMilliseconds >= rules.OfferAfterMs);
            Assert.Equal(due.OrderBy(one => one.Number).Select(one => one.Who.Player), round.Offered());
        });
        // The queues hold enough of everything.
        Assert.True(Math.Min(full, Math.Min(partial, inOther)) > queues / 50, $"{full} full, {partial} partial, {inOther} in another region");
    }

    [Fact]
    public void TwentySeconds()
    {
        // An empty game at night. One player: the offer comes after 20 seconds, once, and then again.
        var queue = Line(Spec, Who(1));
        Assert.Empty(queue.Look(Spec, 19_999).Offers);
        var round = queue.Look(Spec, 20_000);
        Assert.Equal([new(1, "phone1")], round.Offers);
        Assert.Empty(round.Starts);
        Assert.Empty(round.Queue.Look(Spec, 39_999).Offers);
        Assert.Equal([1L], round.Queue.Look(Spec, 40_000).Offered());

        // Yes: the raid starts, although nobody else is there.
        var match = Assert.Single(round.Queue.Say(Spec, 1, true).Look(Spec, 21_000).Starts);
        Assert.Equal((1L, 3), (match.Host, match.FreeSeats));

        // With the numbers of the other config.
        Assert.Empty(Line(Odd, Who(1)).Look(Odd, 899).Offers);
        var odd = Line(Odd, Who(1)).Look(Odd, 900);
        Assert.Equal([1L], odd.Offered());
        Assert.Equal(2, Assert.Single(odd.Queue.Say(Odd, 1, true).Look(Odd, 900).Starts).FreeSeats);
    }

    [Fact]
    public void YesTakesAlongWhoFits()
    {
        // 1 gave no answer, 2 wants to wait, 3 said yes, 4 is too strong.
        var queue = Line(Spec, Who(1), Who(2), Who(3), Who(4, 9_000)).Look(Spec, 20_000).Queue;
        queue = queue.Say(Spec, 2, false).Say(Spec, 3, true);
        var round = queue.Look(Spec, 21_000);
        Assert.Equal(["1,3"], round.Groups());
        Assert.Equal([2L, 4L], round.Queue.Waiting.Keys.Order());
        // Whoever has just come too.
        Assert.Equal(["1,3,5"], Spec.Lost(queue, 2, "phone2").With(Spec, Who(5), 20_500).Look(Spec, 21_000).Groups());
        // Whoever wants to wait still gets a full group, and may still say yes.
        var full = round.Queue.With(Spec, Who(7), 22_000).With(Spec, Who(8), 22_000).With(Spec, Who(9), 22_000);
        Assert.Equal(["2,7,8,9"], full.Look(Spec, 22_000).Groups());
        Assert.Equal(["2"], round.Queue.Say(Spec, 2, true).Look(Spec, 22_000).Groups());
        // A full group is better than a filled one, also for those who said yes.
        Assert.Equal(["2,3,7,8"], Line(Spec, Who(2), Who(3)).Look(Spec, 20_000).Queue.Say(Spec, 3, true)
            .With(Spec, Who(7), 20_000).With(Spec, Who(8), 20_000).Look(Spec, 20_000).Groups());
    }

    [Fact]
    public void NeverTogether()
    {
        // 1 has blocked 2, and 2 waits right behind for ever. Both get their raid, each with others.
        Seeker[] all = [Who(1, 1_000, 2), .. Enumerable.Range(2, 7).Select(i => Who(i))];
        Assert.Equal(["1,3,4,5", "2,6,7,8"], Line(Spec, all).Look(Spec, 0).Groups());
        Assert.Empty(Line(Spec, all[..4]).Look(Spec, 60_000).Starts);
        // The same when the later one did the blocking, and when two of the others cannot stand each other.
        Assert.Equal(["1,3,4,5"], Line(Spec, Who(1), Who(2, 1_000, 1), Who(3), Who(4), Who(5)).Look(Spec, 0).Groups());
        Assert.Equal(["1,2,4,5"], Line(Spec, Who(1), Who(2), Who(3, 1_000, 2), Who(4), Who(5)).Look(Spec, 0).Groups());
        // Not to fill seats either. Nobody is told why: each of them gets the same offer as everybody.
        var two = Line(Spec, all[..2]).Look(Spec, 20_000);
        Assert.Equal([1L, 2L], two.Offered());
        Assert.Equal(["1", "2"], two.Queue.Say(Spec, 1, true).Say(Spec, 2, true).Look(Spec, 21_000).Groups());
        // Blocked while waiting.
        var late = Line(Spec, Who(1), Who(2), Who(3), Who(4));
        Assert.Empty(Spec.Block(late, 4, 2).Look(Spec, 0).Starts);
        Assert.Same(late, Spec.Block(late, 99, 2));
        // One more does not undo those from before.
        var more = Spec.Block(Line(Spec, Who(1, 1_000, 2), Who(2), Who(3), Who(4), Who(5)), 1, 3);
        Assert.Equal(["2,3,4,5"], more.Look(Spec, 0).Groups());
        Assert.Equal(["1,4,5,6"], more.With(Spec, Who(6)).Look(Spec, 0).Groups());
    }

    [Theory]
    [InlineData(AgeBand.Unknown, true, false)]
    [InlineData(AgeBand.Under13, true, false)]
    [InlineData((AgeBand)99, true, false)]
    [InlineData(AgeBand.Older, false, false)]
    [InlineData(AgeBand.Under16, true, true)]
    [InlineData(AgeBand.Under18, true, true)]
    [InlineData(AgeBand.Older, true, true)]
    public void ChildrenNeverEnter(AgeBand age, bool unlocked, bool enters)
    {
        // A child gets exactly the answer of a grown-up who is not far enough in the game.
        var answer = Spec.Join(MatchQueue.Empty, Who(1) with { Age = age, Unlocked = unlocked }, Start);
        Assert.Equal(enters ? null : MatchRefusal.NotOpen, answer.Refused);
        if (enters) Assert.Single(answer.Queue.Waiting);
        else Assert.Equal(new(MatchRefusal.NotOpen, MatchQueue.Empty), answer);
    }

    [Fact]
    public void ACorrectedAgeEndsTheWait()
    {
        // 1 waits, and then it turns out to be a child: whatever else is wrong with the call, the old wait ends too.
        var queue = Line(Spec, Who(1), Who(2), Who(3), Who(4));
        var child = Who(1) with { Age = AgeBand.Under13 };
        foreach (var again in new[] { child, child with { Connection = "new" }, child with { Version = "0.9" }, child with { Raid = new("gone", 1) } })
        {
            var answer = Spec.Join(queue, again, At(1));
            Assert.Equal((MatchRefusal.NotOpen, again.Connection == "new" ? "phone1" : null), (answer.Refused, answer.Closed));
            Assert.Equal([2L, 3L, 4L], answer.Queue.Waiting.Keys.Order());
            Assert.Empty(answer.Queue.Look(Spec, 1).Starts);
        }
        // Without a call of the player: a corrected age or a ban.
        Assert.Equal([2L, 3L, 4L], Spec.Remove(queue, 1).Waiting.Keys.Order());
        Assert.Same(queue, Spec.Remove(queue, 99));
    }

    [Fact]
    public void RefusalsTellNothing()
    {
        // The reasons go to the phone. A new one must be weighed here first. TooManyBlocked speaks of the player's own list only.
        Assert.Equal(
            ["UnknownRaid", "UpdateNeeded", "NotOpen", "BadDelay", "NoRegion", "TooManyBlocked", "Paused", "NotWaiting", "NotOffered"], Enum.GetNames<MatchRefusal>());
        // Somebody whom the only other player has blocked joins like anybody.
        Assert.Null(Spec.Join(Line(Spec, Who(1, 1_000, 2)), Who(2), Start).Refused);
    }

    [Fact]
    public void RefusedWithTheRightReason()
    {
        Refused(MatchRefusal.UnknownRaid, Who(1) with { Raid = new("dragon", 5) });
        Refused(MatchRefusal.UnknownRaid, Who(1) with { Raid = new("Dragon", 3) });
        Refused(MatchRefusal.UpdateNeeded, Who(1) with { Version = "0.9" });
        Refused(MatchRefusal.UpdateNeeded, Who(1) with { Version = null! });
        Refused(MatchRefusal.BadDelay, Who(1).From(("eu", 20), ("us", -1)));
        Refused(MatchRefusal.BadDelay, Who(1) with { Delays = null! });
        Refused(MatchRefusal.NoRegion, Who(1).From());
        Refused(MatchRefusal.TooManyBlocked, Who(1, 1_000, [.. Enumerable.Range(100, 201).Select(i => (long)i)]));
        Assert.Null(Spec.Join(MatchQueue.Empty, Who(1, 1_000, [.. Enumerable.Range(100, 200).Select(i => (long)i)]), Start).Refused);
        Assert.Equal(MatchRefusal.TooManyBlocked, Odd.Join(MatchQueue.Empty, Who(1, 1_000, 5, 6, 7, 8), Start).Refused);
        Assert.Null(Odd.Join(MatchQueue.Empty, Who(1, 1_000, 5, 6, 7), Start).Refused);
        Assert.Null(Spec.Join(MatchQueue.Empty, Who(1).From(("eu", 0)), Start).Refused); // a phone beside the server
        Refused(MatchRefusal.NoRegion, Who(1).From(("moon", 1)));
        Assert.Throws<ArgumentException>(() => Spec.Join(MatchQueue.Empty, Who(1, 0), Start));
        Assert.Throws<ArgumentException>(() => Spec.Join(MatchQueue.Empty, Who(1) with { Connection = " " }, Start));

        static void Refused(MatchRefusal reason, Seeker who)
        {
            var queue = Line(Spec, Who(1));
            Assert.Equal(new(reason, queue), Spec.Join(queue, who, At(1)));
        }
    }

    [Fact]
    public void TheHostIsDrawn()
    {
        var queue = Line(Spec, Who(1), Who(2), Who(3), Who(4));
        var hosts = Enumerable.Range(0, 4).Select(number => Assert.Single(Spec.Round(queue, Start, limit => limit == 4 ? number : -1).Starts).Host);
        Assert.Equal([1L, 2L, 3L, 4L], hosts);
        Assert.Throws<ArgumentOutOfRangeException>(() => Spec.Round(queue, Start, limit => limit));
        Assert.Throws<ArgumentOutOfRangeException>(() => Spec.Round(queue, Start, _ => -1));
    }

    [Fact]
    public void TimesOutOfOrder()
    {
        // 1,000 calls in one second, each with a neighbour that is 5 ms older. The queue has seen one second go by, not three.
        var queue = Line(Spec, Who(1));
        for (var ms = 1; ms <= 1_000; ms++) queue = queue.Look(Spec, ms).Queue.Look(Spec, Math.Max(0, ms - 5)).Queue;
        Assert.Equal(At(1_000), queue.Clock);
        Assert.Empty(queue.Look(Spec, 19_999).Offers);
        Assert.Equal([1L], queue.Look(Spec, 20_000).Offered());
        // Whoever joins with an older time stands behind, and has not waited longer than the others.
        queue = queue.With(Spec, Who(2), 3).With(Spec, Who(3), 2).With(Spec, Who(4), 1);
        Assert.Equal(["1,2,3,4"], queue.Look(Spec, 0).Groups());
    }

    [Fact]
    public void OffersInTheOrderOfTheLine()
    {
        var queue = Line(Spec, [.. Enumerable.Range(1, 9).Select(i => Who(10 - i, 100 * (int)Math.Pow(2, i)))]);
        Assert.Equal([9L, 8L, 7L, 6L, 5L, 4L, 3L, 2L, 1L], queue.Look(Spec, 20_000).Offered());
    }

    /// <summary>
    /// 60 people in two camps stand right behind 1. Each has blocked their own camp and the three who fit 1. There is one good
    /// group among all of them. The search in the order of the line never gets to it, and the camps know that order.
    /// </summary>
    [Fact]
    public void NobodyCanBeKeptWaiting()
    {
        var queue = Camps(30, 3);
        var rounds = Enumerable.Range(0, 20).Select(seed =>
        {
            var chance = new Random(seed);
            return Enumerable.Range(1, 1_000).First(_ => Spec.Round(queue, At(60_000), chance.Next).Starts.Any(match => match.Players[0].Player == 1));
        }).ToArray();
        Assert.InRange(rounds.Max(), 2, 60); // not at once every time: so the looks do run out here
        var found = Enumerable.Range(0, 100).Select(seed => Spec.Round(queue, At(60_000), new Random(seed).Next)).First(round => round.Starts.Count > 0);
        Assert.Equal(["1,1001,1002,1003"], found.Groups()); // still in the order of the line
    }

    [Fact]
    public void AnEndToTheLooks()
    {
        // Two camps of 200, whose own searches end at once: all their threes together are millions of pairs. In the order of the line, and once more by chance.
        var queue = Camps(200, 0);
        var search = new MatchSearch(Rules, ["eu"], [.. queue.Waiting.Values.OrderBy(one => one.Number)], At(60_000), new Random(1).Next);
        search.Run([]);
        Assert.InRange(search.LooksTogether, 2 * MatchSearch.MostLooks, 2 * MatchSearch.MostLooks + 3_000);
        Assert.Equal(10_000, MatchSearch.MostLooks);
    }

    /// <summary>1 has waited long and is near everybody. The camps have just come and are near only their own.</summary>
    private static MatchQueue Camps(int each, int good)
    {
        var queue = Line(Spec, Who(1, 1_060)).Look(Spec, 60_000).Queue;
        long[] free = [.. Enumerable.Range(1_001, good).Select(i => (long)i)];
        for (var i = 0; i < 2 * each; i++)
        {
            long[] own = [.. Enumerable.Range(0, 2 * each).Where(j => j % 2 == i % 2 && j != i).Select(j => 2L + j)];
            // The limit of the config is lifted here: this is about the search.
            queue = queue.With(Maker(Rules with { MostBlocked = 1_000 }), Who(2 + i, i % 2 == 0 ? 1_000 : 1_120, [.. own, .. free]), 60_000);
        }
        return free.Aggregate(queue, (line, player) => line.With(Spec, Who(player, 1_060), 60_000));
    }

    [Theory]
    [MemberData(nameof(Nonsense))]
    public void NonsenseIsRefused(MatchRules rules, string problem)
    {
        Assert.Equal(problem, Assert.Throws<ArgumentException>(() => Maker(rules)).Message);
        Assert.Equal(problem, Assert.Throws<ArgumentException>(() => new Borrowing(rules)).Message);
    }

    public static TheoryData<MatchRules, string> Nonsense => new()
    {
        { Rules with { Seats = 1 }, "a raid has 2 to 8 seats, not 1" },
        { Rules with { Seats = 9 }, "a raid has 2 to 8 seats, not 9" },
        { Rules with { Steps = [] }, "no steps, or an empty one" },
        { Rules with { Steps = [new(0, 1, 1), null!] }, "no steps, or an empty one" },
        { Rules with { Steps = [new(1, 1, 1)] }, "the first step must begin at 0" },
        { Rules with { Steps = [new(0, -1, 1)] }, "a range of power must be from 0 to 100%" },
        { Rules with { Steps = [new(0, 10_001, 1)] }, "a range of power must be from 0 to 100%" },
        { Rules with { Steps = [new(0, 1, -1)] }, "a delay is below 0" },
        { Rules with { Steps = [new(0, 1, 1), new(5, 1, 1), new(5, 2, 2)] }, "the steps are not in the order of their time" },
        { Rules with { Steps = [new(0, 2, 1), new(5, 1, 1)] }, "a later step looks less far" },
        { Rules with { Steps = [new(0, 1, 2), new(5, 1, 1)] }, "a later step looks less far" },
        { Rules with { OfferAfterMs = 0 }, "the offer needs a time above 0" },
        { Rules with { FreeLeaves = -1 }, "the free leaves are below 0" },
        { Rules with { FreeLosses = 4 }, "a lost connection costs more than leaving" },
        { Rules with { MostBlocked = -1 }, "the longest list of blocked players is below 0" },
        { Rules with { LeaveWindowMs = 0 }, "the window for leaving needs a time above 0" },
        { Rules with { PauseMs = -1 }, "the pause is below 0" },
        { Rules with { RecentMs = 0 }, "recent players need a time above 0" },
        { Rules with { BorrowPowerBp = -1 }, "the range of power for borrowed units must be from 0 to 100%" },
        { Rules with { BorrowPowerBp = 10_001 }, "the range of power for borrowed units must be from 0 to 100%" },
    };

    [Fact]
    public void NonsenseAroundTheRulesIsRefused()
    {
        const string raid = "a raid without a boss or a level";
        const string version = "no version of the app, or an empty one";
        const string region = "no region, or an empty one";
        Problem(raid, [new("dragon", 0)], ["1"], ["eu"]);
        Problem(raid, [new(" ", 1)], ["1"], ["eu"]);
        Problem(version, [Dragon], [], ["eu"]);
        Problem(version, [Dragon], ["1", ""], ["eu"]);
        Problem(region, [Dragon], ["1"], []);
        Problem(region, [Dragon], ["1"], ["eu", " "]);
        Assert.Equal(MatchRefusal.UnknownRaid, new Matchmaker(Rules, [], ["1.0"], ["eu"]).Join(MatchQueue.Empty, Who(1), Start).Refused);

        static void Problem(string problem, Raid[] raids, string[] versions, string[] regions) =>
            Assert.Equal(problem, Assert.Throws<ArgumentException>(() => new Matchmaker(Rules, raids, versions, regions)).Message);
    }

    [Fact]
    public void NobodyChangesItLater()
    {
        List<MatchStep> steps = [.. Rules.Steps];
        var maker = Maker(Rules with { Steps = steps });
        steps[0] = new(0, 9_000, 9_000);
        Dictionary<string, int> delays = new() { ["eu"] = 20 };
        List<long> blocked = [2];
        var queue = Line(maker, Who(1) with { Delays = delays, Blocked = blocked }, Who(2, 1_500));
        delays["eu"] = 1;
        blocked.Clear();
        var first = queue.Waiting[1].Who;
        Assert.Equal((20, true), (first.Delays["eu"], first.Blocked.Contains(2)));
        Assert.Empty(queue.With(maker, Who(3, 1_500)).With(maker, Who(4, 1_500)).With(maker, Who(5, 1_000)).Look(maker, 0).Starts);
        // A round gives the new queue and leaves the old one as it was: the same again gives the same.
        var four = Line(Spec, Who(1), Who(2), Who(3), Who(4));
        Assert.Equal(four.Look(Spec, 5).Groups(), four.Look(Spec, 5).Groups());
        Assert.Equal(4, four.Waiting.Count);
    }

    /// <summary>Few people with few different values, so that groups are often almost possible.</summary>
    private static MatchQueue RandomQueue(Random chance, Matchmaker maker, MatchRules rules, out int ms)
    {
        var queue = MatchQueue.Empty;
        ms = 0;
        var count = chance.Next(1, 10);
        for (var i = 1; i <= count; i++)
        {
            ms += chance.Next(3) * chance.Next(rules.OfferAfterMs / 4);
            (string, int)[] delays = [.. Regions.Where(_ => chance.Next(3) > 0).DefaultIfEmpty("eu").Select(region => (region, 1 + chance.Next(2 * rules.Steps[^1].DelayMs)))];
            queue = queue.With(maker, Who(i, chance.Next(3) switch { 0 => 1_250, 1 => 800 + 10 * chance.Next(60), _ => 790 + chance.Next(600) }).From(delays) with
            {
                Raid = chance.Next(12) == 0 ? Golem : Dragon,
                Version = chance.Next(12) == 0 ? "1.1" : "1.0",
                Blocked = [.. Enumerable.Range(0, chance.Next(3)).Select(_ => (long)chance.Next(1, 10))],
            }, ms);
            if (chance.Next(4) == 0) queue = maker.Round(queue, At(ms += chance.Next(rules.OfferAfterMs)), chance.Next).Queue;
        }
        foreach (var one in queue.Waiting.Values.Where(one => one.AskedAt != null).OrderBy(one => one.Number))
        {
            if (chance.Next(2) == 0) queue = queue.Say(maker, one.Who.Player, chance.Next(3) > 0);
        }
        return queue;
    }
}
