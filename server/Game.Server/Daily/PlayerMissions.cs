using Game.Contracts;
using Game.Server.Data;

namespace Game.Server.Daily;

/// <summary>How a feature says that the player did something, inside its own change. README.md in this folder.</summary>
public interface IMissionReports
{
    /// <summary>
    /// Counts for every mission that waits for it. Without one it costs nothing. Say it once for each thing that happened: a
    /// repeated request does not run the change again, so it cannot count twice.
    /// </summary>
    /// <param name="kind">One of <see cref="MissionKinds"/>.</param>
    /// <param name="count">0 does nothing.</param>
    /// <param name="at">When it happened by the server's clock, if that was earlier: a battle that ended before the day did
    /// counts for that day. Null: now.</param>
    Task ReportAsync(Change change, string kind, int count = 1, DateTimeOffset? at = null);
}

public sealed class PlayerMissions(DailyBook book, DailyStore store) : IMissionReports
{
    private static readonly HashSet<CountedEvent> None = [];

    public Task ReportAsync(Change change, string kind, int count = 1, DateTimeOffset? at = null) => change.MustSucceedAsync(async () =>
    {
        if (!MissionKinds.All.Contains(kind)) throw new ArgumentException($"\"{kind}\" is not one of MissionKinds", nameof(kind));
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        if (count == 0 || !book.Waits(kind)) return false;
        var state = await store.LoadAsync(change, missions: true);
        await store.SaveAsync(change, state.Missions, Count(state.Missions, kind, count, at ?? state.Now, state.Now), state.Now, null);
        return true;
    });

    /// <summary>Something that is older than every open day and week moves nothing on. That is no fault of the player's battle.</summary>
    public MissionState Count(MissionState missions, string kind, int count, DateTimeOffset at, DateTimeOffset now) =>
        book.Missions.Record(missions, new("this change", kind, count, at), None, now).Change?.After ?? missions;

    /// <summary>Saves claims and says how many of them were for missions that are there once: a last one may wait for the whole list.</summary>
    public async Task<MissionState> SaveClaimsAsync(Change change, IChangeRequest request, DailyState before, MissionState claimed)
    {
        var first = DailyStore.NewClaims(before.Missions, claimed).Count(row => row.Period == MissionPeriod.Once);
        var after = first == 0 ? claimed : Count(claimed, MissionKinds.FirstClaimed, first, before.Now, before.Now);
        await store.SaveAsync(change, before.Missions, after, before.Now, request);
        return after;
    }
}
