using System.Security.Cryptography;
using Game.Contracts;
using Game.Server.Rooms;
using Game.Sim;

namespace Game.Server.Tests.Rooms;

/// <summary>The rules of a room without network and database. The time is what the test says.</summary>
public sealed class RaidRoomTests
{
    private const long Start = 5_000_000;
    private static readonly RoomRules Rules = RoomSamples.Odd;
    private static readonly Guid Ann = new("aaaaaaaa-0000-0000-0000-000000000001"), Bob = new("bbbbbbbb-0000-0000-0000-000000000002"),
        Cid = new("cccccccc-0000-0000-0000-000000000003"), Dee = new("dddddddd-0000-0000-0000-000000000004"), Eve = new("eeeeeeee-0000-0000-0000-000000000005");

    private long _now = Start;

    [Fact]
    public void FromTheLobbyThroughAFightAndBack()
    {
        var room = Room(Ann, Bob);
        Assert.Equal(RoomPhase.Lobby, room.Phase);
        Choose(room, Ann, 11, 12, 13);
        Choose(room, Bob, 21, 22);
        Assert.Null(Ready(room, Ann));
        Assert.Equal(RoomPhase.Lobby, room.Phase);
        Assert.Null(Ready(room, Bob));
        Assert.Equal((RoomPhase.Countdown, _now + 2_000), (room.Phase, room.StartsAt));

        After(room, 1_999);
        Assert.Equal(RoomPhase.Countdown, room.Phase);
        After(room, 1);
        Assert.Equal(RoomPhase.Starting, room.Phase);
        var order = room.Order!;
        Assert.Equal(("r_dragon", Ann), (order.Raid, order.Payer));
        Assert.Equal([(0, Ann, "11,12"), (1, Bob, "21,22")], order.Fighters.Select(f => (f.Seat, f.Player, string.Join(",", f.Units))));

        room.Began(Guid.NewGuid(), NewFight(order), _now); // the answer for another fight
        Assert.Equal(RoomPhase.Starting, room.Phase);
        Begin(room);
        Assert.Equal(RoomPhase.Fighting, room.Phase);
        After(room, 10 * Rules.IdleMs); // a fight has its own end
        room.Ended(Guid.NewGuid(), _now);
        Assert.Equal(RoomPhase.Fighting, room.Phase);
        room.Ended(order.FightId, _now);
        Assert.Equal(RoomPhase.Results, room.Phase);
        Assert.Null(room.Order);

        Assert.Null(room.Again(Bob, Con(room, Bob), _now));
        Assert.Null(room.Again(Ann, Con(room, Ann), _now)); // both tapped at once
        Assert.Equal((RoomPhase.Lobby, Ann, 2), (room.Phase, room.Host, room.Seats.Count));
        Assert.All(room.Seats, seat => Assert.False(seat.Ready));
        Ready(room, Ann);
        Ready(room, Bob);
        After(room, 2_000);
        Assert.NotEqual(order.FightId, room.Order!.FightId);
    }

    [Theory]
    [InlineData(1, "4")]
    [InlineData(2, "2 2")]
    [InlineData(3, "2 1 1")]
    [InlineData(4, "1 1 1 1")]
    public void AlwaysFourUnits(int players, string each)
    {
        Guid[] people = [.. new[] { Ann, Bob, Cid, Dee }.Take(players)];
        var room = Room(people);
        Assert.Equal(each, string.Join(" ", room.Seats.Select(room.UnitsOf)));
        foreach (var (who, i) in people.Select((who, i) => (who, 10 * (i + 1))))
        {
            Choose(room, who, i, i + 1, i + 2, i + 3);
            Assert.Null(Ready(room, who));
        }
        After(room, Rules.CountdownMs);
        Assert.Equal(each, string.Join(" ", room.Order!.Fighters.Select(f => f.Units.Count)));
        Assert.Equal(4, room.Order.Fighters.SelectMany(f => f.Units).Distinct().Count());
    }

