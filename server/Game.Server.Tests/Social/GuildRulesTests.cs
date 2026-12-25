using Game.Server.Social;
using static Game.Server.Tests.Social.SocialSamples;

namespace Game.Server.Tests.Social;

public sealed class GuildRulesTests
{
    private static readonly GuildHall Spec = new(SpecGuild);
    private static readonly GuildHall Odd = new(OddGuild);

    /// <summary>The table by name, and that each action really asks it.</summary>
    [Theory]
    [InlineData(GuildRole.Leader, GuildRight.Invite, true)]
    [InlineData(GuildRole.Leader, GuildRight.Accept, true)]
    [InlineData(GuildRole.Leader, GuildRight.Remove, true)]
    [InlineData(GuildRole.Leader, GuildRight.Promote, true)]
    [InlineData(GuildRole.Leader, GuildRight.EditText, true)]
    [InlineData(GuildRole.Leader, GuildRight.HandOver, true)]
    [InlineData(GuildRole.Officer, GuildRight.Invite, true)]
    [InlineData(GuildRole.Officer, GuildRight.Accept, true)]
    [InlineData(GuildRole.Officer, GuildRight.Remove, true)]
    [InlineData(GuildRole.Officer, GuildRight.Promote, false)]
    [InlineData(GuildRole.Officer, GuildRight.EditText, false)]
    [InlineData(GuildRole.Officer, GuildRight.HandOver, false)]
    [InlineData(GuildRole.Member, GuildRight.Invite, false)]
    [InlineData(GuildRole.Member, GuildRight.Accept, false)]
    [InlineData(GuildRole.Member, GuildRight.Remove, false)]
    [InlineData(GuildRole.Member, GuildRight.Promote, false)]
    [InlineData(GuildRole.Member, GuildRight.EditText, false)]
    [InlineData(GuildRole.Member, GuildRight.HandOver, false)]
    public void EveryCell(GuildRole role, GuildRight right, bool may)
    {
        // 1 leads, 2 is an officer, 3 and 4 are members, 50 has asked to join.
        var guild = GuildOf(1, 2) with { Requests = [new(50, Start)] };
        var by = role switch { GuildRole.Leader => 1, GuildRole.Officer => 2, _ => 3 };
        GuildAnswer[] Act(long who) => right switch
        {
            GuildRight.Invite => [Spec.Invite(guild, who, Seeker(60), false, At(1))],
            GuildRight.Accept => [Spec.Accept(guild, who, Seeker(50), At(1)), Spec.Decline(guild, who, 50, At(1))],
            GuildRight.Remove => [Spec.Remove(guild, who, 4, At(1))],
            GuildRight.Promote => [Spec.SetRole(guild, who, 4, GuildRole.Officer, At(1))],
            GuildRight.EditText => [Spec.SetOpen(guild, who, true, At(1))],
            _ => [Spec.HandOver(guild, who, 4, At(1))],
        };

        Assert.Equal(may, GuildHall.May(role, right));
        Assert.Equal(may ? null : GuildRefusal.NoRight, GuildHall.Check(guild, by, right));
        Assert.All(Act(by), answer => Assert.Equal(may ? null : GuildRefusal.NoRight, answer.Refused));
        // A stranger, or somebody who was removed a moment ago.
        Assert.Equal(GuildRefusal.NotMember, GuildHall.Check(guild, 99, right));
        Assert.All(Act(99), answer => answer.Refused(GuildRefusal.NotMember));
    }

    [Theory]
    [InlineData(1, 1, GuildRefusal.Self)]
    [InlineData(1, 2, null)]
    [InlineData(1, 4, null)]
    [InlineData(2, 1, GuildRefusal.RoleTooHigh)]
    [InlineData(2, 2, GuildRefusal.Self)]
    [InlineData(2, 3, GuildRefusal.RoleTooHigh)]
    [InlineData(2, 4, null)]
    [InlineData(1, 99, GuildRefusal.NoSuchMember)]
    public void WhoRemovesWhom(long by, long player, GuildRefusal? reason)
    {
        var answer = Spec.Remove(GuildOf(2, 2), by, player, At(1));
        Assert.Equal(reason, answer.Refused);
        if (reason != null) return;
        Assert.DoesNotContain(answer.Change!.After!.Members, member => member.Player == player);
        Assert.Equal(new GuildLeaver(player, null, null), answer.Change.Gone);
    }

