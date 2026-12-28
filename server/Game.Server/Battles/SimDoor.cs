using Game.Contracts;
using Game.Server.Hosting;
using Game.Sim;
using Grpc.Core;

namespace Game.Server.Battles;

/// <summary>The door in front of every fight, for battles, the Arena, rooms and the line of Matching/: the app has to play by the rules of this server (T-074).</summary>
public static class SimDoor
{
    /// <param name="version">Of the app. 0: it is so old that it does not say one.</param>
    /// <returns>Null, or the code.</returns>
    public static string? WhyNot(int version) => version == SimInfo.Version ? null : ErrorCodes.UpdateNeeded;

    /// <exception cref="RefusedException">Another version, older or newer.</exception>
    public static void Check(int version)
    {
        if (WhyNot(version) is { } no) throw new RefusedException(StatusCode.FailedPrecondition, no);
    }
}
