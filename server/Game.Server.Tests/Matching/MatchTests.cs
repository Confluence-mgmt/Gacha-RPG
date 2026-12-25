using Game.Server.Matching;
using static Game.Server.Tests.Matching.MatchSamples;

namespace Game.Server.Tests.Matching;

public sealed class MatchTests
{
    [Fact]
    public void NoGhosts()
    {
        // Twice from two phones: one seat, the newest phone has it, the place in the line stays.
        var queue = Line(Spec, Who(1), Who(2), Who(3));
        var twice = Spec.Join(queue, Who(1) with { Connection = "new" }, At(5_000));
        Assert.Equal((null, "phone1"), (twice.Refused, twice.Closed));
        Assert.Empty(twice.Queue.Look(Spec, 5_000).Starts);
        queue = twice.Queue.With(Spec, Who(4), 5_000);
        var match = Assert.Single(queue.Look(Spec, 5_000).Starts);
        Assert.Equal(["new", "phone2", "phone3", "phone4"], match.Players.Select(one => one.Connection));

        // What still comes from the old phone changes nothing for the new one.
        Assert.Same(queue, Spec.Lost(queue, 1, "phone1"));
        Assert.Equal(new(MatchRefusal.NotWaiting, queue), Spec.Leave(queue, 1, "phone1", At(5_000)));

        // Leaving, and losing the connection: gone from the line.
        var left = Spec.Leave(queue, 2, "phone2", At(5_000));
        Assert.Null(left.Refused);
        Assert.Equal([1L, 3L, 4L], left.Queue.Waiting.Keys.Order());
        Assert.Empty(left.Queue.Look(Spec, 5_000).Starts);
        Assert.Equal([1L, 2L, 3L], Spec.Lost(queue, 4, "phone4").Waiting.Keys.Order());
        Assert.Equal(MatchRefusal.NotWaiting, Spec.Leave(left.Queue, 2, "phone2", At(5_000)).Refused);
        Assert.Same(left.Queue, Spec.Lost(left.Queue, 2, "phone2"));
    }

    [Fact]
    public void LostWhileTheGroupStarts()
    {
        var round = Line(Spec, Who(1), Who(2), Who(3), Who(4)).Look(Spec, 0);
        var match = Assert.Single(round.Starts);
        Assert.Equal(1, match.Host);
        // In the line there is nothing left to do. In the group the seat becomes free and another host is drawn.
        Assert.Same(round.Queue, Spec.Lost(round.Queue, 1, "phone1"));
        var after = match.Without(1, "phone1", Last)!;
        Assert.Equal([2L, 3L, 4L], after.Players.Select(one => one.Player));
        Assert.Equal((4L, 1), (after.Host, after.FreeSeats));
        // The host stays when somebody else goes. An older phone of a player changes nothing.
        Assert.Equal(4, after.Without(2, "phone2", First)!.Host);
        Assert.Same(match, match.Without(1, "older", First));
        Assert.Same(match, match.Without(99, "phone99", First));
        Assert.Equal([2L, 3L, 4L], match.Without(1, null, Last)!.Players.Select(one => one.Player)); // a ban: whatever phone
        Assert.Null(after.Without(2, "phone2", First)!.Without(3, "phone3", First)!.Without(4, "phone4", First));
        // It can join again at once.
        Assert.Null(Spec.Join(round.Queue, Who(1) with { Connection = "new" }, At(10)).Refused);
    }

    [Fact]
    public void JoiningAgain()
    {
        // The same call twice, on a bad network: also the answer to the offer stays.
        var queue = Line(Spec, Who(1)).Look(Spec, 20_000).Queue.Say(Spec, 1, true);
        var again = Spec.Join(queue, Who(1), At(20_100));
        Assert.Null(again.Closed);
        Assert.Equal(["1"], again.Queue.Look(Spec, 20_200).Groups());
        // Another phone has not seen the offer, so it comes again.
        var other = Spec.Join(queue, Who(1) with { Connection = "new" }, At(20_100)).Queue;
        Assert.Equal(MatchRefusal.NotOffered, Spec.Answer(other, 1, "new", true).Refused);
        Assert.Equal([new(1, "new")], other.Look(Spec, 20_200).Offers);
        // For another raid it is a new wait.
        var golem = queue.With(Spec, Who(1) with { Raid = Golem }, 20_100);
        Assert.Empty(golem.Look(Spec, 40_099).Offers);
        Assert.Equal([1L], golem.Look(Spec, 40_100).Offered());
        // What a new call says counts.
        Assert.Equal(1_300, queue.With(Spec, Who(1, 1_300)).Waiting[1].Who.Power);
    }