    [Fact]
    public void OfficersAndHandingOver()
    {
        var guild = GuildOf(2, 4);
        guild = Spec.SetRole(guild, 1, 4, GuildRole.Officer, At(1)).Done();
        Spec.SetRole(guild, 1, 5, GuildRole.Officer, At(1)).Refused(GuildRefusal.OfficersFull);
        Spec.SetRole(guild, 1, 4, GuildRole.Officer, At(1)).Refused(GuildRefusal.AlreadyThatRole);
        Spec.SetRole(guild, 1, 5, GuildRole.Member, At(1)).Refused(GuildRefusal.AlreadyThatRole);
        Spec.SetRole(guild, 1, 1, GuildRole.Member, At(1)).Refused(GuildRefusal.Self);
        Spec.SetRole(guild, 1, 99, GuildRole.Member, At(1)).Refused(GuildRefusal.NoSuchMember);
        Assert.Throws<ArgumentException>(() => Spec.SetRole(guild, 1, 5, GuildRole.Leader, At(1)));
        Odd.SetRole(GuildOf(1, 1), 1, 3, GuildRole.Officer, At(1)).Refused(GuildRefusal.OfficersFull);

        // All three places are taken, so the old leader is a plain member.
        var toMember = Spec.HandOver(guild, 1, 5, At(1)).Done();
        Assert.Equal((GuildRole.Member, GuildRole.Leader), (toMember.Of(1).Role, toMember.Of(5).Role));
        // The officer who leads now has made place.
        var toOfficer = Spec.HandOver(guild, 1, 4, At(1)).Done();
        Assert.Equal((GuildRole.Officer, GuildRole.Leader), (toOfficer.Of(1).Role, toOfficer.Of(4).Role));
        Spec.HandOver(guild, 1, 1, At(1)).Refused(GuildRefusal.Self);
        Spec.HandOver(guild, 1, 99, At(1)).Refused(GuildRefusal.NoSuchMember);

        guild = Spec.SetRole(guild, 1, 4, GuildRole.Member, At(1)).Done();
        Assert.Equal(GuildRole.Member, guild.Of(4).Role);
    }

    [Fact]
    public void NobodyEmptiesAGuildInAnEvening()
    {
        foreach (var (hall, most) in new[] { (Spec, 5), (Odd, 2) })
        {
            var guild = GuildOf(1, 9);
            for (var i = 0; i < most; i++) guild = hall.Remove(guild, 1 + (i % 2), 11 - i, At(1)).Done();
            hall.Remove(guild, 1, 3, At(2)).Refused(GuildRefusal.TooManyRemoved);
            hall.Remove(guild, 2, 3, At(23.9)).Refused(GuildRefusal.TooManyRemoved);
            hall.Remove(guild, 1, 3, At(24)).Done();
        }
        // Also when somebody removed can come back at once.
        var brief = new GuildHall(OddGuild with { RemovedDays = 0 });
        var after = brief.Remove(brief.Remove(GuildOf(1, 9), 1, 11, At(1)).Done(), 1, 10, At(1)).Done();
        brief.Remove(after, 1, 9, At(5)).Refused(GuildRefusal.TooManyRemoved);
    }

