using Game.Server.Social;
using static Game.Server.Tests.Social.SocialSamples;

namespace Game.Server.Tests.Social;

public sealed class FriendRulesTests
{
    private static readonly FriendBook Spec = new(SpecFriends);
    private static readonly FriendBook Odd = new(OddFriends);

    private delegate FriendAnswer Step(FriendState me, FriendState other, DateTimeOffset now);

    [Fact]
    public void AskAndAccept()
    {
        var world = new World(Spec);
        Assert.False(world.Do(Spec.Ask, 1, 2).Friends);
        Assert.Equal([2], world.Seen(1).Asked);
        Assert.Equal([1], world.Seen(2).Waiting);
        Assert.True(world.Do(Spec.Accept, 2, 1).Friends);
        foreach (var (me, other) in new[] { (1, 2), (2, 1) })
        {
            Assert.Equal([other], world.Seen(me).Friends);
            Assert.Empty(world.Of(me).Requests);
            world.Try(Spec.Ask, me, other).Refused(FriendRefusal.AlreadyFriends);
        }
        world.Do(Spec.Unfriend, 1, 2);
        Assert.Empty(world.Of(1).Friends);
        Assert.Empty(world.Of(2).Friends);
        world.Try(Spec.Unfriend, 2, 1).Refused(FriendRefusal.NotFriends);
    }

    [Fact]
    public void AskingTwiceIsRefusedAndAskingEachOtherIsAYes()
    {
        var world = new World(Spec);
        world.Do(Spec.Ask, 1, 2);
        world.Try(Spec.Ask, 1, 2).Refused(FriendRefusal.AlreadyAsked);
        // Only the one who was asked can accept or decline.
        world.Try(Spec.Accept, 1, 2).Refused(FriendRefusal.NoRequest);
        world.Try(Spec.Decline, 1, 2).Refused(FriendRefusal.NoRequest);
        Assert.True(world.Do(Spec.Ask, 2, 1).Friends);
        Assert.Empty(world.Of(1).Requests);
        Assert.Empty(world.Of(2).Requests);
    }

    [Fact]
    public void NobodyIsTheirOwnFriend()
    {
        var me = Alone(1);
        foreach (var step in new Step[] { Spec.Ask, Spec.Accept, Spec.Decline, Spec.Unfriend, Spec.Block, Spec.Unblock }) step(me, me, Start).Refused(FriendRefusal.Self);
    }

    [Theory]
    [InlineData(100, true)]
    [InlineData(2, false)]
    public void AtMostSoManyFriendsOnBothSides(int most, bool spec)
    {
        var book = spec ? Spec : Odd;
        var almost = Alone(1) with { Friends = [.. Enumerable.Range(1_000, most - 1).Select(id => (long)id)] };
        var full = almost with { Friends = [.. almost.Friends, 5_000] };
        var both = book.Ask(Alone(2), almost, Start).Change!;
        Assert.Equal(most, book.Accept(both.Other, both.Me, Start).Change!.Me.Friends.Count);

        book.Ask(full, Alone(2), Start).Refused(FriendRefusal.Full);
        book.Ask(Alone(2), full, Start).Refused(FriendRefusal.OtherFull);
        // The place was free when it was asked, and is taken by now. The request stays for later.
        var late = both.Other with { Friends = full.Friends };
        book.Accept(late, both.Me, Start).Refused(FriendRefusal.Full);
        book.Ask(late, both.Me, Start).Refused(FriendRefusal.Full);
        book.Accept(both.Other, both.Me with { Friends = full.Friends }, Start).Refused(FriendRefusal.OtherFull);
    }

