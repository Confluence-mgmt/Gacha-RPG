using Game.Contracts;
using Game.Server.Rooms;

namespace Game.Server.Matching;

/// <summary>
/// One live connection to the line. How many messages it may send, how it hears a last word and is cut off: all that is the same as
/// for a phone in a room, so <see cref="RoomPhone"/> does it.
/// </summary>
public sealed class MatchPhone(Guid player, Guid id, IMatchHubReceiver screen, Action cut, int perSecond, long now, IReadOnlyList<byte> session, ILogger log)
{
    public RoomPhone Line { get; } = new(player, id, new LastWords(screen), cut, perSecond, now, session, log);

    public Guid Player => Line.Player;

    /// <summary>The name of this connection in the rules.</summary>
    public string Id { get; } = id.ToString();

    /// <summary>Whether it can still wait and be told something.</summary>
    public bool IsThere => !Line.IsGone && Line.ClosedFor is null;

    public void Show(Action<IMatchHubReceiver> what) => Line.Show(_ => what(screen));

    /// <summary>What a RoomPhone says by itself is only that it ends.</summary>
    private sealed class LastWords(IMatchHubReceiver screen) : IRoomHubReceiver
    {
        public void OnClosed(RoomClosed closed) => screen.OnEnded(new() { Code = closed.Code, Ends = closed.Ends });

        public void OnRoom(RoomInfo room) => throw new NotSupportedException();

        public void OnFight(RoomFightInfo fight) => throw new NotSupportedException();

        public void OnSteps(RoomSteps steps) => throw new NotSupportedException();

        public void OnResult(RoomResult result) => throw new NotSupportedException();

        public void OnReward(RoomReward reward) => throw new NotSupportedException();

        public void OnPhrase(RoomPhrase phrase) => throw new NotSupportedException();
    }
}
