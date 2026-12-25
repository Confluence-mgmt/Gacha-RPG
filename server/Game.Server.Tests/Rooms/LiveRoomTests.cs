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
        _live = new(_room, RoomKind.Code, 1_000, Stopwatch.GetTimestamp, NullLogger.Instance);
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
        for (var now = 3_034L; now <= 6_000; now += 34) _live.Frame(now);
        _phone.Gone(4_000);
        _live.Lost(_phone, 6_000);
        Assert.Empty(fight.Log);
        for (var now = 6_034L; now <= 6_960; now += 34) _live.Frame(now);
        Assert.Empty(fight.Log);
        for (var now = 6_970L; now <= 7_150; now += 34) _live.Frame(now);
        Assert.NotEmpty(fight.Log);
    }

    private RaidFight Begin(AutoMode mode = AutoMode.On)
    {
        var start = Assert.IsType<RoomWork.Start>(_live.Frame(3_000));
        var setup = RoomSamples.Setup(start.Order, mode, 900_000);
        var fight = new RaidFight(RoomSamples.Spec, RoomSamples.Rules, setup, 5);
        Assert.True(_live.Begin(new(start.Order, "s_raid", "", new Beginning(RoomSamples.Rules, setup, 5), [], fight), 3_000));
        return fight;
    }

    private RoomWork? ToTheEnd(RaidFight fight)
    {
        RoomWork? work = null;
        for (var now = 3_034L; !fight.IsOver && work is null; now += 34) work = _live.Frame(now);
        return work;
    }
}