    [Fact]
    public void ThirdPlayerMakesTheOthersLookAgain()
    {
        var room = Room(Ann, Bob);
        ChooseFour(room, Ann, Bob);
        Ready(room, Bob);
        Assert.Null(room.Join(Cid, Guid.NewGuid(), _now));
        Assert.All(room.Seats, seat => Assert.False(seat.Ready));
        Assert.Equal([2, 1, 1], room.Seats.Select(room.UnitsOf));
        room.Leave(Cid, Con(room, Cid), _now);
        room.Leave(Bob, Con(room, Bob), _now);
        Assert.Equal(4, room.UnitsOf(room.Seats.Single()));
    }

    [Fact]
    public void TheLastSeatGoesToOne()
    {
        var room = Room(Ann, Bob, Cid);
        Assert.Null(room.Join(Dee, Guid.NewGuid(), _now));
        Refused(RoomsErrorCodes.Full, room, () => room.Join(Eve, Guid.NewGuid(), _now));
        // Whoever goes makes room, and the number of the seat is given again.
        room.Leave(Bob, Con(room, Bob), _now);
        Assert.Null(room.Join(Eve, Guid.NewGuid(), _now));
        Assert.Equal([0, 2, 3, 1], room.Seats.Select(seat => seat.Number));
    }

    [Fact]
    public void TheNewestPhoneCounts()
    {
        var room = Room(Ann);
        Guid old = Guid.NewGuid(), newer = Guid.NewGuid();
        room.Join(Bob, old, _now);
        Assert.Null(room.Join(Bob, newer, _now));
        Assert.Equal(2, room.Seats.Count);
        Assert.Equal(newer, room.SeatOf(Bob)!.Connection);
        room.Lost(Bob, old, _now); // the old one is closed only now
        Assert.Null(room.SeatOf(Bob)!.LostAt);
        room.Lost(Bob, newer, _now);
        Assert.Equal(_now, room.SeatOf(Bob)!.LostAt);
    }

    [Fact]
    public void NobodyComesInWhileItStarts()
    {
        var room = Counting(Ann, Bob);
        Refused(RoomsErrorCodes.Started, room, () => room.Join(Cid, Guid.NewGuid(), _now));
        After(room, Rules.CountdownMs);
        Refused(RoomsErrorCodes.Started, room, () => room.Join(Cid, Guid.NewGuid(), _now));
        Begin(room);
        Refused(RoomsErrorCodes.Started, room, () => room.Join(Cid, Guid.NewGuid(), _now));
        Assert.Null(room.Join(Bob, Guid.NewGuid(), _now)); // but whoever fights in it comes back
        room.Ended(room.Order!.FightId, _now);
        Assert.Null(room.Join(Cid, Guid.NewGuid(), _now));
    }

    [Fact]
    public void LeavingInTheCountdownHappensOnce()
    {
        var room = Counting(Ann, Bob, Cid);
        Assert.Null(room.Leave(Cid, Con(room, Cid), _now));
        Assert.Equal((RoomPhase.Lobby, 2), (room.Phase, room.Seats.Count));
        Assert.All(room.Seats, seat => Assert.False(seat.Ready));
        Refused(RoomsErrorCodes.Barred, room, () => room.Join(Cid, Guid.NewGuid(), _now));
    }

    [Fact]
    public void PullingThePlugStopsNoCountdown()
    {
        var room = Counting(Ann, Bob);
        Lose(room, Bob);
        After(room, Rules.CountdownMs);
        Assert.Equal(RoomPhase.Starting, room.Phase);
        Assert.Equal(2, room.Order!.Fighters.Count);
    }

    [Fact]
    public void OnlyTheHostStopsTheCountdown()
    {
        var room = Counting(Ann, Bob);
        Refused(RoomsErrorCodes.Started, room, () => room.SetReady(Bob, Con(room, Bob), false, room.Version, _now));
        Assert.Null(room.SetReady(Ann, Con(room, Ann), false, room.Version, _now));
        Assert.Equal(RoomPhase.Lobby, room.Phase);
        Assert.All(room.Seats, seat => Assert.False(seat.Ready));
        After(room, 2 * Rules.CountdownMs);
        Assert.Equal(RoomPhase.Lobby, room.Phase);
    }