    [Fact]
    public void RequestsDoNotPileUp()
    {
        var world = new World(Odd);
        for (var i = 10; i < 14; i++) world.Do(Odd.Ask, 1, i);
        world.Try(Odd.Ask, 1, 14).Refused(FriendRefusal.TooManySent);
        // Three can wait. A declined one makes place, but not for the one who sent it.
        for (var i = 20; i < 23; i++) world.Do(Odd.Ask, i, 2);
        world.Try(Odd.Ask, 23, 2).Refused(FriendRefusal.OtherHasTooMany);
        world.Do(Odd.Decline, 2, 20);
        world.Do(Odd.Ask, 23, 2);
        world.Try(Odd.Ask, 20, 2).Refused(FriendRefusal.AlreadyAsked);

        world.Now = Start.AddDays(5).AddSeconds(-1);
        world.Try(Odd.Ask, 1, 14).Refused(FriendRefusal.TooManySent);
        Assert.Equal([21, 22, 23], world.Seen(2).Waiting);
        world.Now = Start.AddDays(5);
        Assert.Empty(world.Seen(2).Waiting);
        Assert.Empty(world.Seen(1).Asked);
        world.Try(Odd.Accept, 2, 21).Refused(FriendRefusal.NoRequest);
        world.Do(Odd.Ask, 1, 14);
        Assert.Single(world.Of(1).Requests);
        world.Do(Odd.Ask, 20, 2);
        Assert.Equal([20], world.Seen(2).Waiting);
    }

    [Fact]
    public void TheSpecLimitsForRequests()
    {
        var world = new World(Spec);
        for (var i = 0; i < 30; i++) world.Do(Spec.Ask, 1, 100 + i);
        world.Try(Spec.Ask, 1, 200).Refused(FriendRefusal.TooManySent);
        for (var i = 0; i < 50; i++) world.Do(Spec.Ask, 300 + i, 2);
        world.Try(Spec.Ask, 400, 2).Refused(FriendRefusal.OtherHasTooMany);
        world.Now = Start.AddDays(14).AddSeconds(-1);
        Assert.Equal(30, world.Seen(1).Asked.Count);
    }

    [Fact]
    public void DeclinedIsNotToldAndCanBeTakenBack()
    {
        var world = new World(Spec);
        world.Do(Spec.Ask, 1, 2);
        var before = world.Seen(1);
        world.Do(Spec.Decline, 2, 1);
        Assert.Equivalent(before, world.Seen(1), strict: true);
        Assert.Empty(world.Seen(2).Waiting);
        world.Try(Spec.Decline, 2, 1).Refused(FriendRefusal.NoRequest);
        world.Try(Spec.Accept, 2, 1).Refused(FriendRefusal.NoRequest);
        Assert.True(world.Do(Spec.Ask, 2, 1).Friends);
    }

    /// <summary>The same story twice, once blocked and once only not answered: every answer and every screen of player 1 is the same.</summary>
    [Fact]
    public void ABlockedPlayerCannotTell()
    {
        foreach (var asksFirst in new[] { false, true })
        {
            var stories = new[] { true, false }.Select(blocked =>
            {
                var world = new World(Odd);
                var told = new List<object?>();
                if (asksFirst) world.Do(Odd.Ask, 1, 2);
                if (blocked) world.Do(Odd.Block, 2, 1);
                Look();
                foreach (var step in new Step[] { Odd.Ask, Odd.Ask, Odd.Accept, Odd.Decline, Odd.Unfriend, Odd.Unblock }) Try(step);
                world.Now = Start.AddDays(6);
                Try(Odd.Ask);
                world.Set(world.Of(2) with { Friends = [50, 51] });
                world.Now = Start.AddDays(12);
                Try(Odd.Ask);
                // So many wait already.
                world.Set(world.Of(2) with { Friends = [], Requests = [.. Enumerable.Range(60, 3).Select(from => new FriendRequest(from, 2, world.Now))] });
                world.Set(world.Of(1) with { Requests = [] });
                Try(Odd.Ask);
                Assert.Equal(blocked, world.Of(2).Blocked.Contains(1));
                return told;

                void Try(Step step)
                {
                    var answer = world.Try(step, 1, 2);
                    if (answer.Change is { } change) world.Set(change.Me, change.Other);
                    told.Add((answer.Refused, answer.Change?.Friends));
                    Look();
                }

                void Look()
                {
                    told.Add(System.Text.Json.JsonSerializer.Serialize(world.Seen(1)));
                    // The one who blocked never sees a request.
                    if (blocked) Assert.DoesNotContain(1, world.Seen(2).Waiting);
                }
            }).ToArray();
            Assert.Equal(stories[1], stories[0]);
            Assert.Contains(((FriendRefusal?)FriendRefusal.OtherFull, (bool?)null), stories[0]);
            Assert.Contains(((FriendRefusal?)FriendRefusal.OtherHasTooMany, (bool?)null), stories[0]);
        }
    }