    [Fact]
    public void LeaderGone()
    {
        // 2 and 3 are officers, 4 and 5 members. 5 was seen last of all.
        var guild = GuildOf(2, 2).With(2, Seen(-6)).With(3, Seen(-5)).With(4, Seen(-4)).With(5, Seen(-3)).With(1, Seen(-20));
        Assert.Equal(1, Leader(Spec.ReplaceLeader(guild, AtDay(9.99))));
        var after = Spec.ReplaceLeader(guild, AtDay(10));
        Assert.Equal((3, GuildRole.Member, 5), (Leader(after), after.Of(1).Role, after.Members.Count));
        Assert.Equal(1, Leader(Odd.ReplaceLeader(guild.With(1, Seen(-2.9)), AtDay(0))));
        Assert.Equal(3, Leader(Odd.ReplaceLeader(guild.With(3, Seen(-1)).With(1, Seen(-3)), AtDay(0))));

        // No officer, then the member. An officer who is gone too is none.
        var noOfficer = guild.With(2, member => member with { Role = GuildRole.Member }).With(3, member => member with { Role = GuildRole.Member });
        Assert.Equal(5, Leader(Spec.ReplaceLeader(noOfficer, AtDay(10))));
        Assert.Equal(5, Leader(Spec.ReplaceLeader(guild.With(2, Seen(-40)).With(3, Seen(-41)), AtDay(10))));
        // Seen at the same moment: who is longer in the guild, then the older account.
        var same = guild.With(2, Seen(-5));
        Assert.Equal(2, Leader(Spec.ReplaceLeader(same, AtDay(10))));
        Assert.Equal(3, Leader(Spec.ReplaceLeader(same.With(3, member => member with { JoinedAt = Start.AddDays(-101) }), AtDay(10))));

        // All are gone, or nobody else is there.
        Assert.Equal(1, Leader(Spec.ReplaceLeader(guild, AtDay(60))));
        Assert.Equal(1, Leader(Spec.ReplaceLeader(GuildOf(0, 0), AtDay(60))));

        static Func<GuildMember, GuildMember> Seen(double day) => member => member with { LastSeen = Start.AddDays(day) };
    }

    [Fact]
    public void LeavingAndClosing()
    {
        var guild = GuildOf(1, 2).With(3, member => member with { LastSeen = Start.AddHours(9) });
        guild = Left(1);
        Assert.Equal(2, Leader(guild));
        guild = Left(2);
        Assert.Equal(3, Leader(guild));
        Spec.Leave(guild, 1, At(1)).Refused(GuildRefusal.NotMember);
        guild = Left(3);
        // Also when the last one was away for a year.
        var last = Spec.Leave(guild, 4, AtDay(400)).Change!;
        Assert.Null(last.After);
        Assert.Equal(new GuildLeaver(4, null, AtDay(400).Now), last.Gone);
        // An officer who is gone is no better than a member who is there.
        Assert.Equal(3, Leader(Spec.Leave(GuildOf(1, 1).With(3, member => member with { LastSeen = AtDay(39).Now }), 1, AtDay(40)).Done()));
        // Two are left and the one who stays is long gone: somebody has to lead.
        Assert.Equal(2, Leader(Spec.Leave(GuildOf(0, 1), 1, AtDay(400)).Done()));

        Guild Left(long player)
        {
            var answer = Spec.Leave(guild, player, At(1));
            Assert.Equal(new GuildLeaver(player, null, At(1).Now), answer.Change!.Gone);
            return answer.Done();
        }
    }

    [Fact]
    public void JoiningAndTheLastPlace()
    {
        foreach (var (hall, most) in new[] { (Spec, 30), (Odd, 6) })
        {
            var guild = GuildOf(1, most - 3, open: true);
            var full = hall.Ask(guild, Seeker(50), At(1)).Done();
            Assert.Equal(new GuildMember(50, GuildRole.Member, At(1).Now, At(1).Now), full.Of(50));
            Assert.Equal(most, full.Members.Count);
            hall.Ask(full, Seeker(51), At(1)).Refused(GuildRefusal.Full);
            hall.Ask(full with { Open = false }, Seeker(51), At(1)).Refused(GuildRefusal.Full);
            hall.Ask(full with { Invites = [new(51, 1, Start)] }, Seeker(51), At(1)).Refused(GuildRefusal.Full);
            hall.Accept(full with { Requests = [new(51, Start)] }, 1, Seeker(51), At(1)).Refused(GuildRefusal.Full);
            hall.Invite(full, 1, Seeker(51), false, At(1)).Refused(GuildRefusal.Full);
        }
    }