    [Fact]
    public void ReadyIsForWhatThePlayerSaw()
    {
        var room = Room(Ann, Bob);
        ChooseFour(room, Ann, Bob);
        var seen = room.Version;
        // Ann goes while Bob's tap is on its way. He would be the host, start alone and pay.
        room.Leave(Ann, Con(room, Ann), _now);
        Refused(RoomsErrorCodes.Changed, room, () => room.SetReady(Bob, Con(room, Bob), true, seen, _now));
        Assert.Null(room.SetReady(Bob, Con(room, Bob), true, room.Version, _now));

        room = Room(Ann, Bob);
        ChooseFour(room, Ann, Bob);
        seen = room.Version;
        room.ChooseRaid(Ann, Con(room, Ann), "r_other", _now);
        Refused(RoomsErrorCodes.Changed, room, () => room.SetReady(Bob, Con(room, Bob), true, seen, _now));
        seen = room.Version;
        Assert.Null(Ready(room, Ann)); // changes nothing that Bob said yes to
        Assert.Null(room.SetReady(Bob, Con(room, Bob), true, seen, _now));
    }

    [Fact]
    public void ReadyNeedsEnoughUnits()
    {
        var room = Room(Ann, Bob, Cid);
        Choose(room, Ann, 1);
        Refused(RoomsErrorCodes.ChooseUnits, room, () => Ready(room, Ann));
        Refused(RoomsErrorCodes.ChooseUnits, room, () => Ready(room, Bob));
        Choose(room, Ann, 1, 2);
        Choose(room, Bob, 3);
        Assert.Null(Ready(room, Ann));
        Assert.Null(Ready(room, Bob));
        Choose(room, Bob, 4);
        Assert.False(room.SeatOf(Bob)!.Ready);
    }

    [Fact]
    public void BrokenChoicesAreRefused()
    {
        var room = Room(Ann);
        foreach (var units in new long[][] { [], [1, 2, 3, 4, 5], [7, 8, 7] })
            Refused(ErrorCodes.BadRequest, room, () => room.ChooseUnits(Ann, Con(room, Ann), units, _now));
        Assert.Empty(room.Seats[0].Units);
    }

    [Fact]
    public void GuestsDecideOnlyForThemselves()
    {
        var room = Room(Ann, Bob, Cid);
        Refused(RoomsErrorCodes.OnlyHost, room, () => room.ChooseRaid(Bob, Con(room, Bob), "r_other", _now));
        Refused(RoomsErrorCodes.OnlyHost, room, () => room.Remove(Bob, Con(room, Bob), 2, _now));
        Refused(RoomsErrorCodes.NotInRoom, room, () => room.ChooseRaid(Eve, Con(room, Eve), "r_other", _now));
        Refused(RoomsErrorCodes.NotInRoom, room, () => room.Remove(Eve, Con(room, Eve), 2, _now));
        Refused(RoomsErrorCodes.NotInRoom, room, () => room.ChooseUnits(Eve, Con(room, Eve), [1], _now));
        Refused(RoomsErrorCodes.NotInRoom, room, () => Ready(room, Eve));
        Refused(RoomsErrorCodes.NotInRoom, room, () => room.Leave(Eve, Con(room, Eve), _now));
        Refused(RoomsErrorCodes.NotInRoom, room, () => room.Again(Eve, Con(room, Eve), _now));
        Refused(RoomsErrorCodes.NotInRoom, room, () => room.Say(Eve, Con(room, Eve), 1, _now));
        Assert.Null(room.ChooseRaid(Ann, Con(room, Ann), "r_other", _now));
        Assert.Equal("r_other", room.Raid);
    }

    [Fact]
    public void RemovedBeforeTheFightAndNeverAfter()
    {
        var room = Room(Ann, Bob, Cid);
        Refused(ErrorCodes.BadRequest, room, () => room.Remove(Ann, Con(room, Ann), 0, _now));
        Refused(RoomsErrorCodes.NotInRoom, room, () => room.Remove(Ann, Con(room, Ann), 3, _now));
        Assert.Null(room.Remove(Ann, Con(room, Ann), 1, _now));
        Refused(RoomsErrorCodes.Barred, room, () => room.Join(Bob, Guid.NewGuid(), _now));

        ChooseFour(room, Ann, Cid);
        Ready(room, Ann);
        Ready(room, Cid);
        After(room, Rules.CountdownMs);
        Refused(RoomsErrorCodes.Started, room, () => room.Remove(Ann, Con(room, Ann), 2, _now));
        Begin(room);
        Refused(RoomsErrorCodes.Started, room, () => room.Remove(Ann, Con(room, Ann), 2, _now));
    }

