using System.Data;
using Game.Contracts;
using Game.Server.Box;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Wallet;
using Grpc.Core;
using MagicOnion;
using Npgsql;

namespace Game.Server.Equipment;

/// <summary>Each step and its preview read with the same code and ask for the same plan. The step then compares the mark and saves.</summary>
public sealed class EquipmentService(
    NpgsqlDataSource database, ChangeHandler changes, EquipmentBook book, BoxRules boxRules, PlayerBox box, PlayerWallet wallet, IChaptersWon chapters, TimeProvider clock)
    : PlayerServiceBase<IEquipmentService>(changes), IEquipmentService
{
    public async UnaryResult<GetUnitEquipmentReply> GetUnitEquipment(GetUnitEquipmentRequest request) => await LookAsync(async command =>
    {
        var (unit, items) = (await ReadUnitAsync(command, request.UnitId), await ReadItemsAsync(command));
        return new GetUnitEquipmentReply { Unit = book.Look(unit, items), Choices = book.Choices(unit, items) };
    });

    public async UnaryResult<GetItemReply> GetItem(GetItemRequest request) => await LookAsync(async command =>
    {
        var items = await ReadItemsAsync(command);
        return book.Screen(items.Find(item => item.Id == request.ItemId) ?? throw RefusedException.NotFound(), items);
    });

    public async UnaryResult<GetRecipesReply> GetRecipes() => await LookAsync(async command =>
    {
        var (won, held) = (await chapters.ReadAsync(command, Cancel), await ReadHeldAsync(command));
        return new GetRecipesReply { Recipes = [.. book.Recipes(clock.GetUtcNow()).Select(recipe => book.Look(recipe, won, held))] };
    });

    public async UnaryResult<EquipPreview> GetEquipPreview(EquipRequest request) => await LookAsync(async command =>
    {
        var plan = Shown(await PlanAsync(command, request));
        return new EquipPreview { Seen = plan.Seen, Why = plan.Why, Step = plan.Step };
    });

    public async UnaryResult<ItemPreview> GetEnhancePreview(EnhanceRequest request) => await LookAsync(async command =>
    {
        var plan = Shown(await PlanAsync(command, request));
        return new ItemPreview { Seen = plan.Seen, Why = plan.Why, Step = plan.Step };
    });

    public async UnaryResult<ItemPreview> GetLimitBreakItemPreview(LimitBreakItemRequest request) => await LookAsync(async command =>
    {
        var plan = Shown(await PlanAsync(command, request));
        var item = (await ReadItemsAsync(command, [request.ItemId]))[0]!;
        return new ItemPreview
        {
            Seen = plan.Seen,
            Why = plan.Why,
            Step = plan.Step,
            Blocked = [.. (await ReadItemsAsync(command, request.Copies)).Select(copy => new BlockedCopy { ItemId = copy!.Id, Why = book.WhyNot(item, copy) }).Where(copy => copy.Why.Length > 0)],
        };
    });

    public async UnaryResult<CraftPreview> GetCraftPreview(CraftRequest request) => await LookAsync(async command =>
    {
        var plan = Shown(await PlanAsync(command, request));
        return new CraftPreview { Seen = plan.Seen, Why = plan.Why, Step = plan.Step };
    });

    public async UnaryResult<EquipStep> Equip(EquipRequest request) => await ChangeAsync("Equipment.Equip", request, async change =>
    {
        var plan = Allowed(await PlanAsync(change.Command, request), request.Seen);
        await box.WearAsync(change, plan.Change!);
        return plan.Step!;
    });

    public async UnaryResult<ItemReply> Enhance(EnhanceRequest request) =>
        await ChangeAsync("Equipment.Enhance", request, async change =>
            await SaveAsync(change, "Equipment.Enhance", request, request.ItemId, Allowed(await PlanAsync(change.Command, request), request.Seen)));

    public async UnaryResult<ItemReply> LimitBreakItem(LimitBreakItemRequest request) =>
        await ChangeAsync("Equipment.LimitBreakItem", request, async change =>
            await SaveAsync(change, "Equipment.LimitBreakItem", request, request.ItemId, Allowed(await PlanAsync(change.Command, request), request.Seen)));

    public async UnaryResult<CraftReply> Craft(CraftRequest request) => await ChangeAsync("Equipment.Craft", request, async change =>
    {
        var plan = Allowed(await PlanAsync(change.Command, request), request.Seen);
        var made = plan.Change!;
        var received = await box.ExchangeAsync(change, request, "Equipment.Craft", Amounts(made.Costs), [Gift.Item(made.Kind, made.Count, made.State)]);
        await using var count = change.Command(
            "INSERT INTO crafting (player_id, recipe, times) VALUES (@me, @recipe, 1) ON CONFLICT (player_id, recipe) DO UPDATE SET times = crafting.times + 1");
        count.Parameters.AddWithValue("recipe", request.Recipe);
        await count.ExecuteNonQueryAsync(change.Cancel);
        return new CraftReply { Step = plan.Step!, Received = received };
    });

    private static RefusedException Refused(string code) => new(StatusCode.FailedPrecondition, code);

    private static Amount[] Amounts(IEnumerable<ItemAmount> costs) => [.. costs.Select(cost => new Amount(cost.Item, cost.Count))];

    /// <summary>For a preview: a reason is part of it, but nothing can be shown of what is not there.</summary>
    private static Plan<TStep, TChange> Shown<TStep, TChange>(Plan<TStep, TChange> plan)
        where TStep : class
        where TChange : class => plan.Why == ErrorCodes.NotFound ? throw RefusedException.NotFound() : plan;

    /// <summary>For a step, under the player's lock. The mark first: after a second tap the copies are gone, and the player should learn that something changed.</summary>
    private static Plan<TStep, TChange> Allowed<TStep, TChange>(Plan<TStep, TChange> plan, string seen)
        where TStep : class
        where TChange : class =>
        seen != plan.Seen ? throw Refused(EquipmentErrorCodes.Changed) : plan.Why.Length > 0 ? throw Refused(plan.Why) : plan;

    private async Task<Plan<EquipStep, WearChange>> PlanAsync(Func<string, NpgsqlCommand> command, EquipRequest request)
    {
        var (unit, items) = (await ReadUnitAsync(command, request.UnitId), await ReadItemsAsync(command));
        var item = items.Find(item => item.Id == request.ItemId);
        var wearer = item?.Worn is { } worn ? await ReadUnitAsync(command, worn.Unit) : null;
        return book.Wear(unit, request.Slot, request.ItemId, item, wearer, items, request.TakeFromOther);
    }

    private async Task<Plan<ItemStep, ItemChange>> PlanAsync(Func<string, NpgsqlCommand> command, EnhanceRequest request) =>
        book.Enhance((await ReadItemsAsync(command, [request.ItemId]))[0] ?? throw RefusedException.NotFound(), request.ToLevel, await ReadHeldAsync(command));

    private async Task<Plan<ItemStep, ItemChange>> PlanAsync(Func<string, NpgsqlCommand> command, LimitBreakItemRequest request)
    {
        if (request.Copies is not { Length: <= GetItemReply.MostCopies } ids || ids.Length == 0 == (request.Breaks == 0)) throw RefusedException.BadRequest();
        var item = (await ReadItemsAsync(command, [request.ItemId]))[0] ?? throw RefusedException.NotFound();
        var held = await ReadHeldAsync(command);
        return ids.Length == 0 ? book.LimitBreak(item, request.Breaks, held) : book.LimitBreak(item, ids, await ReadItemsAsync(command, ids), held);
    }

    private async Task<Plan<CraftStep, CraftChange>> PlanAsync(Func<string, NpgsqlCommand> command, CraftRequest request)
    {
        if (book.Recipe(request.Recipe, clock.GetUtcNow()) is not { } recipe) throw Refused(EquipmentErrorCodes.UnknownRecipe);
        var (won, held) = (await chapters.ReadAsync(command, Cancel), await ReadHeldAsync(command));
        await using var read = command(
            """
            SELECT coalesce((SELECT times FROM crafting WHERE player_id = @me AND recipe = @recipe), 0),
                (SELECT item_places_bought FROM players WHERE id = @me) - (SELECT count(*)::integer FROM equipment WHERE player_id = @me)
            """);
        read.Parameters.AddWithValue("recipe", recipe.Id);
        await using var row = await read.ExecuteReaderAsync(Cancel);
        await row.ReadAsync(Cancel);
        return book.Craft(recipe, request.Count, row.GetInt64(0), boxRules.ItemPlaces + row.GetInt32(1), won, held);
    }

    private async Task<ItemReply> SaveAsync(Change change, string call, IChangeRequest request, long item, Plan<ItemStep, ItemChange> plan)
    {
        var done = plan.Change!;
        if (done.Used.Count > 0) await box.UseUpAsync(change, request, call, [.. done.Used.Select(copy => Thing.Item(copy.Id))]);
        var balances = done.Costs.Count > 0 ? await wallet.TakeAsync(change, request, call, Amounts(done.Costs)) : await wallet.GiveAsync(change, request, call, []);
        await box.SaveAsync(change, request, call, item, done.After);
        return new() { Step = plan.Step!, Balances = balances };
    }

    /// <summary>One view for all the reads, or an item could be from before a step and the goods from after it.</summary>
    private async Task<T> LookAsync<T>(Func<Func<string, NpgsqlCommand>, Task<T>> look)
    {
        await using var connection = await database.OpenConnectionAsync(Cancel);
        await using var view = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, Cancel);
        return await look(sql => new(sql, connection, view) { Parameters = { new("me", PlayerId) } });
    }

    private async Task<EquipUnit> ReadUnitAsync(Func<string, NpgsqlCommand> command, long id)
    {
        await using var read = command(Rows.Units + " AND id = @id");
        read.Parameters.AddWithValue("id", id);
        await using var row = await read.ExecuteReaderAsync(Cancel);
        return await row.ReadAsync(Cancel) ? book.Unit(Rows.Unit(row)) : throw RefusedException.NotFound();
    }

    /// <summary>In the order asked for. Null: it is not there, or not of this player.</summary>
    private async Task<OwnedItem?[]> ReadItemsAsync(Func<string, NpgsqlCommand> command, long[] ids)
    {
        await using var read = command(Rows.Items + " AND id = ANY(@ids)");
        read.Parameters.AddWithValue("ids", ids);
        var items = await ListAsync(read);
        return [.. ids.Select(id => items.Find(item => item.Id == id))];
    }

    private async Task<List<OwnedItem>> ReadItemsAsync(Func<string, NpgsqlCommand> command)
    {
        await using var read = command(Rows.Items + " ORDER BY id");
        return await ListAsync(read);
    }

    private async Task<List<OwnedItem>> ListAsync(NpgsqlCommand read)
    {
        await using var row = await read.ExecuteReaderAsync(Cancel);
        var items = new List<OwnedItem>();
        while (await row.ReadAsync(Cancel)) items.Add(Rows.Item(row));
        return items;
    }

    /// <summary>As PlayerBox.HeldAsync does it, which works only inside a change.</summary>
    private async Task<Func<string, long>> ReadHeldAsync(Func<string, NpgsqlCommand> command)
    {
        await using var goods = command("SELECT item, amount FROM wallet WHERE player_id = @me");
        var held = await PlayerWallet.ReadAsync(goods, Cancel);
        return item => item == WalletItems.Crystals
            ? held.GetValueOrDefault(WalletItems.CrystalsPaid) + held.GetValueOrDefault(WalletItems.CrystalsFree)
            : held.GetValueOrDefault(item);
    }
}
