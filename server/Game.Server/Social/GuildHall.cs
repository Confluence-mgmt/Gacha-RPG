using static Game.Server.Social.SocialCheck;

namespace Game.Server.Social;

/// <summary>
/// Everything that can happen in a guild. No database in here, and nothing is changed: each call gives the new guild.
/// A refusal is the player's mistake, an exception that of the caller.
/// For the service: lock the guild first, then call. That is what gives the last place to only one of two.
/// </summary>
public sealed class GuildHall
{
    private readonly GuildRules rules;

    /// <exception cref="ArgumentException">The rules are nonsense.</exception>
    public GuildHall(GuildRules rules)
    {
        Need(rules.MostMembers >= 1 && rules.MostOfficers >= 0 && rules.MostOfficers < rules.MostMembers, "the places in a guild do not fit");
        Need(rules is { LeaderGoneDays: >= 1 and <= 3_650, LeastDaysToLead: >= 0 and <= 3_650, RequestDays: >= 1 and <= 3_650, RemovedDays: >= 0 and <= 3_650, LeaveWaitHours: >= 0 and <= 87_600 }, "a time for guilds is below zero or endless");
        Need(rules is { MostInvites: >= 1, MostInvitesWaiting: >= 1, MostRequests: >= 1, MostRequestsSent: >= 1, MostRemovedPerDay: >= 1 }, "a limit for guilds is too low");
        Need(rules.GoalOwnWins >= 1, "a member would be paid without a win");
        GoalStep[] steps = [.. rules.GoalSteps.Select(step => step with { Gives = [.. step.Gives] })];
        Need(steps.Length >= 1 && steps[0].Wins >= 1 && steps.Zip(steps.Skip(1)).All(pair => pair.First.Wins < pair.Second.Wins), "the steps of the goal do not rise");
        Need(Array.TrueForAll(steps, step => step.Gives.Count > 0 && step.Gives.All(Good) && step.Gives.DistinctBy(gives => gives.Item).Count() == step.Gives.Count), "a step of the goal gives nothing, or one item twice");
        this.rules = rules with { GoalSteps = steps };
    }

    /// <summary>The one table of who may do what.</summary>
    public static bool May(GuildRole role, GuildRight right) => (role, right) switch
    {
        (GuildRole.Leader, _) => true,
        (GuildRole.Officer, GuildRight.Invite or GuildRight.Accept or GuildRight.Remove) => true,
        _ => false,
    };

    /// <summary>For the name and the text, which the service saves after <see cref="NameFilter"/>. Null: go on.</summary>
    public static GuildRefusal? Check(Guild guild, long by, GuildRight right) =>
        Find(guild, by) is not { } member ? GuildRefusal.NotMember : May(member.Role, right) ? null : GuildRefusal.NoRight;

    public GuildView Seen(Guild guild, SocialTime time)
    {
        guild = Ready(guild, time);
        return new([.. guild.Invites.Select(invite => invite.Player)], [.. Waiting(guild).Select(request => request.Player)]);
    }

    public GuildAnswer Found(long id, bool open, GuildSeeker leader, SocialTime time) =>
        CannotJoin(leader, time) is { } reason ? Refuse(reason) : Done(new(id, open, [NewMember(leader, GuildRole.Leader, time)], [], [], [], null));

    /// <summary>Joins at once when the guild is open or has invited the player, also if the invitation was declined before. Else asks.</summary>
    public GuildAnswer Ask(Guild guild, GuildSeeker player, SocialTime time)
    {
        guild = Ready(guild, time);
        if (CannotJoin(player, time) is { } reason) return Refuse(reason);
        if (guild.Members.Count >= rules.MostMembers) return Refuse(GuildRefusal.Full);
        var removed = guild.Removed.Any(removal => removal.Player == player.Player && StillOut(removal, time));
        if ((guild.Open && !removed) || guild.Invites.Any(invite => invite.Player == player.Player && !invite.Dead)) return Join(guild, player, time);
        var old = guild.Requests.FirstOrDefault(request => request.Player == player.Player);
        if (old is { Taken: false }) return Refuse(GuildRefusal.AlreadyAsked);
        if (player.RequestsSent >= rules.MostRequestsSent) return Refuse(GuildRefusal.TooManyRequestsSent);
        if (Waiting(guild).Count() >= rules.MostRequests) return Refuse(GuildRefusal.TooManyRequests);
        return Done(guild with { Requests = [.. guild.Requests.Where(request => request != old), new(player.Player, time.Now, Hidden: old?.Hidden == true)] });
    }

