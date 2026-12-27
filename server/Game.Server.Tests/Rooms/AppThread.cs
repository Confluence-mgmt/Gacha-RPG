namespace Game.Server.Tests.Rooms;

/// <summary>The main thread of an app, as MagicOnion's client meets it in Unity: what it is to do there waits as long as the app stands still, in the background for example.</summary>
internal sealed class AppThread : SynchronizationContext
{
    /// <summary>How often MagicOnion's client sends a beat of its own then. In real time.</summary>
    public static readonly TimeSpan OwnBeat = TimeSpan.FromMilliseconds(20);

    private readonly Lock _gate = new();
    private readonly Queue<(SendOrPostCallback What, object? With)> _waiting = [];
    private bool _isFrozen;

    public void Freeze()
    {
        lock (_gate) _isFrozen = true;
    }

    public void Thaw()
    {
        lock (_gate)
        {
            _isFrozen = false;
            while (_waiting.TryDequeue(out var next)) next.What(next.With);
        }
    }

    /// <summary>Begins on this thread what connects: MagicOnion's client keeps the one on which that happens.</summary>
    public Task<T> Connect<T>(Func<Task<T>> begin)
    {
        var before = Current;
        SetSynchronizationContext(this);
        try
        {
            return begin();
        }
        finally
        {
            SetSynchronizationContext(before);
        }
    }

    public override void Post(SendOrPostCallback d, object? state)
    {
        lock (_gate)
        {
            if (_isFrozen) _waiting.Enqueue((d, state));
            else d(state);
        }
    }

    public override SynchronizationContext CreateCopy() => this;
}
