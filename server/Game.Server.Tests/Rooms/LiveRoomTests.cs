using System.Diagnostics;
using Game.Contracts;
using Game.Server.Battles;
using Game.Server.Rooms;
using Game.Sim;
using Microsoft.Extensions.Logging.Abstractions;

namespace Game.Server.Tests.Rooms;

/// <summary>A room and its phones, when one of the phones is broken or already gone.</summary>
public sealed class LiveRoomTests
{
    private readonly RoomScreen _screen = new();
    private readonly RoomPhone _phone;
    private readonly RaidRoom _room;
    private readonly LiveRoom _live;
    private volatile bool _isCut;

    public LiveRoomTests()
    {
        _phone = new(Guid.NewGuid(), Guid.NewGuid(), _screen, () => _isCut = true, 20, 0);
        _room = new(RoomSamples.Spec, "ABCDEF", "raid", _phone.Player, _phone.Id, 0);
        _live = new(_room, RoomKind.Code, 1_000, Stopwatch.GetTimestamp, NullLogger.Instance) { QuietAfterMs = 3_000 };
        _live.EnterFirst(_phone, 0);
        Assert.Null(_live.ChooseUnits(_phone, [100, 101, 102, 103], RoomChoice.None, 0));
        Assert.Null(_live.Do(_phone, 0, room => room.SetReady(_phone.Player, _phone.Id, true, room.Version, 0)));
    }

    /// <summary>One message that cannot be sent at the very moment that matters. What the room has to do is not lost: else it would wait for ever.</summary>
    [Fact]
    public void ABrokenPhoneDoesNotKeepARoomFromStarting()
    {
        _screen.Throws = info => info is RoomInfo { Stage: RoomStage.Starting };
        Assert.IsType<RoomWork.Start>(_live.Frame(3_000));
        Assert.Equal((RoomsErrorCodes.Broken, RoomsErrorCodes.Broken, RoomPhase.Starting), (_phone.ClosedFor, _screen.Closed, _room.Phase));
        Assert.True(SpinWait.SpinUntil(() => _isCut, TimeSpan.FromSeconds(60))); // it has a moment to hear why
    }

    [Fact]
    public void ABrokenPhoneDoesNotKeepAFightFromEnding()
    {
        var fight = Begin();
        _screen.Throws = info => info is RoomSteps { Hash: not null } && fight.IsOver;
        var end = Assert.IsType<RoomWork.End>(ToTheEnd(fight));
        Assert.Equal((RoomEnds.Won, RoomsErrorCodes.Broken), (end.Report.Result, _phone.ClosedFor));
    }

    /// <summary>Two ask for a seat at once: each was looked up before either sat down. Nobody comes in without a name for it.</summary>
    [Fact]
    public void TwoWhoComeAtOnceKeepTheirNames()
    {
        var screen = new RoomScreen();
        var (ann, bob) = (new RoomPhone(Guid.NewGuid(), Guid.NewGuid(), screen, () => { }, 20, 0), new RoomPhone(Guid.NewGuid(), Guid.NewGuid(), new RoomScreen(), () => { }, 20, 0));
        Assert.Null(_live.Do(_phone, 0, room => room.SetReady(_phone.Player, _phone.Id, false, room.Version, 0)));
        Assert.Null(_live.Enter(ann, 0, null, () => true, "Annabell"));
        _live.Call([_phone.Player], new Dictionary<Guid, string>(), 0); // a round of the job that has not seen her yet
        Assert.Null(_live.Enter(bob, 0, null, () => true, "Bobinson"));
        Assert.Equal(["", "Annabell", "Bobinson"], screen.Told.OfType<RoomInfo>().Last().Seats.Select(seat => seat.Name));

        // She goes, support takes the name away, and she comes back before any round of the job: the old name is gone.
        Assert.Null(_live.Leave(ann, 0));
        Assert.Null(_live.Enter(ann, 0, null, () => true, ""));
        Assert.Equal(["", "Bobinson", ""], screen.Told.OfType<RoomInfo>().Last().Seats.OrderBy(seat => seat.Name == "Bobinson" ? 1 : seat.Number == 0 ? 0 : 2).Select(seat => seat.Name));
    }

