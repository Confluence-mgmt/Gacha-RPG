using Npgsql;

namespace Game.Server.Social;

/// <summary>
/// One guild as it is at this moment, and the way from the rows to the rules and back. Two things happen before anybody sees
/// it: whoever can be in no guild any more is out, as if they had left, and wins that nobody has counted yet are counted. A
/// page only shows that, a step under the lock of the guild saves it too.
/// </summary>
internal sealed class GuildNow
{
    private readonly GuildRow row;
    private readonly GuildHall hall;
    private readonly PeopleNow people;
    private readonly SocialTime now;
    private readonly Numbers numbers = new();
    private readonly Dictionary<long, GuildInviteRow> invites = [];
    private readonly Dictionary<Guid, GuildLeaver> gone = [];
    private readonly List<(DateOnly Week, GoalPay Pay)> pays = [];
    private readonly Guild before;

    public GuildNow(GuildRow row, PeopleNow people, GuildHall hall, GuildClock clock, SocialTime now)
    {
        (this.row, this.people, this.hall, this.now) = (row, people, hall, now);
        var members = row.Members.Select(member => new GuildMember(numbers.Of(member.Player), member.Role, member.JoinedAt, member.Seen, member.Week)).ToArray();
        foreach (var invite in row.Invites) invites.Add(invite.Player is { } player ? numbers.Of(player) : numbers.Nobody(), invite);
        before = new(1, row.Open, members, [.. invites.Select(invite => new GuildInvite(invite.Key, numbers.Of(invite.Value.By), invite.Value.At, invite.Value.Hidden, invite.Value.Dead))],
            [.. row.Requests.Select(request => new JoinRequest(numbers.Of(request.Player), request.At, request.Hidden, request.Taken))],
            [.. row.Removals.Select(removal => new Removal(numbers.Of(removal.Player), removal.At, removal.Day))], row.Goal);
        Guild = before;
        if (!people.GuildsAreOff)
        {
            // No wait for them: nobody chose to leave.
            foreach (var member in row.Members.Where(member => people.GuildEnds(member.Player) != null))
            {
                if (Guild != null) Apply(hall.Leave(Guild, numbers.Of(member.Player), now), wait: false);
            }
        }
        foreach (var win in row.Wins) Count(win, clock);
    }

    public Guid Id => row.Id;

    public GuildRow Row => row;

    /// <summary>Null: nobody is left.</summary>
    public Guild? Guild { get; private set; }

    /// <summary>Whether saving would change anything.</summary>
    public bool HasNews => Guild != before || row.Wins.Count > 0;

    public long Number(Guid player) => numbers.Of(player);

    public GuildMember? Find(Guid player) => Guild?.Members.FirstOrDefault(member => member.Player == numbers.Of(player));

    public Guid Player(GuildMember member) => numbers.Player(member.Player);

    /// <summary>Null: this member came in with this change.</summary>
    public GuildMemberRow? RowOf(GuildMember member) => row.Members.FirstOrDefault(saved => saved.Player == Player(member));

    public GuildSeeker Seeker(GuildPlayerRow player) => new(numbers.Of(player.Player), player.Guild == null ? null : 1, player.LeftAt, player.Week, player.RequestsSent, player.InvitesWaiting);

    /// <param name="wait">False: whoever goes can come into another guild at once.</param>
    /// <returns>Why not. Null: it is done.</returns>
    public GuildRefusal? Apply(GuildAnswer answer, bool wait = true)
    {
        if (answer.Change is not { } change) return answer.Refused;
        Guild = change.After;
        if (change.Gone is { } left) gone[numbers.Player(left.Player)] = wait ? left : left with { LeftAt = null };
        return null;
    }

    /// <summary>For the nightly job.</summary>
    public void ReplaceLeader()
    {
        if (Guild == null) return;
        var after = hall.ReplaceLeader(Guild, now);
        if (after.Members.Single(member => member.Role == GuildRole.Leader).Player != Guild.Members.Single(member => member.Role == GuildRole.Leader).Player) Guild = after;
    }

