using Npgsql;

namespace Game.Server.Tests;

/// <summary>
/// Looks at the database from the side while the tests run, and writes down what it has been at for more than 15 seconds, and which session holds it up. Only read when a run failed
/// (scripts/check.d/40-server.sh): on 29 December 2026 a part of the check said nothing for 15 minutes and was stopped, and nobody could say where it had stood (T-236).
/// </summary>
internal sealed class StuckWatch : IAsyncDisposable
{
    public static readonly string File = Path.Combine(AppContext.BaseDirectory, "stuck.txt");

    /// <summary>It is written down after 15 to 20 seconds. So a call that gives up after 30 has already left its line.</summary>
    internal static readonly TimeSpan Every = TimeSpan.FromSeconds(5), TooLong = TimeSpan.FromSeconds(15);

    private readonly CancellationTokenSource _stop = new();
    private readonly Task _looks;

    public StuckWatch(string database, string? file = null, TimeSpan? every = null, TimeSpan? tooLong = null) =>
        _looks = LookAsync(database, file ?? File, every ?? Every, tooLong ?? TooLong);

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        await _looks;
        _stop.Dispose();
    }

    private async Task LookAsync(string database, string file, TimeSpan every, TimeSpan tooLong)
    {
        try
        {
            // Without a pool: it stands in nobody's way and nobody in its.
            await using var source = NpgsqlDataSource.Create(database + ";Pooling=false;Timeout=10;Command Timeout=10");
            while (true)
            {
                await Task.Delay(every, _stop.Token);
                try
                {
                    var lines = new List<string>();
                    await using var look = source.CreateCommand(
                        """
                        SELECT format('%s: session %s in %s, %s for %s s, waits for %s %s, held up by %s: %s', to_char(clock_timestamp(), 'HH24:MI:SS'), pid, datname, state,
                            round(extract(epoch FROM clock_timestamp() - coalesce(xact_start, query_start))), coalesce(wait_event_type, 'nothing'), coalesce(wait_event, ''),
                            pg_blocking_pids(pid), left(regexp_replace(query, '\s+', ' ', 'g'), 300))
                        FROM pg_stat_activity
                        WHERE datname IS NOT NULL AND pid <> pg_backend_pid() AND state <> 'idle' AND clock_timestamp() - coalesce(xact_start, query_start) > @long
                        ORDER BY xact_start
                        """);
                    look.Parameters.AddWithValue("long", tooLong);
                    await using (var rows = await look.ExecuteReaderAsync(_stop.Token))
                        while (await rows.ReadAsync(_stop.Token)) lines.Add(rows.GetString(0));
                    if (lines.Count > 0) await System.IO.File.AppendAllLinesAsync(file, lines, _stop.Token);
                }
                catch (Exception e) when (e is NpgsqlException or TimeoutException or IOException)
                {
                    // It is only a help. That it could not look says something too.
                    await System.IO.File.AppendAllLinesAsync(file, [$"{DateTime.UtcNow:HH:mm:ss}: could not look: {e.Message}"], _stop.Token);
                }
            }
        }
        catch (OperationCanceledException) { }
    }
}
