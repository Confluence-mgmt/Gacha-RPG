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
    [Range(1, 24 * 60)] public int LeftoverMinutes { get; set; } = 60;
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
        await changes.RunForJobAsync($"{Reason}.{plan.Id}", day, player, async (change, request) =>
        {
            var (now, has) = (clock.GetUtcNow(), await ShopStore.LoadAsync(change));
            var turned = live.Shops.TurnLeftovers(Held, now);
            if (turned.Count == 0) return false;
            var (_, takes, gives) = turned.Single();
            await wallet.TakeAsync(change, request, Reason, new Amount(takes.Item, takes.Count));
            var sent = await box.MailAsync(change, request, Reason, [Gift.Goods(gives.Item, gives.Count)]);
            await ShopStore.SaveAsync(change, request, turned.Single(), day, sent.Lines.Single().MailId, now);
            return done = true;

            // Only this event, because each has a change of its own. And no more than one line of a mail can count: the rest tomorrow.
            long Held(string item) => item == plan.Currency ? Math.Min(has.Held(item), int.MaxValue / plan.LeftoverGold)
                : live.Events.Plans.Any(other => other.Currency == item) ? 0 : has.Held(item);
        }, cancel);
        return done;
    }

    /// <summary>The next players, and who of them has something left.</summary>
    /// <returns>The last player of this bite. Null: there are no more.</returns>
    private async Task<(Guid? Last, List<(Guid Player, string Currency)> Found)> NextAsync(Guid after, string[] currencies, CancellationToken cancel)
    {
        await using var next = database.CreateCommand(
            """
            SELECT p.id, w.item FROM (SELECT id FROM players WHERE id > @after ORDER BY id LIMIT @count) p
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
            .Append(TimeSpan.FromMinutes(settings.Value.LeftoverMinutes)).Min() + TimeSpan.FromMilliseconds(50); // a timer may be a little early
    }
}