    [Fact]
    public void AskingAClosedGuild()
    {
        var guild = GuildOf(1, 1);
        guild = Odd.Ask(guild, Seeker(50, sent: 6), At(1)).Done();
        Assert.Equal((3, 50L), (guild.Members.Count, Assert.Single(Odd.Seen(guild, At(1)).Asking)));
        Odd.Ask(guild, Seeker(50), At(1)).Refused(GuildRefusal.AlreadyAsked);
        Odd.Ask(guild, Seeker(51, sent: 7), At(1)).Refused(GuildRefusal.TooManyRequestsSent);
        guild = Odd.Ask(guild, Seeker(51), At(1)).Done();
        Odd.Ask(guild, Seeker(52), At(1)).Refused(GuildRefusal.TooManyRequests);

        // Declined: there is place for another one, but the same one has to wait and is not told.
        guild = Odd.Decline(guild, 2, 50, At(1)).Done();
        Assert.Equal([51], Odd.Seen(guild, At(1)).Asking);
        Odd.Ask(guild, Seeker(50), At(1)).Refused(GuildRefusal.AlreadyAsked);
        Odd.Accept(guild, 2, Seeker(50), At(1)).Refused(GuildRefusal.NoRequest);
        Odd.Decline(guild, 2, 50, At(1)).Refused(GuildRefusal.NoRequest);
        guild = Odd.Ask(guild, Seeker(52), At(2)).Done();

        // In another guild by now, or left it a moment ago.
        Odd.Accept(guild, 2, Seeker(51, guild: 8), At(2)).Refused(GuildRefusal.InGuild);
        Odd.Accept(guild, 2, Seeker(51, leftAt: At(1).Now), At(2)).Refused(GuildRefusal.MustWait);
        guild = Odd.Accept(guild, 2, Seeker(51), At(2)).Done();
        Assert.Equal((GuildRole.Member, 4), (guild.Of(51).Role, guild.Members.Count));

        // Five days after it was sent, it is gone.
        Odd.Accept(guild, 2, Seeker(52), At(121.9)).Done();
        Odd.Accept(guild, 2, Seeker(52), At(122)).Refused(GuildRefusal.NoRequest);
        Assert.Equal(50, Assert.Single(Odd.Ask(guild, Seeker(50), At(122)).Done().Requests).Player);
        Spec.Ask(GuildOf(0, 0), Seeker(50, sent: 5), At(1)).Refused(GuildRefusal.TooManyRequestsSent);
    }

    [Fact]
    public void Invitations()
    {
        var guild = GuildOf(1, 1);
        Odd.Invite(guild, 2, Seeker(50, guild: 8), false, At(1)).Refused(GuildRefusal.InGuild);
        Odd.Invite(guild, 2, Seeker(50, waiting: 3), false, At(1)).Refused(GuildRefusal.PlayerHasTooManyInvites);
        guild = Odd.Invite(guild, 2, Seeker(50, waiting: 2), false, At(1)).Done();
        Odd.Invite(guild, 1, Seeker(50), false, At(1)).Refused(GuildRefusal.AlreadyInvited);
        Assert.Equal([50], Odd.Seen(guild, At(1)).Invited);
        var joined = Odd.Ask(guild, Seeker(50), At(2)).Done();
        Assert.Equal((4, 0), (joined.Members.Count, joined.Invites.Count));
        // Closed for everybody else, and after five days for this one too.
        Assert.Equal(3, Odd.Ask(guild, Seeker(51), At(2)).Done().Members.Count);
        Assert.Equal(4, Odd.Ask(guild, Seeker(50), At(120.9)).Done().Members.Count);
        Assert.Equal(3, Odd.Ask(guild, Seeker(50), At(121)).Done().Members.Count);

        // No: the guild is not told, so it cannot go on inviting.
        var declined = Odd.DeclineInvite(guild, 50, At(2)).Done();
        Assert.Equal([50], Odd.Seen(declined, At(2)).Invited);
        Odd.DeclineInvite(declined, 50, At(2)).Refused(GuildRefusal.NoInvite);
        Odd.DeclineInvite(guild, 51, At(2)).Refused(GuildRefusal.NoInvite);
        Odd.Invite(declined, 1, Seeker(50), false, At(2)).Refused(GuildRefusal.AlreadyInvited);
        Assert.Equal(4, Odd.Ask(declined, Seeker(50), At(2)).Done().Members.Count);

        for (var i = 51; i < 54; i++) guild = Odd.Invite(guild, 1, Seeker(i), false, At(1)).Done();
        Odd.Invite(guild, 1, Seeker(54), false, At(1)).Refused(GuildRefusal.TooManyInvites);

        // Who has asked is in at once, unless there is a wait.
        var asked = GuildOf(1, 1) with { Requests = [new(50, Start)] };
        Assert.Equal((4, 0), (Odd.Invite(asked, 2, Seeker(50), false, At(1)).Done().Members.Count, Odd.Invite(asked, 2, Seeker(50), false, At(1)).Done().Requests.Count));
        Odd.Invite(asked, 2, Seeker(50, leftAt: Start), false, At(1)).Refused(GuildRefusal.MustWait);
    }

