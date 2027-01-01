using System.Data;
using Game.Contracts;
using Game.Server.Box;
using Game.Server.Daily;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Privacy;
using Game.Server.Progress;
using Game.Server.Wallet;
using Grpc.Core;
using MagicOnion;
using MessagePack;
using Npgsql;

namespace Game.Server.Equipment;

/// <summary>Each step and its preview read with the same code and ask for the same plan. The step then compares the mark and saves.</summary>
[AsksNobody(
    "a player alone with their own things, and nothing here costs money",
    nameof(GetUnitEquipment), nameof(GetItem), nameof(GetRecipes), nameof(GetEquipPreview), nameof(GetEnhancePreview), nameof(GetLimitBreakItemPreview), nameof(GetCraftPreview), nameof(Equip), nameof(Enhance), nameof(LimitBreakItem), nameof(Craft))]
public sealed class EquipmentService(
    NpgsqlDataSource database, ChangeHandler changes, EquipmentBook book, EquipmentReader reader, PlayerBox box, PlayerWallet wallet, IMissionReports missions, IPlayerUnlocks unlocks)
    : PlayerServiceBase<IEquipmentService>(changes), IEquipmentService
{
    public async UnaryResult<GetUnitEquipmentReply> GetUnitEquipment(GetUnitEquipmentRequest request) => await LookAsync(async source =>
    {
        var (unit, items) = (await reader.UnitAsync(source, request.UnitId), await EquipmentReader.ItemsAsync(source));
        return new GetUnitEquipmentReply { Unit = book.Look(unit, items), Choices = book.Choices(unit, items) };
    });

    public async UnaryResult<GetItemReply> GetItem(GetItemRequest request) =>
        await LookAsync(source => reader.ItemScreenAsync(source, request.ItemId));

    public async UnaryResult<GetRecipesReply> GetRecipes() => await LookAsync(async source => new GetRecipesReply { Recipes = await reader.RecipesAsync(source) });

    public async UnaryResult<EquipPreview> GetEquipPreview(EquipRequest request) => await LookAsync(async source =>
    {
        var plan = Shown(await reader.PlanAsync(source, request));
        return new EquipPreview { Seen = plan.Seen, Refused = plan.Refused, Step = plan.Step };
    });

    public async UnaryResult<ItemPreview> GetEnhancePreview(EnhanceRequest request) => await LookAsync(async source =>
    {
        var plan = Shown(await reader.PlanAsync(source, request));
        return new ItemPreview { Seen = plan.Seen, Refused = plan.Refused, Missing = plan.Missing, Step = plan.Step };
    });

    public async UnaryResult<ItemPreview> GetLimitBreakItemPreview(LimitBreakItemRequest request) => await LookAsync(async source =>
    {
        var plan = Shown(await reader.PlanAsync(source, request));
        var item = (await EquipmentReader.ItemsAsync(source, [request.ItemId]))[0]!;
        return new ItemPreview
        {
            Seen = plan.Seen,
            Refused = plan.Refused,
            Missing = plan.Missing,
            Step = plan.Step,
            Blocked = [.. (await EquipmentReader.ItemsAsync(source, request.Copies)).Select(copy => new BlockedCopy { ItemId = copy!.Id, Refused = book.WhyNot(item, copy) ?? "" }).Where(copy => copy.Refused.Length > 0)],
        };
    });

    public async UnaryResult<CraftPreview> GetCraftPreview(CraftRequest request) => await LookAsync(async source =>
    {
        var plan = Shown(await reader.PlanAsync(source, request));
        return new CraftPreview { Seen = plan.Seen, Refused = plan.Refused, Missing = plan.Missing, Step = plan.Step };
    });

    public async UnaryResult<EquipStep> Equip(EquipRequest request) => await ChangeAsync("Equipment.Equip", request, async change =>
    {
        var plan = await AllowedAsync(change, request.Seen, source => reader.PlanAsync(source, request), source => reader.NowAsync(source, request));
        // One that lay in the box until now. Moving one about, and putting the same one back on where it is, is no new piece.
        var fresh = request.ItemId != 0 && (await EquipmentReader.ItemsAsync(new(change.Command, change.Cancel), [request.ItemId]))[0]!.Worn is null;
        await box.WearAsync(change, plan.Change!);
        if (fresh) await missions.ReportAsync(change, MissionKinds.ItemWorn);
        return plan.Step!;
    });

    public async UnaryResult<ItemReply> Enhance(EnhanceRequest request) =>
        await ChangeAsync("Equipment.Enhance", request, async change =>
            await SaveAsync(change, "Equipment.Enhance", request, request.ItemId,
                await AllowedAsync(change, request.Seen, source => reader.PlanAsync(source, request), source => reader.NowAsync(source, request.ItemId))));

    public async UnaryResult<ItemReply> LimitBreakItem(LimitBreakItemRequest request) =>
        await ChangeAsync("Equipment.LimitBreakItem", request, async change =>
            await SaveAsync(change, "Equipment.LimitBreakItem", request, request.ItemId,
                await AllowedAsync(change, request.Seen, source => reader.PlanAsync(source, request), source => reader.NowAsync(source, request.ItemId))));

    public async UnaryResult<CraftReply> Craft(CraftRequest request) => await ChangeAsync("Equipment.Craft", request, async change =>
    {
        var plan = await AllowedAsync(change, request.Seen, source => reader.PlanAsync(source, request), source => reader.NowAsync(source, request));
        var made = plan.Change!;
        var received = await box.ExchangeAsync(change, request, "Equipment.Craft", Amounts(made.Costs), [Gift.Item(made.Kind, made.Count, made.State)]);
        await using var count = change.Command(
            "INSERT INTO crafting (player_id, recipe, times) VALUES (@me, @recipe, 1) ON CONFLICT (player_id, recipe) DO UPDATE SET times = crafting.times + 1");
        count.Parameters.AddWithValue("recipe", request.Recipe);
        await count.ExecuteNonQueryAsync(change.Cancel);
        return new CraftReply { Step = plan.Step!, Received = received };
    });

    private static Amount[] Amounts(IEnumerable<ItemAmount> costs) => [.. costs.Select(cost => new Amount(cost.Item, cost.Count))];

    /// <summary>For a preview: a reason is part of it, but nothing can be shown of what is not there.</summary>
    private static Plan<TStep, TChange> Shown<TStep, TChange>(Plan<TStep, TChange> plan)
        where TStep : class
        where TChange : class => plan.Refused == ErrorCodes.NotFound ? throw RefusedException.NotFound() : plan;

    /// <summary>
    /// For a step, under the player's lock. The mark first: after a second tap the copies are gone, and the player should learn
    /// that something changed. A refusal brings along how things are now.
    /// </summary>
    private async Task<Plan<TStep, TChange>> AllowedAsync<TStep, TChange>(
        Change change, string seen, Func<Source, Task<Plan<TStep, TChange>>> planAsync, Func<Source, Task<EquipmentRefused>> nowAsync)
        where TStep : class
        where TChange : class
    {
        var source = new Source(change.Command, change.Cancel);
        var plan = await planAsync(source);
        var same = seen == plan.Seen;
        if (same && plan.Refused is null) return plan;
        var more = await nowAsync(source);
        if (same) more.Missing = plan.Missing;
        Context.CallContext.ResponseTrailers.Add(EquipmentRefused.Trailer, MessagePackSerializer.Serialize(more, Wire.Options));
        throw new RefusedException(StatusCode.FailedPrecondition, same ? plan.Refused! : EquipmentErrorCodes.Changed);
    }

    private async Task<ItemReply> SaveAsync(Change change, string call, IChangeRequest request, long item, Plan<ItemStep, ItemChange> plan)
    {
        await unlocks.NeedAsync(change, Progress.Feature.EquipmentUpgrade);
        var done = plan.Change!;
        var before = (await EquipmentReader.ItemsAsync(new(change.Command, change.Cancel), [item]))[0]!.State;
        var steps = Math.Max(0, done.After.Level - before.Level) + Math.Max(0, done.After.Breaks - before.Breaks);
        await missions.ReportAsync(change, MissionKinds.UnitGrown, steps);
        await missions.ReportAsync(change, MissionKinds.ItemGrown, steps);
        if (done.Used.Count > 0) await box.UseUpAsync(change, request, call, [.. done.Used.Select(copy => Thing.Item(copy.Id))]);
        var balances = done.Costs.Count > 0 ? await wallet.TakeAsync(change, request, call, Amounts(done.Costs)) : await wallet.GiveAsync(change, request, call, []);
        await box.SaveAsync(change, request, call, item, done.After);
        return new() { Step = plan.Step!, Balances = balances };
    }

    /// <summary>One view for all the reads, or an item could be from before a step and the goods from after it.</summary>
    private async Task<T> LookAsync<T>(Func<Source, Task<T>> look)
    {
        await using var connection = await database.OpenConnectionAsync(Cancel);
        await using var view = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, Cancel);
        return await look(new(sql => new(sql, connection, view) { Parameters = { new("me", PlayerId) } }, Cancel));
    }
}
