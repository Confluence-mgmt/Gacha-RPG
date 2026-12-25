using System.Security.Cryptography;
using Game.Contracts;
using Game.Server.Data;
using Game.Server.Hosting;
using Npgsql;

namespace Game.Server.Social;

/// <summary>The open rooms of a guild. The feature that has rooms (T-050) registers its own in its IFeature.</summary>
public interface IGuildRooms
{
    /// <returns>Only rooms that a member can still join, and not more than fit on the screen.</returns>
    Task<IReadOnlyList<GuildRoomInfo>> OpenAsync(Guid guild, CancellationToken cancel);
}

internal sealed class NoGuildRooms : IGuildRooms
{
    public Task<IReadOnlyList<GuildRoomInfo>> OpenAsync(Guid guild, CancellationToken cancel) => Task.FromResult<IReadOnlyList<GuildRoomInfo>>([]);
}

/// <summary>For other features: what they ask about guilds and what they tell. How to use it: README.md.</summary>
public sealed class PlayerGuild(GuildTerms terms, GuildClock clock, GuildStore store, SocialPeople people)
{
    /// <summary>The guild for a room. Null: in none, or guilds are closed for this player by now.</summary>
    /// <param name="command">Makes a command for the connection in use.</param>
    public async Task<Guid?> GuildOfAsync(Func<string, NpgsqlCommand> command, Guid player, CancellationToken cancel) =>
        (await people.ReadAsync(command, [player], await FriendStore.NowAsync(command, cancel), cancel)).GuildClosed(player) == null ? await GuildStore.GuildOfAsync(command, player, cancel) : null;

    /// <summary>For the page of the deletion.</summary>
    public async Task<bool> LeadsAsync(Func<string, NpgsqlCommand> command, Guid player, CancellationToken cancel) =>
        await GuildStore.GuildOfAsync(command, player, cancel) is { } guild
        && (await store.ReadAsync(command, [guild], await FriendStore.NowAsync(command, cancel), cancel)).Any(row => row.Members.Any(member => member.Player == player && member.Role == GuildRole.Leader));

    /// <summary>A raid begins. Writes down in which guild each player is, because that is the one for which it counts.</summary>
    /// <param name="fight">A new id of the server, one for each fight. Never one from a phone.</param>
    /// <param name="others">Everybody else who fights along.</param>
    public async Task BeginAsync(Change change, Guid fight, params Guid[] others) =>
        await store.BeginAsync(change.Command, change.PlayerId, [change.PlayerId, .. others], fight, await FriendStore.NowAsync(change.Command, change.Cancel), change.Cancel);

    /// <summary>
    /// The player of this change has won it. It waits for nobody: only an own row is written, and the guild counts it in a moment.
    /// </summary>
    /// <returns>False: it counts for no guild, or it was told before.</returns>
    public async Task<bool> WonAsync(Change change, Guid fight) =>
        await GuildStore.WonAsync(change.Command, change.PlayerId, fight, await FriendStore.NowAsync(change.Command, change.Cancel), change.Cancel);

    /// <summary>For <see cref="PlayerFriends.AccountLeavesAsync"/>, which has the lock of the player.</summary>
    internal async Task LeaveAsync(Change change)
    {
        var (me, command, cancel) = (change.PlayerId, (Func<string, NpgsqlCommand>)change.Command, change.Cancel);
        if (await GuildStore.GuildOfAsync(command, me, cancel) is { } id && await GuildStore.LockAsync(command, id, cancel))
        {
            var now = clock.At(await FriendStore.NowAsync(command, cancel));
            if ((await store.ReadAsync(command, [id], now.Now, cancel)).SingleOrDefault() is { } row)
            {
                var hall = new GuildHall(terms.Guild);
                var guild = new GuildNow(row, await people.ReadAsync(command, [me, .. row.Everybody()], now.Now, cancel), hall, clock, now);
                // Out already when the deletion was saved before this.
                if (guild.Find(me) != null) guild.Apply(hall.Leave(guild.Guild!, guild.Number(me), now));
                await guild.SaveAsync(command, cancel);
            }
        }
        await GuildStore.HideLettersAsync(command, me, cancel);
    }
}

/// <summary>For the admin page: reports, and taking a name away. The caller has checked that it is an admin, and owns the transaction.</summary>
public sealed class GuildNames(GuildStore store)
{
    public Task<IReadOnlyList<GuildReport>> OpenReportsAsync(Func<string, NpgsqlCommand> command, int most, CancellationToken cancel) => GuildStore.ReportsAsync(command, most, cancel);

    /// <summary>There was nothing wrong with it.</summary>
    public static async Task<bool> CloseReportAsync(Func<string, NpgsqlCommand> command, Guid report, CancellationToken cancel) =>
        await GuildStore.CloseReportAsync(command, report, await FriendStore.NowAsync(command, cancel), cancel);

    /// <summary>The guild gets a made-up name and no text, and its leader cannot change them for some days.</summary>
    /// <param name="seen">The mark of the words that the admin saw. If the leader was faster, nothing happens.</param>
    /// <param name="admin">Who. It is written down with the old words, which never go into a log.</param>
    /// <returns>False: there is no such guild, or it has other words by now.</returns>
    public async Task<bool> ResetAsync(Func<string, NpgsqlCommand> command, Guid guild, Guid seen, string admin, CancellationToken cancel)
    {
        if (!await GuildStore.LockAsync(command, guild, cancel)) return false;
        var now = await FriendStore.NowAsync(command, cancel);
        var row = (await store.ReadAsync(command, [guild], now, cancel)).Single();
        if (row.Mark != seen) return false;
        for (var tries = 0; tries < 5; tries++)
        {
            var name = $"Guild {RandomNumberGenerator.GetInt32(100_000, 1_000_000)}";
            // Its own key, whatever words are allowed.
            var key = NameFilter.KeyOf(name);
            if (!await GuildStore.TakeNameAsync(command, guild, key, cancel)) continue;
            await store.ResetAsync(command, row, name, admin, now, cancel);
            return true;
        }
        throw new InvalidOperationException("No free name for a guild was found");
    }
}
