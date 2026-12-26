namespace Game.Server.Data;

/// <summary>
/// Says that the clock of this server is wrong: at once, then once a minute with the number of refused calls, and the rest
/// when the server stops. A line for each call would fill the log and the phone of whoever gets the alarms.
/// </summary>
public sealed class WrongClock(TimeProvider clock, ILogger<WrongClock> log) : IDisposable
{
    private static readonly TimeSpan BetweenLines = TimeSpan.FromMinutes(1);

    private readonly Lock _gate = new();
    private ITimer? _nextLine;
    private int _refused;
    private DateTimeOffset _now, _databaseNow;

    /// <summary>One call was refused because of it.</summary>
    public void Refused(DateTimeOffset now, DateTimeOffset databaseNow)
    {
        lock (_gate)
        {
            _refused++;
            (_now, _databaseNow) = (now, databaseNow);
            if (_nextLine is not null) return;
            Say();
            _nextLine = clock.CreateTimer(_ => AMinuteLater(), null, BetweenLines, BetweenLines);
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_refused > 0) Say();
            _nextLine?.Dispose();
        }
    }

    private void AMinuteLater()
    {
        lock (_gate)
        {
            if (_refused > 0)
            {
                Say();
                return;
            }
            _nextLine?.Dispose(); // nobody was refused for a minute, so the next one is news again
            _nextLine = null;
        }
    }

    private void Say()
    {
        log.LogCritical("The clock of this server is at {Now:O}, that of the database at {Database:O}. It changes nothing for any player until it is right. Calls refused since the last such line: {Count}", _now, _databaseNow, _refused);
        _refused = 0;
    }
}