    [Fact]
    public void NothingIsChosenWhileItStarts()
    {
        var room = Counting(Ann, Bob);
        foreach (var next in new Action[] { () => { }, () => After(room, Rules.CountdownMs), () => Begin(room) })
        {
            next();
            Refused(RoomsErrorCodes.Started, room, () => room.ChooseRaid(Ann, Con(room, Ann), "r_other", _now));
            Refused(RoomsErrorCodes.Started, room, () => room.ChooseUnits(Bob, Con(room, Bob), [99], _now));
            Refused(RoomsErrorCodes.Started, room, () => room.Again(Ann, Con(room, Ann), _now));
        }
        Refused(RoomsErrorCodes.Started, room, () => Ready(room, Bob));
    }

    [Fact]
    public void AnotherHostInTheLobby()
    {
        var room = Room(Ann, Bob, Cid);
        Lose(room, Bob);
        room.Leave(Ann, Con(room, Ann), _now);
        Assert.Equal(Cid, room.Host); // Bob has been here longer, but nobody knows whether he comes back
        room.Leave(Cid, Con(room, Cid), _now);
        Assert.Equal(Bob, room.Host);
        room.Join(Bob, Guid.NewGuid(), _now);
        room.Leave(Bob, Con(room, Bob), _now);
        Assert.Equal(RoomPhase.Closed, room.Phase);
        Refused(RoomsErrorCodes.NoRoom, room, () => room.Join(Dee, Guid.NewGuid(), _now));
    }

    [Fact]
    public void HostLeavesTheFight()
    {
        var room = Counting(Ann, Bob, Cid);
        After(room, Rules.CountdownMs);
        room.Leave(Ann, Con(room, Ann), _now); // while the energy is being paid
        Assert.Equal((RoomPhase.Starting, Ann, 3), (room.Phase, room.Order!.Payer, room.Order.Fighters.Count));
        Begin(room);
        Assert.Equal((Ann, 3), (room.Order!.Payer, room.Seats.Count));
        Refused(RoomsErrorCodes.Left, room, () => room.Join(Ann, Guid.NewGuid(), _now));
        Refused(RoomsErrorCodes.NotInRoom, room, () => room.Leave(Ann, Con(room, Ann), _now));
        Refused(RoomsErrorCodes.NotInRoom, room, () => room.Say(Ann, Con(room, Ann), 1, _now));

        room.Ended(room.Order.FightId, _now);
        Assert.Equal((RoomPhase.Results, Bob), (room.Phase, room.Host));
        Assert.Null(room.SeatOf(Ann));
        Assert.Null(room.Join(Ann, Guid.NewGuid(), _now)); // the next fight is another one
    }

    [Fact]
    public void EverybodyLeavesTheFight()
    {
        var room = Fighting(Ann, Bob);
        room.Leave(Ann, Con(room, Ann), _now);
        room.Leave(Bob, Con(room, Bob), _now);
        Assert.Equal(RoomPhase.Fighting, room.Phase); // until the caller has ended it
        room.Ended(room.Order!.FightId, _now);
        Assert.Equal(RoomPhase.Closed, room.Phase);

        room = Counting(Ann); // the same while the energy is being taken, and then it does not begin
        After(room, Rules.CountdownMs);
        room.Leave(Ann, Con(room, Ann), _now);
        room.DidNotBegin(room.Order!.FightId, "x", _now);
        Assert.Equal(RoomPhase.Closed, room.Phase);
    }

    [Fact]
    public void AStartThatComesToNothing()
    {
        var room = Counting(Ann, Bob, Cid);
        After(room, Rules.CountdownMs);
        room.Leave(Cid, Con(room, Cid), _now);
        room.DidNotBegin(Guid.NewGuid(), "x", _now);
        Assert.Equal(RoomPhase.Starting, room.Phase);
        room.DidNotBegin(room.Order!.FightId, "wallet_not_enough", _now);
        Assert.Equal((RoomPhase.Lobby, "wallet_not_enough", 2), (room.Phase, room.Problem, room.Seats.Count));
        Assert.Null(room.Order);
        Assert.All(room.Seats, seat => Assert.False(seat.Ready));
        Ready(room, Ann);
        Ready(room, Bob);
        Assert.Null(room.Problem);
    }

