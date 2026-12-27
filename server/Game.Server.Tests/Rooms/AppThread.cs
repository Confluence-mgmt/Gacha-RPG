namespace Game.Server.Tests.Rooms;

/// <summary>The main thread of an app, as MagicOnion's client meets it in Unity: what it is to do there waits as long as the app stands still, in the background for example.</summary>
internal sealed class AppThread : SynchronizationContext
{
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
