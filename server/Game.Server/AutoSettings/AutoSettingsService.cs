using Game.Config;
using Game.Contracts;
using Game.Server.Battles;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Privacy;
using Grpc.Core;
using MagicOnion;

namespace Game.Server.AutoSettings;

[AsksNobody("a player alone with their own units, and nothing here costs money", nameof(GetAutoSettings), nameof(SaveAutoSettings))]
public sealed class AutoSettingsService(ChangeHandler changes, GameConfig config, AutoSettingsStore store)
    : PlayerServiceBase<IAutoSettingsService>(changes), IAutoSettingsService
{
    public async UnaryResult<GetAutoSettingsReply> GetAutoSettings(GetAutoSettingsRequest request)
    {
        if (request?.UnitIds is not { Length: <= GetAutoSettingsRequest.Most } ids || ids.Distinct().Count() != ids.Length) throw RefusedException.BadRequest();
        var there = await store.ReadAsync(store.Look(PlayerId, Cancel), ids);
        if (ids.Length == 0) return new() { Units = [.. there.Values.Where(one => one.Auto is not null).OrderBy(one => one.UnitId)] };
        return there.Count == ids.Length ? new() { Units = [.. ids.Select(id => there[id])] } : throw RefusedException.NotFound();
    }

    [Switch]
    public async UnaryResult<UnitAutoSettings> SaveAutoSettings(SaveAutoSettingsRequest request) => await ChangeAsync("AutoSettings.Save", request, async change =>
    {
        // The same question as at a start, so nothing is kept that a start would refuse.
        if (!Fighters.Allows(config, request.Auto)) throw new RefusedException(StatusCode.FailedPrecondition, BattleErrorCodes.BadAuto);
        // Under the lock of the player: of two phones that change the same unit at once, the second one finds what the first one did.
        var there = await store.ReadAsync(new(change.Command, change.Cancel), [request.UnitId]);
        if (!there.TryGetValue(request.UnitId, out var now)) throw RefusedException.NotFound();
        if (now.Seen != request.Seen) throw new RefusedException(StatusCode.FailedPrecondition, AutoSettingsErrorCodes.Changed);
        await AutoSettingsStore.SaveAsync(change, request.UnitId, request.Auto);
        return new UnitAutoSettings { UnitId = request.UnitId, Auto = request.Auto, Seen = AutoSettingsStore.SeenOf(request.Auto) };
    });
}