    [Fact]
    public void AnswersThatCannotBe()
    {
        var queue = Line(Spec, Who(1)).Look(Spec, 19_999).Queue;
        Assert.Equal(new(MatchRefusal.NotOffered, queue), Spec.Answer(queue, 1, "phone1", true));
        queue = queue.Look(Spec, 20_000).Queue;
        Assert.Equal(new(MatchRefusal.NotWaiting, queue), Spec.Answer(queue, 1, "older", true));
        Assert.Equal(new(MatchRefusal.NotWaiting, queue), Spec.Answer(queue, 2, "phone2", true));
        // Yes and then no, before the round: no counts.
        Assert.Empty(queue.Say(Spec, 1, true).Say(Spec, 1, false).Look(Spec, 20_001).Starts);
        // Yes comes when the group has started with others.
        var started = queue.With(Spec, Who(2)).With(Spec, Who(3)).With(Spec, Who(4)).Look(Spec, 20_002);
        Assert.Equal(MatchRefusal.NotWaiting, Spec.Answer(started.Queue, 1, "phone1", true).Refused);
    }

    [Fact]
    public void LeavingToChooseTheOthers()
    {
        // Five times in five minutes are free, the sixth costs 30 seconds. In the line and in the group count the same.
        var queue = MatchQueue.Empty;
        for (var i = 1; i <= 5; i++)
        {
            queue = queue.With(Spec, Who(1), i * 1_000);
            queue = i % 2 == 0
                ? Spec.LeftGroup(Spec.Lost(queue, 1, "phone1"), Group(i, Who(1)), 1, "phone1", At(i * 1_000)).Queue
                : Spec.Leave(queue, 1, "phone1", At(i * 1_000)).Queue;
        }
        queue = Spec.Leave(queue.With(Spec, Who(1), 6_000), 1, "phone1", At(6_000)).Queue;
        Assert.Equal(new(MatchRefusal.Paused, queue, PauseLeft: TimeSpan.FromMilliseconds(29_999)), Spec.Join(queue, Who(1), At(6_001)));
        Assert.Null(Spec.Join(queue, Who(2), At(6_001)).Refused); // others are not touched
        queue = queue.Look(Spec, 35_999).Queue;
        Assert.Equal(TimeSpan.FromMilliseconds(1), Spec.Join(queue, Who(1), At(35_999)).PauseLeft);
        // The next one within the five minutes costs again.
        queue = Spec.Leave(queue.With(Spec, Who(1), 36_000), 1, "phone1", At(36_000)).Queue;
        Assert.Equal(MatchRefusal.Paused, Spec.Join(queue, Who(1), At(65_999)).Refused);
        // Five minutes later all is forgotten, and takes no place any more.
        Assert.NotEmpty(queue.Look(Spec, 335_999).Queue.Leaves);
        Assert.Empty(queue.Look(Spec, 336_000).Queue.Leaves);
        // Whoever loses the connection again and again is not punished.
        for (var i = 0; i < 20; i++) queue = Spec.Lost(queue.With(Spec, Who(3), 400_000), 3, "phone3");
    }

    [Fact]
    public void LeavingAsTheConfigSays()
    {
        var queue = Odd.Leave(Line(Odd, Who(1)), 1, "phone1", Start).Queue;
        var late = Odd.Leave(queue.With(Odd, Who(1), 5_000), 1, "phone1", At(5_000)).Queue;
        Assert.Null(Odd.Join(late, Who(1), At(5_000)).Refused); // the first is five seconds ago
        queue = Odd.Leave(queue.With(Odd, Who(1), 4_999), 1, "phone1", At(4_999)).Queue;
        Assert.Equal(TimeSpan.FromMilliseconds(2_000), Odd.Join(queue, Who(1), At(4_999)).PauseLeft);
        Assert.Null(Odd.Join(queue, Who(1), At(6_999)).Refused);
        // A pause that is longer than the window still lasts to its end.
        var maker = Maker(OddRules with { FreeLeaves = 0, LeaveWindowMs = 10, PauseMs = 500 });
        queue = maker.Leave(Line(maker, Who(1)), 1, "phone1", Start).Queue.Look(maker, 499).Queue;
        Assert.Equal(TimeSpan.FromMilliseconds(1), maker.Join(queue, Who(1), At(499)).PauseLeft);
        Assert.Empty(queue.Look(maker, 500).Queue.Leaves);
        // Once more during a pause, when the others are out of the window: the pause does not end earlier.
        maker = Maker(OddRules with { FreeLeaves = 1, LeaveWindowMs = 10, PauseMs = 500 });
        queue = maker.LeftGroup(MatchQueue.Empty, Group(1, Who(1)), 1, "phone1", Start).Queue;
        queue = maker.LeftGroup(queue, Group(2, Who(1)), 1, "phone1", At(1)).Queue;
        queue = maker.LeftGroup(queue, Group(3, Who(1)), 1, "phone1", At(100)).Queue;
        Assert.Equal(TimeSpan.FromMilliseconds(1), maker.Join(queue, Who(1), At(500)).PauseLeft);
    }