    [Fact]
    public void ABlockEndsEverythingBetweenTheTwo()
    {
        var world = new World(Odd);
        world.Do(Odd.Ask, 1, 2);
        world.Do(Odd.Accept, 2, 1);
        world.Do(Odd.Block, 2, 1);
        Assert.Empty(world.Of(1).Friends);
        Assert.Empty(world.Of(2).Friends);
        world.Try(Odd.Block, 2, 1).Refused(FriendRefusal.AlreadyBlocked);
        world.Try(Odd.Ask, 2, 1).Refused(FriendRefusal.YouBlocked);
        world.Try(Odd.Block, 2, 3).Refused(FriendRefusal.TooManyBlocked);
        Assert.Equal([1], world.Seen(2).Blocked);

        // Asked during the block: never shown. The one who blocked has to ask, and then they are friends at once: player 1 has
        // asked and would otherwise see the other one in both lists, which tells of the block (decided in the attack review).
        world.Do(Odd.Ask, 1, 2);
        world.Do(Odd.Unblock, 2, 1);
        Assert.Empty(world.Seen(2).Waiting);
        world.Try(Odd.Unblock, 2, 1).Refused(FriendRefusal.NotBlocked);
        world.Try(Odd.Accept, 2, 1).Refused(FriendRefusal.NoRequest);
        Assert.True(world.Do(Odd.Ask, 2, 1).Friends);

        // The request of the one who blocks is no yes any more, or the other one would learn that it was there.
        world.Do(Odd.Ask, 3, 4);
        world.Do(Odd.Block, 3, 4);
        Assert.Empty(world.Seen(4).Waiting);
        world.Try(Odd.Accept, 4, 3).Refused(FriendRefusal.NoRequest);
        world.Do(Odd.Unblock, 3, 4);
        world.Try(Odd.Accept, 4, 3).Refused(FriendRefusal.NoRequest);
        Assert.False(world.Do(Odd.Ask, 4, 3).Friends);
        Assert.Equal([4], world.Seen(3).Waiting);
        Assert.Empty(world.Seen(3).Asked);
        // Both may block each other.
        world.Do(Odd.Block, 3, 4);
        world.Do(Odd.Block, 4, 3);
    }

    /// <summary>Whoever of the two blocks, before or after a "no": one request in the time of one request.</summary>
    [Theory]
    [InlineData(1, true)]
    [InlineData(1, false)]
    [InlineData(2, true)]
    [InlineData(2, false)]
    public void BlockingIsNoWayToAskAgain(long blocker, bool declined)
    {
        var world = new World(Odd);
        world.Do(Odd.Ask, 1, 2);
        if (declined) world.Do(Odd.Decline, 2, 1);
        world.Now = Start.AddDays(2);
        for (var i = 0; i < 3; i++)
        {
            world.Do(Odd.Block, blocker, 3 - blocker);
            Assert.Equal([2], world.Seen(1).Asked);
            world.Do(Odd.Unblock, blocker, 3 - blocker);
            world.Try(Odd.Ask, 1, 2).Refused(FriendRefusal.AlreadyAsked);
            world.Try(Odd.Accept, 2, 1).Refused(FriendRefusal.NoRequest);
            Assert.Empty(world.Seen(2).Waiting);
        }
        Assert.Single(world.Of(2).Requests);
        world.Now = Start.AddDays(5);
        world.Do(Odd.Ask, 1, 2);
        Assert.Equal([1], world.Seen(2).Waiting);
        Assert.True(world.Do(Odd.Accept, 2, 1).Friends);
    }