    [Fact]
    public void ALostSeatWaitsAWhile()
    {
        var room = Room(Ann, Bob);
        ChooseFour(room, Ann, Bob);
        Ready(room, Bob);
        Lose(room, Bob);
        Assert.Null(Ready(room, Ann));
        Assert.Equal(RoomPhase.Lobby, room.Phase); // nobody starts with somebody who is away
        After(room, 3_000);
        Assert.Null(room.Join(Bob, Guid.NewGuid(), _now));
        Assert.Equal(4, room.SeatOf(Bob)!.Units.Count);
        After(room, Rules.HoldSeatMs);
        Assert.Equal(2, room.Seats.Count);

        Lose(room, Ann);
        After(room, Rules.HoldSeatMs - 1);
        Assert.Equal(Ann, room.Host);
        After(room, 1);
        Assert.Equal((Bob, 1), (room.Host, room.Seats.Count));
        Lose(room, Bob);
        After(room, Rules.HoldSeatMs);
        Assert.Equal(RoomPhase.Closed, room.Phase);
    }

    [Fact]
    public void WhoeverWasLostInTheFightSeesTheResults()
    {
        var room = Fighting(Ann, Bob);
        Lose(room, Bob);
        After(room, 5 * Rules.HoldSeatMs);
        Assert.Equal(2, room.Seats.Count);
        room.Ended(room.Order!.FightId, _now);
        After(room, Rules.HoldSeatMs - 1);
        Assert.NotNull(room.SeatOf(Bob));
        After(room, 1);
        Assert.Null(room.SeatOf(Bob));
    }

    [Fact]
    public void AForgottenRoomCloses()
    {
        var room = Room(Ann);
        After(room, Rules.IdleMs - 1);
        Choose(room, Ann, 1);
        After(room, Rules.IdleMs - 1);
        room.Say(Ann, Con(room, Ann), 1, _now); // no deed
        Assert.Equal(RoomPhase.Lobby, room.Phase);
        After(room, 1);
        Assert.Equal(RoomPhase.Closed, room.Phase);
        Assert.Single(room.Seats); // so that the caller can tell them
    }

    [Fact]
    public void PhrasesAreFewAndSlow()
    {
        var room = Room(Ann, Bob);
        foreach (var phrase in new[] { -1, 5, int.MaxValue }) Refused(ErrorCodes.BadRequest, room, () => room.Say(Ann, Con(room, Ann), phrase, _now));
        Assert.Null(room.Say(Ann, Con(room, Ann), 4, _now));
        Assert.Null(room.Say(Bob, Con(room, Bob), 0, _now));
        _now += 1_699;
        Refused(ErrorCodes.TooManyRequests, room, () => room.Say(Ann, Con(room, Ann), 0, _now));
        _now += 1;
        Assert.Null(room.Say(Ann, Con(room, Ann), 0, _now));
    }

    [Theory]
    [InlineData(true, false, true, 9, 10_000)]
    [InlineData(true, false, false, 1, 10_000)]
    [InlineData(true, false, false, 2, 3_500)]
    [InlineData(true, true, true, 0, 0)]
    [InlineData(false, false, true, 0, 0)]
    public void ShareOfTheRewards(bool won, bool left, bool acted, int idleWinsToday, int share) =>
        Assert.Equal(share, Rules.RewardShareBp(won, left, acted, idleWinsToday));

    [Fact]
    public void Codes()
    {
        var codes = Enumerable.Range(0, 2_000).Select(_ => RoomCode.New(RandomNumberGenerator.GetInt32)).ToArray();
        // 887 million codes: two alike among these come once in 440 runs, four such pairs once in a million million.
        Assert.InRange(codes.Distinct().Count(), codes.Length - 3, codes.Length);
        Assert.All(codes, code => Assert.Equal(code, RoomCode.Read($" {code.ToLowerInvariant()}\n")));
        Assert.Equal(31, codes.SelectMany(code => code).Distinct().Count());
        Assert.Equal("222222", RoomCode.New(_ => 0));
        Assert.Equal("ZZZZZZ", RoomCode.New(end => end - 1));
        foreach (var bad in new[] { null, "", "22222", "2222222", "22222O", "22222\u0130", "2222\ud83d\ude00", new string(' ', 1_000_000) + "222222" })
            Assert.Null(RoomCode.Read(bad));
    }

