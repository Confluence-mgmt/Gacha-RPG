using Game.Config;
using Game.Contracts;
using Game.Server.Battles;
using Game.Server.Box;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Privacy;
using Grpc.Core;
using MagicOnion;
using Npgsql;

namespace Game.Server.AutoSettings;

[AsksNobody("a player alone with their own units, and nothing here costs money", nameof(GetAutoSettings), nameof(SaveAutoSettings))]
public sealed class AutoSettingsService(NpgsqlDataSource database, ChangeHandler changes, GameConfig config, AutoSettingsStore store, PlayerBox box)
    : PlayerServiceBase<IAutoSettingsService>(changes), IAutoSettingsService
{
    public async UnaryResult<GetAutoSettingsReply> GetAutoSettings(GetAutoSettingsRequest request)
    {
        if (request?.UnitIds is not { Length: <= GetAutoSettingsRequest.Most } ids || ids.Distinct().Count() != ids.Length) throw RefusedException.BadRequest();
        var me = PlayerId;
        var there = await store.ReadAsync(new(sql => Command(sql, me), Cancel), ids);
        if (ids.Length == 0) return new() { Units = [.. there.Where(one => one.Value is not null).OrderBy(one => one.Key).Select(one => new UnitAutoSettings { UnitId = one.Key, Auto = one.Value })] };
        return there.Count == ids.Length ? new() { Units = [.. ids.Select(id => new UnitAutoSettings { UnitId = id, Auto = there[id] })] } : throw RefusedException.NotFound();
    }

    [Switch]
    public async UnaryResult<UnitAutoSettings> SaveAutoSettings(SaveAutoSettingsRequest request) => await ChangeAsync("AutoSettings.Save", request, async change =>
    {
        // The same question as at a start, so nothing is kept that a start would refuse.
        if (!Fighters.Allows(config, request.Auto)) throw new RefusedException(StatusCode.FailedPrecondition, BattleErrorCodes.BadAuto);
        await box.UnitsAsync(change, [request.UnitId]);
        await AutoSettingsStore.SaveAsync(change, request.UnitId, request.Auto);
        return new UnitAutoSettings { UnitId = request.UnitId, Auto = request.Auto };
    });

    private NpgsqlCommand Command(string sql, Guid me)
    {
        var command = database.CreateCommand(sql);
        command.Parameters.AddWithValue("me", me);
        return command;
    }
}
