using Game.Contracts;
using Game.Sim;

namespace Game.RoomBots.Tests;

/// <summary>Each thing that can be wrong turns the verdict red, and nothing else does. A test that cannot fail says nothing.</summary>
public sealed class JudgeTests
{
    [Fact]
    public void AGoodRunIsGood()
    {
        var verdict = Of(Rooms(20), Clean);
        Assert.True(verdict.Finish.IsGood && verdict.Truth.IsGood && verdict.Leftover.IsGood, verdict.ToString());
        Assert.Equal((20, 20), (verdict.Counted, verdict.Finished));
    }

    [Fact]
    public void NineteenOfTwentyIsEnoughAndEighteenIsNot()
    {
        var rooms = Rooms(20);
        rooms[3].Saved = Saved(rooms[3], "cancelled");
        Assert.True(Of(rooms, Clean).Finish.IsGood);
        rooms[4].Saved = null;
        var verdict = Of(rooms, Clean);
        Assert.False(verdict.Finish.IsGood);
        Assert.Contains("room 3", verdict.Finish.Text);
        Assert.Contains("room 4", verdict.Finish.Text);
    }

    public static TheoryData<string, Action<RoomFacts>> Unfinished => new()
    {
        { "no fight", room => room.Saved = null },
        { "cancelled", room => room.Saved = Saved(room, "cancelled") },
        { "still open", room => room.Saved = Saved(room, null) },
        { "a phone that was there heard nothing", room => room.Phones[1].Heard = null },
        { "a phone heard something else", room => room.Phones[1].Heard = RoomOutcome.Lost },
        { "somebody gave up", room => room.Phones[0].GaveUp = "waited too long" },
        { "the room could not be opened", room => room.Why = "rooms_server_full" },
    };

    [Theory]
    [MemberData(nameof(Unfinished))]
    public void IsNotFinished(string why, Action<RoomFacts> harm)
    {
        var rooms = Rooms(2);
        harm(rooms[1]);
        Assert.True(Judge.WhyNotFinished(rooms[0]) is null);
        Assert.True(Judge.WhyNotFinished(rooms[1]) is not null, why);
        Assert.False(Of(rooms, Clean).Finish.IsGood);
    }

    [Fact]
    public void WhoIsAwayOrGoneNeedNotHearIt()
    {
        var rooms = Rooms(1);
        (rooms[0].Phones[1].Heard, rooms[0].Phones[1].End, rooms[0].Phones[1].State) = (null, null, PhoneEnd.Away);
        (rooms[0].Phones[2].Heard, rooms[0].Phones[2].End, rooms[0].Phones[2].State) = (null, null, PhoneEnd.Left);
        Assert.True(Of(rooms, Clean).Finish.IsGood);
        Assert.True(Of(rooms, Clean).Truth.IsGood);
    }

    [Fact]
    public void WhoCameBackForTheLastMomentIsJudgedByTheEnd()
    {
        var rooms = Rooms(1);
        (rooms[0].Phones[2].Hashes, rooms[0].Phones[2].HashesDue) = (0, 0);
        Assert.True(Of(rooms, Clean).Truth.IsGood);
        rooms[0].Phones[2].End = (900, 8, BattleOutcome.Victory);
        Assert.False(Of(rooms, Clean).Truth.IsGood);
    }

    /// <summary>Also a room that is left out of the 95%, and also only one of a thousand.</summary>
    [Fact]
    public void OneOtherHashIsEnough()
    {
        foreach (var harm in new Action<RoomFacts>[]
        {
            room => room.Phones[0].Wrong.Enqueue("another state after tick 30"),
            room => room.Phones[2].End = (900, 8, BattleOutcome.Victory),
            room => room.Phones[2].End = (899, 7, BattleOutcome.Victory),
            room => room.Phones[2].End = (900, 7, BattleOutcome.Defeat), // the server says that it was won
            room => room.Phones[2].End = (900, 7, BattleOutcome.Running),
            room => room.Phones[2].End = null, // it was there and cannot say what it saw
            room => room.Phones[2].Hashes = 0, // and one that compared nothing proves nothing
        })
        {
            var rooms = Rooms(1_000);
            harm(rooms[77]);
            var verdict = Of(rooms, Clean);
            Assert.False(verdict.Truth.IsGood);
            Assert.Contains("room 77", verdict.Truth.Text);
        }
    }

