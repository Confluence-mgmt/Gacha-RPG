using Game.Contracts;
using Game.Server.Box;
using Game.Server.Hosting;
using Game.Server.Progress;
using Game.Server.Wallet;
using Grpc.Core;
using Npgsql;

namespace Game.Server.Equipment;

/// <summary>Where to read: in a change, or in a look at how things are.</summary>
/// <param name="Command">Makes a command there. @me is the player.</param>
/// <param name="Cancel">That of the change, so that nobody ends one half way by hanging up.</param>
public sealed record Source(Func<string, NpgsqlCommand> Command, CancellationToken Cancel);

/// <summary>Reads what a step touches and asks for its plan, the same way for the preview and for the step.</summary>
public sealed class EquipmentReader(EquipmentBook book, BoxRules boxRules, IChaptersWon chapters, IPlayerUnlocks unlocks, TimeProvider clock)
{
    public async Task<Plan<EquipStep, WearChange>> PlanAsync(Source source, EquipRequest request)
    {
        var (unit, items) = (await UnitAsync(source, request.UnitId), await ItemsAsync(source));
        var item = items.Find(item => item.Id == request.ItemId);
        var wearer = item?.Worn is { } worn ? await UnitAsync(source, worn.Unit) : null;
        return book.Wear(unit, request.Slot, request.ItemId, item, wearer, items, request.TakeFromOther);
    }

    public async Task<Plan<ItemStep, ItemChange>> PlanAsync(Source source, EnhanceRequest request) => await OrLockedAsync(source,
        book.Enhance((await ItemsAsync(source, [request.ItemId]))[0] ?? throw RefusedException.NotFound(), request.ToLevel, await HeldAsync(source)));

    public async Task<Plan<ItemStep, ItemChange>> PlanAsync(Source source, LimitBreakItemRequest request)
    {
        if (request.Copies is not { Length: <= GetItemReply.MostCopies } ids || ids.Length == 0 == (request.Breaks == 0)) throw RefusedException.BadRequest();
        var item = (await ItemsAsync(source, [request.ItemId]))[0] ?? throw RefusedException.NotFound();
        var held = await HeldAsync(source);
        return await OrLockedAsync(source, ids.Length == 0 ? book.LimitBreak(item, request.Breaks, held) : book.LimitBreak(item, ids, await ItemsAsync(source, ids), held));
    }

    /// <summary>The preview and the step both come through here. The step also writes down that it is open.</summary>
    private async Task<Plan<ItemStep, ItemChange>> OrLockedAsync(Source source, Plan<ItemStep, ItemChange> plan) =>
        await unlocks.WhyClosedAsync(source.Command, Feature.EquipmentUpgrade, source.Cancel) is { } locked ? new(plan.Seen, locked, null, null) : plan;

    public async Task<Plan<CraftStep, CraftChange>> PlanAsync(Source source, CraftRequest request)
    {
        if (book.Recipe(request.Recipe, clock.GetUtcNow()) is not { } recipe) throw new RefusedException(StatusCode.FailedPrecondition, EquipmentErrorCodes.UnknownRecipe);
        var (won, held) = (await chapters.ReadAsync(source.Command, source.Cancel), await HeldAsync(source));
        await using var read = source.Command(
            """
            SELECT coalesce((SELECT times FROM crafting WHERE player_id = @me AND recipe = @recipe), 0),
                (SELECT item_places_bought FROM players WHERE id = @me) - (SELECT count(*)::integer FROM equipment WHERE player_id = @me)
            """);
        read.Parameters.AddWithValue("recipe", recipe.Id);
        await using var row = await read.ExecuteReaderAsync(source.Cancel);
        await row.ReadAsync(source.Cancel);
        return book.Craft(recipe, request.Count, row.GetInt64(0), boxRules.ItemPlaces + row.GetInt32(1), won, held);
    }

    /// <summary>What a refused step brings along: small, because it goes into a trailer.</summary>
    public async Task<EquipmentRefused> NowAsync(Source source, EquipRequest request)
    {
        var (unit, items) = (await UnitAsync(source, request.UnitId), await ItemsAsync(source));
        return new()
        {
            Unit = book.Look(unit, items),
            Choice = book.Choices(unit, [.. items.Where(item => item.Id == request.ItemId || item.Worn?.Unit == unit.Id)]).FirstOrDefault(choice => choice.Item.Item.Id == request.ItemId),
        };
    }

    public async Task<EquipmentRefused> NowAsync(Source source, long item) => new() { Item = await ItemScreenAsync(source, item) };

    public async Task<EquipmentRefused> NowAsync(Source source, CraftRequest request) =>
        new() { Recipe = (await RecipesAsync(source)).First(recipe => recipe.Recipe == request.Recipe) };

    public async Task<GetItemReply> ItemScreenAsync(Source source, long id)
    {
        var items = await ItemsAsync(source);
        return book.Screen(items.Find(item => item.Id == id) ?? throw RefusedException.NotFound(), items);
    }

    public async Task<EquipUnit> UnitAsync(Source source, long id)
    {
        await using var read = source.Command(Rows.Units + " AND id = @id");
        read.Parameters.AddWithValue("id", id);
        await using var row = await read.ExecuteReaderAsync(source.Cancel);
        return await row.ReadAsync(source.Cancel) ? book.Unit(Rows.Unit(row)) : throw RefusedException.NotFound();
    }

    /// <summary>In the order asked for. Null: it is not there, or not of this player.</summary>
    public static async Task<OwnedItem?[]> ItemsAsync(Source source, long[] ids)
    {
        await using var read = source.Command(Rows.Items + " AND id = ANY(@ids)");
        read.Parameters.AddWithValue("ids", ids);
        var items = await ListAsync(source, read);
        return [.. ids.Select(id => items.Find(item => item.Id == id))];
    }

    public static async Task<List<OwnedItem>> ItemsAsync(Source source)
    {
        await using var read = source.Command(Rows.Items + " ORDER BY id");
        return await ListAsync(source, read);
    }

    private static async Task<List<OwnedItem>> ListAsync(Source source, NpgsqlCommand read)
    {
        await using var row = await read.ExecuteReaderAsync(source.Cancel);
        var items = new List<OwnedItem>();
        while (await row.ReadAsync(source.Cancel)) items.Add(Rows.Item(row));
        return items;
    }

    public async Task<RecipeLook[]> RecipesAsync(Source source)
    {
        var (won, held) = (await chapters.ReadAsync(source.Command, source.Cancel), await HeldAsync(source));
        return [.. book.Recipes(clock.GetUtcNow()).Select(recipe => book.Look(recipe, won, held))];
    }

    /// <summary>As PlayerBox.HeldAsync, which works only inside a change. The same limit as there: both kinds of crystals together may be more than can be counted.</summary>
    private static async Task<Func<string, long>> HeldAsync(Source source)
    {
        await using var read = source.Command("SELECT item, amount FROM wallet WHERE player_id = @me");
        var held = await PlayerWallet.ReadAsync(read, source.Cancel);
        var (paid, free) = (held.GetValueOrDefault(WalletItems.CrystalsPaid), held.GetValueOrDefault(WalletItems.CrystalsFree));
        held[WalletItems.Crystals] = paid > long.MaxValue - free ? long.MaxValue : paid + free;
        return item => held.GetValueOrDefault(item);
    }
}
