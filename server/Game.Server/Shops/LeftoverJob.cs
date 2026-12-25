using System.ComponentModel.DataAnnotations;
using Game.Contracts;
using Game.Server.Box;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Wallet;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Game.Server.Shops;

/// <summary>The "Shops" section of the settings.</summary>
public sealed class ShopSettings
{
    /// <summary>How often the server looks for currency of events whose shop has closed. It also looks when one closes.</summary>
    [Range(1, 24 * 3600)] public int LeftoverSeconds { get; set; } = 3600;
}

/// <summary>
/// Turns what is left of an event's currency into gold once its shop has closed, and sends the gold by mail (ruling R45). It
/// always takes what it pays for, so a second run, on this server or another, finds nothing. Currency that comes later, from a
/// long battle, is turned on one of the next days.
/// </summary>
public sealed class LeftoverJob(
    NpgsqlDataSource database, IServiceScopeFactory scopes, ChangeHandler changes, IOptions<ShopSettings> settings, TimeProvider clock, ILogger<LeftoverJob> log) : BackgroundService
{
    private const string Reason = "Shops.Leftovers"; // in the ledger and the mail
    private const int PlayersAtOnce = 1000;

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        try
        {
            while (true)
            {
                await Task.Delay(await UntilNextAsync(), clock, stop);
                try
                {
                    await RunOnceAsync(stop);
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    log.LogError(e, "Turning left-over currency into gold did not finish. It goes on at the next look");
                }
            }
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
            // The server is stopping.
        }
    }

    /// <summary>All players, bite by bite, so that no statement grows with their number.</summary>
    /// <returns>How many players got something.</returns>
    public async Task<int> RunOnceAsync(CancellationToken cancel)
    {
        await using var scope = scopes.CreateAsyncScope();
        var events = scope.ServiceProvider.GetRequiredService<ShopsOfConfig>().Events;
        var closed = events.Plans.Where(plan => events.ShopCloses(plan) <= clock.GetUtcNow()).ToDictionary(plan => plan.Currency, StringComparer.Ordinal);
        if (closed.Count == 0) return 0;

        var (after, given, failed) = (Guid.Empty, 0, 0);
        while (true)
        {
            var (last, found) = await NextAsync(after, [.. closed.Keys], cancel);
            if (last is null) break;
            foreach (var (player, currency) in found)
            {
                try
                {
                    if (await TurnAsync(scope.ServiceProvider, closed[currency], player, cancel)) given++;
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    // Also when somebody used the request id of the job first (R45). Tomorrow it has another one.
                    log.LogError(e, "The left-over currency of event {Event} was not turned for player {Player}. The others go on, this one is tried again", closed[currency].Id, player);
                    failed++;
                }
            }
            after = last.Value;
        }
        if (given + failed > 0) log.LogInformation("Turned left-over currency of {Given} players into gold, {Failed} failed", given, failed);
        return given;
    }

    private async Task<bool> TurnAsync(IServiceProvider services, EventPlan plan, Guid player, CancellationToken cancel)
    {
        var (live, wallet, box) = (services.GetRequiredService<ShopsOfConfig>(), services.GetRequiredService<PlayerWallet>(), services.GetRequiredService<PlayerBox>());
        var day = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var done = false; // the stored answer of an earlier run is no work of this one
        try
        {
            await changes.RunForJobAsync($"{Reason}.{plan.Id}", day, player, async (change, request) =>
            {
                var (now, has) = (clock.GetUtcNow(), await ShopStore.LoadAsync(change));
                var (closes, newest) = await NewestAsync(change, live.Events, plan);
                // No more than one line of a mail can count: the rest tomorrow.
                if (now < closes || live.Shops.Turn(newest, Math.Min(has.Held(plan.Currency), int.MaxValue / newest.LeftoverGold), has.Held(live.Events.Rules.Gold)) is not { } turned)
                    throw new NothingNow();
                var (_, takes, gives) = turned;
                await wallet.TakeAsync(change, request, Reason, new Amount(takes.Item, takes.Count));
                var sent = await box.MailAsync(change, request, Reason, [Gift.Goods(gives.Item, gives.Count)]);
                await ShopStore.SaveAsync(change, request, turned, day, sent.Lines.Single().MailId, now);
                return done = true;
            }, cancel);
        }
        catch (NothingNow)
        {
            return false;
        }
        return done;
    }

    /// <summary>
    /// While a new config goes out, a server with the old one still runs. It must not turn currency of an event that has become
    /// longer, nor for less gold. The lock waits for a server that is just writing down the new events, and holds up the next.
    /// </summary>
    private static async Task<(DateTimeOffset Closes, EventPlan Plan)> NewestAsync(Change change, EventBook live, EventPlan plan)
    {
        await using (var hold = change.Command("LOCK TABLE event_books IN SHARE MODE")) await hold.ExecuteNonQueryAsync(change.Cancel);
        await using var read = change.Command("");
        if (await KeptBook.NewestAsync(read, change.Cancel) is not { } kept || kept.Plans.FirstOrDefault(other => other.Id == plan.Id) is not { } newest) return (live.ShopCloses(plan), plan);
        var (closes, later) = (live.ShopCloses(plan), kept.Events.ShopCloses(newest));
        return (closes > later ? closes : later, plan with { LeftoverGold = Math.Max(plan.LeftoverGold, newest.LeftoverGold) });
    }

    /// <summary>Undoes the change, so that the name of the job is not used up for this day.</summary>
    private sealed class NothingNow : Exception;

    /// <summary>
    /// The next players, and who of them has something left. Without a login the account was deleted: what is in its wallet stays
    /// there, and a change for it is refused.
    /// </summary>
    /// <returns>The last player of this bite. Null: there are no more.</returns>
    private async Task<(Guid? Last, List<(Guid Player, string Currency)> Found)> NextAsync(Guid after, string[] currencies, CancellationToken cancel)
    {
        await using var next = database.CreateCommand(
            """
            SELECT p.id, w.item FROM (SELECT id FROM players WHERE id > @after AND EXISTS (SELECT FROM logins WHERE player_id = players.id) ORDER BY id LIMIT @count) p
            LEFT JOIN wallet w ON w.player_id = p.id AND w.item = ANY(@currencies) AND w.amount > 0 ORDER BY p.id, w.item
            """);
        next.Parameters.AddWithValue("after", after);
        next.Parameters.AddWithValue("count", PlayersAtOnce);
        next.Parameters.AddWithValue("currencies", currencies);
        var (last, found) = ((Guid?)null, new List<(Guid, string)>());
        await using var row = await next.ExecuteReaderAsync(cancel);
        while (await row.ReadAsync(cancel))
        {
            last = row.GetGuid(0);
            if (!row.IsDBNull(1)) found.Add((last.Value, row.GetString(1)));
        }
        return (last, found);
    }

    /// <summary>To the next look, or to the moment when a shop closes if that is sooner.</summary>
    private async Task<TimeSpan> UntilNextAsync()
    {
        await using var scope = scopes.CreateAsyncScope();
        var (events, now) = (scope.ServiceProvider.GetRequiredService<ShopsOfConfig>().Events, clock.GetUtcNow());
        return events.Plans.Select(plan => events.ShopCloses(plan) - now).Where(left => left > TimeSpan.Zero)
            .Append(TimeSpan.FromSeconds(settings.Value.LeftoverSeconds)).Min() + TimeSpan.FromMilliseconds(50); // a timer may be a little early
    }
}
