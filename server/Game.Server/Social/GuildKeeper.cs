using Game.Server.Data;
using Game.Server.Hosting;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Game.Server.Social;

/// <summary>
/// Counts wins that nobody has counted yet, each few seconds. Once a night a leader who is gone is replaced, whoever can be in
/// no guild any more is out, and old raids are taken away. It gives nothing itself: what is due is one row for each player,
/// week and step, and <see cref="GuildMail"/> sends it.
/// </summary>
[WritingJob("Everything is read again under the lock of the guild, and a win is counted once and marked in the same transaction, so a second run finds nothing to do")]
public sealed class GuildKeeper(NpgsqlDataSource database, IServiceScopeFactory scopes, IOptions<GuildSettings> settings, TimeProvider clock, ILogger<GuildKeeper> log) : BackgroundService
{
    private const int GuildsAtOnce = 200;
    private const int PlayersAtOnce = 2_000;
    private const int RaidsAtOnce = 5_000;

    private readonly Retries<Guid> retries = new(clock);

    /// <summary>Two loops: with many guilds the night takes long, and nobody's reward waits for it.</summary>
    protected override Task ExecuteAsync(CancellationToken stop)
    {
        var night = NextNight(clock.GetUtcNow(), settings.Value.LeaderHourUtc);
        return Task.WhenAll(LoopAsync(() => RunOnceAsync(false, stop), stop), LoopAsync(NightAsync, stop));

        // Looks at the clock each time, and does not sleep until then: a clock that is put right counts at once.
        async Task NightAsync()
        {
            if (clock.GetUtcNow() < night) return;
            night = clock.GetUtcNow().AddHours(1); // if it fails
            await RunOnceAsync(true, stop);
            night = NextNight(clock.GetUtcNow(), settings.Value.LeaderHourUtc);
        }
    }

    private async Task LoopAsync(Func<Task> work, CancellationToken stop)
    {
        try
        {
            while (true)
            {
                await Task.Delay(TimeSpan.FromSeconds(settings.Value.GoalSeconds), clock, stop);
                try
                {
                    await work();
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    log.LogError(e, "Looking after the guilds did not finish. It goes on at a later look");
                }
            }
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
            // The server is stopping.
        }
    }

    /// <param name="night">The work of the night. Else only wins are counted.</param>
    /// <returns>How many guilds were another one afterwards.</returns>
    public async Task<int> RunOnceAsync(bool night, CancellationToken cancel)
    {
        await using var scope = scopes.CreateAsyncScope();
        var services = scope.ServiceProvider;
        // Asked for first, so that each round is a part of its own for the watch of the tests (OneConnection.BeginPart): the other loop runs beside it.
        var store = services.GetRequiredService<GuildStore>();
        if (!night) return await EachAsync(services, true, GuildStore.GuildsWithWinsAsync, cancel);

        // Only guilds in which there is something to do get a lock.
        var changed = await TakeOutAsync(services, cancel);
        var time = await AskAsync(FriendStore.NowAsync, cancel);
        changed += await EachAsync(services, false, (command, after, most, stop) => store.WithoutLeaderAsync(command, after, most, time, stop), cancel);
        var raids = await TidyAsync(store, time, cancel);
        log.LogInformation("Looked after the guilds: {Changed} changed, {Raids} old raids taken away", changed, raids);
        return changed;
    }

    /// <summary>When the work of the night is next, after this moment.</summary>
    internal static DateTimeOffset NextNight(DateTimeOffset now, int hourUtc)
    {
        var today = new DateTimeOffset(now.UtcDateTime.Date, TimeSpan.Zero).AddHours(hourUtc);
        return today > now ? today : today.AddDays(1);
    }

    /// <summary>Whoever can be in no guild any more is out, also when nobody of the guild calls.</summary>
    private async Task<int> TakeOutAsync(IServiceProvider services, CancellationToken cancel)
    {
        var people = services.GetRequiredService<SocialPeople>();
        var (after, changed) = (Guid.Empty, 0);
        while (true)
        {
            var from = after;
            var (members, known) = await AskAsync(async (command, stop) =>
            {
                var some = await GuildStore.MembersAsync(command, from, PlayersAtOnce, stop);
                return (some, await people.ReadAsync(command, some.Select(member => member.Player), await FriendStore.NowAsync(command, stop), stop));
            }, cancel);
            if (members.Count == 0 || known.GuildsAreOff) return changed;
            foreach (var guild in members.Where(member => known.GuildEnds(member.Player) != null).Select(member => member.Guild).Distinct())
                if (await TryAsync(services, guild, cancel)) changed++;
            after = members[^1].Player;
        }
    }

    /// <param name="waits">One that failed before is left out until it is worth another try.</param>
    private async Task<int> EachAsync(IServiceProvider services, bool waits, Func<Func<string, NpgsqlCommand>, Guid, int, CancellationToken, Task<IReadOnlyList<Guid>>> find, CancellationToken cancel)
    {
        var (after, changed) = (Guid.Empty, 0);
        while (true)
        {
            var from = after;
            var next = await AskAsync((command, stop) => find(command, from, GuildsAtOnce, stop), cancel);
            if (next.Count == 0) return changed;
            foreach (var guild in next.Where(guild => !waits || !retries.Waits(guild)))
                if (await TryAsync(services, guild, cancel)) changed++;
            after = next[^1];
        }
    }

    private async Task<bool> TryAsync(IServiceProvider services, Guid guild, CancellationToken cancel)
    {
        try
        {
            var changed = await KeepAsync(services, guild, cancel);
            retries.Worked(guild);
            return changed;
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            log.LogError(e, "Guild {Guild} was not looked after. The others go on, the next try is at {Until}", guild, retries.Failed(guild));
            return false;
        }
    }

    /// <summary>In small bites, so that no transaction is long.</summary>
    private async Task<long> TidyAsync(GuildStore store, DateTimeOffset now, CancellationToken cancel)
    {
        var all = 0L;
        while (true)
        {
            await using var connection = await database.OpenConnectionAsync(cancel);
            await using var transaction = await connection.BeginWriteAsync(cancel);
            var gone = await store.TidyWinsAsync(sql => new(sql, connection, transaction), RaidsAtOnce, now, cancel);
            await transaction.CommitAsync(CancellationToken.None);
            all += gone;
            if (gone < RaidsAtOnce) return all;
        }
    }

    private async Task<T> AskAsync<T>(Func<Func<string, NpgsqlCommand>, CancellationToken, Task<T>> ask, CancellationToken cancel)
    {
        await using var connection = await database.OpenConnectionAsync(cancel);
        return await ask(sql => new(sql, connection), cancel);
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
}
