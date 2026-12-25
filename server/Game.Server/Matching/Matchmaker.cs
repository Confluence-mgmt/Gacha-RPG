using System.Collections.Immutable;

namespace Game.Server.Matching;

/// <summary>
/// Puts strangers together for a raid. No clock, no chance of its own and no connection in here, and nothing is changed: every
/// call gives the new queue. One thread at a time goes from queue to queue, under a lock.
/// "now" is the time since the server started: TimeProvider.GetElapsedTime(started), read while holding that lock. That clock only
/// goes forward. The time of day can be put back.
/// The way of FlexMatch and PlayFab: whoever waits longest is served first, and the rules get wider with the wait of that player.
/// An exception means broken content or a broken caller.
/// </summary>
public sealed class Matchmaker
{
    private readonly MatchRules rules;
    private readonly HashSet<Raid> raids;
    private readonly HashSet<string> versions;
    private readonly string[] regions;

    /// <param name="raids">All that are open.</param>
    /// <param name="versions">Of the app, that this server serves. They never meet each other.</param>
    /// <exception cref="ArgumentException">The content makes no sense.</exception>
    public Matchmaker(MatchRules rules, IEnumerable<Raid> raids, IEnumerable<string> versions, IEnumerable<string> regions)
    {
        this.rules = rules.Checked();
        this.raids = [.. raids];
        this.versions = new(versions, StringComparer.Ordinal);
        this.regions = [.. regions.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
        Need(this.raids.All(raid => raid != null && !string.IsNullOrWhiteSpace(raid.Boss) && raid.Level >= 1), "a raid without a boss or a level");
        Need(this.versions.Count > 0 && !this.versions.Any(string.IsNullOrWhiteSpace), "no version of the app, or an empty one");
        Need(this.regions.Length > 0 && !this.regions.Any(string.IsNullOrWhiteSpace), "no region, or an empty one");

        static void Need(bool good, string problem)
        {
            if (!good) throw new ArgumentException(problem);
        }
    }

    /// <summary>
    /// Joining again keeps the place in the line when it is for the same raid. The newest phone wins. Everybody can become the
    /// host, so let only those join who can pay. Somebody in a room that has started is not known here.
    /// <see cref="MatchRefusal.NotOpen"/> also ends a wait from before, because the age may have been put right since.
    /// </summary>
    public MatchAnswer Join(MatchQueue queue, Seeker who, TimeSpan now)
    {
        if (who.Power < 1 || string.IsNullOrWhiteSpace(who.Connection)) throw new ArgumentException("no power or no connection", nameof(who));
        var before = queue.Waiting.GetValueOrDefault(who.Player);
        var newPhone = before != null && before.Who.Connection != who.Connection;
        // Before all other checks, so that no other answer leaves a child waiting.
        if (!who.Unlocked || !MayMeetStrangers(who.Age))
        {
            return new(MatchRefusal.NotOpen, Remove(queue, who.Player), newPhone ? before!.Who.Connection : null);
        }
        if (!raids.Contains(who.Raid)) return new(MatchRefusal.UnknownRaid, queue);
        if (who.Version == null || !versions.Contains(who.Version)) return new(MatchRefusal.UpdateNeeded, queue);
        if (who.Delays == null || who.Delays.Values.Any(delay => delay < 0)) return new(MatchRefusal.BadDelay, queue);
        var delays = regions.Where(who.Delays.ContainsKey).ToDictionary(region => region, region => who.Delays[region], StringComparer.Ordinal);
        if (delays.Count == 0) return new(MatchRefusal.NoRegion, queue);
        if (who.Blocked.Count > rules.MostBlocked) return new(MatchRefusal.TooManyBlocked, queue);
        var open = queue.At(now);
        if (open.Leaves.TryGetValue(who.Player, out var leaves) && leaves.PausedUntil > open.Clock)
        {
            return new(MatchRefusal.Paused, queue, PauseLeft: leaves.PausedUntil - open.Clock);
        }

        var copy = who with { Delays = delays, Blocked = new HashSet<long>(who.Blocked) };
        var ticket = before?.Who.Raid != who.Raid ? new Waiting(copy, open.NextNumber, open.Clock)
            : newPhone ? new(copy, before!.Number, before.Since) // it has not seen the offer
            : before with { Who = copy };
        return new(
            null,
            open with { Waiting = open.Waiting.SetItem(who.Player, ticket), NextNumber = open.NextNumber + 1 },
            newPhone ? before!.Who.Connection : null);
    }

    /// <summary>The player taps "leave" in the line.</summary>
    public MatchAnswer Leave(MatchQueue queue, long player, string connection, TimeSpan now) =>
        IsWaiting(queue, player, connection)
            ? new(null, Count(Remove(queue, player), player, 0, lost: false, now))
            : new(MatchRefusal.NotWaiting, queue);

    /// <summary>
    /// The connection is gone. No penalty for a bad network. When a newer phone has joined, or the group has started, nothing
    /// happens here: for the second use <see cref="LostGroup"/>.
    /// </summary>
    public MatchQueue Lost(MatchQueue queue, long player, string connection) =>
        IsWaiting(queue, player, connection) ? Remove(queue, player) : queue;

    /// <summary>Out of the line, whatever phone it is: for a ban, or when the age of a player is put right.</summary>
    public MatchQueue Remove(MatchQueue queue, long player) =>
        queue.Waiting.ContainsKey(player) ? queue with { Waiting = queue.Waiting.Remove(player) } : queue;

    /// <summary>
    /// The player saw the group and tapped "leave" before the fight began. Counts like leaving the line, or people would do it
    /// until they like the others. Who waits again already is taken out of the line. The same group counts once.
    /// </summary>
    public MatchAnswer LeftGroup(MatchQueue queue, Match match, long player, string connection, TimeSpan now) =>
        OutOfGroup(queue, match, player, connection, lost: false, now);

    /// <summary>
    /// The connection was lost before the fight began. Counts against its own limit. Who waits again already keeps the place,
    /// unless it was once too often. The same group counts once.
    /// </summary>
    public MatchAnswer LostGroup(MatchQueue queue, Match match, long player, string connection, TimeSpan now) =>
        OutOfGroup(queue, match, player, connection, lost: true, now);

    /// <summary>The player blocks somebody while waiting, in addition to those from before.</summary>
    public MatchQueue Block(MatchQueue queue, long player, long blocked) =>
        queue.Waiting.TryGetValue(player, out var ticket)
            ? queue with
            {
                Waiting = queue.Waiting.SetItem(
                    player, ticket with { Who = ticket.Who with { Blocked = new HashSet<long>(ticket.Who.Blocked) { blocked } } }),
            }
            : queue;

    /// <summary>The answer to a <see cref="FillOffer"/>. Yes: the raid starts in the next round, whoever is there.</summary>
    public MatchAnswer Answer(MatchQueue queue, long player, string connection, bool fill)
    {
        if (!IsWaiting(queue, player, connection)) return new(MatchRefusal.NotWaiting, queue);
        var ticket = queue.Waiting[player];
        if (ticket.AskedAt == null) return new(MatchRefusal.NotOffered, queue);
        ticket = ticket with { Answer = fill ? FillAnswer.Fill : FillAnswer.KeepWaiting };
        return new(null, queue with { Waiting = queue.Waiting.SetItem(player, ticket) });
    }

    /// <summary>
    /// One look at everybody. First the full groups, whoever waited longest first. Then everybody who said yes to borrowed units
    /// starts, together with as many real people as fit: also those who gave no answer yet, never those who said they would wait.
    /// </summary>
    /// <param name="below">Chance: a number from 0 up to below the limit, each equally likely.</param>
    public MatchRound Round(MatchQueue queue, TimeSpan now, Func<int, int> below)
    {
        var open = queue.At(now);
        List<(string Region, Waiting[] Players)> groups = [];
        foreach (var same in open.Waiting.Values.OrderBy(one => one.Number).GroupBy(one => (one.Who.Raid, one.Who.Version)))
        {
            new MatchSearch(rules, regions, [.. same], open.Clock, below).Run(groups);
        }
        groups.Sort((a, b) => a.Players[0].Number.CompareTo(b.Players[0].Number));
        var number = open.NextGroup;
        var starts = groups.ConvertAll(group =>
        {
            Seeker[] players = [.. group.Players.Select(one => one.Who)];
            return new Match(number++, players[0].Raid, players[0].Version, group.Region, rules.Seats, players, Match.Draw(players, below).Player);
        });

        var waiting = open.Waiting.ToBuilder();
        waiting.RemoveRange(groups.SelectMany(group => group.Players, (_, one) => one.Who.Player));
        var offerAfter = TimeSpan.FromMilliseconds(rules.OfferAfterMs);
        var asked = waiting.Values.Where(one => open.Clock - (one.AskedAt ?? one.Since) >= offerAfter).OrderBy(one => one.Number).ToArray();
        foreach (var one in asked) waiting[one.Who.Player] = one with { AskedAt = open.Clock };
        var left = open.Leaves.RemoveRange(open.Leaves.Where(one => Forgotten(one.Value, open.Clock)).Select(one => one.Key));
        return new(
            open with { Waiting = waiting.ToImmutable(), Leaves = left, NextGroup = number },
            starts,
            [.. asked.Select(one => new FillOffer(one.Who.Player, one.Who.Connection))]);
    }

    internal static bool MayMeetStrangers(AgeBand age) => age is AgeBand.Under16 or AgeBand.Under18 or AgeBand.Older;

    private static bool IsWaiting(MatchQueue queue, long player, string connection) =>
        queue.Waiting.TryGetValue(player, out var ticket) && ticket.Who.Connection == connection;

    private bool Forgotten(Leaves leaves, TimeSpan clock) =>
        leaves.PausedUntil <= clock && !leaves.Left.Concat(leaves.Lost).Any(time => InWindow(time, clock));

    private bool InWindow(TimeSpan time, TimeSpan clock) => clock - time < TimeSpan.FromMilliseconds(rules.LeaveWindowMs);

    private MatchAnswer OutOfGroup(MatchQueue queue, Match match, long player, string connection, bool lost, TimeSpan now)
    {
        if (!match.Players.Any(one => one.Player == player && one.Connection == connection)) return new(null, queue);
        if (queue.Leaves.TryGetValue(player, out var before) && match.Number <= before.LastGroup) return new(null, queue);
        var open = Count(queue, player, match.Number, lost, now);
        var stays = lost && open.Leaves[player].PausedUntil <= open.Clock;
        return stays || !open.Waiting.TryGetValue(player, out var again)
            ? new(null, open)
            : new(null, Remove(open, player), again.Who.Connection);
    }

    /// <param name="group">0: it was in the line.</param>
    private MatchQueue Count(MatchQueue queue, long player, long group, bool lost, TimeSpan now)
    {
        var open = queue.At(now);
        var before = open.Leaves.GetValueOrDefault(player) ?? new([], [], TimeSpan.Zero, 0);
        var free = lost ? rules.FreeLosses : rules.FreeLeaves;
        // One more than the free ones is enough to know that it was too often.
        ImmutableArray<TimeSpan> times =
            [.. (lost ? before.Lost : before.Left).Where(time => InWindow(time, open.Clock)).TakeLast(free), open.Clock];
        var after = lost ? before with { Lost = times } : before with { Left = times };
        after = after with { LastGroup = Math.Max(before.LastGroup, group) };
        if (times.Length > free) after = after with { PausedUntil = open.Clock + TimeSpan.FromMilliseconds(rules.PauseMs) };
        return open with { Leaves = open.Leaves.SetItem(player, after) };
    }
}
