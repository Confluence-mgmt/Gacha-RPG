using System.Buffers.Binary;

namespace Game.RoomBots;

/// <summary>
/// The server heard nothing from this phone for so long that auto may take over, and packets were really lost in that time. What the line itself saw, not what its plan makes likely.
/// </summary>
/// <param name="From">The tick on the screen when the last message reached the server. -1: before the fight.</param>
/// <param name="To">When the next one did. Null: the player hung up, fell silent or was through before that.</param>
public sealed record Hole(int From, int? To, int Ms);

/// <summary>What one line knows about the last message that got through. It has no clock of its own.</summary>
public sealed class LifeSigns(Action<Hole> found, int tick)
{
    /// <summary>So much sooner than the clock here says may the server be. In ticks also: when its loop is late, it has played fewer of them in the 3 seconds.</summary>
    public const int ClocksMs = 200;

    /// <summary>The 3 seconds of 13.4, less what the way from this line to the clock of the server can differ by on a busy machine.</summary>
    public const int LeastHoleMs = 3_000 - ClocksMs;

    /// <summary>
    /// A loss that explains 3 seconds without an answer. The server asks every second, so an answer comes at the most a second after the one before it, and what is more is held up on the way there or back: 2 seconds
    /// for both, so in one of them a second, without what jitter and timers take. One loss alone never costs so much, it takes two in a row at least.
    /// </summary>
    public const int LeastHeldMs = 800;

    private readonly Lock _gate = new();
    private readonly List<(long Sent, long Due)> _held = [];
    private (long Ms, int Tick) _last = (0, tick);
    private bool _isOver;

    /// <summary>The tick on the screen when the last message got through.</summary>
    public int LastTick
    {
        get
        {
            lock (_gate) return _last.Tick;
        }
    }

    /// <summary>Something was lost, and comes so much later.</summary>
    public void Held(long sent, long due)
    {
        lock (_gate) _held.Add((sent, due));
    }

    /// <summary>A message reaches the server now.</summary>
    public void Heard(long now, int tick) => Look(now, tick);

    /// <summary>From now on none will, because the plan says so.</summary>
    public void End(long now) => Look(now, null);

    private void Look(long now, int? tick)
    {
        lock (_gate)
        {
            if (_isOver) return;
            _isOver = tick is null;
            if (now - _last.Ms >= LeastHoleMs && _held.Exists(loss => loss.Due > _last.Ms && loss.Sent < now)) found(new(_last.Tick, tick, (int)(now - _last.Ms)));
            _held.RemoveAll(loss => loss.Due <= now);
            if (tick is { } there) _last = (now, there);
        }
    }
}

/// <summary>
/// Finds the messages in what a phone sends. Only a DATA frame with something in it carries one (RFC 9113, 4.1 and 6.1). PING, WINDOW_UPDATE and the like are HTTP/2 talking to itself: the hub never hears of them.
/// </summary>
/// <remarks>That is what counts for auto on the server: requests and answers. A beat that MagicOnion's client sends by itself does not count there, but the bots send none (it is off as long as nobody sets ClientHeartbeatInterval).</remarks>
public sealed class Frames
{
    private const int HeadLength = 9;

    private readonly byte[] _head = new byte[HeadLength];
    private int _left = "PRI * HTTP/2.0\r\n\r\nSM\r\n\r\n".Length; // of the frame. 3.4: every client begins with this
    private int _known;
    private bool _isData;

    /// <returns>True: a DATA frame came to its end in these bytes.</returns>
    public bool Read(ReadOnlySpan<byte> bytes)
    {
        var isMessage = false;
        while (!bytes.IsEmpty)
        {
            if (_left > 0)
            {
                var some = Math.Min(_left, bytes.Length);
                _left -= some;
                bytes = bytes[some..];
                isMessage |= _isData && _left == 0;
                continue;
            }
            var part = Math.Min(HeadLength - _known, bytes.Length);
            bytes[..part].CopyTo(_head.AsSpan(_known));
            _known += part;
            bytes = bytes[part..];
            if (_known < HeadLength) continue;
            _known = 0;
            _left = (int)(BinaryPrimitives.ReadUInt32BigEndian(_head) >> 8);
            _isData = _head[3] == 0;
        }
        return isMessage;
    }
}
