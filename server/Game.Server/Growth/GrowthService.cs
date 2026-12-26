using System.Data;
using Game.Contracts;
using Game.Server.Box;
using Game.Server.Daily;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Wallet;
using Grpc.Core;
using MagicOnion;
using MessagePack;
using Npgsql;

namespace Game.Server.Growth;

public sealed class GrowthService(NpgsqlDataSource database, ChangeHandler changes, GrowthBook book, PlayerBox box, IMissionReports missions)
    : PlayerServiceBase<IGrowthService>(changes), IGrowthService
{
    /// <summary>Stands in box_history of every player, and the first session looks for it there. Never another value.</summary>
    public const string LevelUpCall = "Growth.LevelUp";

    private delegate GrowthAnswer Rule(OwnedUnit unit, Func<string, long> held, OwnedUnit? duplicate);

    private UnitGrowth Rules => book.Rules;

    public async UnaryResult<GrowthInfo> GetGrowth(GetGrowthRequest request)
    {
        var (units, goods) = await LookAsync((request ?? throw RefusedException.BadRequest()).UnitId);
        return book.Show(units[0], Held(goods));
    }

    public async UnaryResult<GrowthReply> LevelUp(LevelUpRequest request) => await StepAsync(Of(request));
    public async UnaryResult<GrowthReply> Evolve(EvolveRequest request) => await StepAsync(Of(request));
    public async UnaryResult<GrowthReply> Awaken(AwakenRequest request) => await StepAsync(Of(request));
    public async UnaryResult<GrowthReply> Ascend(AscendRequest request) => await StepAsync(Of(request));
    public async UnaryResult<GrowthReply> LimitBreak(LimitBreakRequest request) => await StepAsync(Of(request));
    public async UnaryResult<GrowthReply> Boost(BoostRequest request) => await StepAsync(Of(request));

    public async UnaryResult<GrowthPreview> GetLevelUpPreview(LevelUpRequest request) => await PreviewAsync(Of(request));
    public async UnaryResult<GrowthPreview> GetEvolvePreview(EvolveRequest request) => await PreviewAsync(Of(request));
    public async UnaryResult<GrowthPreview> GetAwakenPreview(AwakenRequest request) => await PreviewAsync(Of(request));
    public async UnaryResult<GrowthPreview> GetAscendPreview(AscendRequest request) => await PreviewAsync(Of(request));
    public async UnaryResult<GrowthPreview> GetLimitBreakPreview(LimitBreakRequest request) => await PreviewAsync(Of(request));
    public async UnaryResult<GrowthPreview> GetBoostPreview(BoostRequest request) => await PreviewAsync(Of(request));

    private Step<LevelUpRequest> Of(LevelUpRequest? request)
    {
        if (request?.Items is not { Length: <= LevelUpRequest.MostLines } items || Array.Exists(items, line => line?.Item is null)) throw RefusedException.BadRequest();
        // More than the rules can count is as impossible as less than one.
        return new(LevelUpCall, request, (unit, held, _) =>
            Rules.LevelUp(unit, [.. items.Select(line => (line.Item, line.Count is > 0 and <= int.MaxValue ? (int)line.Count : 0))], held));
    }

    private Step<EvolveRequest> Of(EvolveRequest? request) =>
        new("Growth.Evolve", request ?? throw RefusedException.BadRequest(), (unit, held, _) => Rules.Evolve(unit, held, request.Way));

    private Step<AwakenRequest> Of(AwakenRequest? request) =>
        new("Growth.Awaken", request ?? throw RefusedException.BadRequest(), (unit, held, _) => Rules.Awaken(unit, held, request.Way));

    private Step<AscendRequest> Of(AscendRequest? request) =>
        new("Growth.Ascend", request ?? throw RefusedException.BadRequest(), (unit, held, _) => Rules.Ascend(unit, held, request.Way));

    private Step<LimitBreakRequest> Of(LimitBreakRequest? request) => new("Growth.LimitBreak", request!, request switch
    {
        { With: BreakWith.Stone, DuplicateId: 0 } => (unit, held, _) => Rules.LimitBreakWithStone(unit, held),
        { With: BreakWith.Duplicate, DuplicateId: not 0 } => (unit, _, duplicate) => Rules.LimitBreak(unit, duplicate!),
        { With: BreakWith.DuplicateForTokens, DuplicateId: not 0 } => (unit, _, duplicate) => Rules.TradeDuplicate(unit, duplicate!),
        _ => throw RefusedException.BadRequest(),
    }, request.DuplicateId);

    private Step<BoostRequest> Of(BoostRequest? request) =>
        new("Growth.Boost", request?.Item is null ? throw RefusedException.BadRequest() : request, (unit, held, _) => Rules.Boost(unit, request.Item, request.Count, held));

    /// <summary>Every step: read under the player's lock, let the rules decide, then take, give and save what they say.</summary>
    private Task<GrowthReply> StepAsync<TRequest>(Step<TRequest> step) where TRequest : IGrowthRequest =>
        ChangeAsync(step.Call, step.Request, async change =>
        {
            var (call, request) = (step.Call, step.Request);
            var unit = (await box.UnitsAsync(change, [request.UnitId]))[0];
            var held = await box.HeldAsync(change);
            BoxUnit? other = null;
            if (step.Duplicate != 0)
            {
                try
                {
                    other = (await box.UnitsAsync(change, [step.Duplicate]))[0];
                }
                catch (RefusedException e) when (e.Status == StatusCode.NotFound)
                {
                    // Most often a second tap has used it up already. So the player gets to see how things are now.
                    throw Refused(GrowthErrorCodes.Changed, []);
                }
            }
            if (request.Seen != Mark(unit, other)) throw Refused(GrowthErrorCodes.Changed, []);
            var answer = step.Ask(book, unit, held, other);
            if (answer.Change is not { } done) throw Refused(CodeOf(answer.Refused!.Value), Counts(answer.Missing));

            await missions.ReportAsync(change, MissionKinds.UnitGrown, done.Steps(unit.State));
            if (done.Used is { } used) await box.UseUpAsync(change, request, call, [Thing.Unit(used.Id)]);
            Gift[] gives = [.. done.Gives.Select(give => Gift.Goods(give.Item, give.Count))];
            var received = done.Costs.Count > 0
                ? await box.ExchangeAsync(change, request, call, Amounts(done.Costs), gives)
                : await box.GiveAsync(change, request, call, gives);
            if (done.After != unit.State) await box.SaveAsync(change, request, call, unit.Id, done.After);
            return Reply(unit, other, done, await box.HeldAsync(change), received);

            RefusedException Refused(string code, ItemCount[] missing)
            {
                var more = new GrowthRefused { Missing = missing, Now = book.Show(unit, held) };
                Context.CallContext.ResponseTrailers.Add(GrowthRefused.Trailer, MessagePackSerializer.Serialize(more, Wire.Options));
                return new(StatusCode.FailedPrecondition, code);
            }
        });

    /// <summary>What StepAsync would answer now. Asks the same rule and the same wallet rules, but writes nothing and takes no lock.</summary>
    private async Task<GrowthPreview> PreviewAsync<TRequest>(Step<TRequest> step) where TRequest : IGrowthRequest
    {
        var (units, goods) = await LookAsync(step.Duplicate == 0 ? [step.Request.UnitId] : [step.Request.UnitId, step.Duplicate]);
        var (unit, other, held) = (units[0], units.ElementAtOrDefault(1), Held(goods));
        var answer = step.Ask(book, unit, held, other);
        return new()
        {
            Seen = Mark(unit, other),
            Now = book.Show(unit, held),
            Refused = answer.Refused is { } reason ? CodeOf(reason) : null,
            Missing = Counts(answer.Missing),
            After = answer.Change is { } done ? After(done) : null,
        };

        GrowthReply After(GrowthChange done)
        {
            var (costs, gives) = (Amounts(done.Costs), Amounts(done.Gives));
            // The rule has just found that there is enough.
            foreach (var line in (Amount[])[.. WalletRules.Take(goods, costs)!, .. WalletRules.Give(gives)])
                goods[line.Item] = goods.GetValueOrDefault(line.Item) + line.Count;
            string[] moved = [.. costs.Concat(gives).Select(line => line.Item), WalletItems.CrystalsPaid, WalletItems.CrystalsFree];
            return Reply(unit, other, done, Held(goods), new()
            {
                // Only goods, which always fit.
                Lines = [.. gives.Select(give => new ReceivedLine { As = ReceivedAs.Goods, Id = give.Item, Count = give.Count })],
                Balances = PlayerWallet.ToReply(goods.Where(line => moved.Contains(line.Key)).ToDictionary()),
            });
        }
    }

    /// <summary>These units, in this order, and all goods by their rows in the wallet. "not_found" if a unit is not there or not of this player.</summary>
    private async Task<(BoxUnit[] Units, Dictionary<string, long> Goods)> LookAsync(params long[] ids)
    {
        await using var connection = await database.OpenConnectionAsync(Cancel);
        // One view for both reads, or the unit could be from before a step and the goods from after it.
        await using var view = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, Cancel);
        var units = new List<BoxUnit>();
        await using (var read = new NpgsqlCommand(Rows.Units + " AND id = ANY(@ids)", connection, view) { Parameters = { new("me", PlayerId), new("ids", ids) } })
        await using (var row = await read.ExecuteReaderAsync(Cancel))
            while (await row.ReadAsync(Cancel)) units.Add(Rows.Unit(row));
        await using var goods = new NpgsqlCommand("SELECT item, amount FROM wallet WHERE player_id = @me", connection, view) { Parameters = { new("me", PlayerId) } };
        return ([.. ids.Select(id => units.Find(unit => unit.Id == id) ?? throw RefusedException.NotFound())], await PlayerWallet.ReadAsync(goods, Cancel));
    }

    private static Func<string, long> Held(Dictionary<string, long> goods) => item => item == WalletItems.Crystals
        ? goods.GetValueOrDefault(WalletItems.CrystalsPaid) + goods.GetValueOrDefault(WalletItems.CrystalsFree)
        : goods.GetValueOrDefault(item);

    /// <summary>Over every unit that the step touches.</summary>
    private string Mark(BoxUnit unit, BoxUnit? duplicate) => duplicate is null ? book.Mark(book.Owned(unit)) : book.Mark(book.Owned(unit), book.Owned(duplicate));

    /// <param name="held">After the step.</param>
    private GrowthReply Reply(BoxUnit unit, BoxUnit? duplicate, GrowthChange done, Func<string, long> held, Received received) => new()
    {
        Now = book.Show(unit with { State = done.After }, held),
        StatsBefore = GrowthBook.Show(done.StatsBefore),
        Used = Counts(done.Costs),
        Received = received,
        LostXp = done.LostXp,
        Duplicate = done.Used is null ? null : new() { Unit = duplicate!.ToInfo(), KeptLuck = done.Used.KeptLuck, LostLuck = done.Used.LostLuck },
    };

    private static Amount[] Amounts(IEnumerable<ItemAmount> amounts) => [.. amounts.Select(amount => new Amount(amount.Item, amount.Count))];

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

    /// <summary>What a request asks for, whether it is only looked at or done.</summary>
    /// <param name="Call">Its name in the history and the ledger.</param>
    /// <param name="Duplicate">0: none.</param>
    private sealed record Step<TRequest>(string Call, TRequest Request, Rule Rule, long Duplicate = 0) where TRequest : IGrowthRequest
    {
        public GrowthAnswer Ask(GrowthBook book, BoxUnit unit, Func<string, long> held, BoxUnit? duplicate) =>
            Rule(book.Owned(unit), held, duplicate is null ? null : book.Owned(duplicate));
    }
}