    [Fact]
    public void ClosingTheAppToChooseTheOthers()
    {
        // Eight losses in shown groups are free, the ninth costs the pause. Those in the line are never counted.
        var queue = MatchQueue.Empty;
        for (var i = 1; i <= 9; i++)
        {
            Assert.Null(Spec.Join(queue, Who(1), At(i * 1_000)).Refused);
            queue = Spec.Lost(queue.With(Spec, Who(1), i * 1_000), 1, "phone1");
            queue = Spec.LostGroup(queue, Group(i, Who(1), Who(2)), 1, "phone1", At(i * 1_000)).Queue;
        }
        Assert.Equal(TimeSpan.FromMilliseconds(29_999), Spec.Join(queue, Who(1), At(9_001)).PauseLeft);
        // With the numbers of the other config: two are free. Leaving has its own count.
        queue = Odd.LostGroup(MatchQueue.Empty, Group(1, Who(1)), 1, "phone1", Start).Queue;
        Assert.NotEmpty(queue.Look(Odd, 4_999).Queue.Leaves);
        Assert.Empty(queue.Look(Odd, 5_000).Queue.Leaves);
        queue = Odd.LostGroup(queue, Group(2, Who(1)), 1, "phone1", Start).Queue;
        queue = Odd.LeftGroup(queue, Group(3, Who(1)), 1, "phone1", Start).Queue;
        Assert.Null(Odd.Join(queue, Who(1), Start).Refused);
        // A round forgets nothing that still counts.
        queue = Odd.LostGroup(queue.Look(Odd, 4_999).Queue, Group(4, Who(1)), 1, "phone1", At(4_999)).Queue;
        Assert.Equal(TimeSpan.FromMilliseconds(2_000), Odd.Join(queue, Who(1), At(4_999)).PauseLeft);
    }

    [Fact]
    public void AGroupCountsOnce()
    {
        var round = Line(Odd, Who(1), Who(2), Who(3)).Look(Odd, 0);
        var match = Assert.Single(round.Starts);
        var once = Odd.LeftGroup(round.Queue, match, 1, "phone1", Start).Queue;
        // The same call again, and the loss that follows when the app closes.
        Assert.Equal(new(null, once), Odd.LeftGroup(once, match, 1, "phone1", At(1)));
        Assert.Equal(new(null, once), Odd.LostGroup(once, match, 1, "phone1", At(1)));
        Assert.Null(Odd.Join(once, Who(1), At(1)).Refused);
        // Somebody who is not in the group, and an older phone.
        Assert.Equal(new(null, once), Odd.LeftGroup(once, match, 99, "phone99", At(1)));
        Assert.Equal(new(null, once), Odd.LeftGroup(once, match, 2, "older", At(1)));
        // The next group is another one.
        round = once.With(Odd, Who(1)).With(Odd, Who(4)).With(Odd, Who(5)).Look(Odd, 2);
        Assert.NotEqual(match.Number, round.Starts[0].Number);
        Assert.Equal(MatchRefusal.Paused, Odd.Join(Odd.LeftGroup(round.Queue, round.Starts[0], 1, "phone1", At(2)).Queue, Who(1), At(3)).Refused);
        // Groups of one round have numbers of their own too.
        var two = Line(Odd, [.. Enumerable.Range(1, 6).Select(i => Who(i))]).Look(Odd, 0);
        Assert.Equal(2, two.Starts.DistinctBy(one => one.Number).Count());
    }

    [Fact]
    public void WaitingAgainWhileTheGroupEnds()
    {
        var again = Line(Odd, Who(1) with { Connection = "new" });
        var match = Group(1, Who(1), Who(2));
        // Left the group on purpose: out of the line too, and that phone is told.
        var left = Odd.LeftGroup(again, match, 1, "phone1", Start);
        Assert.Equal((null, "new"), (left.Refused, left.Closed));
        Assert.Empty(left.Queue.Waiting);
        // Lost the connection and came back before the server noticed: the place stays, until it was too often.
        for (var i = 1; i <= 2; i++)
        {
            var lost = Odd.LostGroup(again, match with { Number = i }, 1, "phone1", Start);
            Assert.Null(lost.Closed);
            Assert.Single(lost.Queue.Waiting);
            again = lost.Queue;
        }
        var third = Odd.LostGroup(again, match with { Number = 3 }, 1, "phone1", Start);
        Assert.Equal("new", third.Closed);
        Assert.Empty(third.Queue.Waiting);
    }

    private static Match Group(long number, params Seeker[] players) => new(number, Dragon, "1.0", "eu", 4, players, players[0].Player);
}
