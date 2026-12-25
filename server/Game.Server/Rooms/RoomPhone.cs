using Game.Contracts;

namespace Game.Server.Rooms;

/// <summary>One live connection of a player. The hub says what it asks for, one thing after the other. The room says what it sees.</summary>
/// <param name="cut">Ends the connection at once.</param>
internal sealed class RoomPhone(Guid player, Guid id, IRoomHubReceiver screen, Action cut, int perSecond, long now)
{
    /// <summary>So many refused in a row is no hurry any more, that is a program.</summary>
    private const int MostRefused = 200;

    private static readonly TimeSpan LastWords = TimeSpan.FromSeconds(1);

    private readonly Lock _cutting = new();
    private readonly int _most = 2 * perSecond * 1000; // 1/1000 of a message each
    private long _tokens = 2 * perSecond * 1000;
    private long _countedAt = now;
    private int _refused;
    private int _closed;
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

    /// <summary>The network says so. It never comes back.</summary>
    public bool IsGone => _isGone;

    public bool IsClosed => Volatile.Read(ref _closed) != 0;

    /// <summary>Since when it has been in no room, as the last look found it. Only for that look.</summary>
    public long? IdleSince { get; set; }

    /// <summary>May this phone ask for one thing more now? Whoever goes on and on is cut off.</summary>
    /// <param name="weight">How many ordinary messages it is worth.</param>
    public bool MayAsk(long now, int weight = 1)
    {
        _tokens = Math.Min(_most, _tokens + (Math.Max(0, now - _countedAt) * perSecond));
        _countedAt = now;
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
        if (IsClosed || IsGone) return;
        try
        {
            what(screen);
        }
        catch (Exception e) when (e is InvalidOperationException or ObjectDisposedException)
        {
            // It ended at this very moment. OnDisconnected says so to the room.
        }
    }

    public void Gone()
    {
        lock (_cutting) _isGone = true;
    }

    /// <summary>Tells the player why, and ends the connection. The first reason counts.</summary>
    public void Close(string code)
    {
        if (Interlocked.Exchange(ref _closed, 1) != 0 || IsGone) return;
        try
        {
            screen.OnClosed(new() { Code = code, Ends = true });
        }
        catch (Exception e) when (e is InvalidOperationException or ObjectDisposedException)
        {
            // Gone already.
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
