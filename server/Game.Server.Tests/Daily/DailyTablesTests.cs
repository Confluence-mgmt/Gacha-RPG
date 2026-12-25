using System.Text.RegularExpressions;
using Npgsql;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Daily;

/// <summary>What the database refuses by itself, whatever the code above it does.</summary>
[Collection(ServerTests.Name)]
public sealed partial class DailyTablesTests(PostgresFixture postgres)
{
    private readonly TestServer _server = postgres.Server;

    [Theory]
    [InlineData("energy", "0, now(), 1, 1, NULL, 0", null)]
    [InlineData("energy", "0, now(), 1, 1, '2024-03-08', 1", null)]
    [InlineData("energy", "-1, now(), 1, 1, NULL, 0", "energy_points_check")]
    [InlineData("energy", "0, now(), 0, 1, NULL, 0", "energy_regen_ms_check")]
    [InlineData("energy", "0, now(), 1, 0, NULL, 0", "energy_cap_check")]
    [InlineData("energy", "0, now(), 1, 1, '2024-03-08', -1", "energy_refills_check")]
    [InlineData("energy", "0, now(), 1, 1, NULL, 1", "energy_check")]
    [InlineData("energy", "0, now(), 1, 1, '2024-03-08', 0", "energy_check")]
    [InlineData("energy_payments", "gen_random_uuid(), 0, now(), NULL", null)]
    [InlineData("energy_payments", "gen_random_uuid(), -1, now(), NULL", "energy_payments_paid_check")]
    [InlineData("login_rewards", "'2024-03-08', 1", null)]
    [InlineData("login_rewards", "'2024-03-08', 0", "login_rewards_claimed_check")]
    [InlineData("missions", "'m', 0, '2024-03-08', 0, false, NULL, NULL", null)]
    [InlineData("missions", "'m', 2, '2000-01-01', 1, true, now(), gen_random_uuid()", null)]
    [InlineData("missions", "'', 0, '2024-03-08', 0, false, NULL, NULL", "missions_mission_check")]
    [InlineData("missions", "'m', 3, '2024-03-08', 0, false, NULL, NULL", "missions_period_check")]
    [InlineData("missions", "'m', -1, '2024-03-08', 0, false, NULL, NULL", "missions_period_check")]
    [InlineData("missions", "'m', 0, '2024-03-08', -1, false, NULL, NULL", "missions_done_check")]
    [InlineData("missions", "'m', 2, '2024-03-08', 0, false, NULL, NULL", "missions_check")]
    [InlineData("missions", "'m', 1, '2000-01-01', 0, false, NULL, NULL", "missions_check")]
    [InlineData("missions", "'m', 0, '2024-03-08', 1, true, now(), NULL", "missions_check1")]
    [InlineData("missions", "'m', 0, '2024-03-08', 1, true, NULL, gen_random_uuid()", "missions_check1")]
    [InlineData("missions", "'m', 0, '2024-03-08', 1, false, now(), gen_random_uuid()", "missions_check2")]
    public async Task OnlyWhatCanBe(string table, string values, string? refusedBy)
    {
        var player = (await _server.NewPlayerAsync()).Id;
        Assert.Equal(refusedBy, await InsertAsync(table, values, player));
    }

    [Theory]
    [InlineData("energy", "0, now(), 1, 1, NULL, 0")]
    [InlineData("energy_payments", "'00000000-0000-0000-0000-000000000001', 0, now(), NULL")]
    [InlineData("login_rewards", "'2024-03-08', 1")]
    [InlineData("mission_days", "'2024-03-08', '2024-03-04'")]
    [InlineData("missions", "'m', 0, '2024-03-08', 0, false, NULL, NULL")]
    public async Task EachOnceAndOnlyForAPlayer(string table, string values)
    {
        var (player, other) = ((await _server.NewPlayerAsync()).Id, (await _server.NewPlayerAsync()).Id);
        Assert.Null(await InsertAsync(table, values, player));
        Assert.Equal(table + "_pkey", await InsertAsync(table, values, player));
        Assert.Null(await InsertAsync(table, values, other));
        Assert.Equal(table + "_player_id_fkey", await InsertAsync(table, values, Guid.NewGuid()));
    }

    /// <summary>Stops forgetting, not intent.</summary>
    [Fact]
    public void OnlyTheStoreWritesThem()
    {
        var root = FeatureTests.ServerSource();
        var writers = Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal) && Writes().IsMatch(File.ReadAllText(file)));
        Assert.Equal(["DailyStore.cs"], writers.Select(Path.GetFileName));
    }

    [GeneratedRegex(@"\b(INSERT\s+INTO|UPDATE|DELETE\s+FROM|MERGE\s+INTO|COPY|TRUNCATE)\s+(ONLY\s+)?(energy|energy_payments|login_rewards|mission_days|missions|players\s+SET\s+rank)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Writes();

    /// <returns>The name of the guard that refused it.</returns>
    private async Task<string?> InsertAsync(string table, string values, Guid player)
    {
        try
        {
            await ExecuteAsync(_server.Database, $"INSERT INTO {table} VALUES (@me, {values})", ("me", player));
            return null;
        }
        catch (PostgresException e)
        {
            return e.ConstraintName;
        }
    }
}