    /// <summary>
    /// The guild does not see it any more, and it lets nobody in. A no of the guild stays with it, also when the player asks
    /// again: else this would be a way to ask again and again, and a refusal here would tell of the no.
    /// </summary>
    public GuildAnswer TakeBack(Guild guild, long player, SocialTime time)
    {
        guild = Ready(guild, time);
        if (!guild.Requests.Any(request => request.Player == player && !request.Taken)) return Refuse(GuildRefusal.NoRequest);
        return Done(guild with { Requests = [.. guild.Requests.Select(request => request.Player == player ? request with { Taken = true } : request)] });
    }

    /// <summary>Somebody who has asked to join is in at once.</summary>
    /// <param name="blocked">The player has blocked the one who invites. The answer is the same, so nobody learns of it.</param>
    public GuildAnswer Invite(Guild guild, long by, GuildSeeker player, bool blocked, SocialTime time)
    {
        guild = Ready(guild, time);
        if (Check(guild, by, GuildRight.Invite) is { } reason) return Refuse(reason);
        if (player.Guild != null) return Refuse(GuildRefusal.InGuild);
        if (guild.Members.Count >= rules.MostMembers) return Refuse(GuildRefusal.Full);
        if (guild.Requests.Any(request => request.Player == player.Player && !request.Taken))
            return CannotJoin(player, time) is { } wait ? Refuse(wait) : Join(guild, player, time);
        if (guild.Invites.Any(invite => invite.Player == player.Player)) return Refuse(GuildRefusal.AlreadyInvited);
        if (TooManyInvites(guild)) return Refuse(GuildRefusal.TooManyInvites);
        if (player.InvitesWaiting >= rules.MostInvitesWaiting) return Refuse(GuildRefusal.PlayerHasTooManyInvites);
        // Only now: everything above is the same for somebody who is blocked.
        return Done(guild with { Invites = [.. guild.Invites, new(player.Player, by, time.Now, Hidden: blocked)] });
    }

    /// <summary>
    /// What a phone may do. Whoever cannot be invited, for whatever reason, gives the answer of somebody who only does not come:
    /// the guild sees an invitation that waits. So a code that nobody has, a child, somebody who blocks and somebody with too
    /// many invitations are one and the same from outside.
    /// </summary>
    /// <param name="player">Nobody has this code: somebody made up.</param>
    /// <param name="canBeInvited">False: there is no such player, or guilds are closed for that one.</param>
    public GuildAnswer InviteFromOutside(Guild guild, long by, GuildSeeker player, bool canBeInvited, bool blocked, SocialTime time)
    {
        if (canBeInvited)
        {
            var answer = Invite(guild, by, player, blocked, time);
            if (answer.Refused is not (GuildRefusal.InGuild or GuildRefusal.MustWait or GuildRefusal.PlayerHasTooManyInvites)) return answer;
        }
        guild = Ready(guild, time);
        if (Check(guild, by, GuildRight.Invite) is { } reason) return Refuse(reason);
        if (guild.Members.Count >= rules.MostMembers) return Refuse(GuildRefusal.Full);
        if (guild.Invites.Any(invite => invite.Player == player.Player)) return Refuse(GuildRefusal.AlreadyInvited);
        if (TooManyInvites(guild)) return Refuse(GuildRefusal.TooManyInvites);
        // Somebody who is in a guild now sees it, and may leave that one for this.
        var hidden = !canBeInvited || blocked || player.InvitesWaiting >= rules.MostInvitesWaiting;
        return Done(guild with { Invites = [.. guild.Invites, new(player.Player, by, time.Now, hidden)] });
    }

