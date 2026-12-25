using System.Collections.Immutable;

namespace Game.Server.Daily;

public enum MissionPeriod { Daily, Weekly }

/// <summary>A mission as /config has it. For another period give it a new id: progress belongs to id and period.</summary>
/// <param name="Counts">The kind of event that moves it on.</param>
/// <param name="Goal">So many of them.</param>
public sealed record Mission(string Id, MissionPeriod Period, string Counts, int Goal, IReadOnlyList<ItemAmount> Gets);

/// <summary>Something that a player did, as another feature reports it.</summary>
/// <param name="Id">The same for the same event, however often it is reported. For example that of the battle.</param>
/// <param name="At">When it happened by the clock of the server. It counts for that day, also when it is reported later.</param>
public sealed record MissionEvent(string Id, string Kind, int Count, DateTimeOffset At);

/// <summary>How far one mission is on one day or in one week.</summary>
/// <param name="From">The day, or the first day of the week.</param>
/// <param name="Finished">Stays true when the config asks for more later.</param>
public sealed record MissionRow(string Mission, MissionPeriod Period, DateOnly From, int Done, bool Finished = false, bool Claimed = false);

/// <param name="Day">The latest day that anything was saved for. Null: nothing yet. A clock that goes back never opens an older one again.</param>
/// <param name="Week">The same for weeks.</param>
/// <param name="Rows">Those that are over for good are left out.</param>
public sealed record MissionState(DateOnly? Day, DateOnly? Week, IReadOnlyList<MissionRow> Rows)
{
    public static MissionState Empty { get; } = new(null, null, []);
}

/// <param name="Gets">Each item once. Empty when an event was counted.</param>
public sealed record MissionChange(MissionState After, IReadOnlyList<ItemAmount> Gets);

/// <param name="Done">Never more than the goal.</param>
/// <param name="EndsAt">From then on nothing can move it on.</param>
public sealed record MissionLine(Mission Mission, DateOnly From, int Done, bool Finished, bool Claimed, DateTimeOffset EndsAt);

/// <summary>
/// Counts what players do and gives each reward once. No clock and no database in here, and nothing is changed. An exception
/// means broken content or a broken caller.
/// </summary>
public sealed class MissionBook
{
    private readonly GameCalendar calendar;
    private readonly ImmutableArray<Mission> missions;
    private readonly ImmutableHashSet<string> kinds;
    private readonly int claimableAfter;

    /// <param name="missions">In the order of the screen.</param>
    /// <param name="eventKinds">All that the features report. A mission for anything else could never be done.</param>
    /// <param name="claimableAfter">
    /// For so many more days, or weeks, the reward of a finished mission can still be fetched. 0: it is lost when the day ends.
    /// </param>
    /// <exception cref="ArgumentException">The missions make no sense.</exception>
    public MissionBook(IReadOnlyList<Mission> missions, IEnumerable<string> eventKinds, int claimableAfter, GameCalendar calendar)
    {
        kinds = eventKinds.ToImmutableHashSet(StringComparer.Ordinal);
        Need(claimableAfter >= 0, "rewards end before the day does");
        Need(missions.DistinctBy(mission => mission.Id, StringComparer.Ordinal).Count() == missions.Count, "a mission is there twice");
        foreach (var mission in missions)
        {
            Need(!string.IsNullOrWhiteSpace(mission.Id) && Enum.IsDefined(mission.Period), $"{mission.Id}: no id, or a period that is not there");
            Need(mission.Counts != null && kinds.Contains(mission.Counts), $"{mission.Id}: nobody reports {mission.Counts}");
            Need(mission.Goal >= 1 && Amounts.Good(mission.Gets), $"{mission.Id}: nothing to do, or no reward or a broken one");
        }
        this.missions = [.. missions.Select(mission => mission with { Gets = [.. mission.Gets] })];
        this.claimableAfter = claimableAfter;
        this.calendar = calendar;

        static void Need(bool good, string problem)
        {
            if (!good) throw new ArgumentException(problem, nameof(missions));
        }
    }

    /// <summary>Counts an event for every mission that waits for its kind.</summary>
    /// <param name="counted">The ids of events counted before: at least this one, if it was. Save the id together with the change.</param>
    public DailyAnswer<MissionChange> Record(MissionState state, MissionEvent what, IReadOnlySet<string> counted, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(what.Id) || what.Count < 1) throw new ArgumentException($"{what} cannot be", nameof(what));
        if (!kinds.Contains(what.Kind)) throw new ArgumentException($"{what.Kind} is not in the list of event kinds", nameof(what));
        if (counted.Contains(what.Id)) return DailyAnswer<MissionChange>.No(DailyRefusal.AlreadyCounted);
        var open = Open(state, now);
        var at = what.At < now ? what.At : now;
        if (at < Oldest(open, now)) return DailyAnswer<MissionChange>.No(DailyRefusal.TooOld);

