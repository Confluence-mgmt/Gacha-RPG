using Game.Server.Social;
using Npgsql;

namespace Game.Server.Admin;

/// <summary>The reported guilds. Who reported stays in Social/: this page never asks.</summary>
internal sealed class GuildNameDesk(GuildNames names) : INameDesk
{
    public string Kind => "Guilds";

    public async Task<IReadOnlyList<NameReport>> OpenAsync(Func<string, NpgsqlCommand> command, int most, CancellationToken cancel) =>
        [.. (await names.OpenReportsAsync(command, most, cancel)).Select(report =>
            new NameReport(report.Id, report.Guild, report.Mark, report.Name, report.Reason == (int)Contracts.GuildReportReason.Name ? "the name" : "the text", report.At, report.About))];

    public async Task<NameReset> ResetAsync(Func<string, NpgsqlCommand> command, Guid about, Guid mark, string admin, CancellationToken cancel)
    {
        var leader = await LeaderAsync(command, about, cancel);
        var tell = leader is { } player && await NameDesks.HoldAsync(command, player, cancel);
        if (!await names.ResetAsync(command, about, mark, admin, cancel)) return new(false, null, await IsThereAsync(command, "guilds", about, cancel));
        // The guild is locked now. If somebody else leads it since a moment ago, they see the new name and get no mail: a second
        // player must not be locked after a guild.
        return new(true, tell && await LeaderAsync(command, about, cancel) == leader ? leader : null);
    }

    public async Task<bool?> CloseAsync(Func<string, NpgsqlCommand> command, Guid report, CancellationToken cancel) =>
        await GuildNames.CloseReportAsync(command, report, cancel) ? true : await IsThereAsync(command, "guild_reports", report, cancel) ? false : null;

    private static async Task<Guid?> LeaderAsync(Func<string, NpgsqlCommand> command, Guid guild, CancellationToken cancel)
    {
        await using var find = command("SELECT player_id FROM guild_members WHERE guild_id = @guild AND role = @leader");
        find.Parameters.AddWithValue("guild", guild);
        find.Parameters.AddWithValue("leader", (short)GuildRole.Leader);
        return await find.ExecuteScalarAsync(cancel) as Guid?;
    }

    private static async Task<bool> IsThereAsync(Func<string, NpgsqlCommand> command, string table, Guid id, CancellationToken cancel)
    {
        await using var find = command($"SELECT EXISTS (SELECT FROM {table} WHERE id = @id)");
        find.Parameters.AddWithValue("id", id);
        return await find.ExecuteScalarAsync(cancel) is true;
    }
}