    /// <summary>For the guild nothing changes, so inviting again has to wait until the invitation runs out.</summary>
    public GuildAnswer DeclineInvite(Guild guild, long player, SocialTime time)
    {
        guild = Ready(guild, time);
        if (!guild.Invites.Any(invite => invite.Player == player && !invite.Hidden)) return Refuse(GuildRefusal.NoInvite);
        return Done(guild with { Invites = [.. guild.Invites.Select(invite => invite.Player == player ? invite with { Hidden = true } : invite)] });
    }

    public GuildAnswer Accept(Guild guild, long by, GuildSeeker player, SocialTime time)
    {
        guild = Ready(guild, time);
        if (Check(guild, by, GuildRight.Accept) is { } reason) return Refuse(reason);
        if (!Waiting(guild).Any(request => request.Player == player.Player)) return Refuse(GuildRefusal.NoRequest);
        if (CannotJoin(player, time) is { } cannot) return Refuse(cannot);
        return guild.Members.Count >= rules.MostMembers ? Refuse(GuildRefusal.Full) : Join(guild, player, time);
    }

    /// <summary>For the player nothing changes, so asking again has to wait until the request runs out.</summary>
    public GuildAnswer Decline(Guild guild, long by, long player, SocialTime time)
    {
        guild = Ready(guild, time);
        if (Check(guild, by, GuildRight.Accept) is { } reason) return Refuse(reason);
        if (!Waiting(guild).Any(request => request.Player == player)) return Refuse(GuildRefusal.NoRequest);
        return Done(guild with { Requests = [.. guild.Requests.Select(request => request.Player == player ? request with { Hidden = true } : request)] });
    }

    /// <summary>The last one closes the guild. After a leader somebody has to lead, so also newcomers and those who are gone can be next, but last.</summary>
    public GuildAnswer Leave(Guild guild, long player, SocialTime time)
    {
        guild = Ready(guild, time);
        if (Find(guild, player) is not { } member) return Refuse(GuildRefusal.NotMember);
        var rest = Without(guild, player);
        if (rest.Members.Count == 0) return new(null, new(null, new(player, member.Week, time.Now), []));
        if (member.Role == GuildRole.Leader) rest = WithRole(rest, InOrder(rest.Members, time).First().Player, GuildRole.Leader);
        return Done(rest, new(player, member.Week, time.Now));
    }

    /// <summary>What was paid before stays with the player. Whoever is removed can go to another guild at once.</summary>
    public GuildAnswer Remove(Guild guild, long by, long player, SocialTime time)
    {
        guild = Ready(guild, time);
        if (Reach(guild, by, player, GuildRight.Remove) is { } reason) return Refuse(reason);
        if (guild.Removed.Count(removal => removal.Day == time.Day) >= rules.MostRemovedPerDay) return Refuse(GuildRefusal.TooManyRemoved);
        var gone = new GuildLeaver(player, Find(guild, player)!.Week, null);
        return Done(Without(guild, player) with { Removed = [.. guild.Removed, new(player, time.Now, time.Day)] }, gone);
    }

    /// <param name="role">Member or officer. For the leader there is <see cref="HandOver"/>.</param>
    public GuildAnswer SetRole(Guild guild, long by, long player, GuildRole role, SocialTime time)
    {
        Need(role is GuildRole.Member or GuildRole.Officer, "a leader is made by handing over");
        guild = Ready(guild, time);
        if (Reach(guild, by, player, GuildRight.Promote) is { } reason) return Refuse(reason);
        if (Find(guild, player)!.Role == role) return Refuse(GuildRefusal.AlreadyThatRole);
        if (role == GuildRole.Officer && Officers(guild) >= rules.MostOfficers) return Refuse(GuildRefusal.OfficersFull);
        return Done(WithRole(guild, player, role));
    }

    /// <summary>The old leader becomes an officer, or a member when there is no place.</summary>
    public GuildAnswer HandOver(Guild guild, long by, long player, SocialTime time)
    {
        guild = Ready(guild, time);
        if (Reach(guild, by, player, GuildRight.HandOver) is { } reason) return Refuse(reason);
        guild = WithRole(guild, player, GuildRole.Leader);
        return Done(WithRole(guild, by, Officers(guild) < rules.MostOfficers ? GuildRole.Officer : GuildRole.Member));
    }

