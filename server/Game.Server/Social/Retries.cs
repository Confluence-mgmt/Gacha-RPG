using System.Collections.Concurrent;

namespace Game.Server.Social;

/// <summary>
/// What did not work in a job, and from when on it is worth another try. Without it one broken row would be tried at every look,
/// with a trace in the log each time. Only in memory: another server or a new start tries it once more, which does no harm.
/// </summary>
internal sealed class Retries<TKey>(TimeProvider clock) where TKey : notnull
{
    private static readonly TimeSpan First = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan Longest = TimeSpan.FromDays(1);

    private readonly ConcurrentDictionary<TKey, (DateTimeOffset Until, TimeSpan Wait)> failed = [];

    public bool Waits(TKey key) => failed.TryGetValue(key, out var one) && one.Until > clock.GetUtcNow();

    public void Worked(TKey key) => failed.TryRemove(key, out _);

    /// <summary>A minute, then twice as long each time, a day at most.</summary>
    /// <returns>From when on it is tried again.</returns>
    public DateTimeOffset Failed(TKey key)
    {
        var now = clock.GetUtcNow();
        return failed.AddOrUpdate(key, _ => (now + First, First), (_, old) => old.Wait * 2 is var wait && wait < Longest ? (now + wait, wait) : (now + Longest, Longest)).Until;
    }

    /// <summary>It cannot work before the next day (UTC).</summary>
    public DateTimeOffset FailedForToday(TKey key)
    {
        var next = new DateTimeOffset(clock.GetUtcNow().UtcDateTime.Date.AddDays(1), TimeSpan.Zero);
        failed[key] = (next, First);
        return next;
    }
}