    /// <summary>
    /// Any story with blocks and with players who are closed for a while. Nobody has one person twice in the lists, no friend
    /// is asked or waits, and a yes needs that both wanted it.
    /// </summary>
    [Fact]
    public void NobodyIsTwiceOnOnePage()
    {
        var joined = 0;
        for (var seed = 0; seed < 1_200; seed++)
        {
            var random = new Random(seed);
            var world = new World(Odd);
            var closed = new HashSet<long>();
            var wants = new HashSet<(long, long)>();
            for (var i = 0; i < 120; i++)
            {
                world.Now += TimeSpan.FromHours(random.Next(9));
                var (me, other) = (random.Next(1, 5), random.Next(1, 5));
                if (me == other) continue;
                if (random.Next(8) == 0 && !closed.Remove(me)) closed.Add(me);
                if (closed.Contains(me)) continue;
                // As the service does it: a friend who is closed is not there for the rules.
                Step ask = (one, two, now) => closed.Contains(other)
                    ? Odd.AskFromOutside(one with { Friends = [.. one.Friends.Where(friend => friend != other)] }, two with { Friends = [.. two.Friends.Where(friend => friend != me)] }, false, now)
                    : Odd.AskFromOutside(one, two, true, now);
                var steps = closed.Contains(other) ? [ask, Odd.Block, Odd.Unblock, Odd.TakeBack] : new[] { ask, ask, Odd.TakeBack, Odd.Accept, Odd.Decline, Odd.Unfriend, Odd.Block, Odd.Unblock };
                var step = steps[random.Next(steps.Length)];
                var were = world.Of(me).Friends.Contains(other);
                if (world.Try(step, me, other).Change is not { } change) continue;
                world.Set(change.Me, change.Other);
                if (step == Odd.Block || step == Odd.TakeBack || step == Odd.Unfriend) wants.Remove((me, other));
                else if (step == ask) wants.Add((me, other));
                if (change.Friends && !were)
                {
                    joined++;
                    Assert.True(step == Odd.Accept || step == ask);
                    Assert.True(wants.Remove((other, me)), $"seed {seed}: {other} did not want {me}");
                    wants.Remove((me, other));
                }
                foreach (var seen in Enumerable.Range(1, 4).Select(player => world.Seen(player)))
                    Assert.Equal(seen.Friends.Count + seen.Asked.Count + seen.Waiting.Count, seen.Friends.Concat(seen.Asked).Concat(seen.Waiting).Distinct().Count());
            }
        }
        Assert.True(joined > 1_000, $"only {joined}");
    }

    /// <summary>Whoever takes a request back has not asked, but must wait like everybody.</summary>
    [Fact]
    public void TakenBackIsGoneForBothButCounts()
    {
        var world = new World(Odd);
        for (var i = 10; i < 14; i++) world.Do(Odd.Ask, 1, i);
        world.Do(Odd.TakeBack, 1, 10);
        Assert.Equal([11, 12, 13], world.Seen(1).Asked);
        Assert.Empty(world.Seen(10).Waiting);
        world.Try(Odd.TakeBack, 1, 10).Refused(FriendRefusal.NoRequest);
        world.Try(Odd.TakeBack, 11, 1).Refused(FriendRefusal.NoRequest);
        world.Try(Odd.Accept, 10, 1).Refused(FriendRefusal.NoRequest);
        world.Try(Odd.Decline, 10, 1).Refused(FriendRefusal.NoRequest);
        world.Try(Odd.Ask, 1, 10).Refused(FriendRefusal.AlreadyAsked);
        world.Try(Odd.Ask, 1, 14).Refused(FriendRefusal.TooManySent);
        // It is no yes. The other one may ask, and then this player can.
        Assert.False(world.Do(Odd.Ask, 10, 1).Friends);
        Assert.Equal([10], world.Seen(1).Waiting);
        Assert.True(world.Do(Odd.Ask, 1, 10).Friends);

        world.Do(Odd.TakeBack, 1, 11);
        world.Now = Start.AddDays(5);
        world.Do(Odd.Ask, 1, 11);
        Assert.Equal([1], world.Seen(11).Waiting);
        // One that was declined can be taken back too, or the refusal would tell.
        world.Do(Odd.Decline, 11, 1);
        world.Do(Odd.TakeBack, 1, 11);
        Assert.Empty(world.Seen(1).Asked);
        Assert.False(world.Do(Odd.Ask, 11, 1).Friends);
    }