    /// <summary>Every answer and every screen of the guild is the same, whether the player has blocked the inviter or not.</summary>
    [Fact]
    public void ABlockedInviterCannotTell()
    {
        var guild = GuildOf(1, 1);
        var (yes, no) = (Odd.Invite(guild, 2, Seeker(50), true, At(1)), Odd.Invite(guild, 2, Seeker(50), false, At(1)));
        Assert.Null(yes.Refused);
        Assert.Equivalent(Odd.Seen(no.Done(), At(1)), Odd.Seen(yes.Done(), At(1)), strict: true);
        Assert.Equal((true, false), (yes.Done().Invites.Single().Hidden, no.Done().Invites.Single().Hidden));
        Odd.DeclineInvite(yes.Done(), 50, At(1)).Refused(GuildRefusal.NoInvite);
        Odd.Invite(yes.Done(), 2, Seeker(50), true, At(2)).Refused(GuildRefusal.AlreadyInvited);
        Odd.Invite(guild, 2, Seeker(50, guild: 8), true, At(1)).Refused(GuildRefusal.InGuild);
        Odd.Invite(guild, 2, Seeker(50, waiting: 3), true, At(1)).Refused(GuildRefusal.PlayerHasTooManyInvites);
        var many = guild with { Invites = [.. Enumerable.Range(60, 4).Select(player => new GuildInvite(player, 1, Start))] };
        Odd.Invite(many, 2, Seeker(50), true, At(1)).Refused(GuildRefusal.TooManyInvites);
    }

    /// <summary>An officer invites friends and is then thrown out, leaves or loses the role.</summary>
    [Fact]
    public void InvitationsEndWithTheRightOfTheInviter()
    {
        var guild = GuildOf(1, 1) with { Invites = [new(50, 2, Start), new(51, 1, Start)] };
        foreach (var after in new[]
        {
            Spec.Remove(guild, 1, 2, At(1)).Done(), Spec.Leave(guild, 2, At(1)).Done(), Spec.SetRole(guild, 1, 2, GuildRole.Member, At(1)).Done(),
        })
        {
            Assert.Equal(51, Assert.Single(after.Invites).Player);
            Assert.DoesNotContain(Spec.Ask(after, Seeker(50), At(1)).Done().Members, member => member.Player == 50);
        }
    }

    [Fact]
    public void AfterLeavingThereIsAWaitAndAfterRemovalAQuestion()
    {
        var open = GuildOf(1, 1, open: true);
        foreach (var (hall, hours) in new[] { (Spec, 24), (Odd, 9) })
        {
            var gone = hall.Leave(open, 3, At(1)).Change!;
            var seeker = Seeker(3, leftAt: gone.Gone!.LeftAt);
            hall.Ask(gone.After!, seeker, At(hours + 0.9)).Refused(GuildRefusal.MustWait);
            hall.Found(71, true, seeker, At(hours + 0.9)).Refused(GuildRefusal.MustWait);
            Assert.Equal(3, hall.Ask(gone.After!, seeker, At(hours + 1)).Done().Members.Count);
        }
        foreach (var (hall, days) in new[] { (Spec, 7), (Odd, 4) })
        {
            var gone = hall.Remove(open, 1, 3, At(1)).Change!;
            var seeker = Seeker(3, leftAt: gone.Gone!.LeftAt);
            // Another guild at once, this one only when somebody says yes.
            Assert.Equal(4, hall.Ask(open.With(3, member => member with { Player = 9 }), seeker, At(1)).Done().Members.Count);
            var asked = hall.Ask(gone.After!, seeker, At(1)).Done();
            Assert.Equal((2, 3L), (asked.Members.Count, asked.Requests.Single().Player));
            Assert.Equal(3, hall.Accept(asked, 1, seeker, At(1)).Done().Members.Count);
            Assert.Equal(3, hall.Ask(gone.After! with { Invites = [new(3, 1, Start)] }, seeker, At(1)).Done().Members.Count);
            Assert.Equal(2, hall.Ask(gone.After!, seeker, At((days * 24) + 0.9)).Done().Members.Count);
            Assert.Equal(3, hall.Ask(gone.After!, seeker, At((days * 24) + 1)).Done().Members.Count);
        }
    }

