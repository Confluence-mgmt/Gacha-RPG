using Game.Server.Data;

namespace Game.Server.Daily;

/// <summary>For a feature that wants to know of every mission whose reward is claimed, such as the pass. Registered as a service, any number of them.</summary>
public interface IMissionClaims
{
    /// <summary>In the change of the claim, so it happens exactly as often as the claim does.</summary>
    /// <param name="missions">The period of each one that is claimed now. One id twice when two days waited.</param>
    Task ClaimedAsync(Change change, IReadOnlyList<MissionPeriod> missions, DateTimeOffset now);
}