    [Fact]
    public void TwoStatesThatDoNotFitAreStopped()
    {
        Assert.Throws<ArgumentException>(() => Spec.Ask(Alone(1) with { Friends = [2] }, Alone(2), Start));
        Assert.Throws<ArgumentException>(() => Spec.Ask(Alone(1), Alone(2) with { Friends = [1] }, Start));
        Assert.Throws<ArgumentException>(() => Spec.Ask(Alone(1), Alone(2) with { Requests = [new(1, 2, Start)] }, Start));
        Assert.Throws<ArgumentException>(() => Spec.Ask(Alone(1) with { Requests = [new(2, 1, Start)] }, Alone(2), Start));
    }

    /// <summary>Whoever cannot be asked gives the answer of one who only does not say yes. What is the player's own is told first.</summary>
    [Fact]
    public void FromOutsideNobodyIsRefusedBecauseOfTheOther()
    {
        var full = Alone(2) with { Friends = [50, 51] };
        var asked = Alone(2) with { Requests = [.. Enumerable.Range(60, 3).Select(from => new FriendRequest(from, 2, Start))] };
        foreach (var (other, can) in new[] { (full, true), (asked, true), (Alone(2), false), (full, false) })
        {
            var change = Odd.AskFromOutside(Alone(1), other, can, Start).Change!;
            Assert.Equal((false, new FriendRequest(1, 2, Start, Hidden: true)), (change.Friends, change.Me.Requests.Single()));
            Assert.Contains(new FriendRequest(1, 2, Start, Hidden: true), change.Other.Requests);
            Odd.AskFromOutside(change.Me, change.Other, can, Start).Refused(FriendRefusal.AlreadyAsked);
            // It is kept: when that one asks by itself, the two are friends.
            Assert.True(Odd.AskFromOutside(change.Other with { Friends = [], Requests = [new(1, 2, Start, Hidden: true)] }, change.Me, true, Start).Change!.Friends);

            var busy = Alone(1) with { Requests = [.. Enumerable.Range(70, 4).Select(to => new FriendRequest(1, to, Start))] };
            Odd.AskFromOutside(busy, other, can, Start).Refused(FriendRefusal.TooManySent);
            Odd.AskFromOutside(Alone(1) with { Friends = [80, 81] }, other, can, Start).Refused(FriendRefusal.Full);
            Odd.AskFromOutside(Alone(1) with { Blocked = [2] }, other, can, Start).Refused(FriendRefusal.YouBlocked);
            var blocks = Odd.AskFromOutside(Alone(1), other with { Blocked = [1] }, can, Start).Change!;
            Assert.Equal(new(1, 2, Start, Hidden: true), blocks.Me.Requests.Single());
        }
        Odd.AskFromOutside(Alone(1), Alone(1), true, Start).Refused(FriendRefusal.Self);
        Odd.AskFromOutside(Alone(1), Alone(1), false, Start).Refused(FriendRefusal.Self);
        // One who can be asked is asked as ever.
        Assert.Equal(new(1, 2, Start), Odd.AskFromOutside(Alone(1), Alone(2), true, Start).Change!.Me.Requests.Single());
        // Who asked first may hear that there is no place, and gets no request that nobody sees.
        var first = new FriendRequest(2, 1, Start);
        Odd.AskFromOutside(Alone(1) with { Requests = [first] }, full with { Requests = [first] }, true, Start).Refused(FriendRefusal.OtherFull);
        // Closed by now: the old request is no yes.
        var hidden = first with { Hidden = true };
        Assert.False(Odd.AskFromOutside(Alone(1) with { Requests = [hidden] }, Alone(2) with { Requests = [hidden] }, false, Start).Change!.Friends);
    }