    /// <summary>Everything that is another one now. Only under the lock of the guild.</summary>
    /// <param name="by">Who invited, if somebody was invited.</param>
    /// <param name="to">Whom. Null: nobody has the code.</param>
    /// <returns>The new invitation.</returns>
    public async Task<Guid?> SaveAsync(Func<string, NpgsqlCommand> command, CancellationToken cancel, Guid by = default, Guid? to = null, string? code = null)
    {
        if (row.Wins.Count > 0) await GuildStore.CountedAsync(command, row.Wins, now.Now, cancel);
        foreach (var (week, pay) in pays) await GuildStore.AddPayAsync(command, Id, numbers.Player(pay.Player), week, pay, now.Now, cancel);
        // Who goes is out first, and the new leader comes last: there is never a second one.
        foreach (var (player, left) in gone) await GuildStore.SaveLeaverAsync(command, Id, player, left, cancel);
        if (Guild == null)
        {
            await GuildStore.CloseAsync(command, Id, now.Now, cancel);
            return null;
        }
        foreach (var member in Guild.Members.Except(before.Members).OrderBy(member => member.Role).ThenBy(member => member.Player))
            await GuildStore.SaveMemberAsync(command, Id, Player(member), member, cancel);
        if (Guild.Goal is { } goal && goal != before.Goal) await GuildStore.SaveGoalAsync(command, Id, goal, cancel);
        var made = await SaveLettersAsync(command, Guild, by, to, code, cancel);
        // The very last thing: these are rows of other guilds, whose lock nobody has here.
        foreach (var came in Guild.Members.Where(member => RowOf(member) == null)) await GuildStore.DropRequestsOfAsync(command, Player(came), cancel);
        return made;
    }

    private async Task<Guid?> SaveLettersAsync(Func<string, NpgsqlCommand> command, Guild after, Guid by, Guid? to, string? code, CancellationToken cancel)
    {
        // With the time: one that ran out and was made again is another one, with another entry.
        Guid? made = null;
        var kept = after.Invites.Select(invite => (invite.Player, invite.At)).ToHashSet();
        var over = invites.Where(invite => !kept.Contains((invite.Key, invite.Value.At))).Select(invite => invite.Value.Id).ToArray();
        if (over.Length > 0) await GuildStore.DropInvitesAsync(command, over, cancel);
        foreach (var invite in after.Invites.Except(before.Invites))
        {
            if (invites.TryGetValue(invite.Player, out var saved) && saved.At == invite.At) await GuildStore.SaveInviteAsync(command, saved.Id, invite, cancel);
            else made = await GuildStore.AddInviteAsync(command, Id, to, code, by, invite, cancel);
        }
        var asking = after.Requests.Select(request => (numbers.Player(request.Player), request.At)).ToHashSet();
        var answered = row.Requests.Where(request => !asking.Contains((request.Player, request.At))).Select(request => request.Id).ToArray();
        if (answered.Length > 0) await GuildStore.DropRequestsAsync(command, answered, cancel);
        foreach (var request in after.Requests.Except(before.Requests))
        {
            var player = numbers.Player(request.Player);
            if (row.Requests.FirstOrDefault(saved => saved.Player == player && saved.At == request.At) is { } saved) await GuildStore.SaveRequestAsync(command, saved.Id, request, cancel);
            else await GuildStore.AddRequestAsync(command, Id, player, request, cancel);
        }
        foreach (var removal in row.Removals.Where(saved => !after.Removed.Any(removal => (removal.Player, removal.At) == (numbers.Of(saved.Player), saved.At)))) await GuildStore.DropRemovalAsync(command, removal, cancel);
        foreach (var removal in after.Removed.Except(before.Removed)) await GuildStore.AddRemovalAsync(command, Id, numbers.Player(removal.Player), removal, cancel);
        return made;
    }

    /// <summary>
    /// For the week in which it was won. One that comes in after the guild has begun the next week counts for that one: so
    /// nothing is lost at the change of the week. Whoever is not here any more has won for nobody.
    /// </summary>
    private void Count(GuildWinRow win, GuildClock clock)
    {
        if (Guild == null) return;
        var at = clock.At(win.At);
        var answer = hall.Win(Guild, numbers.Of(win.Player), at);
        if (answer.Refused == GuildRefusal.WeekOver) answer = hall.Win(Guild, numbers.Of(win.Player), at = now);
        if (Apply(answer) == null) pays.AddRange(answer.Change!.Pays.Select(pay => (at.Week, pay)));
    }
}
