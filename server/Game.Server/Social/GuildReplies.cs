using Game.Contracts;
using Game.Server.PlayerNames;

namespace Game.Server.Social;

/// <summary>What goes out to a phone about guilds. No id of a player, and nothing that is hidden.</summary>
internal static class GuildReplies
{
    /// <summary>Null: nobody is in it, so for others it is not there.</summary>
    public static GuildInfo? Info(GuildNow guild, GuildTerms terms) => guild.Guild == null ? null : new()
    {
        Id = guild.Id,
        Mark = guild.Row.Mark,
        Name = guild.Row.Name,
        About = guild.Row.About,
        Open = guild.Row.Open,
        Members = guild.Guild.Members.Count,
        MostMembers = terms.Guild.MostMembers,
    };

    public static GuildMemberInfo Member(GuildMember member, GuildNow guild, PeopleNow people, Guid me, DateOnly week, IReadOnlyDictionary<Guid, string> names)
    {
        var player = guild.Player(member);
        return new()
        {
            Id = guild.RowOf(member)!.Entry,
            Tag = FriendReplies.Tag(player),
            Rank = people.Rank(player),
            Role = (GuildPlace)member.Role,
            Wins = member.Week?.Week == week ? member.Week.Wins : 0,
            IsMe = player == me,
            Name = names.GetValueOrDefault(player, NameBook.None),
        };
    }

    public static GuildGoalInfo Goal(GuildNow guild, GuildMember me, GuildTerms terms, GuildClock clock, DateOnly week)
    {
        var goal = guild.Guild!.Goal is { } saved && saved.Week == week ? saved : new(week, 0, []);
        return new()
        {
            Wins = goal.Wins,
            OwnWinsNeeded = terms.Guild.GoalOwnWins,
            Steps = [.. terms.Guild.GoalSteps.Select((step, i) => new GuildStepInfo
            {
                Wins = step.Wins,
                Gives = [.. step.Gives.Select(gives => new ItemCount { Item = gives.Item, Count = gives.Count })],
                Reached = i < goal.Reached.Count,
                Mine = me.Week?.Week == week && me.Week.Paid.Contains(i),
            })],
            EndsAtMs = clock.EndOf(week).ToUnixTimeMilliseconds(),
        };
    }

    /// <summary>The tag only of somebody from a list. By code it would tell that the code belongs to somebody.</summary>
    public static GuildInvitedInfo Invited(Guid id, Guid? player, string? code, DateTimeOffset at, GuildTerms terms, string name = "") =>
        new() { Id = id, Code = code ?? "", Tag = code == null ? FriendReplies.Tag(player!.Value) : 0, EndsAtMs = EndMs(at, terms), Name = code == null ? name : "" };

    public static long EndMs(DateTimeOffset at, GuildTerms terms) => at.AddDays(terms.Guild.RequestDays).ToUnixTimeMilliseconds();
}
