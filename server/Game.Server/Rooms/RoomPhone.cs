using Game.Contracts;

namespace Game.Server.Rooms;

/// <summary>One live connection of a player. The hub says what it asks for, one thing after the other. The room says what it sees.</summary>
/// <param name="cut">Ends the connection at once.</param>
/// <param name="session">The hash of the session it came with, as logins has it. Empty: there is none to look at.</param>
public sealed class RoomPhone(Guid player, Guid id, IRoomHubReceiver screen, Action cut, int perSecond, long now, IReadOnlyList<byte>? session = null, ILogger? log = null)
{
    /// <summary>So many refused in a row is no hurry any more, that is a program.</summary>
    private const int MostRefused = 200;

    private static readonly TimeSpan LastWords = TimeSpan.FromSeconds(1);

    private readonly Lock _cutting = new();
    private readonly int _most = 2 * perSecond * 1000; // 1/1000 of a message each
    private long _tokens = 2 * perSecond * 1000;
    private long _countedAt = now;
    private int _refused;
    private string? _closedFor;
    private long _heardAt = now;
    private long _lineAt = now;
    private long _goneAt;
    private long _appGoneAt;
    private volatile bool _isGone;
    private volatile LiveRoom? _room;

    public Guid Player { get; } = player;

    /// <summary>The connection, for the room.</summary>
    public Guid Id { get; } = id;

    /// <summary>Changed with the gate of that room held.</summary>
    public LiveRoom? Room
    {
        get => _room;
        set => _room = value;
    }

    public IReadOnlyList<byte> Session { get; } = session ?? [];

    /// <summary>The network says so. It never comes back.</summary>
    public bool IsGone => _isGone;

    /// <summary>When its line was there for the last time: its seat counts from here. Means something once it is gone.</summary>
    public long GoneAt => Volatile.Read(ref _goneAt);

    /// <summary>When its app was there for the last time: auto counts from here. Never after <see cref="GoneAt"/>.</summary>
    public long AppGoneAt => Volatile.Read(ref _appGoneAt);

    /// <summary>When its app said something for the last time: a request, or the answer to our question. For auto (13.4) only this counts.</summary>
    public long HeardAt => Volatile.Read(ref _heardAt);

    /// <summary>When anything at all came over its line. That keeps the connection, and with it the seat.</summary>
    public long LineAt => Volatile.Read(ref _lineAt);

    /// <summary>The fight in which auto plays for it, because it says nothing although its connection is there. Changed with the gate of its room held.</summary>
    public Guid? QuietIn { get; set; }

    /// <summary>The code with which we ended it, or null. From then on it has no say.</summary>
    public string? ClosedFor => Volatile.Read(ref _closedFor);

    /// <summary>Since when it has been in no room, as the last look found it. Only for that look.</summary>
    public long? IdleSince { get; set; }

    public void Heard(long at, bool isApp = true)
    {
        Volatile.Write(ref _lineAt, at);
        if (isApp) Volatile.Write(ref _heardAt, at);
    }

    /// <summary>May this phone ask for one thing more now? Whoever goes on and on is cut off.</summary>
    /// <param name="weight">How many ordinary messages it is worth.</param>
    public bool MayAsk(long now, int weight = 1)
    {
        _tokens = Math.Min(_most, _tokens + (Math.Max(0, now - _countedAt) * perSecond));
        _countedAt = now;
        Heard(now);
        if (_tokens < weight * 1000L)
        {
            if (++_refused >= MostRefused) Close(ErrorCodes.TooManyRequests);
            return false;
        }
        (_tokens, _refused) = (_tokens - (weight * 1000L), 0);
        return true;
    }

    /// <summary>Only puts it into the queue of this connection, so a slow phone holds up nobody. If the queue is too long, MagicOnion ends the connection.</summary>
    public void Show(Action<IRoomHubReceiver> what)
    {
        if (ClosedFor is not null || IsGone) return;
        try
        {
            what(screen);
        }
        catch (Exception e) when (e is InvalidOperationException or ObjectDisposedException)
        {
            // It ended at this very moment. OnDisconnected says so to the room.
        }
        catch (Exception e)
        {
            // From here on it would miss something. So it goes, and gets everything when it comes back. The room and the others go on.
            log?.LogError(e, "Player {Player} could not be told something. The connection is ended", Player);
            Close(RoomsErrorCodes.Broken);
        }
    }

    /// <param name="at">When its line was there for the last time.</param>
    /// <param name="appAt">When its app was. Null: as long.</param>
    public void Gone(long at, long? appAt = null)
    {
        Volatile.Write(ref _goneAt, at);
        Volatile.Write(ref _appGoneAt, appAt ?? at);
        lock (_cutting) _isGone = true;
    }

    /// <summary>Tells the player why, and ends the connection. The first reason counts.</summary>
    public void Close(string code)
    {
        if (Interlocked.CompareExchange(ref _closedFor, code, null) is not null || IsGone) return;
        try
        {
            screen.OnClosed(new() { Code = code, Ends = true });
        }
        catch (Exception e)
        {
            log?.LogDebug(e, "Player {Player} did not hear why the connection ends", Player); // gone already
        }
        _ = CutAsync();
    }

    /// <summary>The app hangs up by itself when it hears that. One that does not is cut off after a moment.</summary>
    private async Task CutAsync()
    {
        await Task.Delay(LastWords);
        // Together with Gone: Kestrel uses the same objects for the next call, and that one must not be cut off.
        lock (_cutting)
            if (!IsGone) cut();
    }
}