    /// <summary>It ended while the server still looked for the room, so nobody could tell the room.</summary>
    [Fact]
    public void APhoneThatHungUpOnTheWayInIsNotThere()
    {
        Begin();
        var late = new RoomPhone(_phone.Player, Guid.NewGuid(), new RoomScreen(), () => { }, 20, 0);
        late.Gone(3_400);
        Assert.Null(_live.Enter(late, 3_500, null, () => true));
        Assert.Equal(3_400, _room.SeatOf(_phone.Player)!.LostAt);
    }

    /// <summary>The spec's three seconds are from the last sign of life, and not from when the server has understood.</summary>
    [Fact]
    public void AutoTakesOverThreeSecondsAfterTheLastSign()
    {
        var fight = Begin(AutoMode.Off);
        _phone.Heard(4_000);
        for (var now = 3_034L; now <= 6_000; now += 34) _live.Frame(now);
        _phone.Gone(4_000);
        _live.Lost(_phone, 6_000);
        Assert.Empty(fight.Log);
        for (var now = 6_034L; now <= 6_960; now += 34) _live.Frame(now);
        Assert.Empty(fight.Log);
        for (var now = 6_970L; now <= 7_150; now += 34) _live.Frame(now);
        Assert.NotEmpty(fight.Log);
    }

    /// <summary>We ended the connection. Its line was there for longer than its app: the seat counts from the one, auto from the other, also when the fight begins only then.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AutoCountsFromTheAppAndTheSeatFromTheLine(bool isBeforeTheFight)
    {
        _phone.Heard(1_000);
        _phone.Gone(2_900, 1_000);
        if (isBeforeTheFight) _live.Lost(_phone, 2_950);
        var fight = Begin(AutoMode.Off);
        if (!isBeforeTheFight) _live.Lost(_phone, 3_000);
        Assert.Equal(2_900, _room.Seats[0].LostAt);
        for (var now = 3_034L; now <= 3_950; now += 34) _live.Frame(now);
        Assert.Empty(fight.Log);
        for (var now = 3_970L; now <= 4_150; now += 34) _live.Frame(now);
        Assert.NotEmpty(fight.Log);
    }

    /// <summary>Its connection is there and nothing comes over it. The next word is a tap, before the loop has come round again: it counts, and auto is off before it.</summary>
    [Fact]
    public void ATapAfterSilenceCountsAtOnce()
    {
        _phone.Heard(3_000);
        var fight = Begin(AutoMode.Off);
        var now = 3_034L;
        for (; now < 6_000; now += 34) _live.Frame(now);
        Assert.Empty(fight.Log);
        Assert.True(IsHere());
        for (; now < 6_100; now += 34) _live.Frame(now);
        Assert.NotEmpty(fight.Log);
        Assert.All(fight.Log, input => Assert.True(input.TryReadAuto(out _, out var mode) && mode == AutoMode.On));
        Assert.False(IsHere());

        var (taken, tick) = (fight.Log.Count, fight.Tick);
        _phone.Heard(now);
        Assert.Null(_live.Do(_phone, now, room => room.Offer(_phone.Player, _phone.Id, new(Guid.NewGuid(), tick, 0, InputAction.Skill))));
        Assert.True(IsHere());
        for (var i = 0; i < 3; i++) _live.Frame(now += 34);
        var after = fight.Log.Skip(taken).ToArray();
        Assert.Equal(taken + 1, after.Length); // each setting back, and the tap behind them
        Assert.All(after[..^1], input => Assert.True(input.TryReadAuto(out _, out var mode) && mode == AutoMode.Off));
        Assert.Equal(InputAction.Skill, after[^1].Action);

        bool IsHere() => _screen.Told.OfType<RoomInfo>().Last().Seats[0].Here;
    }

