using System.Text.Json;
using Game.Contracts;
using Game.Server.Box;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Progress;
using Game.Server.Switches;
using Grpc.Core;
using MessagePack;
using Microsoft.Extensions.Options;

namespace Game.Server.Shops;

/// <summary>
/// The one entrance for battles and rooms, always inside their own change: what a win gives from events is written down when the
/// fight begins and given when it is won. So it counts however long the fight takes and whatever goes live meanwhile. How to
/// plug it in: README.md in this folder.
/// </summary>
public sealed class EventEarnings(ShopsOfConfig live, TimeProvider clock, IOptions<ServerSettings> server, PlayerBox box, ILogger<EventEarnings> log)
{
    /// <summary>Refuses a stage that is closed: "not_found" when nobody may know of it, "events_over" when its event has ended, and what the switches say when it or the whole game has just gone off.</summary>
    /// <param name="fight">An id that the server made for it. A second time is a fault of ours: the call fails and nothing changes.</param>
    /// <param name="others">In a room the other players. The one of this change is always in it.</param>
    /// <returns>What a win will give to each of them. Often nothing. Nothing from an event that is switched off now.</returns>
    /// <remarks>In a room all the energy of the stage counts for everybody, also for whoever joined for free (ruling R57).</remarks>
    public Task<IReadOnlyList<EventEarning>> BeginAsync(Change change, Guid fight, string stage, params IReadOnlyCollection<Guid> others) =>
        BeginAsync(change, fight, stage, null, others);

    /// <summary>For a battle alone.</summary>
    /// <param name="paid">The energy that the player really paid. After a free start only the first win of the stage gives currency.</param>
    public Task<IReadOnlyList<EventEarning>> BeginAsync(Change change, Guid fight, string stage, int paid) => BeginAsync(change, fight, stage, paid, []);

    private Task<IReadOnlyList<EventEarning>> BeginAsync(Change change, Guid fight, string stage, int? paid, IReadOnlyCollection<Guid> others) =>
        change.MustSucceedAsync(async () =>
        {
            if (fight == Guid.Empty) throw new ArgumentException("A fight without an id", nameof(fight));
            var now = clock.GetUtcNow();
            var entry = live.Events.Enter(stage, now, paid);
            if (entry.Refused == EventRefusal.UnknownStage && live.IsOpenWithoutEvents(stage)) entry = new(null, []);
            if (entry.Refused is { } reason)
                throw reason == EventRefusal.Over || entry.WasOn ? new(StatusCode.FailedPrecondition, EventsErrorCodes.Over) : RefusedException.NotFound();

            // In this change, like the gate of the switches: a promise is never made from what a server remembers.
            // It may have gone off since the gate looked, and the energy is taken by now. A refusal brings that back.
            var off = (await SwitchStore.OffAsync(change.Command, change.Cancel)).ToDictionary(one => one.Key);
            if (off.TryGetValue(SwitchKey.All, out var game)) throw Closed(game, SwitchesErrorCodes.Maintenance);
            if (entry.OpenThrough.Count > 0 && entry.OpenThrough.All(IsOff)) throw Closed(off[KeyOf(entry.OpenThrough[0])], SwitchesErrorCodes.Off);
            IReadOnlyList<EventEarning> earns = [.. entry.Earns.Where(earning => !IsOff(earning.Event))];

            bool IsOff(string id) => off.ContainsKey(KeyOf(id));

            await using var begin = change.Command(
                "INSERT INTO event_fights (player_id, fight_id, stage, earns, began_at) SELECT player, @fight, @stage, @earns::jsonb, @now FROM unnest(@players) AS player");
            begin.Parameters.AddWithValue("fight", fight);
            begin.Parameters.AddWithValue("stage", stage);
            begin.Parameters.AddWithValue("earns", JsonSerializer.Serialize(earns));
            begin.Parameters.AddWithValue("now", now.ToUniversalTime());
            begin.Parameters.AddWithValue("players", (Guid[])[change.PlayerId, .. others]);
            await begin.ExecuteNonQueryAsync(change.Cancel);
            await DropOldAsync(change, now);
            return earns;
        });

    /// <summary>For a caller who gives more with it: give all of these in this same change. Once for each fight and player, then "events_already_paid".</summary>
    public Task<IReadOnlyList<Gift>> WonAsync(Change change, Guid fight) => change.MustSucceedAsync<IReadOnlyList<Gift>>(async () =>
    {
        var now = clock.GetUtcNow();
        EventEarning[]? earns;
        var stage = "";
        await using (var pay = change.Command("UPDATE event_fights SET paid_at = @now WHERE player_id = @me AND fight_id = @fight AND paid_at IS NULL RETURNING earns::text, stage"))
        {
            pay.Parameters.AddWithValue("fight", fight);
            pay.Parameters.AddWithValue("now", now.ToUniversalTime());
            await using var row = await pay.ExecuteReaderAsync(change.Cancel);
            earns = await row.ReadAsync(change.Cancel) ? JsonSerializer.Deserialize<EventEarning[]>(row.GetString(0))! : null;
            if (earns is not null) stage = row.GetString(1);
        }
        if (earns is null) return await NothingAsync(change, fight);
        await DropOldAsync(change, now);
        // Asked now and not when the fight began, and of Progress/, whom the battle asks too for the rank.
        var wonBefore = earns.Any(earning => earning.OnlyFirstWin) && await WonBefore.AskAsync(change, stage);
        return [.. earns.Where(earning => !(earning.OnlyFirstWin && wonBefore)).Select(earning => Gift.Goods(earning.Gives.Item, earning.Gives.Count))];
    });

    /// <summary>The same with the giving.</summary>
    /// <param name="reason">A fixed name for the ledger, best the name of the call.</param>
    public async Task<Received> GiveAsync(Change change, IChangeRequest request, string reason, Guid fight) =>
        await box.GiveAsync(change, request, reason, await WonAsync(change, fight));

    private static SwitchKey KeyOf(string id) => new(SwitchKinds.Event, id);

    /// <summary>As SwitchGate refuses. What the player reads goes with it, under the name of the trailer: a job has no answer to put it in.</summary>
    private static RefusedException Closed(OffTime off, string code) => new(StatusCode.FailedPrecondition, code)
    {
        Data = { [SwitchedOff.Trailer] = MessagePackSerializer.Serialize(SwitchesService.Show(off), Wire.Options, CancellationToken.None) },
    };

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
    /// What a room still owes stays however long it takes. Only those of this player, the lock of the others is not held.
    /// </summary>
    private async Task DropOldAsync(Change change, DateTimeOffset now)
    {
        await using var drop = change.Command(
            """
            DELETE FROM event_fights e WHERE player_id = @me AND coalesce(paid_at, began_at) < @old
                AND NOT EXISTS (SELECT FROM room_fighters r WHERE r.fight_id = e.fight_id AND r.player_id = @me AND r.state IN ('fighting', 'owed'))
            """);
        drop.Parameters.AddWithValue("old", now.ToUniversalTime().AddDays(-server.Value.RequestDays));
        await drop.ExecuteNonQueryAsync(change.Cancel);
    }
}
