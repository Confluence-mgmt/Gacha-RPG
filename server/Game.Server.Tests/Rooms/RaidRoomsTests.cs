using System.Security.Cryptography;
using Game.Contracts;
using Game.Server.Rooms;

namespace Game.Server.Tests.Rooms;

/// <summary>Finding rooms, and the rule that a player is in one at most.</summary>
public sealed class RaidRoomsTests
{
    private static readonly RoomRules Rules = RoomSamples.Odd;

    private readonly RaidRooms _rooms = new(Rules, 3, RandomNumberGenerator.GetInt32);

    [Fact]
    public void OnePlayerIsInOneRoom()
    {
        var (ann, bob, cid) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var (first, second) = (Create(ann), Create(bob));
        Assert.Null(Join(cid, first.Code));
        Assert.Same(first, _rooms.Of(cid));

        Assert.Equal(RoomsErrorCodes.InAnotherRoom, _rooms.Create(ann, "r", Guid.NewGuid(), 0).Refused); // a host
        Assert.Equal(RoomsErrorCodes.InAnotherRoom, _rooms.Create(cid, "r", Guid.NewGuid(), 0).Refused); // a guest
        Assert.Equal(RoomsErrorCodes.InAnotherRoom, Join(ann, second.Code));
        Assert.Equal(RoomsErrorCodes.InAnotherRoom, Join(cid, second.Code));
        // Else somebody in a room could ask which codes are real, and nobody would count the tries.
        foreach (var code in new[] { "ABCDEF", "", null }) Assert.Equal(RoomsErrorCodes.InAnotherRoom, Join(cid, code));
        Assert.Equal((2, 1, 2), (first.Seats.Count, second.Seats.Count, _rooms.Count));
        Assert.Null(Join(cid, first.Code)); // back to one's own

        first.Leave(cid, first.SeatOf(cid)!.Connection, 1);
        Assert.Equal(RoomsErrorCodes.InAnotherRoom, Join(cid, second.Code));
        _rooms.Tidy(first);
        Assert.Null(Join(cid, second.Code));
        Assert.Same(second, _rooms.Of(cid));
        Assert.Same(first, _rooms.Of(ann));
    }

    [Fact]
    public void WhoeverLeavesAFightIsInItUntilItsEnd()
    {
        var (ann, bob) = (Guid.NewGuid(), Guid.NewGuid());
        var room = Create(ann);
        Join(bob, room.Code);
        foreach (var one in new[] { ann, bob }) room.ChooseUnits(one, room.SeatOf(one)!.Connection, [one == ann ? 1 : 3, one == ann ? 2 : 4], 0);
        foreach (var one in new[] { ann, bob }) room.SetReady(one, room.SeatOf(one)!.Connection, true, room.Version, 0);
        room.Advance(Rules.CountdownMs);
        room.Leave(ann, room.SeatOf(ann)!.Connection, 3_000); // she paid, and could get the energy back
        _rooms.Tidy(room);
        Assert.Equal(RoomsErrorCodes.InAnotherRoom, _rooms.Create(ann, "r", Guid.NewGuid(), 3_000).Refused);
        room.Began(room.Order!.FightId, new RaidFight(Rules, RoomSamples.Rules, RoomSamples.Setup(room.Order), 5), 3_000);
        room.Ended(room.Order!.FightId, 4_000);
        _rooms.Tidy(room);
        Assert.Null(_rooms.Of(ann));
        Assert.Same(room, _rooms.Of(bob));
    }

