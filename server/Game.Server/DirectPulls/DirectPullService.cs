using Game.Contracts;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Privacy;
using MagicOnion;
using Npgsql;

namespace Game.Server.DirectPulls;

[AsksNobody("a look at what was paid and rolled, and the note that it was seen", nameof(GetDirectPulls), nameof(SayDirectPullSeen))]
public sealed class DirectPullService(NpgsqlDataSource database, ChangeHandler changes, TimeProvider clock) : PlayerServiceBase<IDirectPullService>(changes), IDirectPullService
{
    public async UnaryResult<DirectPullsInfo> GetDirectPulls()
    {
        await using var connection = await database.OpenConnectionAsync(Cancel);
        return await DirectPullRows.WaitingAsync(sql => new(sql, connection) { Parameters = { new("me", PlayerId) } }, Cancel);
    }

    [Switch(StaysOpen = "it only notes that a result was seen")]
    public async UnaryResult<DirectPullsInfo> SayDirectPullSeen(SayDirectPullSeenRequest request) => await ChangeAsync("Summon.DirectPullSeen", request, async change =>
        await DirectPullRows.SeenAsync(change, request.PurchaseId, clock.GetUtcNow()) ? await DirectPullRows.WaitingAsync(change.Command, change.Cancel) : throw RefusedException.NotFound());
}