    public GuildAnswer SetOpen(Guild guild, long by, bool open, SocialTime time)
    {
        guild = Ready(guild, time);
        return Check(guild, by, GuildRight.EditText) is { } reason ? Refuse(reason) : Done(guild with { Open = open });
    }

    /// <summary>
    /// For the nightly job. A leader who is gone becomes a member. Next is the most active officer, without one the most active
    /// member (spec 23). Somebody who is gone too or came in only lately does not get it: when nobody is left nothing changes.
    /// </summary>
    public Guild ReplaceLeader(Guild guild, SocialTime time)
    {
        guild = Ready(guild, time);
        var leader = guild.Members.Single(member => member.Role == GuildRole.Leader);
        if (!Gone(leader, time)) return guild;
        var next = InOrder(guild.Members, time).FirstOrDefault(member => !Gone(member, time) && !New(member, time));
        return next == null ? guild : WithRole(WithRole(guild, leader.Player, GuildRole.Member), next.Player, GuildRole.Leader);
    }

    /// <summary>
    /// One raid win of one member. A step is paid to every member who took part this week and was in the guild when it was
    /// reached: at once, or with the win by which the member took part. Each step once per player and week, whatever the guild.
    /// So coming in when the work is done gives nothing, and going round the guilds gives nothing twice.
    /// </summary>
    public GuildAnswer Win(Guild guild, long player, SocialTime time)
    {
        guild = Ready(guild, time);
        if (Find(guild, player) is not { } winner) return Refuse(GuildRefusal.NotMember);
        if (guild.Goal?.Week > time.Week || winner.Week?.Week > time.Week) return Refuse(GuildRefusal.WeekOver);
        var goal = guild.Goal is { } old && old.Week == time.Week ? old : new(time.Week, 0, []);
        var wins = goal.Wins + 1;
        var reached = goal.Reached.ToList();
        while (reached.Count < rules.GoalSteps.Count && rules.GoalSteps[reached.Count].Wins <= wins) reached.Add(time.Now);

        var pays = new List<GoalPay>();
        var members = guild.Members.Select(member =>
        {
            // This win is a late one, and the member was paid for a later week already, maybe in another guild.
            if (member.Week?.Week > time.Week) return member;
            var week = ThisWeek(member.Week, time);
            if (member.Player == player) week = week with { Wins = week.Wins + 1 };
            var due = Enumerable.Range(0, Math.Min(reached.Count, rules.GoalSteps.Count))
                .Where(step => week.Wins >= rules.GoalOwnWins && member.JoinedAt <= reached[step] && !week.Paid.Contains(step)).ToArray();
            pays.AddRange(due.Select(step => new GoalPay(member.Player, step, rules.GoalSteps[step].Gives)));
            return member with { Week = week with { Paid = [.. week.Paid, .. due] } };
        }).ToArray();
        return new(null, new(guild with { Members = members, Goal = new(time.Week, wins, reached) }, null, pays));
    }

    /// <summary>A dead one counts as long as its inviter is here. After that not: else one bad officer could stop all inviting.</summary>
    private bool TooManyInvites(Guild guild) => guild.Invites.Count(invite => !invite.Dead || Find(guild, invite.By) != null) >= rules.MostInvites;

    private static GuildAnswer Refuse(GuildRefusal reason) => new(reason, null);

    private static GuildAnswer Done(Guild after, GuildLeaver? gone = null) => new(null, new(after, gone, []));

    private static GuildMember? Find(Guild guild, long player) => guild.Members.FirstOrDefault(member => member.Player == player);

    private static IEnumerable<JoinRequest> Waiting(Guild guild) => guild.Requests.Where(request => !request.Hidden && !request.Taken);

    private static int Officers(Guild guild) => guild.Members.Count(member => member.Role == GuildRole.Officer);