    [Fact]
    public void Founding()
    {
        var guild = Spec.Found(71, true, Seeker(5), At(3)).Done();
        Assert.Equal((71, true, new GuildMember(5, GuildRole.Leader, At(3).Now, At(3).Now)), (guild.Id, guild.Open, Assert.Single(guild.Members)));
        Assert.False(Spec.Found(71, false, Seeker(5), At(3)).Done().Open);
        Spec.Found(71, true, Seeker(5, guild: 8), At(3)).Refused(GuildRefusal.InGuild);
        Spec.Ask(guild, Seeker(6, guild: 8), At(3)).Refused(GuildRefusal.InGuild);
        Assert.False(Spec.SetOpen(guild, 5, false, At(3)).Done().Open);
    }

    [Fact]
    public void GoalOnce()
    {
        var guild = GuildOf(1, 2);
        var paid = new List<(long, int)>();
        // The leader wins 20: only he took part.
        for (var i = 0; i < 20; i++) Win(1, 1);
        Assert.Equal([(1, 0)], paid);
        // The officer comes later in the week and gets the first step with the first win.
        Win(2, 30);
        Assert.Equal([(1, 0), (2, 0)], paid);
        for (var i = 0; i < 28; i++) Win(1, 31);
        Assert.Equal(2, paid.Count);
        Win(2, 32);
        Assert.Equal([(1, 0), (2, 0), (1, 1), (2, 1)], paid);
        Win(3, 33);
        for (var i = 0; i < 200; i++) Win(1 + (i % 3), 34);
        // 4 never took part.
        Assert.Equal(9, paid.Count);
        Assert.Equal(9, paid.Distinct().Count());
        Assert.DoesNotContain(paid, pay => pay.Item1 == 4);
        Assert.Equal(251, guild.Goal!.Wins);

        // The next week starts at nothing, one second after the last one.
        paid.Clear();
        for (var i = 0; i < 19; i++) Win(1, 168);
        Assert.Empty(paid);
        Assert.Equal(19, guild.Goal!.Wins);
        Win(2, 168);
        Assert.Equal([(1, 0), (2, 0)], paid);
        // A win of last week that arrives late.
        Spec.Win(guild, 1, At(167.9)).Refused(GuildRefusal.WeekOver);
        Spec.Win(GuildOf(0, 1).With(2, member => member with { Week = new(At(168).Week, 0, []) }), 2, At(167.9)).Refused(GuildRefusal.WeekOver);
        Spec.Win(GuildOf(0, 1) with { Goal = new(At(168).Week, 0, []) }, 2, At(167.9)).Refused(GuildRefusal.WeekOver);
        Spec.Win(guild, 99, At(169)).Refused(GuildRefusal.NotMember);

        void Win(long player, double hours)
        {
            var answer = Spec.Win(guild, player, At(hours));
            guild = answer.Done();
            Assert.All(answer.Change!.Pays, pay => Assert.Equal(SpecGuild.GoalSteps[pay.Step].Gives, pay.Gives));
            paid.AddRange(answer.Change!.Pays.Select(pay => (pay.Player, pay.Step)));
        }
    }

    [Fact]
    public void GoalWithOtherNumbers()
    {
        // Steps at 1, 3, 4 and 7 wins, and two wins of one's own are "took part".
        var guild = GuildOf(1, 1);
        Assert.Empty(Win(1));
        Assert.Equal([(1, 0)], Win(1));
        Assert.Equal([(1, 1)], Win(2));
        // The fourth win of the guild is the second of player 2: three steps for one, one for the other.
        Assert.Equal([(1, 2), (2, 0), (2, 1), (2, 2)], Win(2));
        Assert.Empty(Win(3));
        Assert.Equal([(3, 0), (3, 1), (3, 2)], Win(3));
        Assert.Equal([(1, 3), (2, 3), (3, 3)], Win(3));
        Assert.Empty(Win(1));

        (long, int)[] Win(long player)
        {
            var answer = Odd.Win(guild, player, At(5));
            guild = answer.Done();
            return [.. answer.Change!.Pays.Select(pay => (pay.Player, pay.Step))];
        }
    }

