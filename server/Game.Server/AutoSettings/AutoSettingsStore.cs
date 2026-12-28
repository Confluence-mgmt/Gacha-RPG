using System.Text.Json;
using Game.Config;
using Game.Contracts;
using Game.Server.Battles;
using Game.Server.Data;
using Game.Server.Equipment;
using NpgsqlTypes;

namespace Game.Server.AutoSettings;

/// <summary>The table auto_settings, and nobody else's.</summary>
public sealed class AutoSettingsStore(GameConfig config) : IUnitAuto
{
    /// <summary>The names are in the database: never rename them.</summary>
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<BattleAuto?[]> OfAsync(Change change, IReadOnlyList<long> units)
    {
        if (units.Count == 0) return [];
        var there = await ReadAsync(new(change.Command, change.Cancel), units);
        return [.. units.Select(there.GetValueOrDefault)];
    }

    /// <param name="units">None: all for which something is saved.</param>
    /// <returns>Those of the units that are there and of this player.</returns>
    internal async Task<Dictionary<long, BattleAuto?>> ReadAsync(Source source, IReadOnlyList<long> units)
    {
        await using var read = source.Command(
            """
            SELECT u.id, a.modes, a.arts, a.rules::text FROM units u LEFT JOIN auto_settings a ON (a.player_id, a.unit_id) = (u.player_id, u.id)
            WHERE u.player_id = @me AND CASE WHEN cardinality(@units) = 0 THEN a.unit_id IS NOT NULL ELSE u.id = ANY(@units) END
            """);
        read.Parameters.AddWithValue("units", units.ToArray());
        var there = new Dictionary<long, BattleAuto?>();
        await using var row = await read.ExecuteReaderAsync(source.Cancel);
        while (await row.ReadAsync(source.Cancel))
        {
            var auto = row.IsDBNull(1) ? null : new BattleAuto
            {
                Modes = [.. row.GetFieldValue<short[]>(1).Select(mode => (int)mode)],
                Arts = row.IsDBNull(2) ? null : row.GetInt16(2),
                Rules = [.. JsonSerializer.Deserialize<Rule[]>(row.GetString(3), Json)!.Select(rule => new BattleAutoRule { Condition = rule.Condition, Value = rule.Value, Action = rule.Action })],
            };
            // A newer config may offer less. Then the unit fights as a new one, and no start is refused for something the player cannot see.
            there.Add(row.GetInt64(0), Fighters.Allows(config, auto) ? auto : null);
        }
        return there;
    }

    /// <param name="auto">Checked before with Fighters.Allows, and of a unit that this player has.</param>
    internal static async Task SaveAsync(Change change, long unit, BattleAuto? auto)
    {
        await using var write = change.Command(auto is null
            ? "DELETE FROM auto_settings WHERE player_id = @me AND unit_id = @unit"
            : """
              INSERT INTO auto_settings (player_id, unit_id, modes, arts, rules) VALUES (@me, @unit, @modes, @arts, @rules)
              ON CONFLICT (player_id, unit_id) DO UPDATE SET modes = @modes, arts = @arts, rules = @rules
              """);
        write.Parameters.AddWithValue("unit", unit);
        if (auto is not null)
        {
            write.Parameters.AddWithValue("modes", auto.Modes.Select(mode => (short)mode).ToArray());
            write.Parameters.Add(new("arts", NpgsqlDbType.Smallint) { Value = auto.Arts is { } arts ? (short)arts : DBNull.Value });
            write.Parameters.AddWithValue("rules", NpgsqlDbType.Jsonb, JsonSerializer.Serialize(auto.Rules.Select(rule => new Rule(rule.Condition, rule.Value, rule.Action)), Json));
        }
        await write.ExecuteNonQueryAsync(change.Cancel);
    }

    private sealed record Rule(int Condition, long Value, int Action);
}