    [Fact]
    public void FirstBattleOnce()
    {
        var rules = new FirstBattles(new(new("crystal", 1), 100));
        var met = new MetPlayers(1, new HashSet<long>(), 0);
        Assert.Equal([new("crystal", 3)], Fight(2, 3, 4));
        Assert.Empty(Fight(2, 3, 4));
        Assert.Equal([new("crystal", 1)], Fight(4, 5, 4));
        Assert.Empty(Fight());

        // Friends or not, blocked or not: that is not asked. Only the player counts, never a code.
        var world = new World(Spec);
        world.Do(Spec.Ask, 1, 2);
        world.Do(Spec.Accept, 2, 1);
        world.Do(Spec.Unfriend, 1, 2);
        Assert.Empty(Fight(2));

        // With one new account after the other there is an end at 100, and nothing more is written down.
        var sum = 4L;
        for (var other = 10L; other < 300; other += 2) sum += Fight(other, other + 1).Sum(gives => gives.Count);
        Assert.Equal((100, 100, 100), (sum, met.Total, met.Paid.Count));
        Assert.Empty(Fight(999));

        IReadOnlyList<ItemAmount> Fight(params long[] others)
        {
            var change = rules.After(met, others);
            met = change.After;
            return change.Gives;
        }
    }

    [Fact]
    public void FirstBattleWithOtherNumbers()
    {
        var rules = new FirstBattles(new(new("shell", 30), 70));
        var change = rules.After(new(9, new HashSet<long> { 5 }, 10), [7, 5, 6, 8]);
        // 10 were there, 60 are left: two whole ones. The third new person is not written down.
        Assert.Equal([new("shell", 60)], change.Gives);
        Assert.Equal([5, 6, 7], change.After.Paid.Order());
        Assert.Equal([new("shell", 5)], rules.After(new(9, new HashSet<long>(), 65), [1]).Gives);
        // The limit was made lower later.
        Assert.Empty(rules.After(new(9, new HashSet<long>(), 80), [1]).Gives);
        Assert.Empty(new FirstBattles(new(new("shell", 30), 0)).After(new(9, new HashSet<long>(), 0), [1]).Gives);
        Assert.Throws<ArgumentException>(() => rules.After(new(9, new HashSet<long>(), 0), [1, 9]));
        Assert.Throws<ArgumentException>(() => rules.After(new(9, new HashSet<long>(), -1), [1]));
    }

    /// <summary>Saves what each call gives back, as the service will.</summary>
    private sealed class World(FriendBook book)
    {
        private readonly Dictionary<long, FriendState> states = [];

        public DateTimeOffset Now { get; set; } = Start;

        public FriendState Of(long player) => states.GetValueOrDefault(player, Alone(player));

        public FriendView Seen(long player) => book.Seen(Of(player), Now);

        public FriendAnswer Try(Step step, long me, long other) => step(Of(me), Of(other), Now);

        public FriendChange Do(Step step, long me, long other)
        {
            var answer = Try(step, me, other);
            Assert.Null(answer.Refused);
            Set(answer.Change!.Me, answer.Change.Other);
            return answer.Change;
        }

        public void Set(params FriendState[] changed)
        {
            foreach (var state in changed) states[state.Player] = state;
        }
    }
}
