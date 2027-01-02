using System.Collections.Immutable;

namespace Game.Server.Daily;

public enum MissionPeriod
{
    Daily, Weekly,
    /// <summary>Once for each account and without an end, such as the list of the first day. It counts from when it is in the config.</summary>
    Once,
}

/// <summary>A mission as /config has it. For another period give it a new id: progress belongs to id and period.
/// It is never taken out of the config but retired, or players would lose what they finished.</summary>
/// <param name="Counts">The kind of event that moves it on.</param>
/// <param name="Goal">So many of them.</param>
/// <param name="Retired">Nothing moves it on any more. What is finished can be claimed as long as any other.</param>
/// <param name="Members">Null for all but a list: <see cref="ForList"/>.</param>
public sealed record Mission(
    string Id, MissionPeriod Period, string Counts, int Goal, IReadOnlyList<ItemAmount> Gets, bool Retired = false, IReadOnlyList<string>? Members = null)
{
    /// <summary>
    /// The reward for a whole list. Each member whose reward is claimed counts, also when it is retired afterwards. To do are
    /// as many as there are members that are not retired: MissionBook works that out.
    /// </summary>
    /// <param name="members">Ids of missions that are there once.</param>
    public static Mission ForList(string id, IReadOnlyList<string> members, IReadOnlyList<ItemAmount> gets, bool retired = false) =>
        new(id, MissionPeriod.Once, "", 0, gets, retired, members);
}

/// <summary>Something that a player did, as another feature reports it.</summary>
/// <param name="Id">
/// The same for the same event, however often it is reported. For example that of the battle, also when it is reported once
/// as a battle and once as a boss.
/// </param>
/// <param name="At">When it happened by the clock of the server. It counts for that day, also when it is reported later.</param>
public sealed record MissionEvent(string Id, string Kind, int Count, DateTimeOffset At);

/// <summary>An event that was counted. One event can be reported as more than one kind: each of them counts once.</summary>
public sealed record CountedEvent(string Id, string Kind);

/// <summary>How far one mission is on one day or in one week.</summary>
/// <param name="From">The day, or the first day of the week. For a mission that is there once: <see cref="MissionBook.Always"/>.</param>
/// <param name="Finished">Stays true when the config asks for more later.</param>
public sealed record MissionRow(string Mission, MissionPeriod Period, DateOnly From, int Done, bool Finished = false, bool Claimed = false);

/// <param name="Day">The latest day that anything was saved for. Null: nothing yet. A clock that goes back never opens an older one again.</param>
/// <param name="Week">The same for weeks.</param>
/// <param name="Rows">Claimed ones stay for some weeks, so that no change of the config can pay them again.</param>
public sealed record MissionState(DateOnly? Day, DateOnly? Week, IReadOnlyList<MissionRow> Rows)
{
    public static MissionState Empty { get; } = new(null, null, []);
}

/// <param name="Gets">Each item once. Empty when an event was counted.</param>
public sealed record MissionChange(MissionState After, IReadOnlyList<ItemAmount> Gets);

/// <param name="Done">Never more than the goal.</param>
/// <param name="EndsAt">From then on nothing can move it on. Null: never.</param>
/// <param name="ClaimUntil">From then on its reward is lost. Null: never.</param>
public sealed record MissionLine(Mission Mission, DateOnly From, int Done, bool Finished, bool Claimed, DateTimeOffset? EndsAt, DateTimeOffset? ClaimUntil);

/// <summary>
/// Counts what players do and gives each reward once. No clock and no database in here, and nothing is changed. An exception
/// means broken content or a broken caller.
/// </summary>
public sealed class MissionBook
{
    /// <summary>The config may not let a reward wait for more days or weeks than this.</summary>
    public const int LongestClaimableAfter = 4;

    /// <summary>The "day" of missions that are there once. Before every real one.</summary>
    public static readonly DateOnly Always = new(2000, 1, 1);

    /// <summary>
    /// Progress and the ids of events are kept for so many weeks, whatever the config says now: it can say more tomorrow. One
    /// more than the longest wait, because the start of the week can be moved too.
    /// </summary>
    private const int WeeksKept = LongestClaimableAfter + 1;

    private readonly GameCalendar calendar;
    private readonly ImmutableArray<Mission> missions;
    private readonly ImmutableHashSet<string> kinds;
    private readonly int claimableAfter;

