using System.Data;
using Game.Contracts;
using Game.Server.Box;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Wallet;
using Grpc.Core;
using MagicOnion;
using MessagePack;
using Npgsql;

namespace Game.Server.Growth;

public sealed class GrowthService(NpgsqlDataSource database, ChangeHandler changes, GrowthBook book, PlayerBox box)
    : PlayerServiceBase<IGrowthService>(changes), IGrowthService
{
    private UnitGrowth Rules => book.Rules;

    public async UnaryResult<GrowthInfo> GetGrowth(GetGrowthRequest request)
    {
        if (request is null) throw RefusedException.BadRequest();
        await using var connection = await database.OpenConnectionAsync(Cancel);
        // One view for both reads, or the unit could be from before a step and the goods from after it.
        await using var view = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, Cancel);
        BoxUnit unit;
        await using (var read = new NpgsqlCommand(Rows.Units + " AND id = @id", connection, view) { Parameters = { new("me", PlayerId), new("id", request.UnitId) } })
        await using (var row = await read.ExecuteReaderAsync(Cancel))
            unit = await row.ReadAsync(Cancel) ? Rows.Unit(row) : throw RefusedException.NotFound();
        await using var goods = new NpgsqlCommand("SELECT item, amount FROM wallet WHERE player_id = @me", connection, view) { Parameters = { new("me", PlayerId) } };
        var held = await PlayerWallet.ReadAsync(goods, Cancel);
        return book.Show(unit, item => item == WalletItems.Crystals
            ? held.GetValueOrDefault(WalletItems.CrystalsPaid) + held.GetValueOrDefault(WalletItems.CrystalsFree)
            : held.GetValueOrDefault(item));
    }

    public async UnaryResult<GrowthReply> LevelUp(LevelUpRequest request) => await StepAsync("Growth.LevelUp", request, (unit, held, _) =>
    {
        if (request.Items is not { Length: <= LevelUpRequest.MostLines } items || Array.Exists(items, line => line?.Item is null)) throw RefusedException.BadRequest();
        // More than the rules can count is as impossible as less than one.
        return Rules.LevelUp(unit, [.. items.Select(line => (line.Item, line.Count is > 0 and <= int.MaxValue ? (int)line.Count : 0))], held);
    });

    public async UnaryResult<GrowthReply> Evolve(EvolveRequest request) =>
        await StepAsync("Growth.Evolve", request, (unit, held, _) => Rules.Evolve(unit, held, request.Way));

    public async UnaryResult<GrowthReply> Awaken(AwakenRequest request) =>
        await StepAsync("Growth.Awaken", request, (unit, held, _) => Rules.Awaken(unit, held, request.Way));

    public async UnaryResult<GrowthReply> Ascend(AscendRequest request) =>
        await StepAsync("Growth.Ascend", request, (unit, held, _) => Rules.Ascend(unit, held, request.Way));

    public async UnaryResult<GrowthReply> LimitBreak(LimitBreakRequest request) =>
        await StepAsync("Growth.LimitBreak", request, (unit, held, duplicate) => (request.With, duplicate) switch
        {
            (BreakWith.Stone, null) => Rules.LimitBreakWithStone(unit, held),
            (BreakWith.Duplicate, { } other) => Rules.LimitBreak(unit, other),
            (BreakWith.DuplicateForTokens, { } other) => Rules.TradeDuplicate(unit, other),
            _ => throw RefusedException.BadRequest(),
        }, request.DuplicateId);

    public async UnaryResult<GrowthReply> Boost(BoostRequest request) => await StepAsync("Growth.Boost", request, (unit, held, _) =>
        Rules.Boost(unit, request.Item ?? throw RefusedException.BadRequest(), request.Count, held));

    /// <summary>Every step: read under the player's lock, let the rules decide, then take, give and save what they say.</summary>
    /// <param name="step">Gets the unit, how much there is of an item, and the duplicate if one is named.</param>
    /// <param name="duplicate">0: none.</param>
    private Task<GrowthReply> StepAsync<TRequest>(
        string call, TRequest request, Func<OwnedUnit, Func<string, long>, OwnedUnit?, GrowthAnswer> step, long duplicate = 0) where TRequest : IGrowthRequest =>
        ChangeAsync(call, request, async change =>
        {
            var unit = (await box.UnitsAsync(change, [request.UnitId]))[0];
            var held = await box.HeldAsync(change);
            // Before the duplicate is looked for: after a second tap it is gone, and the player should see why.
            if (request.Seen != book.Mark(book.Owned(unit))) throw Refused(GrowthErrorCodes.Changed, []);
            var other = duplicate == 0 ? null : (await box.UnitsAsync(change, [duplicate]))[0];
            var answer = step(book.Owned(unit), held, other is null ? null : book.Owned(other));
            if (answer.Change is not { } done) throw Refused(CodeOf(answer.Refused!.Value), Counts(answer.Missing));

            if (done.Used is { } used) await box.UseUpAsync(change, request, call, [Thing.Unit(used.Id)]);
            Gift[] gives = [.. done.Gives.Select(give => Gift.Goods(give.Item, give.Count))];
            var received = done.Costs.Count > 0
                ? await box.ExchangeAsync(change, request, call, [.. done.Costs.Select(cost => new Amount(cost.Item, cost.Count))], gives)
                : await box.GiveAsync(change, request, call, gives);
            if (done.After != unit.State) await box.SaveAsync(change, request, call, unit.Id, done.After);

            return new GrowthReply
            {
                Now = book.Show(unit with { State = done.After }, await box.HeldAsync(change)),
                StatsBefore = GrowthBook.Show(done.StatsBefore),
                Used = Counts(done.Costs),
                Received = received,
                LostXp = done.LostXp,
                Duplicate = done.Used is null ? null : new() { Unit = other!.ToInfo(), KeptLuck = done.Used.KeptLuck, LostLuck = done.Used.LostLuck },
            };

            RefusedException Refused(string code, ItemCount[] missing)
            {
                var more = new GrowthRefused { Missing = missing, Now = book.Show(unit, held) };
                Context.CallContext.ResponseTrailers.Add(GrowthRefused.Trailer, MessagePackSerializer.Serialize(more, Wire.Options));
                return new(StatusCode.FailedPrecondition, code);
            }
        });

    private static ItemCount[] Counts(IEnumerable<ItemAmount> amounts) => [.. amounts.Select(amount => new ItemCount { Item = amount.Item, Count = amount.Count })];

    private static string CodeOf(GrowthRefusal reason) => reason switch
    {
        GrowthRefusal.UnknownItem => GrowthErrorCodes.UnknownItem,
        GrowthRefusal.BadCount => GrowthErrorCodes.BadCount,
        GrowthRefusal.UnknownWay => GrowthErrorCodes.UnknownWay,
        GrowthRefusal.NotEnough => WalletErrorCodes.NotEnough,
        GrowthRefusal.LevelCap => GrowthErrorCodes.LevelCap,
        GrowthRefusal.OnlyBattles => GrowthErrorCodes.OnlyBattles,
        GrowthRefusal.LevelTooLow => GrowthErrorCodes.LevelTooLow,
        GrowthRefusal.WrongTier => GrowthErrorCodes.WrongTier,
        GrowthRefusal.LastTier => GrowthErrorCodes.LastTier,
        GrowthRefusal.MaxBreaks => GrowthErrorCodes.MaxBreaks,
        GrowthRefusal.CanStillBreak => GrowthErrorCodes.CanStillBreak,
        GrowthRefusal.SameUnit => GrowthErrorCodes.SameUnit,
        GrowthRefusal.OtherKind => GrowthErrorCodes.OtherKind,
        GrowthRefusal.Locked => BoxErrorCodes.UnitLocked,
        GrowthRefusal.Equipped => BoxErrorCodes.UnitEquipped,
        GrowthRefusal.InTeam => BoxErrorCodes.UnitInTeam,
        GrowthRefusal.BoostsFull => GrowthErrorCodes.BoostsFull,
        _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, "a new reason"),
    };
}