        List<MissionRow> rows = [.. open.Rows];
        foreach (var mission in missions.Where(mission => mission.Counts == what.Kind))
        {
            // Right after the clock or the start of the day was put back, "now" is in a day before the one that is open.
            var from = Term(mission.Period, at) == Term(mission.Period, now) ? Now(open, mission.Period) : Term(mission.Period, at);
            if (from < OldestFrom(open, mission.Period)) continue;
            var index = rows.FindIndex(row => Same(row, mission) && row.From == from);
            var row = index < 0 ? new(mission.Id, mission.Period, from, 0) : rows[index];
            var done = (int)Math.Min(int.MaxValue, (long)row.Done + what.Count);
            row = row with { Done = done, Finished = row.Finished || done >= mission.Goal };
            if (index < 0) rows.Add(row);
            else rows[index] = row;
        }
        return DailyAnswer<MissionChange>.Yes(new(open with { Rows = rows }, []));
    }

    /// <summary>Gives the reward of a finished mission, that of the oldest day first.</summary>
    public DailyAnswer<MissionChange> Claim(MissionState state, string id, DateTimeOffset now)
    {
        var mission = missions.FirstOrDefault(mission => mission.Id == id);
        if (mission == null) return DailyAnswer<MissionChange>.No(DailyRefusal.UnknownMission);
        var open = Open(state, now);
        var row = open.Rows.Where(row => CanClaim(row, mission)).MinBy(row => row.From);
        if (row != null) return DailyAnswer<MissionChange>.Yes(new(Claimed(open, [row]), Amounts.Merge(mission.Gets)));
        var today = open.Rows.Any(row => Same(row, mission) && row.From == Now(open, mission.Period) && row.Claimed);
        return DailyAnswer<MissionChange>.No(today ? DailyRefusal.AlreadyClaimed : DailyRefusal.NotFinished);
    }

    /// <summary>Gives every reward that waits.</summary>
    public DailyAnswer<MissionChange> ClaimAll(MissionState state, DateTimeOffset now)
    {
        var open = Open(state, now);
        var ready = missions.SelectMany(mission => open.Rows.Where(row => CanClaim(row, mission)).Select(row => (Row: row, mission.Gets))).ToArray();
        return ready.Length == 0
            ? DailyAnswer<MissionChange>.No(DailyRefusal.NothingToClaim)
            : DailyAnswer<MissionChange>.Yes(new(Claimed(open, [.. ready.Select(one => one.Row)]), Amounts.Merge(ready.SelectMany(one => one.Gets))));
    }

    /// <summary>For the screen: every mission of now, and before it those of older days whose reward still waits.</summary>
    public IReadOnlyList<MissionLine> Look(MissionState state, DateTimeOffset now)
    {
        var open = Open(state, now);
        return [.. missions.SelectMany(mission =>
        {
            var from = Now(open, mission.Period);
            var row = open.Rows.FirstOrDefault(row => Same(row, mission) && row.From == from) ?? new(mission.Id, mission.Period, from, 0);
            return open.Rows.Where(old => CanClaim(old, mission) && old.From != from).OrderBy(old => old.From).Append(row).Select(line => Line(mission, line));
        })];

        MissionLine Line(Mission mission, MissionRow row) => new(
            mission, row.From, IsFinished(row, mission) ? mission.Goal : row.Done, IsFinished(row, mission), row.Claimed, calendar.StartOf(row.From.AddDays(DaysOf(mission.Period))));
    }

    /// <summary>Ids of events from before this moment can be forgotten: a repeat would be refused as too old.</summary>
    public DateTimeOffset ForgetBefore(MissionState state, DateTimeOffset now) => Oldest(Open(state, now), now);

    private static int DaysOf(MissionPeriod period) => period == MissionPeriod.Daily ? 1 : 7;

    private static bool Same(MissionRow row, Mission mission) => row.Mission == mission.Id && row.Period == mission.Period;

    private static bool IsFinished(MissionRow row, Mission mission) => row.Finished || row.Done >= mission.Goal;

    private static bool CanClaim(MissionRow row, Mission mission) => Same(row, mission) && IsFinished(row, mission) && !row.Claimed;

    private static MissionState Claimed(MissionState open, IReadOnlyCollection<MissionRow> now) =>
        open with { Rows = [.. open.Rows.Select(row => now.Contains(row) ? row with { Finished = true, Claimed = true } : row)] };

    private static DateOnly Now(MissionState open, MissionPeriod period) => (period == MissionPeriod.Daily ? open.Day : open.Week)!.Value;

    private DateOnly Term(MissionPeriod period, DateTimeOffset time) => period == MissionPeriod.Daily ? calendar.DayOf(time) : calendar.WeekOf(time);

    private DateOnly OldestFrom(MissionState open, MissionPeriod period) =>
        DateOnly.FromDayNumber((int)Math.Max(0, Now(open, period).DayNumber - ((long)DaysOf(period) * claimableAfter)));

    /// <summary>What happens now always counts, also when the clock was put back to a day that was closed.</summary>
    private DateTimeOffset Oldest(MissionState open, DateTimeOffset now) => calendar.StartOf(
        new[] { OldestFrom(open, MissionPeriod.Daily), OldestFrom(open, MissionPeriod.Weekly), calendar.DayOf(now) }.Min());

    /// <summary>The state at this moment, without what is over for good.</summary>
    private MissionState Open(MissionState state, DateTimeOffset now)
    {
        if (state.Rows.Any(row => row.Done < 0) || state.Rows.DistinctBy(row => (row.Mission, row.Period, row.From)).Count() != state.Rows.Count)
            throw new ArgumentException("progress below zero, or twice for the same day", nameof(state));
        var open = state with { Day = Later(state.Day, Term(MissionPeriod.Daily, now)), Week = Later(state.Week, Term(MissionPeriod.Weekly, now)) };
        return open with { Rows = [.. state.Rows.Where(row => row.From >= OldestFrom(open, row.Period))] };

        static DateOnly Later(DateOnly? saved, DateOnly now) => saved > now ? saved.Value : now;
    }
}
