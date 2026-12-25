namespace Game.Server.Arena;

/// <summary>
/// Tries come back with the time that passed, counted from a time stamp. The same way as energy. A "now" before the last count
/// gives nothing and takes nothing. The wait goes on from where the last try came, so its begun part is never lost. A new
/// speed or cap in the config counts from the next change.
/// </summary>
internal static class TryBook
{
    public static TriesNow Look(TryState state, DateTimeOffset now)
    {
        var counted = Count(state, now);
        return new(counted.Left, counted.Cap, counted.Left >= counted.Cap ? null : counted.CountedAt.AddMilliseconds(counted.RegenMs));
    }

    /// <summary>Null: there is none.</summary>
    public static TryState? Use(TryState state, ArenaRules rules, DateTimeOffset now)
    {
        var counted = Settle(state, rules, now);
        return counted.Left < 1 ? null : counted with { Left = counted.Left - 1 };
    }

    /// <summary>Counts up to now as it was saved, and goes on with the numbers of the config. A begun wait keeps its share.</summary>
    public static TryState Settle(TryState state, ArenaRules rules, DateTimeOffset now)
    {
        var counted = Count(state, now) with { Cap = rules.StoredTries };
        if (counted.RegenMs == rules.TryRegenMs || now < counted.CountedAt) return counted;
        var waited = (Int128)(now - counted.CountedAt).Ticks * rules.TryRegenMs / counted.RegenMs;
        return counted with { CountedAt = now.AddTicks(-(long)waited), RegenMs = rules.TryRegenMs };
    }

    private static TryState Count(TryState state, DateTimeOffset now)
    {
        if (state.Left < 0 || state.RegenMs < 1 || state.Cap < 1) throw new ArgumentException($"{state} cannot be", nameof(state));
        if (now <= state.CountedAt) return state;
        if (state.Left >= state.Cap) return state with { CountedAt = now };
        var regen = state.RegenMs * TimeSpan.TicksPerMillisecond;
        var came = (now - state.CountedAt).Ticks / regen;
        return came >= state.Cap - state.Left
            ? state with { Left = state.Cap, CountedAt = now }
            : state with { Left = state.Left + (int)came, CountedAt = state.CountedAt.AddTicks(came * regen) };
    }
}