    [Fact]
    public async Task ManyPhonesAtOneMoment()
    {
        for (var round = 0; round < 200; round++)
        {
            var rooms = new RaidRooms(Rules, 100, RandomNumberGenerator.GetInt32);
            var (hostA, hostB, player) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
            var a = rooms.Create(hostA, "r", Guid.NewGuid(), 0).Room!;
            var b = rooms.Create(hostB, "r", Guid.NewGuid(), 0).Room!;
            foreach (var room in new[] { a, a, b, b }) Assert.Null(rooms.Join(Guid.NewGuid(), room.Code, Guid.NewGuid(), 0).Refused);

            // One seat is left in each. The same player on many phones, and strangers who want the same seats.
            using var start = new Barrier(6);
            var tries = new Func<string?>[]
            {
                () => rooms.Create(player, "r", Guid.NewGuid(), 0).Refused,
                () => rooms.Create(player, "r", Guid.NewGuid(), 0).Refused,
                () => rooms.Join(player, a.Code, Guid.NewGuid(), 0).Refused,
                () => rooms.Join(player, b.Code, Guid.NewGuid(), 0).Refused,
                () => rooms.Join(Guid.NewGuid(), a.Code, Guid.NewGuid(), 0).Refused,
                () => rooms.Join(Guid.NewGuid(), b.Code, Guid.NewGuid(), 0).Refused,
            }.Select(attempt => Task.Factory.StartNew(() =>
            {
                start.SignalAndWait();
                return attempt();
            }, TaskCreationOptions.LongRunning)).ToArray();
            var answers = await Task.WhenAll(tries);

            Assert.InRange(answers[..4].Count(code => code is null), 0, 1);
            Assert.All(answers.Where(code => code is not null), code => Assert.Contains(code, new[] { RoomsErrorCodes.InAnotherRoom, RoomsErrorCodes.Full }));
            Assert.Equal((4, 4), (a.Seats.Count, b.Seats.Count));
            Assert.InRange(new[] { a, b }.Count(room => room.SeatOf(player) is not null) + rooms.Count - 2, 0, 1);
        }
    }

    [Fact]
    public void WrongCodesAllGetTheSameAnswer()
    {
        var (ann, bob) = (Guid.NewGuid(), Guid.NewGuid());
        var room = Create(ann);
        Assert.Null(Join(bob, $" {room.Code.ToLowerInvariant()} "));
        room.Close();
        Assert.Equal(RoomsErrorCodes.NoRoom, Join(Guid.NewGuid(), room.Code)); // closed a moment ago
        _rooms.Tidy(room);
        Assert.Equal(0, _rooms.Count);
        foreach (var code in new[] { room.Code, "ABCDEF", "", null, "what is this" }) Assert.Equal(RoomsErrorCodes.NoRoom, Join(Guid.NewGuid(), code));
        Assert.Null(_rooms.Of(ann));
        Assert.NotNull(Create(bob)); // free again
        _rooms.Tidy(room); // said twice, and the new room is not touched
        Assert.NotNull(_rooms.Of(bob));
    }

    [Fact]
    public void AFullServerOpensNoMoreRooms()
    {
        var open = Enumerable.Range(0, 3).Select(_ => Create(Guid.NewGuid())).ToArray();
        Assert.Equal(RoomsErrorCodes.ServerFull, _rooms.Create(Guid.NewGuid(), "r", Guid.NewGuid(), 0).Refused);
        Assert.Null(Join(Guid.NewGuid(), open[0].Code));
        open[1].Close();
        _rooms.Tidy(open[1]);
        Create(Guid.NewGuid());
    }

    [Fact]
    public void TwoRoomsNeverShareACode()
    {
        var numbers = new Queue<int>([.. new int[12], 1, 1, 1, 1, 1, 1]);
        var rooms = new RaidRooms(Rules, 3, _ => numbers.Dequeue());
        Assert.Equal("222222", rooms.Create(Guid.NewGuid(), "r", Guid.NewGuid(), 0).Room!.Code);
        Assert.Equal("333333", rooms.Create(Guid.NewGuid(), "r", Guid.NewGuid(), 0).Room!.Code);
    }

    private RaidRoom Create(Guid player)
    {
        var (room, refused) = _rooms.Create(player, "r", Guid.NewGuid(), 0);
        Assert.Null(refused);
        return room!;
    }

    private string? Join(Guid player, string? code) => _rooms.Join(player, code, Guid.NewGuid(), 0).Refused;
}
