using Game.Server.Drops;
using Game.Server.Progress;
using Game.Server.Rooms;
using Game.Server.Wallet;

namespace Game.Server.WeeklyRaid;

/// <summary>
/// The Weekly Raid without a database, a clock or chance of its own: "now" is the time of the server, and "below" gives a number
/// from 0 up to one less than what it is asked for. Nothing that is passed in is changed. An exception means a broken caller, a
/// refusal is something a player can cause.
/// </summary>
/// <remarks>
/// For the service:
/// <list type="bullet">
/// <item>Read and save state and entry under the lock of their player, in the change that gives the reward.</item>
/// <item>Begin with the live config, end with the one that the fight began with.</item>
/// <item>Who won, left or did nothing comes from the room, never from a phone.</item>
/// </list>
/// </remarks>
/// <param name="plan">Without terms everything is refused: <see cref="RaidRefusal.Closed"/>.</param>
public sealed class RaidBook(RaidPlan plan)
{
    private const int DaysInWeek = 7;

    /// <summary>
    /// Whether this player has unlocked it (5.2). The table of the unlocks decides, here as for every feature: what was open once
    /// stays open.
    /// </summary>
    public static bool IsUnlocked(UnlockBook unlocks, ProgressState state, PlayerFacts facts) => unlocks.Check(state, facts, Feature.WeeklyRaid) == null;

    /// <summary>For the screen, and for the week whose state to load.</summary>
    public RaidAnswer<RaidWeek> WeekOf(DateTimeOffset now)
    {
        if (plan.Terms is not { } terms) return No<RaidWeek>(RaidRefusal.Closed);
        var week = terms.Calendar.WeekOf(now);
        if (terms.Weeks.LastOrDefault(part => part.From <= week) is not { } list) return No<RaidWeek>(RaidRefusal.NoRaidNow);
        var turn = list.Turns[(week.DayNumber - list.From.DayNumber) / DaysInWeek % list.Turns.Count];
        var boss = terms.Bosses.Single(one => one.Id == turn.Boss);
        return Yes(new RaidWeek(
            week, terms.Calendar.StartOf(week.AddDays(DaysInWeek)), boss.Id, boss.Levels, [.. (turn.Rules ?? boss.Rules).Select(name => terms.Rules.Single(rule => rule.Id == name))]));
    }

    /// <summary>A fight begins. Week and guilds are those of this moment, whatever happens until it ends.</summary>
    /// <param name="fight">A new id of the server.</param>
    /// <param name="raid">The level that the host chose.</param>
    /// <param name="seats">Everybody who fights, not only the host.</param>
    public RaidAnswer<RaidBegin> Begin(Guid fight, string raid, IReadOnlyList<RaidSeat> seats, DateTimeOffset now)
    {
        if (fight == Guid.Empty) throw new ArgumentException("no id", nameof(fight));
        if (plan.Terms is not { } terms) return No<RaidBegin>(RaidRefusal.Closed);
        if (seats.Count < 1 || seats.Count > terms.Rooms.Units || seats.Any(seat => seat.Player == Guid.Empty) || seats.DistinctBy(seat => seat.Player).Count() != seats.Count)
            throw new ArgumentException("nobody, too many, or somebody twice", nameof(seats));
        if (Find(terms, raid) == null) return No<RaidBegin>(RaidRefusal.UnknownRaid);
        var (refused, week, _) = WeekOf(now);
        if (refused is { } reason) return No<RaidBegin>(reason);
        if (week!.Levels.All(level => level.Raid != raid)) return No<RaidBegin>(RaidRefusal.OtherWeek);
        if (seats.FirstOrDefault(seat => !seat.IsUnlocked) is { } locked) return new(RaidRefusal.Locked, null, locked.Player);
        return Yes(new RaidBegin(week.Week, week.Rules, [.. seats.Select(seat => new RaidEntry(fight, seat.Player, week.Week, raid, seat.Guild, IsSettled: false))]));
    }

    /// <summary>The fight is over for one player: what to save and what to give.</summary>
    /// <param name="state">Of this player and of the week of the fight, not of the week now.</param>
    /// <param name="below">The dice of the server. Only asked for a halved reward.</param>
    public RaidAnswer<RaidEnd> End(RaidState state, RaidEntry entry, RaidReport report, Func<int, int> below)
    {
        Check(state, entry, report);
        // Before the config, so that a repeat is one whatever the config says.
        if (entry.IsSettled) return No<RaidEnd>(RaidRefusal.AlreadySettled);
        if (plan.Terms is not { } terms) return No<RaidEnd>(RaidRefusal.Closed);
        var level = Find(terms, entry.Raid) ?? throw new ArgumentException($"There is no {entry.Raid} in this config. Take the one that the fight began with", nameof(entry));

        var settled = entry with { IsSettled = true };
        var share = terms.Rooms.RewardShareBp(report.Outcome == RaidOutcome.Won, report.Left, report.Acted, report.IdleWinsToday);
        if (share == 0) return Yes(new RaidEnd(state, settled, IsFull: false, IsHalved: false, [], null, null));

        var (isFull, isHalved) = (state.Wins < terms.FullWinsPerWeek, share < RoomRules.FullBp);
        var gives = level.Always.Select(Part).ToList();
        string? frame = null;
        if (isFull)
        {
            gives.AddRange(level.Full.Select(Part));
            // What is left out because it was halved is not lost: only what was given counts for the week.
            gives.Add(new(WalletItems.Crystals, Math.Max(0, Math.Min(Share(level.Crystals), terms.CrystalsPerWeek - state.Crystals))));
            if (level.Frame is { } there && !state.Frames.Contains(there) && Stays()) frame = there;
        }
        gives.RemoveAll(line => line.Count == 0);
        return Yes(new RaidEnd(
            state with
            {
                // Also a halved win. Else whoever does nothing would get half of the cores again and again, without an end.
                Wins = state.Wins + 1,
                Crystals = state.Crystals + gives.Where(line => line.Item == WalletItems.Crystals).Sum(line => line.Count),
                Frames = frame == null ? state.Frames : new HashSet<string>(state.Frames, StringComparer.Ordinal) { frame },
            },
            settled, isFull, isHalved, gives, frame,
            // As a halved win does not move the count to a sure item either (R50).
            isHalved ? null : entry.Guild));

        // R50: gold is cut, a material is there or not, because half of one cannot be.
        Amount Part(Amount line) => line.Item == WalletItems.Gold ? line with { Count = Share(line.Count) } : Stays() ? line : line with { Count = 0 };

        long Share(long count) => count * share / RoomRules.FullBp;

        bool Stays() => !isHalved || DropTable.Happens(below, terms.HalvedKeepsBp);
    }

    private static RaidLevel? Find(RaidTerms terms, string raid) => terms.Bosses.SelectMany(boss => boss.Levels).SingleOrDefault(level => level.Raid == raid);

    private static void Check(RaidState state, RaidEntry entry, RaidReport report)
    {
        if (state.Player != entry.Player) throw new ArgumentException("the state of another player", nameof(state));
        if (state.Week != entry.Week) throw new ArgumentException("the state of another week than the one in which the fight began", nameof(state));
        if (state.Wins < 0 || state.Crystals < 0) throw new ArgumentException($"{state} cannot be", nameof(state));
        if (!Enum.IsDefined(report.Outcome) || report.IdleWinsToday < 0) throw new ArgumentException($"{report} cannot be", nameof(report));
    }

    private static RaidAnswer<T> Yes<T>(T value)
        where T : class => new(null, value);

    private static RaidAnswer<T> No<T>(RaidRefusal reason)
        where T : class => new(reason, null);
}