    [Fact]
    public void ComingAndGoingCannotKeepTheOthersFromStarting()
    {
        var room = Room(Ann, Bob);
        ChooseFour(room, Ann, Bob);
        var tries = 0;
        for (; room.Join(Eve, Guid.NewGuid(), _now) is null && tries < 20; tries++) Assert.Null(room.Leave(Eve, Con(room, Eve), _now));
        Assert.Equal(3, tries);
        Refused(RoomsErrorCodes.Barred, room, () => room.Join(Eve, Guid.NewGuid(), _now));
        Ready(room, Ann);
        Ready(room, Bob);
        After(room, Rules.CountdownMs);
        Assert.Equal(RoomPhase.Starting, room.Phase);

        // Whoever goes home after a fight has disturbed nobody.
        Begin(room);
        room.Ended(room.Order!.FightId, _now);
        for (var i = 0; i < 5; i++)
        {
            Assert.Null(room.Leave(Bob, Con(room, Bob), _now));
            Assert.Null(room.Join(Bob, Guid.NewGuid(), _now));
        }
    }

    [Fact]
    public void AnOldPhoneHasNoSay()
    {
        var room = Room(Ann, Bob);
        ChooseFour(room, Ann, Bob);
        var (oldA, oldB) = (Con(room, Ann), Con(room, Bob));
        var before = room.Version;
        room.Join(Ann, Guid.NewGuid(), _now);
        Assert.True(room.Version > before); // the others see it
        room.Join(Bob, Guid.NewGuid(), _now);
        NoSay(RoomsErrorCodes.OtherPhone);
        Assert.Null(Ready(room, Ann));
        Assert.Null(Ready(room, Bob));
        NoSay(RoomsErrorCodes.OtherPhone);
        After(room, Rules.CountdownMs);
        Begin(room);
        NoSay(RoomsErrorCodes.OtherPhone);

        // The same for the newest one, once it is known to be gone.
        room = Room(Ann, Bob);
        ChooseFour(room, Ann, Bob);
        (oldA, oldB) = (Con(room, Ann), Con(room, Bob));
        Lose(room, Ann);
        Lose(room, Bob);
        NoSay(RoomsErrorCodes.NotInRoom);

        void NoSay(string code)
        {
            Refused(code, room, () => room.Leave(Bob, oldB, _now));
            Refused(code, room, () => room.SetReady(Bob, oldB, true, room.Version, _now));
            Refused(code, room, () => room.SetReady(Ann, oldA, false, room.Version, _now));
            Refused(code, room, () => room.ChooseUnits(Bob, oldB, [9], _now));
            Refused(code, room, () => room.ChooseRaid(Ann, oldA, "r_other", _now));
            Refused(code, room, () => room.Remove(Ann, oldA, 1, _now));
            Refused(code, room, () => room.Say(Bob, oldB, 1, _now));
            Refused(code, room, () => room.Again(Bob, oldB, _now));
            Refused(code, room, () => room.Offer(Bob, oldB, Skill(room, 2)));
        }
    }

    [Fact]
    public void WhoeverIsAwayWhenItBeginsIsAwayInTheFight()
    {
        var room = Counting(Ann, Bob, Cid, Dee); // one unit each
        Lose(room, Bob);
        After(room, Rules.CountdownMs);
        room.Leave(Cid, Con(room, Cid), _now);
        _now += 1_000;
        Lose(room, Dee);
        _now += 500;
        Begin(room);
        var fight = room.Fight!;
        fight.Step();
        Assert.True(fight.HasLeft(2)); // so no reward
        Assert.Equal([AutoMode.Off, AutoMode.Off, AutoMode.On, AutoMode.Off], Skills());
        for (var i = 0; i < 15; i++) fight.Step(); // Bob has been away for 3.5 of the 4 seconds
        Assert.Equal([AutoMode.Off, AutoMode.On, AutoMode.On, AutoMode.Off], Skills());
        Assert.Null(room.Join(Bob, Guid.NewGuid(), _now));
        for (var i = 0; i < 90; i++) fight.Step();
        Assert.Equal([AutoMode.Off, AutoMode.Off, AutoMode.On, AutoMode.On], Skills());

        AutoMode[] Skills() => [.. fight.State.Units.Take(4).Select(unit => unit.Auto[AutoSlot.Skill])];
    }

