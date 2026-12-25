using System.Collections.Immutable;

namespace Game.Server.Daily;

/// <summary>Rewards for days with a login, one after the other. A day without a login does not lose the place.</summary>
/// <param name="Repeats">After the last day it starts again. If not, it is for new accounts and ends.</param>
/// <param name="Days">What the player gets on the first day with a login, the second, and so on.</param>
public sealed record LoginTrack(string Id, bool Repeats, IReadOnlyList<IReadOnlyList<ItemAmount>> Days);

/// <param name="LastDay">The last day that was claimed. Null: none yet.</param>
/// <param name="Claimed">How many days so far.</param>
public sealed record LoginState(DateOnly? LastDay = null, int Claimed = 0);

/// <param name="Gets">Of all tracks together, each item once.</param>
public sealed record LoginChange(LoginState After, IReadOnlyList<ItemAmount> Gets);

/// <param name="Claimed">So many of its days, from the first. After the last one all of them, until the next day begins.</param>
public sealed record LoginTrackNow(LoginTrack Track, int Claimed);

/// <param name="NextAt">Null: a reward can be claimed now.</param>
/// <param name="Tracks">Without those that are over.</param>
public sealed record LoginNow(DateTimeOffset? NextAt, IReadOnlyList<LoginTrackNow> Tracks);

/// <summary>The reward for coming back, once each day. All tracks run side by side.</summary>
public sealed class LoginBook
{
    private readonly GameCalendar calendar;
    private readonly ImmutableArray<LoginTrack> tracks;

    /// <exception cref="ArgumentException">The tracks make no sense.</exception>
    public LoginBook(IReadOnlyList<LoginTrack> tracks, GameCalendar calendar)
    {
        ArgumentNullException.ThrowIfNull(tracks);
        ArgumentNullException.ThrowIfNull(calendar);
        Need(tracks.All(track => track != null), "an empty entry in the list of tracks");
        Need(tracks.DistinctBy(track => track.Id, StringComparer.Ordinal).Count() == tracks.Count, "a track is there twice");
        Need(tracks.Any(track => track.Repeats), "no track repeats, so one day a login gives nothing");
        foreach (var track in tracks)
        {
            Need(!string.IsNullOrWhiteSpace(track.Id) && track.Days is { Count: > 0 }, "a track has no id or no days");
            Need(track.Days.All(Amounts.Good), $"{track.Id}: a day has no reward or a broken one");
        }
        this.calendar = calendar;
        this.tracks = [.. tracks.Select(track => track with { Days = [.. track.Days.Select(day => day.ToImmutableArray())] })];

        static void Need(bool good, string problem)
        {
            if (!good) throw new ArgumentException(problem, nameof(tracks));
        }
    }

    public DailyAnswer<LoginChange> Claim(LoginState state, DateTimeOffset now)
    {
        Check(state);
        var today = calendar.DayOf(now);
        if (state.LastDay >= today) return DailyAnswer<LoginChange>.No(DailyRefusal.AlreadyClaimed);
        var gets = tracks
            .Where(track => track.Repeats || state.Claimed < track.Days.Count)
            .SelectMany(track => track.Days[state.Claimed % track.Days.Count]);
        return DailyAnswer<LoginChange>.Yes(new(new(today, checked(state.Claimed + 1)), Amounts.Merge(gets)));
    }

    /// <summary>For the screen.</summary>
    public LoginNow Look(LoginState state, DateTimeOffset now)
    {
        Check(state);
        var done = state.LastDay >= calendar.DayOf(now);
        // On the day of a claim the calendar still shows the round to which that claim belongs.
        var shown = done ? state.Claimed - 1 : state.Claimed;
        return new(done ? calendar.StartOf(state.LastDay!.Value.AddDays(1)) : null,
        [
            .. tracks.Where(track => track.Repeats || shown < track.Days.Count)
                .Select(track => new LoginTrackNow(track, (shown % track.Days.Count) + (done ? 1 : 0))),
        ]);
    }

    private static void Check(LoginState state)
    {
        if (state.Claimed < 0 || state.LastDay == null != (state.Claimed == 0)) throw new ArgumentException($"{state} cannot be", nameof(state));
    }
}
