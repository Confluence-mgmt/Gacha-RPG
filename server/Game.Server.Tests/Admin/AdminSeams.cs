using Game.Server.Admin;
using Game.Server.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Game.Server.Tests.Admin;

/// <summary>What a feature adds to the admin page, the way Admin/README.md says: a code to find a player by, and a part of the player's page.</summary>
internal sealed class SeamFeature : IFeature
{
    public const string Hostile = "<script>alert('x')</script>\"><img src=x onerror=alert(1)>";

    public void AddServices(IServiceCollection services) => services
        .AddScoped<IPlayerSearch, CodeSearch>()
        .AddPlayerPanel("Name and reports", "What the player calls themselves.", ["Name"], $"SELECT 1::bigint, '{Hostile.Replace("'", "''")}' WHERE @me IS NOT NULL AND 1 < @before LIMIT @most")
        .AddScoped<IPlayerPanel, BrokenPanel>();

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
}