    [Fact]
    public void ARoomThatEverybodyLeftIsNotCountedButStillLookedAt()
    {
        var all = Enumerable.Range(0, 5_000).Select(number => Plan.Of(1, number, 900)).First(plan => plan.IsLeftOut);
        var rooms = Rooms(3);
        rooms[1] = new(all) { Saved = Saved(rooms[1], "cancelled") };
        var verdict = Of(rooms, Clean);
        Assert.Equal((2, 2), (verdict.Counted, verdict.Finished));
        rooms[1].Phones[0].Wrong.Enqueue("another beginning");
        Assert.False(Of(rooms, Clean).Truth.IsGood);
    }

    [Fact]
    public void AnythingLeftOverIsRed()
    {
        foreach (var left in new[]
        {
            Clean with { Rooms = 1 }, Clean with { Phones = 1 }, Clean with { Fights = 1 }, Clean with { OpenInDatabase = 1 }, Clean with { FightersInDatabase = 1 },
            Clean with { StillInMemory = ["LiveRoom"] }, Clean with { Seen = 0 }, Clean with { Grown = 2_000_000 + (10_000 * 20) + 1 }, Clean with { Errors = 1 },
        })
            Assert.False(Of(Rooms(20), left).Leftover.IsGood, left.ToString());
        Assert.True(Of(Rooms(20), Clean with { Grown = 2_000_000 + (10_000 * 20) }).Leftover.IsGood);
    }

    /// <summary>README.md says why. Not one more, and nothing but the room.</summary>
    [Fact]
    public void EachLoopMayRememberOneRoom()
    {
        var two = Clean with { Loops = 2, StillInMemory = ["LiveRoom", "RaidRoom", "LiveRoom", "RaidRoom"] };
        Assert.True(Of(Rooms(20), two).Leftover.IsGood);
        foreach (var left in new[] { two with { StillInMemory = ["LiveRoom", "LiveRoom", "LiveRoom"] }, two with { StillInMemory = ["RaidFight"] }, two with { StillInMemory = ["RoomPhone"] }, two with { Rooms = 1 } })
            Assert.False(Of(Rooms(20), left).Leftover.IsGood, left.ToString());
    }

    /// <summary>The server says "lost" to everybody and writes it down, and only the phones have seen the win.</summary>
    [Fact]
    public void AWinThatIsCalledADefeatIsWrong()
    {
        var rooms = Rooms(20);
        foreach (var phone in rooms[5].Phones) phone.Heard = RoomOutcome.Lost;
        rooms[5].Saved = Saved(rooms[5], "lost");
        var verdict = Of(rooms, Clean);
        Assert.True(verdict.Finish.IsGood);
        Assert.False(verdict.Truth.IsGood);
        Assert.Equal([rooms[5]], verdict.Suspects);
    }

