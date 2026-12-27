using System.Data;
using Game.Config;
using Game.Contracts;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.PlayerNames;
using Game.Server.Privacy;
using Grpc.Core;
using MagicOnion;
using Npgsql;

namespace Game.Server.Social;

public sealed class GuildService(
    NpgsqlDataSource database, ChangeHandler changes, GameConfig config, GuildTerms terms, GuildClock clock, GuildStore store, FriendStore friends, FriendPlaces places, SocialPeople people, IGuildRooms rooms, NameBook names, EntryNames entries)
    : PlayerServiceBase<IGuildService>(changes), IGuildService
{
    private readonly GuildHall hall = new(terms.Guild);

    [Asks(Feature.Guild)]
    public async UnaryResult<GetGuildReply> GetGuild()
    {
        var reply = await LookAsync(ReadAsync);
        // Not inside the look: this asks the database again, and whoever holds one connection must not wait for another (server/README.md).
        if (reply.Guild is { } page) page.Rooms = [.. await rooms.OpenAsync(page.Info.Id, Cancel)];
        return reply;
    }

    private async Task<GetGuildReply> ReadAsync(Func<string, NpgsqlCommand> command, SocialTime now)
    {
        var me = PlayerId;
        var mine = await store.PlayerAsync(command, me, now.Now, Cancel);
        var (letters, asked) = await store.LettersAsync(command, me, now.Now, Cancel);
        Guid[] ids = [.. mine.Guild is { } own ? [own] : Array.Empty<Guid>(), .. letters.Select(invite => invite.Guild), .. asked.Select(request => request.Guild)];
        var (guilds, known) = await GuildsAsync(command, me, [.. ids.Distinct()], now);
        var page = mine.Guild is { } home && guilds.TryGetValue(home, out var guild) && guild.Find(me) is { } member
            ? await PageAsync(command, guild, member, known, now) : null;
        return new GetGuildReply
        {
            Guild = page,
            // One whose inviter may not invite any more is as gone as one that ran out.
            Invites = [.. letters.Where(invite => invite.Guild != mine.Guild && guilds.TryGetValue(invite.Guild, out var from) && from.Guild?.Invites.Any(live => live.Player == from.Number(me) && !live.Hidden) == true)
                .Select(invite => new GuildInviteInfo { Id = invite.Id, Guild = GuildReplies.Info(guilds[invite.Guild], terms)!, EndsAtMs = GuildReplies.EndMs(invite.At, terms) })],
            Asked = [.. asked.Where(request => request.Guild != mine.Guild && guilds.TryGetValue(request.Guild, out var to) && to.Guild != null)
                .Select(request => new GuildAskInfo { Id = request.Id, Guild = GuildReplies.Info(guilds[request.Guild], terms)!, EndsAtMs = GuildReplies.EndMs(request.At, terms) })],
            WaitUntilMs = mine.LeftAt?.AddHours(terms.Guild.LeaveWaitHours) is { } until && until > now.Now ? until.ToUnixTimeMilliseconds() : 0,
            NowMs = now.Now.ToUnixTimeMilliseconds(),
        };
    }

    [Asks(Feature.Guild)]
    public async UnaryResult<ListGuildsReply> ListGuilds(ListGuildsRequest request) => await LookAsync(async (command, now) =>
    {
        var key = new NameFilter(terms.Names).Search(request.Search);
        if (key == null && !string.IsNullOrWhiteSpace(request.Search))
        {
            await GateAsync(command, await people.ReadAsync(command, [PlayerId], now.Now, Cancel), PlayerId, Cancel);
            return new ListGuildsReply();
        }
        var found = await store.FindAsync(command, key, Cancel);
        var (guilds, _) = await GuildsAsync(command, PlayerId, found, now);
        return new ListGuildsReply
        {
            Guilds = [.. found.Where(guilds.ContainsKey).Select(id => GuildReplies.Info(guilds[id], terms)).OfType<GuildInfo>().Where(guild => key != null || guild.Members < guild.MostMembers)],
        };
    });

    [Asks(Feature.Guild)]
    [Switch(Feature = "Guilds")]
    public async UnaryResult<GuildDoneReply> FoundGuild(FoundGuildRequest request) => await ChangeAsync("Social.FoundGuild", request, async change =>
    {
        var step = await OpenAsync(change, null);
        var (name, about) = Words(request.Name, request.About);
        var answer = hall.Found(1, request.Open, Alone(step.Mine), step.Now);
        if (answer.Refused is { } reason) throw Reason(reason);
        var guild = await GuildStore.FoundAsync(change.Command, name, about, request.Open, step.Now.Now, change.Cancel) ?? throw Refused(SocialErrorCodes.NameTaken);
        await GuildStore.SaveMemberAsync(change.Command, guild, change.PlayerId, answer.Change!.After!.Members.Single(), change.Cancel);
        await GuildStore.DropRequestsOfAsync(change.Command, change.PlayerId, change.Cancel);
        return new GuildDoneReply { GuildId = guild };
    });

    [Asks(Feature.Guild)]
    [Switch(Feature = "Guilds")]
    public async UnaryResult<JoinGuildReply> JoinGuild(JoinGuildRequest request) => await ChangeAsync("Social.JoinGuild", request, async change =>
    {
        var step = await OpenAsync(change, request.GuildId);
        var guild = step.Guild ?? throw RefusedException.NotFound();
        if (guild.Row.Mark != request.Mark) throw Refused(SocialErrorCodes.GuildChanged);
        Do(guild, hall.Ask(guild.Guild!, guild.Seeker(step.Mine), step.Now));
        await guild.SaveAsync(change.Command, change.Cancel);
        return guild.Find(change.PlayerId) != null ? new JoinGuildReply { Joined = true } : new JoinGuildReply { EndsAtMs = GuildReplies.EndMs(step.Now.Now, terms) };
    });

    [Asks(Feature.Guild)]
    [Switch(Feature = "Guilds")]
    public async UnaryResult<GuildDoneReply> TakeBackGuildRequest(GuildEntryRequest request) => await ChangeAsync("Social.TakeBackGuildRequest", request, async change =>
    {
        var step = await OpenAsync(change, now => store.AskedAsync(change.Command, change.PlayerId, request.EntryId, now, change.Cancel));
        var guild = step.Guild ?? throw RefusedException.NotFound();
        Do(guild, hall.TakeBack(guild.Guild!, guild.Number(change.PlayerId), step.Now));
        await guild.SaveAsync(change.Command, change.Cancel);
        return new GuildDoneReply { GuildId = guild.Id };
    });

    [Asks(Feature.Guild)]
    [Switch(Feature = "Guilds")]
    public async UnaryResult<GuildDoneReply> DeclineGuildInvite(GuildEntryRequest request) => await ChangeAsync("Social.DeclineGuildInvite", request, async change =>
    {
        var step = await OpenAsync(change, now => store.InvitingAsync(change.Command, change.PlayerId, request.EntryId, now, change.Cancel));
        var guild = step.Guild ?? throw RefusedException.NotFound();
        Do(guild, hall.DeclineInvite(guild.Guild!, guild.Number(change.PlayerId), step.Now));
        await guild.SaveAsync(change.Command, change.Cancel);
        return new GuildDoneReply { GuildId = guild.Id };
    });

    [Asks(Feature.Guild)]
    [Switch(Feature = "Guilds")]
    public async UnaryResult<InviteToGuildReply> InviteToGuild(InviteToGuildRequest request) => await entries.AddAsync(PlayerId, await ChangeAsync("Social.InviteToGuild", request, async change =>
    {
        if (string.IsNullOrEmpty(request.Code) == (request.PersonId == Guid.Empty)) throw RefusedException.BadRequest();
        var code = request.PersonId == Guid.Empty ? FriendCode.Read(request.Code) ?? throw Refused(SocialErrorCodes.CodeWrong) : null;
        var me = change.PlayerId;
        var step = await OpenAsync(change, _ => Task.FromResult<Guid?>(request.GuildId), PersonAsync, code);
        var guild = Mine(step, me);
        if (step.Other == null && code == null) throw RefusedException.NotFound();
        if (step.Other == me) throw Refused(SocialErrorCodes.Self);
        var theirs = await store.PlayerAsync(change.Command, step.Other, step.Now.Now, change.Cancel);
        var oldest = step.Now.Now.AddDays(-terms.Guild.RequestDays);
        // Whoever asked is in at once, whatever else is there.
        var asks = step.Other is { } one && guild.Row.Requests.Any(asked => asked.Player == one && !asked.Taken && asked.At > oldest) && CanCome(theirs, step);
        var live = guild.Row.Invites.Where(invite => invite.At > oldest).ToArray();
        // Whoever it belonged to then: else inviting again would tell that the code was changed.
        if (!asks && code != null && live.Any(invite => invite.Code == code))
            throw Check(guild, me, GuildRight.Invite) ?? Refused(SocialErrorCodes.AlreadyInvited);
        var to = step.Other;
        if (!asks && to is { } known && (guild.Find(known) != null || live.Any(invite => invite.Player == known)))
        {
            // From a list everybody sees who it is. By a code it would tell whose that is, so it is one that nobody has.
            if (code == null) throw Check(guild, me, GuildRight.Invite) ?? Refused(guild.Find(known) != null ? SocialErrorCodes.InGuild : SocialErrorCodes.AlreadyInvited);
            to = null;
        }
        var blocked = await GuildStore.BlocksAsync(change.Command, to, me, change.Cancel);
        var seeker = to == null ? Alone(theirs) with { Player = -1 } : guild.Seeker(theirs);
        Do(guild, hall.InviteFromOutside(guild.Guild!, guild.Number(me), seeker, to is { } other && step.People.GuildClosed(other) == null, blocked, step.Now));
        var made = await guild.SaveAsync(change.Command, change.Cancel, me, to, code);
        return made is { } id ? new InviteToGuildReply { Invited = GuildReplies.Invited(id, to, code, step.Now.Now, terms) } : new InviteToGuildReply { Joined = true };

        // A friend who is closed is in no list, so an old entry must be as gone as after the end of a friendship.
        async Task<Guid?> PersonAsync(DateTimeOffset now)
        {
            if (code != null) return await FriendStore.WithCodeAsync(change, code);
            if (await friends.MetAsync(change, request.PersonId, now) is { } met) return met;
            return await FriendStore.FriendAsync(change, request.PersonId) is { } friend
                && (await people.ReadAsync(change.Command, [me, friend], now, change.Cancel)).Open(me, friend) ? friend : null;
        }
    }), Cancel);

    [Asks(Feature.Guild)]
    [Switch(Feature = "Guilds")]
    public async UnaryResult<GuildDoneReply> AcceptMember(GuildEntryRequest request) => await ChangeAsync("Social.AcceptMember", request, async change =>
    {
        var step = await OpenAsync(change, MineAsync(change), _ => GuildStore.AskingAsync(change.Command, request.EntryId, change.Cancel));
        var guild = Mine(step, change.PlayerId);
        if (Check(guild, change.PlayerId, GuildRight.Accept) is { } reason) throw reason;
        var player = Asking(guild, request.EntryId);
        var theirs = await store.PlayerAsync(change.Command, player, step.Now.Now, change.Cancel);
        if (player != step.Other || !CanCome(theirs, step)) throw RefusedException.NotFound();
        Do(guild, hall.Accept(guild.Guild!, guild.Number(change.PlayerId), guild.Seeker(theirs), step.Now));
        await guild.SaveAsync(change.Command, change.Cancel);
        return new GuildDoneReply { GuildId = guild.Id };
    });

    [Asks(Feature.Guild)]
    [Switch(Feature = "Guilds")]
    public async UnaryResult<GuildDoneReply> DeclineMember(GuildEntryRequest request) => await ChangeAsync("Social.DeclineMember", request, async change =>
    {
        var step = await OpenAsync(change, MineAsync(change), _ => GuildStore.AskingAsync(change.Command, request.EntryId, change.Cancel));
        var guild = Mine(step, change.PlayerId);
        if (Check(guild, change.PlayerId, GuildRight.Accept) is { } reason) throw reason;
        var player = Asking(guild, request.EntryId);
        if (player != step.Other || !CanCome(await store.PlayerAsync(change.Command, player, step.Now.Now, change.Cancel), step)) throw RefusedException.NotFound();
        Do(guild, hall.Decline(guild.Guild!, guild.Number(change.PlayerId), guild.Number(player), step.Now));
        await guild.SaveAsync(change.Command, change.Cancel);
        return new GuildDoneReply { GuildId = guild.Id };
    });

    [Asks(Feature.Guild)]
    [Switch(Feature = "Guilds")]
    public async UnaryResult<GuildDoneReply> RemoveMember(GuildEntryRequest request) => await ChangeAsync("Social.RemoveMember", request,
        change => WithMemberAsync(change, request.EntryId, (guild, me, member, now) => hall.Remove(guild, me, member, now)));

    [Asks(Feature.Guild)]
    [Switch(Feature = "Guilds")]
    public async UnaryResult<GuildDoneReply> SetOfficer(SetOfficerRequest request) => await ChangeAsync("Social.SetOfficer", request,
        change => WithMemberAsync(change, request.EntryId, (guild, me, member, now) => hall.SetRole(guild, me, member, request.Officer ? GuildRole.Officer : GuildRole.Member, now)));

    [Asks(Feature.Guild)]
    [Switch(Feature = "Guilds")]
    public async UnaryResult<GuildDoneReply> HandOverGuild(GuildEntryRequest request) => await ChangeAsync("Social.HandOverGuild", request,
        change => WithMemberAsync(change, request.EntryId, (guild, me, member, now) => hall.HandOver(guild, me, member, now)));

    [Asks(Feature.Guild)]
    [Switch(Feature = "Guilds")]
    public async UnaryResult<GuildDoneReply> EditGuild(EditGuildRequest request) => await ChangeAsync("Social.EditGuild", request, async change =>
    {
        var step = await OpenAsync(change, request.GuildId);
        var guild = Mine(step, change.PlayerId);
        if (Check(guild, change.PlayerId, GuildRight.EditText) is { } reason) throw reason;
        if (guild.Row.Mark != request.Mark) throw Refused(SocialErrorCodes.GuildChanged);
        var same = (request.Name, request.About) == (guild.Row.Name, guild.Row.About);
        // The made-up name after a reset stays as it is, also when only Open changes.
        var (name, about) = same ? (new NameAnswer(null, guild.Row.Name, null), guild.Row.About) : Words(request.Name, request.About);
        if (!same && guild.Row.EditFrom > step.Now.Now) throw Refused(SocialErrorCodes.EditWait);
        if (name.Key != null && !await GuildStore.TakeNameAsync(change.Command, guild.Id, name.Key, change.Cancel)) throw Refused(SocialErrorCodes.NameTaken);
        Do(guild, hall.SetOpen(guild.Guild!, guild.Number(change.PlayerId), request.Open, step.Now));
        await guild.SaveAsync(change.Command, change.Cancel);
        await GuildStore.EditAsync(change.Command, guild.Id, name.Name!, about, request.Open, change.Cancel);
        return new GuildDoneReply { GuildId = guild.Id };
    });

    [Asks(Feature.Guild)]
    [Switch(StaysOpen = "nobody is kept in a guild with people they want to get away from")]
    public async UnaryResult<GuildDoneReply> LeaveGuild(LeaveGuildRequest request) => await ChangeAsync("Social.LeaveGuild", request, async change =>
    {
        var step = await OpenAsync(change, request.GuildId);
        var guild = Mine(step, change.PlayerId);
        if ((request.SeenRole, request.Closes) != ((GuildPlace)guild.Find(change.PlayerId)!.Role, guild.Guild!.Members.Count == 1)) throw Refused(SocialErrorCodes.GuildChanged);
        Do(guild, hall.Leave(guild.Guild, guild.Number(change.PlayerId), step.Now));
        await guild.SaveAsync(change.Command, change.Cancel);
        return new GuildDoneReply { GuildId = guild.Id };
    });

    /// <summary>Without the lock of the guild: a report changes nothing in it.</summary>
    [Asks(Feature.Guild)]
    [Switch(Feature = "Guilds")]
    public async UnaryResult<GuildDoneReply> ReportGuild(ReportGuildRequest request) => await ChangeAsync("Social.ReportGuild", request, async change =>
    {
        if (request.Reason is not (GuildReportReason.Name or GuildReportReason.About)) throw RefusedException.BadRequest();
        var now = clock.At(await FriendStore.NowAsync(change.Command, change.Cancel));
        var (guilds, _) = await GuildsAsync(change.Command, change.PlayerId, [request.GuildId], now);
        if (!guilds.TryGetValue(request.GuildId, out var guild) || guild.Guild == null) throw RefusedException.NotFound();
        if (guild.Row.Mark != request.Mark) throw Refused(SocialErrorCodes.GuildChanged);
        if (!await store.ReportAsync(change.Command, guild.Row, change.PlayerId, (int)request.Reason, now, change.Cancel)) throw Refused(SocialErrorCodes.TooManyReports);
        return new GuildDoneReply { GuildId = guild.Id };
    });

    /// <summary>All but the rooms.</summary>
    private async Task<GuildPage> PageAsync(Func<string, NpgsqlCommand> command, GuildNow guild, GuildMember me, PeopleNow known, SocialTime now)
    {
        var state = guild.Guild!;
        var officer = GuildHall.May(me.Role, GuildRight.Accept);
        var asking = !officer ? [] : state.Requests.Where(request => !request.Hidden && !request.Taken).Select(request => guild.Row.Requests.Single(row => guild.Number(row.Player) == request.Player)).ToArray();
        var theirs = (await store.PlayersAsync(command, [.. asking.Select(request => request.Player)], now.Now, Cancel)).ToDictionary(row => row.Player);
        var invites = !officer ? [] : guild.Row.Invites.Where(invite => invite.At > now.Now.AddDays(-terms.Guild.RequestDays)).ToArray();
        var named = await names.ReadAsync(command, [.. state.Members.Select(guild.Player), .. asking.Select(request => request.Player), .. invites.Select(invite => invite.Player).OfType<Guid>()], Cancel);
        return new()
        {
            Info = GuildReplies.Info(guild, terms)!,
            Members = [.. state.Members.OrderByDescending(member => member.Role).ThenBy(member => member.JoinedAt).ThenBy(member => member.Player)
                .Select(member => GuildReplies.Member(member, guild, known, guild.Player(me), now.Week, named))],
            MyRole = (GuildPlace)me.Role,
            Goal = GuildReplies.Goal(guild, me, terms, clock, now.Week),
            // Somebody who went into another guild meanwhile, or cannot be in one, is not told to be there.
            Asking = [.. asking.Where(request => CanCome(theirs[request.Player], now, known)).Select(request => new GuildAskingInfo { Id = request.Id, Tag = FriendReplies.Tag(request.Player), Rank = known.Rank(request.Player), Name = named.GetValueOrDefault(request.Player, NameBook.None) })],
            Invited = [.. invites.Select(invite => GuildReplies.Invited(invite.Id, invite.Player, invite.Code, invite.At, terms, invite.Player is { } to ? named.GetValueOrDefault(to, NameBook.None) : NameBook.None))],
            EditFromMs = guild.Row.EditFrom > now.Now ? guild.Row.EditFrom.ToUnixTimeMilliseconds() : 0,
        };
    }

    /// <summary>For a page: everything as it was at one moment.</summary>
    private async Task<T> LookAsync<T>(Func<Func<string, NpgsqlCommand>, SocialTime, Task<T>> look)
    {
        await using var connection = await database.OpenConnectionAsync(Cancel);
        await using var view = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, Cancel);
        return await look(Command, clock.At(await FriendStore.NowAsync(Command, Cancel)));

        NpgsqlCommand Command(string sql) => new(sql, connection, view);
    }

    /// <summary>These guilds as they are now, after the gate of the player.</summary>
    private async Task<(IReadOnlyDictionary<Guid, GuildNow> Guilds, PeopleNow People)> GuildsAsync(Func<string, NpgsqlCommand> command, Guid me, Guid[] ids, SocialTime now)
    {
        var rows = await store.ReadAsync(command, ids, now.Now, Cancel);
        var known = await people.ReadAsync(command, [me, .. rows.SelectMany(row => row.Everybody())], now.Now, Cancel);
        await GateAsync(command, known, me, Cancel);
        return (rows.ToDictionary(row => row.Id, row => new GuildNow(row, known, hall, clock, now)), known);
    }

    /// <summary>Whoever is in a guild may do everything there, whatever the rank.</summary>
    private async Task GateAsync(Func<string, NpgsqlCommand> command, PeopleNow known, Guid me, CancellationToken cancel)
    {
        if (known.GuildEnds(me) is { } ends) throw Refused(ends);
        if (known.GuildClosed(me) is { } closed && await GuildStore.GuildOfAsync(command, me, cancel) == null) throw Refused(closed);
        if (terms.Unknown(config).Any()) throw Refused(SocialErrorCodes.GuildsClosed);
    }

    private Task<Step> OpenAsync(Change change, Guid? guild) => OpenAsync(change, _ => Task.FromResult(guild));

    /// <summary>
    /// Finds the other player, takes the locks of both players, then that of the guild, and reads everything under them. What
    /// was found has to be the same afterwards.
    /// </summary>
    private async Task<Step> OpenAsync(Change change, Func<DateTimeOffset, Task<Guid?>> findGuild, Func<DateTimeOffset, Task<Guid?>>? findOther = null, string? code = null)
    {
        var (me, command, cancel) = (change.PlayerId, (Func<string, NpgsqlCommand>)change.Command, change.Cancel);
        var start = await FriendStore.NowAsync(command, cancel);
        var target = await findGuild(start);
        var before = findOther == null ? null : await findOther(start);
        Guid[] both = before is { } one && one != me ? [me, one] : [me];
        // The same as in FriendService: how busy a code is says nothing about whose it is.
        using (code == null ? places.Take(before ?? Guid.NewGuid()) : places.TakeForCode(code))
        {
            if (code != null) await FriendStore.LockCodeAsync(change, code);
            await friends.LockAsync(change, both);
        }
        var there = false;
        if (target is { } id)
        {
            using (places.Take(id)) there = await GuildStore.LockAsync(command, id, cancel);
        }
        var now = clock.At(await FriendStore.NowAsync(command, cancel));
        there = there && await findGuild(now.Now) == target;
        var other = findOther != null && await findOther(now.Now) == before ? before : null;
        var row = (await store.ReadAsync(command, there ? [target!.Value] : [], now.Now, cancel)).SingleOrDefault();
        var known = await people.ReadAsync(command, [.. both, .. row?.Everybody() ?? []], now.Now, cancel);
        await GateAsync(command, known, me, cancel);
        var guild = row == null ? null : new GuildNow(row, known, hall, clock, now);
        return new(now, guild?.Guild == null ? null : guild, other, await store.PlayerAsync(command, me, now.Now, cancel), known);
    }

    private static Func<DateTimeOffset, Task<Guid?>> MineAsync(Change change) => _ => GuildStore.GuildOfAsync(change.Command, change.PlayerId, change.Cancel);

    /// <summary>One step of the leader or an officer with a member of the same guild.</summary>
    private async Task<GuildDoneReply> WithMemberAsync(Change change, Guid entry, Func<Guild, long, long, SocialTime, GuildAnswer> work)
    {
        var step = await OpenAsync(change, MineAsync(change));
        var guild = Mine(step, change.PlayerId);
        // Somebody who left and came back has another entry.
        var member = guild.Guild!.Members.FirstOrDefault(one => guild.RowOf(one)?.Entry == entry) ?? throw RefusedException.NotFound();
        Do(guild, work(guild.Guild, guild.Number(change.PlayerId), member.Player, step.Now));
        await guild.SaveAsync(change.Command, change.Cancel);
        return new() { GuildId = guild.Id };
    }

    private static GuildNow Mine(Step step, Guid me) => step.Guild is { } guild && guild.Find(me) != null ? guild : throw Refused(SocialErrorCodes.NotInGuild);

    private static Guid Asking(GuildNow guild, Guid entry) => guild.Row.Requests.FirstOrDefault(request => request.Id == entry)?.Player ?? throw RefusedException.NotFound();

    private bool CanCome(GuildPlayerRow player, Step step) => CanCome(player, step.Now, step.People);

    private bool CanCome(GuildPlayerRow player, SocialTime now, PeopleNow known) =>
        player.Guild == null && known.GuildClosed(player.Player) == null && !(player.LeftAt?.AddHours(terms.Guild.LeaveWaitHours) > now.Now);

    private static GuildSeeker Alone(GuildPlayerRow row) => new(1, row.Guild == null ? null : 1, row.LeftAt, row.Week, row.RequestsSent, row.InvitesWaiting);

    private (NameAnswer Name, string About) Words(string sentName, string sentAbout)
    {
        var name = new NameFilter(terms.Names, WordList.Shipped).Check(sentName);
        if (name.Refused is { } bad)
        {
            throw Refused(bad switch
            {
                NameRefusal.TooShort => SocialErrorCodes.NameTooShort,
                NameRefusal.TooLong => SocialErrorCodes.NameTooLong,
                NameRefusal.BadWord => SocialErrorCodes.NameBadWord,
                _ => SocialErrorCodes.NameSign,
            });
        }
        var about = new NameFilter(terms.Texts, WordList.Shipped, isText: true).Check(sentAbout);
        return about.Refused switch
        {
            null => (name, about.Name!),
            NameRefusal.TooLong or NameRefusal.TooShort => throw Refused(SocialErrorCodes.TextTooLong),
            NameRefusal.BadWord => throw Refused(SocialErrorCodes.TextBadWord),
            _ => throw Refused(SocialErrorCodes.TextSign),
        };
    }

    private static RefusedException? Check(GuildNow guild, Guid me, GuildRight right) => GuildHall.Check(guild.Guild!, guild.Number(me), right) is { } reason ? Reason(reason) : null;

    private static void Do(GuildNow guild, GuildAnswer answer)
    {
        if (guild.Apply(answer) is { } reason) throw Reason(reason);
    }

    private static RefusedException Reason(GuildRefusal reason) => reason switch
    {
        GuildRefusal.NoRight or GuildRefusal.RoleTooHigh => Refused(SocialErrorCodes.NoRight),
        GuildRefusal.Self => Refused(SocialErrorCodes.Self),
        GuildRefusal.InGuild => Refused(SocialErrorCodes.InGuild),
        GuildRefusal.MustWait => Refused(SocialErrorCodes.GuildWait),
        GuildRefusal.Full => Refused(SocialErrorCodes.GuildFull),
        GuildRefusal.AlreadyAsked => Refused(SocialErrorCodes.AlreadyAsked),
        GuildRefusal.AlreadyInvited => Refused(SocialErrorCodes.AlreadyInvited),
        GuildRefusal.TooManyRequests => Refused(SocialErrorCodes.GuildBusy),
        GuildRefusal.TooManyRequestsSent => Refused(SocialErrorCodes.TooManySent),
        GuildRefusal.TooManyInvites => Refused(SocialErrorCodes.TooManyInvites),
        GuildRefusal.AlreadyThatRole => Refused(SocialErrorCodes.AlreadyThatRole),
        GuildRefusal.OfficersFull => Refused(SocialErrorCodes.OfficersFull),
        GuildRefusal.TooManyRemoved => Refused(SocialErrorCodes.TooManyRemoved),
        GuildRefusal.NoRequest or GuildRefusal.NoInvite => RefusedException.NotFound(),
        _ => throw new InvalidOperationException($"No answer for {reason}"), // the service has looked for these before
    };

    private static RefusedException Refused(string code) => new(StatusCode.FailedPrecondition, code);

    /// <param name="Guild">Null: there is none, or nobody is left in it.</param>
    /// <param name="Mine">What this player has to do with guilds.</param>
    private sealed record Step(SocialTime Now, GuildNow? Guild, Guid? Other, GuildPlayerRow Mine, PeopleNow People);
}