    /// <summary>One win each at 1, 2 and 3: a player goes through two guilds and comes back in one week.</summary>
    [Fact]
    public void GoingRoundTheGuildsPaysNothingTwice()
    {
        var hall = new GuildHall(SpecGuild with { LeaveWaitHours = 0, GoalSteps = [new(1, [new("shell", 1)]), new(2, [new("shell", 2)]), new(3, [new("shell", 3)])] });
        var home = hall.Win(GuildOf(0, 1, open: true), 2, At(1));
        Assert.Equal([0], Steps(home));

        // The next guild has one win less than a step. The first step is not paid again, the second one is.
        var gone = hall.Leave(home.Done(), 2, At(2)).Change!;
        Assert.Equal([0], gone.Gone!.Week!.Paid);
        var away = hall.Ask(GuildOf(0, 1, open: true) with { Id = 80, Members = [new(9, GuildRole.Leader, Start, Start)] }, Seeker(2, leftAt: gone.Gone.LeftAt, week: gone.Gone.Week), At(3)).Done();
        Assert.Equal(0, away.Of(2).Week!.Wins);
        var second = hall.Win(away, 2, At(4));
        Assert.Empty(Steps(second));
        second = hall.Win(second.Done(), 2, At(4));
        Assert.Equal([1], Steps(second));

        // Removed, and back home: that guild has one win and reaches two and three.
        var removed = hall.Remove(second.Done(), 9, 2, At(5)).Change!.Gone!;
        Assert.Equal([0, 1], removed.Week!.Paid);
        var back = hall.Ask(gone.After!, Seeker(2, week: removed.Week), At(6)).Done();
        var third = hall.Win(back, 2, At(7));
        Assert.Empty(Steps(third));
        third = hall.Win(third.Done(), 2, At(7));
        Assert.Equal([2], Steps(third));

        // Next week all of it counts again.
        Assert.Equal([0], Steps(hall.Win(third.Done(), 2, At(169))));

        static int[] Steps(GuildAnswer answer) => [.. answer.Change!.Pays.Where(pay => pay.Player == 2).Select(pay => pay.Step)];
    }

    [Fact]
    public void ComingInWhenTheWorkIsDoneGivesNothing()
    {
        var guild = GuildOf(0, 0, open: true);
        for (var i = 0; i < 99; i++) guild = Spec.Win(guild, 1, At(1)).Done();
        // Two steps were reached before. The third one is reached with the newcomer's own win.
        guild = Spec.Ask(guild, Seeker(2), At(160)).Done();
        var pays = Spec.Win(guild, 2, At(161)).Change!.Pays;
        Assert.Equal([(1, 2), (2, 2)], pays.Select(pay => (pay.Player, pay.Step)));
        // Wins for another guild are not wins for this one.
        guild = Spec.Ask(guild, Seeker(3, week: new(At(1).Week, 12, [])), At(160)).Done();
        Assert.DoesNotContain(Spec.Win(guild, 2, At(161)).Change!.Pays, pay => pay.Player == 3);
        // All three were reached: a late one gets nothing from the week.
        guild = Spec.Ask(Spec.Win(guild, 1, At(161)).Done(), Seeker(4), At(162)).Done();
        Assert.Empty(Spec.Win(guild, 4, At(163)).Change!.Pays);
    }

    [Fact]
    public void AGuildThatCannotBeIsStopped()
    {
        var guild = GuildOf(0, 1);
        foreach (var bad in new[]
        {
            guild with { Members = [] }, guild.With(1, member => member with { Role = GuildRole.Member }), guild.With(2, member => member with { Role = GuildRole.Leader }),
            guild.With(2, member => member with { Player = 1 }),
        })
        {
            Assert.Throws<ArgumentException>(() => Spec.Ask(bad, Seeker(50), At(1)));
            Assert.Throws<ArgumentException>(() => Spec.Win(bad, 1, At(1)));
            Assert.Throws<ArgumentException>(() => Spec.ReplaceLeader(bad, At(1)));
        }
    }

    private static long Leader(Guild guild) => guild.Members.Single(member => member.Role == GuildRole.Leader).Player;
}