    /// <summary>13.4: who left gets nothing. Who only lost the connection does. Who tapped has done something.</summary>
    [Fact]
    public void WhatIsStoredForEachPlayerIsWhatTheyDid()
    {
        foreach (var (isGood, state, end, acted, taps) in new[]
        {
            (true, PhoneEnd.There, "paid", false, 0), (false, PhoneEnd.There, "none", false, 0), (false, PhoneEnd.Away, "none", false, 0), (true, PhoneEnd.Left, "none", false, 0), (false, PhoneEnd.Left, "paid", false, 0),
            (true, PhoneEnd.There, "paid", true, 1), (false, PhoneEnd.There, "paid", false, 1), (false, PhoneEnd.There, "paid", true, 0),
        })
        {
            var rooms = Rooms(1);
            var phone = rooms[0].Phones[1];
            (phone.State, phone.Player) = (state, Guid.NewGuid());
            if (state == PhoneEnd.Left) phone.Leaves = (100, 102);
            for (var i = 0; i < taps; i++) phone.Taps.Enqueue(Tapped(10));
            rooms[0].Saved = Saved(rooms[0], "won") with { Seats = [new(phone.Player, [1], end, acted, null, false)] };
            Assert.Equal(isGood, Of(rooms, Clean).Truth.IsGood);
        }

        static TapFact Tapped(int tick)
        {
            var tap = new TapFact(tick, 0, InputAction.Skill, -1);
            tap.Answer(null);
            return tap;
        }
    }

    /// <summary>The limit is for each phone and minute: 80 phones for half a minute are 40 minutes, so not even 1, and 2 more for bad luck.</summary>
    [Fact]
    public void AFewBrokenLinesAreLifeAndManyAreAFault()
    {
        var rooms = Rooms(20);
        foreach (var phone in rooms.SelectMany(room => room.Phones)) phone.Seat = phone.Plan.Number;
        foreach (var room in rooms.Take(2)) room.Phones[0].Dropped.Enqueue("at tick 7");
        Assert.True(Of(rooms, Clean).Lines.IsGood);
        rooms[0].Phones[1].Dropped.Enqueue("at tick 8");
        Assert.False(Of(rooms, Clean).Lines.IsGood);
    }

    [Fact]
    public void WhatWasNotPaidIsWrong()
    {
        Assert.True(Of(Rooms(1), Clean).Pay.IsGood);
        Assert.False(Of(Rooms(1), Clean, "somebody has nothing").Pay.IsGood);
        Assert.False(Of(Rooms(1), Clean, "somebody has nothing").IsGood);
    }

    /// <summary>A server that just begins fills its pools. That is no leak, and no proof against one either: so it says that it did not look.</summary>
    [Fact]
    public void TheHeapOfAColdServerIsNotJudged()
    {
        var cold = Clean with { IsWarm = false, Grown = 5_000_000 };
        Assert.True(Of(Rooms(20), cold).Leftover.IsGood);
        Assert.Contains("not judged", Of(Rooms(20), cold).Leftover.Text);
        Assert.False(Of(Rooms(20), cold with { StillInMemory = ["RaidFight"] }).Leftover.IsGood);
        Assert.False(Of(Rooms(20), cold with { IsWarm = true }).Leftover.IsGood);
    }

    [Fact]
    public void NoRoomsAreNoProof() => Assert.False(Of([], Clean).Finish.IsGood);

    private static Leftover Clean { get; } = new() { Seen = 40, IsWarm = true };

    private static Verdict Of(IReadOnlyList<RoomFacts> rooms, Leftover left, params string[] unpaid) => Judge.Of(rooms, left, unpaid);

    private static RoomFacts[] Rooms(int count) => [.. Enumerable.Range(0, 5_000).Select(number => Plan.Of(1, number, 900)).Where(plan => !plan.IsLeftOut && plan.Bots.Length == 4)
        .Take(count).Select((plan, number) => Good(plan with { Number = number }))];

    private static RoomFacts Good(RoomPlan plan)
    {
        var room = new RoomFacts(plan) { Fight = Guid.NewGuid() };
        foreach (var phone in room.Phones) (phone.State, phone.Heard, phone.End, phone.Hashes, phone.HashesDue) = (PhoneEnd.There, RoomOutcome.Won, (900, 7, BattleOutcome.Victory), 30, 30);
        room.Saved = Saved(room, "won");
        return room;
    }

    private static SavedFight Saved(RoomFacts room, string? result) => new(room.Fight ?? default, result, 900, 7);
}
