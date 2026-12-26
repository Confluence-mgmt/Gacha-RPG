using Game.Contracts;
using Game.Server.Rooms;

namespace Game.Server.Tests.Rooms;

/// <summary>The part of the rules that the server needed: who has been looked at, and sitting down while others do.</summary>
public sealed class RoomSeatingTests
{
    private static readonly Guid Ann = Guid.NewGuid(), Bob = Guid.NewGuid(), Cid = Guid.NewGuid();
    private static readonly Guid Phone = Guid.NewGuid();

    [Fact]
    public void OnlyWithThoseWhoWereLookedAt()
    {
        var room = new RaidRoom(RoomSamples.Spec, "ABCDEF", "r", Ann, Phone, 0);
        Assert.Null(room.Join(Bob, Phone, 1, new HashSet<Guid> { Ann }));
        var version = room.Version;
        Assert.Equal(ErrorCodes.TryAgain, room.Join(Cid, Phone, 2, new HashSet<Guid> { Ann }));
        Assert.Equal(version, room.Version);
        Assert.Null(room.Join(Bob, Phone, 3, new HashSet<Guid>())); // one's own seat is one's own
        Assert.Null(room.Join(Cid, Phone, 4, new HashSet<Guid> { Ann, Bob }));
    }

    [Fact]
    public void WhoeverIsPutOutStaysOut()
    {
        var room = new RaidRoom(RoomSamples.Spec, "ABCDEF", "r", Ann, Phone, 0);
        room.Join(Bob, Phone, 1);
        room.PutOut(Bob, 2);
        room.PutOut(Bob, 2);
        room.PutOut(Cid, 2);
        Assert.Equal((1, RoomsErrorCodes.Barred), (room.Seats.Count, room.Join(Bob, Phone, 3)));
        room.ChooseUnits(Ann, Phone, [1, 2, 3, 4], 4);
        room.SetReady(Ann, Phone, true, room.Version, 5);
        room.PutOut(Ann, 6);
        Assert.Equal((1, RoomPhase.Countdown), (room.Seats.Count, room.Phase));
    }

    /// <summary>A room that hangs keeps nobody else waiting, neither in other rooms nor at the door.</summary>
    [Fact]
    public async Task ARoomThatHangsStopsNoOther()
    {
        var rooms = new RaidRooms(RoomSamples.Spec, 10, System.Security.Cryptography.RandomNumberGenerator.GetInt32);
        var hangs = rooms.Create(Ann, "r", Phone, 0).Room!;
        using var isIn = new ManualResetEventSlim();
        using var goOn = new ManualResetEventSlim();
        var stuck = Task.Run(() => rooms.Join(Bob, hangs.Code, _ =>
        {
            isIn.Set();
            goOn.Wait();
            return "no";
        }));
        isIn.Wait();
        var tidy = Task.Run(() => rooms.Tidy(hangs));
        var other = await Task.Run(() =>
        {
            var (room, _) = rooms.Create(Cid, "r", Phone, 0);
            Assert.Equal(2, rooms.Count);
            // Bob is on his way into one, so no other takes him. A second phone of his may ask again.
            Assert.Equal(RoomsErrorCodes.InAnotherRoom, rooms.Join(Bob, room!.Code, Phone, 0).Refused);
            Assert.Equal(RoomsErrorCodes.InAnotherRoom, rooms.Create(Bob, "r", Phone, 0).Refused);
            Assert.Equal(ErrorCodes.TryAgain, rooms.Join(Bob, hangs.Code, Phone, 0).Refused);
            return room;
        }).WaitAsync(TimeSpan.FromSeconds(30));
        goOn.Set();
        Assert.Equal("no", (await stuck).Refused);
        await tidy;
        Assert.Null(rooms.Join(Bob, other.Code, Phone, 0).Refused); // refused there, so free again
    }

    [Fact]
    public void AnErrorWhileSittingDownLeavesNobodyBehind()
    {
        var rooms = new RaidRooms(RoomSamples.Spec, 10, System.Security.Cryptography.RandomNumberGenerator.GetInt32);
        var room = rooms.Create(Ann, "r", Phone, 0).Room!;
        Assert.Throws<InvalidOperationException>(() => rooms.Join(Bob, room.Code, _ => throw new InvalidOperationException()));
        Assert.Null(rooms.Of(Bob));
        Assert.NotNull(rooms.Create(Bob, "r", Phone, 0).Room);
    }

    /// <summary>The room closes and is tidied away while somebody sits down in it.</summary>
    [Fact]
    public void NobodyStaysInARoomThatIsGone()
    {
        var rooms = new RaidRooms(RoomSamples.Spec, 10, System.Security.Cryptography.RandomNumberGenerator.GetInt32);
        var room = rooms.Create(Ann, "r", Phone, 0).Room!;
        var (_, refused) = rooms.Join(Bob, room.Code, one =>
        {
            one.Join(Bob, Phone, 1);
            one.Close();
            rooms.Tidy(one); // the gate can be taken again by the same thread
            return null;
        });
        Assert.Null(refused);
        Assert.Equal((0, null, null, null), (rooms.Count, rooms.Of(Ann), rooms.Of(Bob), rooms.Find(room.Code)));
    }
}