    [Fact]
    public void TheRoomTellsTheFight()
    {
        var room = Counting(Ann, Bob);
        Refused(RoomsErrorCodes.NoFight, room, () => room.Offer(Bob, Con(room, Bob), Skill(room, 2)));
        After(room, Rules.CountdownMs);
        Begin(room);
        var fight = room.Fight!;
        Refused(RoomsErrorCodes.NotYourUnit, room, () => room.Offer(Bob, Con(room, Bob), Skill(room, 0)));
        Assert.Null(room.Offer(Bob, Con(room, Bob), Skill(room, 2)));
        Assert.Equal(1, fight.Step().Length);
        Lose(room, Bob);
        for (var i = 0; i < 121; i++) fight.Step();
        Assert.Equal(AutoMode.On, fight.State.Units[2].Auto[AutoSlot.Skill]);
        room.Leave(Ann, Con(room, Ann), _now);
        Assert.True(fight.HasLeft(0));
        room.Ended(room.Order!.FightId, _now);
        Assert.Null(room.Fight);
    }

    private static Tap Skill(RaidRoom room, int unit) => new(Guid.NewGuid(), room.Fight?.Tick ?? 0, unit, InputAction.Skill);

    /// <summary>A refused request gives its code and leaves everything as it was.</summary>
    private static void Refused(string code, RaidRoom room, Func<string?> request)
    {
        var before = Picture(room);
        Assert.Equal(code, request());
        Assert.Equal(before, Picture(room));
    }

    private static string Picture(RaidRoom room) => $"{room.Phase} {room.Version} {room.Host} {room.Raid} {room.StartsAt} {room.Order} "
        + string.Join("|", room.Seats.Select(s => $"{s.Number} {s.Player} {s.Connection} {s.Ready} {s.LostAt} {s.Left} {string.Join(",", s.Units)}"));

    private RaidRoom Room(params Guid[] people)
    {
        var room = new RaidRoom(Rules, "ABCDEF", "r_dragon", people[0], Guid.NewGuid(), _now);
        foreach (var guest in people[1..]) Assert.Null(room.Join(guest, Guid.NewGuid(), _now));
        return room;
    }

    private RaidRoom Counting(params Guid[] people)
    {
        var room = Room(people);
        ChooseFour(room, people);
        foreach (var one in people) Assert.Null(Ready(room, one));
        Assert.Equal(RoomPhase.Countdown, room.Phase);
        return room;
    }

    private RaidRoom Fighting(params Guid[] people)
    {
        var room = Counting(people);
        After(room, Rules.CountdownMs);
        Begin(room);
        return room;
    }

    private void After(RaidRoom room, long milliseconds) => room.Advance(_now += milliseconds);

    /// <summary>The connection that has the seat now. For somebody without a seat any.</summary>
    private static Guid Con(RaidRoom room, Guid player) => room.SeatOf(player)?.Connection ?? Guid.NewGuid();

    private void Begin(RaidRoom room) => room.Began(room.Order!.FightId, NewFight(room.Order), _now);

    private static RaidFight NewFight(FightOrder order) => new(Rules, RoomSamples.Rules, RoomSamples.Setup(order), 77);

    private void Lose(RaidRoom room, Guid player) => room.Lost(player, room.SeatOf(player)!.Connection, _now);

    private string? Ready(RaidRoom room, Guid player) => room.SetReady(player, Con(room, player), true, room.Version, _now);

    private void Choose(RaidRoom room, Guid player, params long[] units) => Assert.Null(room.ChooseUnits(player, Con(room, player), units, _now));

    private void ChooseFour(RaidRoom room, params Guid[] people)
    {
        foreach (var (one, i) in people.Select((one, i) => (one, 10L * (i + 1)))) Choose(room, one, i, i + 1, i + 2, i + 3);
    }
}