    /// <summary>The server stood still for 5 seconds and heard nobody. That is no silence of the phones, and what was silent before is not forgotten.</summary>
    [Fact]
    public void APauseOfTheServerIsNoSilence()
    {
        _phone.Heard(3_000);
        var fight = Begin(AutoMode.Off);
        var now = 3_034L;
        for (; now < 5_000; now += 34) _live.Frame(now);
        for (now += 5_000; now < 10_980; now += 34) _live.Frame(now); // 2 seconds before the pause, and almost one after it
        Assert.Empty(fight.Log);
        for (; now < 11_200; now += 34) _live.Frame(now);
        Assert.NotEmpty(fight.Log);
    }

    [Fact]
    public void WhoComesOverANewLineAfterSilenceIsHere()
    {
        _phone.Heard(3_000);
        var fight = Begin(AutoMode.Off);
        var now = 3_034L;
        for (; now < 8_000; now += 34) _live.Frame(now);
        Assert.True(_room.Seats[0].IsQuiet);
        var taken = fight.Log.Count;

        var screen = new RoomScreen();
        var next = new RoomPhone(_phone.Player, Guid.NewGuid(), screen, () => { }, 20, now);
        Assert.Null(_live.Enter(next, now, null, () => true));
        for (var i = 0; i < 3; i++) _live.Frame(now += 34);
        Assert.True(screen.Told.OfType<RoomInfo>().Last().Seats[0].Here);
        Assert.Equal(2 * taken, fight.Log.Count);
    }

    /// <summary>It was silent in one fight, came back for the next and was silent again. The first silence says nothing about the second.</summary>
    [Fact]
    public void SilenceInOneFightIsNotThatInTheNext()
    {
        _phone.Heard(3_000);
        var end = Assert.IsType<RoomWork.End>(ToTheEnd(Begin()));
        _live.Settled(end.Report.Fight, RoomOutcome.Won, 60_000);
        _phone.Heard(60_100);
        Assert.Null(_live.Do(_phone, 60_100, room => room.Again(_phone.Player, _phone.Id, 60_100)));
        Assert.Null(_live.ChooseUnits(_phone, [100, 101, 102, 103], RoomChoice.None, 60_100));
        Assert.Null(_live.Do(_phone, 60_100, room => room.SetReady(_phone.Player, _phone.Id, true, room.Version, 60_100)));
        for (var now = 60_100L; now < 63_100; now += 34) _live.Frame(now);
        var fight = Begin(AutoMode.Off, 63_200);
        for (var now = 63_234L; now < 63_400; now += 34) _live.Frame(now);
        Assert.NotEmpty(fight.Log);
        Assert.True(_room.Seats[0].IsQuiet);
    }

    /// <summary>Silence belongs to one fight. The results show everybody who is connected.</summary>
    [Fact]
    public void AfterTheFightNobodyIsAwayWhoIsConnected()
    {
        _phone.Heard(3_000);
        var fight = Begin();
        var end = Assert.IsType<RoomWork.End>(ToTheEnd(fight));
        Assert.True(_room.Seats[0].IsQuiet);
        _live.Settled(end.Report.Fight, RoomOutcome.Won, 60_000);
        Assert.False(_room.Seats[0].IsQuiet);
        Assert.True(_screen.Told.OfType<RoomInfo>().Last().Seats[0].Here);
    }

    private RaidFight Begin(AutoMode mode = AutoMode.On, long at = 3_000)
    {
        var start = Assert.IsType<RoomWork.Start>(_live.Frame(at));
        var setup = RoomSamples.Setup(start.Order, mode, 900_000);
        var fight = new RaidFight(RoomSamples.Spec, RoomSamples.Rules, setup, 5);
        Assert.True(_live.Begin(new(start.Order, "s_raid", "", new Beginning(RoomSamples.Rules, setup, 5), [], fight), at));
        return fight;
    }

    private RoomWork? ToTheEnd(RaidFight fight)
    {
        RoomWork? work = null;
        for (var now = 3_034L; !fight.IsOver && work is null; now += 34) work = _live.Frame(now);
        return work;
    }
}
