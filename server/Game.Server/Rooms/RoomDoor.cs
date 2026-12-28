using Game.Config;
using Game.Contracts;
using Game.Server.Drops;
using Game.Server.PlayerNames;
using Game.Server.Privacy;
using Game.Server.Social;
using Npgsql;
using Commands = System.Func<string, Npgsql.NpgsqlCommand>;

namespace Game.Server.Rooms;

/// <summary>Who may be together in a room, and which raids there are for whom. Reads only.</summary>
public sealed class RoomDoor(
    NpgsqlDataSource database, GameConfig config, RoomRules rules, PlayerFriends friends, PlayerGuild guilds, AccessTable access, PlayersWho players,
    IRoomGate gate, IEnumerable<IRoomRaids> raids, IStageRelease release, RoomSwitch isOn, TimeProvider clock, NameBook names)
{
    /// <summary>The feature whose raid it is. Null: one of the room itself.</summary>
    public IRoomRaids? OwnerOf(string raid) => raids.FirstOrDefault(one => one.Has(raid));

    /// <summary>Whether it is made for the weekly raid. Such a one is open only through the feature that claims it.</summary>
    public static bool IsWeekly(GameConfig config, Stage stage) => stage.Waves.SelectMany(wave => wave.Enemies)
        .Select(spawn => spawn.Boss is { } boss && config.Tables.BossTable.TryFindById(boss, out var row) ? row.Enemy : spawn.Enemy)
        .Any(id => id is not null && config.Tables.EnemyTable.TryFindById(id, out var enemy) && enemy.Kind == EnemyKind.WeeklyRaid);

    /// <returns>The stage of this raid, or null when nobody may fight it now.</returns>
    public Stage? StageOf(string? raid) =>
        config.Tables.RaidTable.TryFindById(raid ?? "", out var found) && config.Tables.StageTable.TryFindById(found.Stage, out var stage)
        && release.OutFrom(config, stage) <= clock.GetUtcNow() && !(IsWeekly(config, stage) && OwnerOf(found.Id) is null) ? stage : null;

    /// <summary>For a new room and another raid. The start asks once more, in its own change.</summary>
    /// <exception cref="RoomIsOffException">It is switched off.</exception>
    public async Task CheckSwitchAsync(string? raid, CancellationToken cancel)
    {
        if (StageOf(raid) is { } stage) await isOn.CheckAsync(database.CreateCommand, stage, cancel);
    }

    /// <summary>Whether this player has unlocked it.</summary>
    /// <returns>Null: yes. Else the code, which only this player may hear.</returns>
    public async Task<string?> WhyLockedAsync(Guid player, string? raid, CancellationToken cancel)
    {
        if (StageOf(raid) is not { } stage) return RoomsErrorCodes.RaidClosed;
        await using var connection = await database.OpenConnectionAsync(cancel);
        return await WhyLockedAsync(CommandsOf(connection, player), raid!, stage, cancel);
    }

    /// <summary>The same for everybody in the room. The host hears the own reason, and of the others only that there is one.</summary>
    public async Task<string?> WhyLockedAsync(Guid host, IEnumerable<Guid> all, string? raid, CancellationToken cancel)
    {
        if (StageOf(raid) is not { } stage) return RoomsErrorCodes.RaidClosed;
        await using var connection = await database.OpenConnectionAsync(cancel);
        if (await WhyLockedAsync(CommandsOf(connection, host), raid!, stage, cancel) is { } why) return why;
        foreach (var guest in all.Where(player => player != host))
            if (await WhyLockedAsync(CommandsOf(connection, guest), raid!, stage, cancel) is not null) return RoomsErrorCodes.SomebodyLocked;
        return null;
    }

    /// <summary>The guild for which this player can open a room now.</summary>
    public async Task<Guid?> GuildOfAsync(Guid player, CancellationToken cancel)
    {
        await using var connection = await database.OpenConnectionAsync(cancel);
        return await guilds.GuildOfAsync(CommandsOf(connection, player), player, cancel);
    }

    /// <summary>
    /// Whether anything about this player alone stands in the way of meeting others: age, or an account that leaves. In any room but
    /// an empty one: also in one for friends sit people who are no friends of each other.
    /// </summary>
    public async Task<string?> WhyAloneAsync(Guid player, CancellationToken cancel)
    {
        await using var connection = await database.OpenConnectionAsync(cancel);
        return OwnReason(access.Ask(Feature.CoopWithStrangers, await players.ReadAsync(CommandsOf(connection, player), player, cancel), clock.GetUtcNow()));
    }

    /// <summary>
    /// Whether this player may sit down with these people. It never says who or what stands in the way, and it asks the same number
    /// of questions for a room that is not there: else the time of the answer would give a block away.
    /// </summary>
    /// <param name="guild">Of a room for a guild.</param>
    /// <param name="host">Null: there is no such room.</param>
    public async Task<bool> MayMeetAsync(Guid player, RoomKind kind, Guid? guild, Guid? host, IReadOnlyCollection<Guid> people, CancellationToken cancel)
    {
        await using var connection = await database.OpenConnectionAsync(cancel);
        var command = CommandsOf(connection, player);
        Guid[] others = [.. Enumerable.Range(0, rules.Units - 1).Select(i => people.ElementAtOrDefault(i) is var other && other != default ? other : Guid.NewGuid())];
        var isFine = host is not null;
        var apart = await ApartAsync(command, Feature.CoopWithStrangers, player, others, cancel);
        isFine &= !people.Any(apart.Contains);
        if (!isFine) return false;
        return kind switch
        {
            RoomKind.Code => true,
            RoomKind.Friends => await friends.AreFriendsAsync(command, player, host!.Value, cancel),
            RoomKind.Guild => guild is { } its && await guilds.GuildOfAsync(command, player, cancel) == its && await guilds.GuildOfAsync(command, host!.Value, cancel) == its,
            _ => false, // Public: T-051
        };
    }

    /// <summary>
    /// Two of a room who must not fight together after all: one has blocked the other since they sat down, or may not play with
    /// others any more. The answer is who has to go, never the host.
    /// </summary>
    public async Task<Guid?> ApartAsync(FightOrder order, CancellationToken cancel)
    {
        if (order.Fighters.Count < 2) return null;
        await using var connection = await database.OpenConnectionAsync(cancel);
        var command = CommandsOf(connection, order.Payer);
        Guid[] people = [order.Payer, .. order.Fighters.Select(fighter => fighter.Player).Where(player => player != order.Payer)];
        for (var later = 1; later < people.Length; later++)
            if ((await ApartAsync(command, Feature.CoopWithStrangers, people[later], people[..later], cancel)).Count > 0) return people[later];
        return null;
    }

    /// <summary>A sticker or a phrase. Nobody is told that somebody does not see it.</summary>
    /// <param name="people">In the room.</param>
    /// <returns>Why this player may not say anything, or who hears it.</returns>
    public async Task<(string? Refused, IReadOnlySet<Guid> Hear)> HearAsync(Guid player, IReadOnlyCollection<Guid> people, CancellationToken cancel)
    {
        await using var connection = await database.OpenConnectionAsync(cancel);
        var command = CommandsOf(connection, player);
        if (OwnReason(access.Ask(Feature.ChatSigns, await players.ReadAsync(command, player, cancel), clock.GetUtcNow())) is { } why) return (why, new HashSet<Guid>());
        var apart = await ApartAsync(command, Feature.ChatSigns, player, [.. people.Where(other => other != player)], cancel);
        return (null, people.Where(other => !apart.Contains(other)).ToHashSet());
    }

    /// <summary>
    /// Which rooms of a guild this member may see: only those that they could really enter, so a room with somebody who blocks them is
    /// not in the list, without a word.
    /// </summary>
    public async Task<IReadOnlyList<OpenRoom>> SeenAsync(Guid viewer, Guid guild, IReadOnlyList<OpenRoom> rooms, CancellationToken cancel)
    {
        if (rooms.Count == 0) return [];
        await using var connection = await database.OpenConnectionAsync(cancel);
        var command = CommandsOf(connection, viewer);
        var apart = await ApartAsync(command, Feature.CoopWithStrangers, viewer, [.. rooms.SelectMany(room => room.People).Distinct()], cancel);
        var seen = new List<OpenRoom>();
        foreach (var room in rooms)
            if (!room.People.Any(apart.Contains) && await guilds.GuildOfAsync(command, room.Host, cancel) == guild) seen.Add(room);
        return seen;
    }

    /// <summary>
    /// Which rooms of friends this player may see. As with those of a guild, and only a fight that this player has reached: what stands in the
    /// list can be entered. That they are friends whoever asks knows already.
    /// </summary>
    public async Task<IReadOnlyList<OpenRoom>> SeenByFriendAsync(Guid viewer, IReadOnlyList<OpenRoom> rooms, CancellationToken cancel)
    {
        if (rooms.Count == 0) return [];
        await using var connection = await database.OpenConnectionAsync(cancel);
        var command = CommandsOf(connection, viewer);
        var apart = await ApartAsync(command, Feature.CoopWithStrangers, viewer, [.. rooms.SelectMany(room => room.People).Distinct()], cancel);
        var open = new HashSet<string>(StringComparer.Ordinal);
        foreach (var raid in rooms.Select(room => room.Raid).Distinct(StringComparer.Ordinal))
            if (StageOf(raid) is { } stage && await WhyLockedAsync(command, raid, stage, cancel) is null) open.Add(raid);
        return [.. rooms.Where(room => open.Contains(room.Raid) && !room.People.Any(apart.Contains))];
    }

    /// <summary>For the seats. Only of those who have a name to show.</summary>
    public async Task<IReadOnlyDictionary<Guid, string>> NamesAsync(IReadOnlyCollection<Guid> people, CancellationToken cancel)
    {
        await using var connection = await database.OpenConnectionAsync(cancel);
        return await names.ReadAsync(sql => new(sql, connection), people, cancel);
    }

    /// <summary>Which player this entry of the list of friends is. Null: none.</summary>
    public async Task<Guid?> FriendAsync(Guid player, Guid entry, CancellationToken cancel)
    {
        await using var connection = await database.OpenConnectionAsync(cancel);
        return (await friends.FriendsAsync(CommandsOf(connection, player), player, cancel)).TryGetValue(entry, out var friend) ? friend : null;
    }

    /// <summary>Those of the others with whom this player must not do that. One question for each of them, whatever the answers are.</summary>
    private async Task<HashSet<Guid>> ApartAsync(Commands command, Feature what, Guid player, IReadOnlyCollection<Guid> others, CancellationToken cancel)
    {
        var who = await players.ReadAsync(command, [player, .. others], cancel);
        var now = clock.GetUtcNow();
        var apart = new HashSet<Guid>();
        foreach (var other in others)
            if (await friends.IsBlockedAsync(command, player, other, cancel) | !access.AskWith(what, who[player], who[other], now).Allows(what)) apart.Add(other);
        return apart;
    }

    private async Task<string?> WhyLockedAsync(Commands command, string raid, Stage stage, CancellationToken cancel) =>
        await gate.WhyClosedAsync(command, stage, cancel) ?? (OwnerOf(raid) is { } owner ? await owner.WhyClosedAsync(command, raid, cancel) : null);

    private static string? OwnReason(AccessTable.Answer answer) => answer.OwnSideIsOpen ? null : PlayerAccess.Refusal(answer.Refused!.Value).Message;

    private static Commands CommandsOf(NpgsqlConnection connection, Guid me) => sql =>
    {
        var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("me", me);
        return command;
    };
}

/// <summary>An open room, for the list of those who may come in.</summary>
/// <param name="People">Everybody in it, with the host.</param>
public sealed record OpenRoom(string Code, string Raid, Guid Host, IReadOnlyCollection<Guid> People);
