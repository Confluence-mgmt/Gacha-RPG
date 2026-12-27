using Game.Server.Admin;
using Game.Server.Hosting;
using Game.Server.PlayerNames;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Game.Server.Tests.Admin;

/// <summary>What a feature adds to the admin page, the way Admin/README.md says: a code to find a player by, and a part of the player's page.</summary>
internal sealed class SeamFeature : IFeature
{
    public const string Hostile = "<script>alert('x')</script>\"><img src=x onerror=alert(1)>";

    /// <summary>With this the names of players are not there yet, as before T-164.</summary>
    public static readonly (string Name, string Value) NoPlayers = ("Test:NoNamesOfPlayers", "yes");

    public void AddServices(IServiceCollection services)
    {
        var players = services.Single(one => one.ServiceType == typeof(INameDesk) && one.ImplementationType == typeof(PlayerNameDesk));
        services.Remove(players);
        services.AddScoped<INameDesk>(s => s.GetRequiredService<IConfiguration>()[NoPlayers.Name] == null ? ActivatorUtilities.CreateInstance<PlayerNameDesk>(s) : new TestNames("Others"));
        Add(services);
    }

    private static void Add(IServiceCollection services) => services
        .AddScoped<IPlayerSearch, CodeSearch>()
        .AddPlayerPanel("Shops", "What a feature adds.", ["Name"], $"SELECT 1::bigint, '{Hostile.Replace("'", "''")}' WHERE @me IS NOT NULL AND 1 < @before LIMIT @most")
        .AddScoped<IPlayerPanel, BrokenPanel>()
        .AddScoped<INameDesk>(_ => new TestNames("Tests"));

    /// <summary>"CODE-" and the end of the id.</summary>
    private sealed class CodeSearch(NpgsqlDataSource database) : IPlayerSearch
    {
        public string By => "test code";

        public async Task<Guid?> FindAsync(string typed, CancellationToken cancel)
        {
            if (!typed.StartsWith("CODE-", StringComparison.Ordinal)) return null;
            await using var find = database.CreateCommand("SELECT id FROM players WHERE right(id::text, 12) = @end");
            find.Parameters.AddWithValue("end", typed[5..]);
            return await find.ExecuteScalarAsync(cancel) as Guid?;
        }
    }

    private sealed class BrokenPanel : IPlayerPanel
    {
        public string Title => "Broken";

        public string About => "Always fails.";

        public Task<PanelRows> ReadAsync(Guid player, long before, CancellationToken cancel) => throw new InvalidOperationException("broken on purpose");
    }

    /// <summary>Stands for a feature with names. A test makes its table, without that there is no report.</summary>
    private sealed class TestNames(string kind) : INameDesk
    {
        public string Kind => kind;

        public async Task<IReadOnlyList<NameReport>> OpenAsync(Func<string, NpgsqlCommand> command, int most, CancellationToken cancel)
        {
            await using (var there = command("SELECT to_regclass('test_names') IS NOT NULL"))
                if (await there.ExecuteScalarAsync(cancel) is not true) return [];
            await using var read = command("SELECT report, id, mark, name, now() FROM test_names WHERE open ORDER BY name LIMIT @most");
            read.Parameters.AddWithValue("most", most);
            var all = new List<NameReport>();
            await using var row = await read.ExecuteReaderAsync(cancel);
            while (await row.ReadAsync(cancel)) all.Add(new(row.GetGuid(0), row.GetGuid(1), row.GetGuid(2), row.GetString(3), "the name", row.GetDateTime(4)));
            return all;
        }

        public async Task<NameReset> ResetAsync(Func<string, NpgsqlCommand> command, Guid about, Guid mark, string admin, CancellationToken cancel)
        {
            await using var reset = command("UPDATE test_names SET name = 'Guild 1', mark = gen_random_uuid(), open = false, by_admin = @admin WHERE id = @id AND mark = @mark RETURNING leader");
            reset.Parameters.AddWithValue("id", about);
            reset.Parameters.AddWithValue("mark", mark);
            reset.Parameters.AddWithValue("admin", admin);
            return await reset.ExecuteScalarAsync(cancel) is Guid leader ? new(true, leader) : new(false, null, await IsThereAsync(command, "id", about, cancel));
        }

        public async Task<bool?> CloseAsync(Func<string, NpgsqlCommand> command, Guid report, CancellationToken cancel)
        {
            await using var close = command("UPDATE test_names SET open = false WHERE report = @report AND open");
            close.Parameters.AddWithValue("report", report);
            return await close.ExecuteNonQueryAsync(cancel) == 1 ? true : await IsThereAsync(command, "report", report, cancel) ? false : null;
        }

        private static async Task<bool> IsThereAsync(Func<string, NpgsqlCommand> command, string column, Guid id, CancellationToken cancel)
        {
            await using var find = command($"SELECT EXISTS (SELECT FROM test_names WHERE {column} = @id)");
            find.Parameters.AddWithValue("id", id);
            return await find.ExecuteScalarAsync(cancel) is true;
        }
    }
}