    private static PlayerWeek ThisWeek(PlayerWeek? week, SocialTime time) => week?.Week == time.Week ? week : new(time.Week, 0, []);

    private static Guild WithRole(Guild guild, long player, GuildRole role) =>
        EndInvites(guild with { Members = [.. guild.Members.Select(member => member.Player == player ? member with { Role = role } : member)] });

    private static Guild Without(Guild guild, long player) =>
        EndInvites(guild with { Members = [.. guild.Members.Where(member => member.Player != player)] });

    /// <summary>
    /// The invitations of whoever may not invite any more. Else somebody who is thrown out could still bring in friends. They stay
    /// dead until they run out, else taking the role and giving it back would be a way to invite again and again.
    /// </summary>
    private static Guild EndInvites(Guild guild) => guild with
    {
        Invites = [.. guild.Invites.Select(invite => Check(guild, invite.By, GuildRight.Invite) == null ? invite : invite with { Hidden = true, Dead = true })],
    };

    /// <summary>For what one member does to another one.</summary>
    private static GuildRefusal? Reach(Guild guild, long by, long player, GuildRight right)
    {
        if (Check(guild, by, right) is { } reason) return reason;
        if (by == player) return GuildRefusal.Self;
        if (Find(guild, player) is not { } target) return GuildRefusal.NoSuchMember;
        return target.Role >= Find(guild, by)!.Role ? GuildRefusal.RoleTooHigh : null;
    }

    private bool Gone(GuildMember member, SocialTime time) => member.LastSeen.AddDays(rules.LeaderGoneDays) <= time.Now;

    private bool New(GuildMember member, SocialTime time) => member.JoinedAt.AddDays(rules.LeastDaysToLead) > time.Now;

    /// <summary>Who leads next. The most active is who was seen last. Whoever was seen at one moment: who is here longer.</summary>
    private IEnumerable<GuildMember> InOrder(IReadOnlyList<GuildMember> members, SocialTime time) =>
        members.OrderBy(member => New(member, time)).ThenBy(member => Gone(member, time)).ThenByDescending(member => member.Role)
            .ThenByDescending(member => member.LastSeen).ThenBy(member => member.JoinedAt).ThenBy(member => member.Player);

    private bool StillOut(Removal removal, SocialTime time) => removal.At.AddDays(rules.RemovedDays) > time.Now;

    private GuildRefusal? CannotJoin(GuildSeeker player, SocialTime time) =>
        player.Guild != null ? GuildRefusal.InGuild : player.LeftAt is { } left && left.AddHours(rules.LeaveWaitHours) > time.Now ? GuildRefusal.MustWait : null;

    /// <summary>The wins for another guild do not count here, but what was paid there does.</summary>
    private static GuildMember NewMember(GuildSeeker player, GuildRole role, SocialTime time) =>
        new(player.Player, role, time.Now, time.Now, player.Week is { } week ? week with { Wins = 0 } : null);

    private static GuildAnswer Join(Guild guild, GuildSeeker player, SocialTime time) => Done(guild with
    {
        Members = [.. guild.Members, NewMember(player, GuildRole.Member, time)],
        Invites = [.. guild.Invites.Where(invite => invite.Player != player.Player)],
        Requests = [.. guild.Requests.Where(request => request.Player != player.Player)],
    });

    /// <summary>Takes out what has run out, and stops a caller who read a guild that cannot be.</summary>
    private Guild Ready(Guild guild, SocialTime time)
    {
        Need(guild.Members.Count(member => member.Role == GuildRole.Leader) == 1 && guild.Members.DistinctBy(member => member.Player).Count() == guild.Members.Count, "a guild without exactly one leader, or with a member twice");
        return guild with
        {
            Invites = [.. guild.Invites.Where(invite => NotOver(invite.At))],
            Requests = [.. guild.Requests.Where(request => NotOver(request.At))],
            Removed = [.. guild.Removed.Where(removal => StillOut(removal, time) || removal.Day == time.Day)],
        };

        bool NotOver(DateTimeOffset at) => at.AddDays(rules.RequestDays) > time.Now;
    }
}
