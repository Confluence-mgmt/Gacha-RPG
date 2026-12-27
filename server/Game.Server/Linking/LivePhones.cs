using Game.Contracts;
using Game.Server.Rooms;

namespace Game.Server.Linking;

/// <summary>
/// Ends the live connections of sessions that are over, on this server and at once. Rooms/RoomJob.cs does it for all servers, some seconds
/// later, and the line for raids with every round (Matching/MatchKeeper.cs).
/// </summary>
public sealed class LivePhones(RoomKeeper rooms)
{
    /// <param name="sessions">Hashes, as logins had them. Call it after the commit.</param>
    public void End(Guid player, IReadOnlyCollection<byte[]> sessions)
    {
        if (sessions.Count == 0) return;
        foreach (var phone in rooms.Phones)
            if (phone.Player == player && sessions.Any(session => session.AsSpan().SequenceEqual([.. phone.Session]))) phone.Close(ErrorCodes.NotLoggedIn);
    }
}