    /// <param name="missions">In the order of the screen.</param>
    /// <param name="eventKinds">All that the features report. A mission for anything else could never be done.</param>
    /// <param name="claimableAfter">
    /// For so many more days, or weeks, the reward of a finished mission can still be fetched. 0: it is lost when the day ends.
    /// At most <see cref="LongestClaimableAfter"/>.
    /// </param>
    /// <exception cref="ArgumentException">The missions make no sense.</exception>
    public MissionBook(IReadOnlyList<Mission> missions, IEnumerable<string> eventKinds, int claimableAfter, GameCalendar calendar)
    {
        ArgumentNullException.ThrowIfNull(missions);
        ArgumentNullException.ThrowIfNull(eventKinds);
        ArgumentNullException.ThrowIfNull(calendar);
        string[] all = [.. eventKinds];
        Need(!Array.Exists(all, string.IsNullOrWhiteSpace), "an empty entry in the list of event kinds");
        kinds = all.ToImmutableHashSet(StringComparer.Ordinal);
        Need(claimableAfter is >= 0 and <= LongestClaimableAfter, $"rewards must wait for 0 to {LongestClaimableAfter} days or weeks");
        Need(missions.All(mission => mission != null), "an empty entry in the list of missions");
        Need(missions.DistinctBy(mission => mission.Id, StringComparer.Ordinal).Count() == missions.Count, "a mission is there twice");
        var byId = missions.ToDictionary(mission => mission.Id ?? "", StringComparer.Ordinal);
        missions = [.. missions.Select(mission => mission.Members == null ? mission : WithGoal(mission))];
        foreach (var mission in missions)
        {
            Need(!string.IsNullOrWhiteSpace(mission.Id) && Enum.IsDefined(mission.Period), $"{mission.Id}: no id, or a period that is not there");
            Need(mission.Retired || mission.Members != null || (mission.Counts != null && kinds.Contains(mission.Counts)), $"{mission.Id}: nobody reports {mission.Counts}");
            Need(mission.Goal >= 1 && Amounts.Good(mission.Gets), $"{mission.Id}: nothing to do, or no reward or a broken one");
        }
        this.missions = [.. missions.Select(mission => mission with { Gets = [.. mission.Gets] })];
        this.claimableAfter = claimableAfter;
        this.calendar = calendar;

        Mission WithGoal(Mission list)
        {
            string[] members = [.. list.Members!];
            Need(list.Period == MissionPeriod.Once && list.Counts == "", $"{list.Id}: a list is there once and counts nothing but its members");
            Need(members.Distinct(StringComparer.Ordinal).Count() == members.Length, $"{list.Id}: a member is there twice");
            foreach (var id in members)
                Need(byId.TryGetValue(id ?? "", out var member) && member is { Period: MissionPeriod.Once, Members: null }, $"{list.Id}: the member {id} is not a mission that is there once");
            // A retired list moves on no more, also not because one of its members is retired after it.
            return list with { Members = members, Goal = members.Count(id => list.Retired || !byId[id].Retired) };
        }

        static void Need(bool good, string problem)
        {
            if (!good) throw new ArgumentException(problem, nameof(missions));
        }
    }

    /// <summary>Counts an event for every mission that waits for its kind.</summary>
    /// <param name="counted">
    /// Events counted before: at least this one, if it was. Save its id and kind together with the change, and keep them until
    /// <see cref="ForgetBefore"/>.
    /// </param>
    public DailyAnswer<MissionChange> Record(MissionState state, MissionEvent what, IReadOnlySet<CountedEvent> counted, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(what.Id) || what.Count < 1) throw new ArgumentException($"{what} cannot be", nameof(what));
        if (!kinds.Contains(what.Kind)) throw new ArgumentException($"{what.Kind} is not in the list of event kinds", nameof(what));
        if (counted.Contains(new(what.Id, what.Kind))) return DailyAnswer<MissionChange>.No(DailyRefusal.AlreadyCounted);
        var open = Open(state, now);
        var at = what.At < now ? what.At : now;
        if (at < Oldest(open, now)) return DailyAnswer<MissionChange>.No(DailyRefusal.TooOld);

