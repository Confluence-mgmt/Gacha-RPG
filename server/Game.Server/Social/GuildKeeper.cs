using Game.Server.Data;
using Game.Server.Hosting;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Game.Server.Social;

/// <summary>
/// Counts wins that nobody has counted yet, each few seconds, and once a night looks after every guild: a leader who is gone is
/// replaced, and whoever can be in no guild any more is out. It gives nothing itself: what is due is one row for each player,
/// week and step, and <see cref="GuildMail"/> sends it.
/// </summary>
[WritingJob("Everything is read again under the lock of the guild, and a win is counted once and marked in the same transaction, so a second run finds nothing to do")]
public sealed class GuildKeeper(NpgsqlDataSource database, IServiceScopeFactory scopes, IOptions<GuildSettings> settings, TimeProvider clock, ILogger<GuildKeeper> log) : BackgroundService
{
    private const int GuildsAtOnce = 200;

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        var night = NextNight();
        try
        {
            while (true)
            {
                await Task.Delay(TimeSpan.FromSeconds(settings.Value.GoalSeconds), clock, stop);
                try
                {
                    await RunOnceAsync(false, stop);
                    if (clock.GetUtcNow() < night) continue;
                    await RunOnceAsync(true, stop);
                    night = NextNight();
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    log.LogError(e, "Looking after the guilds did not finish. It goes on at the next look");
                }
            }
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
            // The server is stopping.
        }
    }

    /// <param name="all">Every guild, not only those with new wins.</param>
    /// <returns>How many were another one afterwards.</returns>
    public async Task<int> RunOnceAsync(bool all, CancellationToken cancel)
    {
        await using var scope = scopes.CreateAsyncScope();
        var (after, changed, failed) = (Guid.Empty, 0, 0);
        while (true)
        {
            IReadOnlyList<Guid> next;
            await using (var connection = await database.OpenConnectionAsync(cancel))
            {
                NpgsqlCommand Command(string sql) => new(sql, connection);
                next = all ? await GuildStore.AllGuildsAsync(Command, after, GuildsAtOnce, cancel) : await GuildStore.GuildsWithWinsAsync(Command, after, GuildsAtOnce, cancel);
            }
            if (next.Count == 0) break;
            foreach (var guild in next)
            {
                try
                {
                    if (await KeepAsync(scope.ServiceProvider, guild, cancel)) changed++;
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    log.LogError(e, "Guild {Guild} was not looked after. The others go on, this one is tried again", guild);
                    failed++;
                }
            }
            after = next[^1];
        }
        if (all) log.LogInformation("Looked after the guilds: {Changed} changed, {Failed} failed", changed, failed);
        return changed;
    }

    private async Task<bool> KeepAsync(IServiceProvider services, Guid id, CancellationToken cancel)
    {
        var (terms, store, people, calendar) = (services.GetRequiredService<GuildTerms>(), services.GetRequiredService<GuildStore>(), services.GetRequiredService<SocialPeople>(), services.GetRequiredService<GuildClock>());
        await using var connection = await database.OpenConnectionAsync(cancel);
        await using var transaction = await connection.BeginWriteAsync(cancel);
        if (!await GuildStore.LockAsync(Command, id, cancel)) return false;
        var now = calendar.At(await FriendStore.NowAsync(Command, cancel));
        var row = (await store.ReadAsync(Command, [id], now.Now, cancel)).Single();
        var guild = new GuildNow(row, await people.ReadAsync(Command, row.Everybody(), now.Now, cancel), new GuildHall(terms.Guild), calendar, now);
        guild.ReplaceLeader();
        if (!guild.HasNews) return false;
        await guild.SaveAsync(Command, cancel);
        await transaction.CommitAsync(CancellationToken.None);
        return true;

        NpgsqlCommand Command(string sql) => new(sql, connection, transaction);
    }

    private DateTimeOffset NextNight()
    {
        var now = clock.GetUtcNow();
        var today = new DateTimeOffset(now.UtcDateTime.Date, TimeSpan.Zero).AddHours(settings.Value.LeaderHourUtc);
        return today > now ? today : today.AddDays(1);
    }
}
