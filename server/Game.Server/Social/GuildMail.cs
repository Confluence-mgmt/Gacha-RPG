using Game.Contracts;
using Game.Server.Box;
using Game.Server.Data;
using Game.Server.Hosting;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Game.Server.Social;

/// <summary>
/// Sends the rewards of the weekly goal, each in a change of the player who gets it (ruling R45). The row in guild_pays says
/// that it was sent, in the same transaction. So a second run, on this server or another, sends nothing, on whatever day.
/// </summary>
public sealed class GuildMail(NpgsqlDataSource database, IServiceScopeFactory scopes, ChangeHandler changes, IOptions<GuildSettings> settings, TimeProvider clock, ILogger<GuildMail> log) : BackgroundService
{
    private const string Reason = "Guild.Goal"; // in the mail and the ledger
    private const int AtOnce = 500;

    private readonly Retries<DuePay> retries = new(clock);

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        try
        {
            while (true)
            {
                await Task.Delay(TimeSpan.FromSeconds(settings.Value.GoalSeconds), clock, stop);
                try
                {
                    await RunOnceAsync(stop);
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    log.LogError(e, "Sending the rewards of the guilds did not finish. It goes on at the next look");
                }
            }
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
            // The server is stopping.
        }
    }

    /// <returns>How many mails went out.</returns>
    public async Task<int> RunOnceAsync(CancellationToken cancel)
    {
        await using var scope = scopes.CreateAsyncScope();
        var box = scope.ServiceProvider.GetRequiredService<PlayerBox>();
        var (after, sent) = (default(DuePay), 0);
        while (true)
        {
            IReadOnlyList<DuePay> next;
            await using (var connection = await database.OpenConnectionAsync(cancel))
                next = await GuildStore.DueAsync(sql => new(sql, connection), after, AtOnce, cancel);
            if (next.Count == 0) return sent;
            foreach (var due in next.Where(due => !retries.Waits(due)))
            {
                try
                {
                    if (await SendAsync(box, due, cancel)) sent++;
                    retries.Worked(due);
                }
                catch (RefusedException e) when (e.Message == ErrorCodes.RequestIdReused)
                {
                    // Somebody used the request id of the job first (R45). Tomorrow it has another one.
                    log.LogWarning("Step {Step} of the week {Week} was not sent to player {Player}: the request id of today is used. The next try is at {Until}", due.Step, due.Week, due.Player, retries.FailedForToday(due));
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    log.LogError(e, "Step {Step} of the week {Week} was not sent to player {Player}. The others go on, the next try is at {Until}", due.Step, due.Week, due.Player, retries.Failed(due));
                }
            }
            after = next[^1];
        }
    }

    private async Task<bool> SendAsync(PlayerBox box, DuePay due, CancellationToken cancel)
    {
        var done = false; // the stored answer of an earlier run is no work of this one
        await changes.RunForJobAsync($"{Reason}.{due.Week:yyyy-MM-dd}.{due.Step}", DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime), due.Player, async (change, request) =>
        {
            var gives = await GuildStore.MailedAsync(change.Command, due, await FriendStore.NowAsync(change.Command, change.Cancel), change.Cancel);
            if (gives.Count == 0) return false;
            await box.MailAsync(change, request, Reason, [.. gives.Select(item => Gift.Goods(item.Item, item.Count))]);
            return done = true;
        }, cancel);
        return done;
    }
}