        List<MissionRow> rows = [.. open.Rows];
        foreach (var mission in missions.Where(mission => !mission.Retired && mission.Counts == what.Kind))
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
        var row = Waiting(open, mission).FirstOrDefault();
        if (row != null) return DailyAnswer<MissionChange>.Yes(new(Claimed(open, [row]), Amounts.Merge(mission.Gets)));
        var today = open.Rows.Any(row => Same(row, mission) && row.From == Now(open, mission.Period) && row.Claimed);
        return DailyAnswer<MissionChange>.No(today ? DailyRefusal.AlreadyClaimed : DailyRefusal.NotFinished);
    }

    /// <summary>Gives every reward that waits. only: of these missions. One that nobody knows is no fault: the config may have changed meanwhile.</summary>
    public DailyAnswer<MissionChange> ClaimAll(MissionState state, DateTimeOffset now, IReadOnlyCollection<string>? only = null)
    {
        var open = Open(state, now);
        var ready = missions.Where(mission => only == null || only.Contains(mission.Id)).SelectMany(mission => Waiting(open, mission).Select(row => (Row: row, mission.Gets))).ToArray();
        return ready.Length == 0
            ? DailyAnswer<MissionChange>.No(DailyRefusal.NothingToClaim)
            : DailyAnswer<MissionChange>.Yes(new(Claimed(open, [.. ready.Select(one => one.Row)]), Amounts.Merge(ready.SelectMany(one => one.Gets))));
    }

    /// <summary>For the screen: every mission of now, and before it those of older days whose reward still waits. A retired one only while its reward waits.</summary>
    public IReadOnlyList<MissionLine> Look(MissionState state, DateTimeOffset now)
    {
        var open = Open(state, now);
        return [.. missions.SelectMany(mission =>
        {
            var from = Now(open, mission.Period);
            var row = open.Rows.FirstOrDefault(row => Same(row, mission) && row.From == from) ?? new(mission.Id, mission.Period, from, 0);
            var waiting = Waiting(open, mission);
            return (mission.Retired ? waiting : waiting.Where(old => old.From != from).Append(row)).Select(line => Line(mission, line));
        })];

        MissionLine Line(Mission mission, MissionRow row) => new(
            mission, row.From, IsFinished(row, mission) ? mission.Goal : row.Done, IsFinished(row, mission), row.Claimed,
            End(mission, row, 1), End(mission, row, 1 + claimableAfter));

        DateTimeOffset? End(Mission mission, MissionRow row, int terms) =>
            mission.Period == MissionPeriod.Once ? null : calendar.StartOf(row.From.AddDays(DaysOf(mission.Period) * terms));
    }

    /// <summary>Events from before this moment can be forgotten: with every config that is allowed a repeat is refused as too old.</summary>
    public DateTimeOffset ForgetBefore(MissionState state, DateTimeOffset now) =>
        calendar.StartOf(new[] { OldestKept(Open(state, now)), calendar.DayOf(now) }.Min());

    private static int DaysOf(MissionPeriod period) => period switch { MissionPeriod.Daily => 1, MissionPeriod.Weekly => 7, _ => 0 };

    private static bool Same(MissionRow row, Mission mission) => row.Mission == mission.Id && row.Period == mission.Period;

    private static bool IsFinished(MissionRow row, Mission mission) => row.Finished || row.Done >= mission.Goal;

    private MissionState Claimed(MissionState open, IReadOnlyCollection<MissionRow> now) =>
        WithLists(open with { Rows = [.. open.Rows.Select(row => now.Contains(row) ? row with { Finished = true, Claimed = true } : row)] });

    /// <summary>
    /// The progress of missions that reward a list, out of what is claimed. Not out of events: who claimed the list before
    /// such a mission was in the config would never get it.
    /// </summary>
    private MissionState WithLists(MissionState state)
    {
        List<MissionRow> rows = [.. state.Rows];
        foreach (var list in missions.Where(mission => mission is { Members: not null, Retired: false }))
        {
            var claimed = state.Rows.Count(row => row.Period == MissionPeriod.Once && row.Claimed && list.Members!.Contains(row.Mission));
            if (claimed == 0) continue;
            var index = rows.FindIndex(row => Same(row, list));
            var row = index < 0 ? new(list.Id, list.Period, Always, 0) : rows[index];
            row = row with { Done = claimed, Finished = row.Finished || claimed >= list.Goal };
            if (index < 0) rows.Add(row);
            else rows[index] = row;
        }
        return state with { Rows = rows };
    }

    private static DateOnly Now(MissionState open, MissionPeriod period) => period switch
    {
        MissionPeriod.Daily => open.Day!.Value,
        MissionPeriod.Weekly => open.Week!.Value,
        _ => Always,
    };

    private DateOnly Term(MissionPeriod period, DateTimeOffset time) => period switch
    {
        MissionPeriod.Daily => calendar.DayOf(time),
        MissionPeriod.Weekly => calendar.WeekOf(time),
        _ => Always,
    };

    private DateOnly OldestFrom(MissionState open, MissionPeriod period) =>
        Now(open, period).AddDays(-DaysOf(period) * claimableAfter);

    private static DateOnly OldestKept(MissionState open) => open.Week!.Value.AddDays(-DaysOf(MissionPeriod.Weekly) * WeeksKept);

    /// <summary>What can be claimed, the oldest first.</summary>
    private IEnumerable<MissionRow> Waiting(MissionState open, Mission mission) => open.Rows
        .Where(row => Same(row, mission) && IsFinished(row, mission) && !row.Claimed && row.From >= OldestFrom(open, mission.Period))
        .OrderBy(row => row.From);

    /// <summary>What happens now always counts, also when the clock was put back to a day that was closed.</summary>
    private DateTimeOffset Oldest(MissionState open, DateTimeOffset now) => calendar.StartOf(
        new[] { OldestFrom(open, MissionPeriod.Daily), OldestFrom(open, MissionPeriod.Weekly), calendar.DayOf(now) }.Min());

    /// <summary>The state at this moment, without what no config could bring back.</summary>
    private MissionState Open(MissionState state, DateTimeOffset now)
    {
        if (state.Rows.Any(row => row.Done < 0) || state.Rows.DistinctBy(row => (row.Mission, row.Period, row.From)).Count() != state.Rows.Count)
            throw new ArgumentException("progress below zero, or twice for the same day", nameof(state));
        var open = state with { Day = Later(state.Day, Term(MissionPeriod.Daily, now)), Week = Later(state.Week, Term(MissionPeriod.Weekly, now)) };
        return WithLists(open with { Rows = [.. state.Rows.Where(row => row.Period == MissionPeriod.Once || row.From >= OldestKept(open))] });

        static DateOnly Later(DateOnly? saved, DateOnly now) => saved > now ? saved.Value : now;
    }
}
