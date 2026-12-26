using Game.Contracts;

namespace Game.Server.Tests.Rooms;

/// <summary>A phone without a network. A test says what cannot be sent to it.</summary>
internal sealed class RoomScreen : IRoomHubReceiver
{
    public Func<object, bool> Throws { get; set; } = _ => false;

    public List<object> Told { get; } = [];

    public string? Closed => Told.OfType<RoomClosed>().LastOrDefault()?.Code;

    public void OnRoom(RoomInfo room) => Tell(room);

    public void OnFight(RoomFightInfo fight) => Tell(fight);

    public void OnSteps(RoomSteps steps) => Tell(steps);

    public void OnResult(RoomResult result) => Tell(result);

    public void OnReward(RoomReward reward) => Tell(reward);

    public void OnPhrase(RoomPhrase phrase) => Tell(phrase);

    public void OnClosed(RoomClosed closed) => Tell(closed);

    private void Tell(object what)
    {
        if (Throws(what)) throw new IOException("cannot be sent");
        Told.Add(what);
    }
}
