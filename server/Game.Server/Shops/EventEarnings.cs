using System.Text.Json;
using Game.Contracts;
using Game.Server.Box;
using Game.Server.Data;
using Game.Server.Hosting;
using Grpc.Core;
using Microsoft.Extensions.Options;

namespace Game.Server.Shops;

/// <summary>
/// The one entrance for battles and rooms, always inside their own change: what a win gives from events is written down when the
/// fight begins and given when it is won. So it counts however long the fight takes and whatever goes live meanwhile. How to
/// plug it in: README.md in this folder.
/// </summary>
public sealed class EventEarnings(ShopsOfConfig live, TimeProvider clock, IOptions<ServerSettings> server, PlayerBox box, ILogger<EventEarnings> log)
{
    /// <summary>Refuses a stage that is closed: "not_found" when nobody may know of it, "events_over" when its event has ended.</summary>
    /// <param name="fight">An id that the server made for it. A second time is a fault of ours: the call fails and nothing changes.</param>
    /// <param name="others">In a room the other players. The one of this change is always in it.</param>
    /// <returns>What a win will give to each of them. Often nothing.</returns>
    public Task<IReadOnlyList<EventEarning>> BeginAsync(Change change, Guid fight, string stage, params IReadOnlyCollection<Guid> others) =>
        change.MustSucceedAsync(async () =>
        {
            if (fight == Guid.Empty) throw new ArgumentException("A fight without an id", nameof(fight));
            var now = clock.GetUtcNow();
            var entry = live.Events.Enter(stage, now);
            if (entry.Refused == EventRefusal.UnknownStage && live.IsOpenWithoutEvents(stage)) entry = new(null, []);
            if (entry.Refused is { } reason)
                throw reason == EventRefusal.Over || entry.WasOn ? new(StatusCode.FailedPrecondition, EventsErrorCodes.Over) : RefusedException.NotFound();

            await using var begin = change.Command(
                "INSERT INTO event_fights (player_id, fight_id, stage, earns, began_at) SELECT player, @fight, @stage, @earns::jsonb, @now FROM unnest(@players) AS player");
            begin.Parameters.AddWithValue("fight", fight);
            begin.Parameters.AddWithValue("stage", stage);
            begin.Parameters.AddWithValue("earns", JsonSerializer.Serialize(entry.Earns));
            begin.Parameters.AddWithValue("now", now.ToUniversalTime());
            begin.Parameters.AddWithValue("players", (Guid[])[change.PlayerId, .. others]);
            await begin.ExecuteNonQueryAsync(change.Cancel);
            await DropOldAsync(change, now);
            return entry.Earns;
        });

    /// <summary>For a caller who gives more with it: give all of these in this same change. Once for each fight and player, then "events_already_paid".</summary>
    public Task<IReadOnlyList<Gift>> WonAsync(Change change, Guid fight) => change.MustSucceedAsync<IReadOnlyList<Gift>>(async () =>
    {
        var now = clock.GetUtcNow();
        EventEarning[] earns;
        await using (var pay = change.Command(
            "UPDATE event_fights SET paid_at = @now WHERE player_id = @me AND fight_id = @fight AND paid_at IS NULL RETURNING earns::text"))
        {
            pay.Parameters.AddWithValue("fight", fight);
            pay.Parameters.AddWithValue("now", now.ToUniversalTime());
            if (await pay.ExecuteScalarAsync(change.Cancel) is not string text) return await NothingAsync(change, fight);
            earns = JsonSerializer.Deserialize<EventEarning[]>(text)!;
        }
        await DropOldAsync(change, now);
        return [.. earns.Select(earning => Gift.Goods(earning.Gives.Item, earning.Gives.Count))];
    });

    /// <summary>The same with the giving.</summary>
    /// <param name="reason">A fixed name for the ledger, best the name of the call.</param>
    public async Task<Received> GiveAsync(Change change, IChangeRequest request, string reason, Guid fight) =>
        await box.GiveAsync(change, request, reason, await WonAsync(change, fight));

    /// <summary>A win must not be lost because somebody forgot BeginAsync, but we have to hear of it.</summary>
    private async Task<IReadOnlyList<Gift>> NothingAsync(Change change, Guid fight)
    {
        await using var find = change.Command("SELECT 1 FROM event_fights WHERE player_id = @me AND fight_id = @fight");
        find.Parameters.AddWithValue("fight", fight);
        if (await find.ExecuteScalarAsync(change.Cancel) is not null) throw new RefusedException(StatusCode.FailedPrecondition, EventsErrorCodes.AlreadyPaid);
        log.LogError("Player {Player} won fight {Fight}, but nobody said that it began. If an event was on, its currency is missing", change.PlayerId, fight);
        return [];
    }

    /// <summary>
    /// Older than any repeat, and than any fight: Daily/README.md. A paid one stays as long after it was paid, to know it again.
    /// Only those of this player, the lock of the others is not held.
    /// </summary>
    private async Task DropOldAsync(Change change, DateTimeOffset now)
    {
        await using var drop = change.Command("DELETE FROM event_fights WHERE player_id = @me AND coalesce(paid_at, began_at) < @old");
        drop.Parameters.AddWithValue("old", now.ToUniversalTime().AddDays(-server.Value.RequestDays));
        await drop.ExecuteNonQueryAsync(change.Cancel);
    }
}
