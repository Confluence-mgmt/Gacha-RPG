using System.Data;
using Game.Contracts;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Privacy;
using Grpc.Core;
using MagicOnion;
using MessagePack;
using Npgsql;

namespace Game.Server.Packs;

[AsksNobody("it was asked before the money was taken, and what is paid for has to arrive", nameof(GetPacks), nameof(TakeCardDays), nameof(UseTicket))]
public sealed class PacksService(NpgsqlDataSource database, ChangeHandler changes, PlayerCards cards, StarterPacks starters, TimeProvider clock)
    : PlayerServiceBase<IPacksService>(changes), IPacksService
{
    public async UnaryResult<PacksInfo> GetPacks()
    {
        await using var connection = await database.OpenConnectionAsync(Cancel);
        await using var view = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, Cancel);
        return await PageAsync(sql => new(sql, connection, view) { Parameters = { new("me", PlayerId) } }, Cancel);
    }

    [Switch]
    public async UnaryResult<CardDaysReply> TakeCardDays(TakeCardDaysRequest request) => await ChangeAsync("Packs.TakeCardDays", request, async change =>
    {
        var taken = await cards.TakeAsync(change, request);
        return new CardDaysReply { Crystals = taken?.Crystals ?? 0, Days = taken?.Days ?? 0, Balances = taken?.Now, Now = await PageAsync(change.Command, change.Cancel) };
    });

    [Switch]
    public async UnaryResult<UseTicketReply> UseTicket(UseTicketRequest request) => await ChangeAsync("Packs.UseTicket", request, async change =>
    {
        try
        {
            return new UseTicketReply { Received = await starters.UseTicketAsync(change, request, request.Unit ?? ""), Now = await PageAsync(change.Command, change.Cancel) };
        }
        catch (RefusedException e) when (e.Status == StatusCode.FailedPrecondition)
        {
            Context.CallContext.ResponseTrailers.Add(PacksRefused.Trailer, MessagePackSerializer.Serialize(new PacksRefused { Now = await PageAsync(change.Command, change.Cancel) }, Wire.Options));
            throw;
        }
    });

    private async Task<PacksInfo> PageAsync(Func<string, NpgsqlCommand> command, CancellationToken cancel)
    {
        var now = clock.GetUtcNow();
        return new()
        {
            NowMs = now.ToUnixTimeMilliseconds(),
            DayEndsAtMs = cards.DayEndsAt(now).ToUnixTimeMilliseconds(),
            Card = cards.ToInfo(await PackRows.CardsAsync(command, cancel), now),
            Ticket = starters.ToInfo(await PackRows.StarterAsync(command, cancel)),
        };
    }
}
