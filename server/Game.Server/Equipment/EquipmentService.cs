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

public sealed class EquipmentService(
    NpgsqlDataSource database, ChangeHandler changes, EquipmentBook book, PlayerBox box, PlayerWallet wallet, IChaptersWon chapters, TimeProvider clock)
    : PlayerServiceBase<IEquipmentService>(changes), IEquipmentService
{
    private ItemWorkshop Rules => book.Rules;

    public async UnaryResult<GetUnitEquipmentReply> GetUnitEquipment(GetUnitEquipmentRequest request) => await LookAsync(async command =>
    {
        BoxUnit found;
        await using (var read = command(Rows.Units + " AND id = @id"))
        {
            read.Parameters.AddWithValue("id", request.UnitId);
            await using var row = await read.ExecuteReaderAsync(Cancel);
            found = await row.ReadAsync(Cancel) ? Rows.Unit(row) : throw RefusedException.NotFound();
        }
        var (unit, items) = (book.Unit(found), await ReadItemsAsync(command));
        return new GetUnitEquipmentReply { Unit = book.Look(unit, items), Choices = book.Choices(unit, items) };
    });

    public async UnaryResult<ItemScreen> GetItem(GetItemRequest request) => await LookAsync(async command =>
    {
        var items = await ReadItemsAsync(command);
        return book.Screen(items.Find(item => item.Id == request.ItemId) ?? throw RefusedException.NotFound(), items, await ReadHeldAsync(command));
    });

    public async UnaryResult<GetRecipesReply> GetRecipes() => await LookAsync(async command =>
    {
        var times = new Dictionary<string, long>(StringComparer.Ordinal);
        await using (var read = command("SELECT recipe, times FROM crafting WHERE player_id = @me"))
        await using (var row = await read.ExecuteReaderAsync(Cancel))
            while (await row.ReadAsync(Cancel)) times.Add(row.GetString(0), row.GetInt64(1));
        var (won, held) = (await chapters.ReadAsync(command, Cancel), await ReadHeldAsync(command));
        return new GetRecipesReply { Recipes = [.. book.Recipes(clock.GetUtcNow()).Select(recipe => book.Look(recipe, times.GetValueOrDefault(recipe.Id), won, held))] };
    });

    public async UnaryResult<EquipReply> Equip(EquipRequest request) =>
        await ChangeAsync("Equipment.Equip", request, change => WearAsync(change, request.UnitId, request.UnitSeen, (unit, items) =>
        {
            var item = items.FirstOrDefault(item => item.Id == request.ItemId) ?? throw RefusedException.NotFound();
            if (request.ItemSeen != book.Mark(item)) throw Refused(EquipmentErrorCodes.Changed);
            return Rules.Equip(unit, request.Slot, item, items, request.TakeFromOther);
        }));

    public async UnaryResult<EquipReply> TakeOff(TakeOffRequest request) =>
        await ChangeAsync("Equipment.TakeOff", request, change => WearAsync(change, request.UnitId, request.UnitSeen, (unit, items) => Rules.TakeOff(unit, request.Slot, items)));

    public async UnaryResult<ItemReply> Enhance(EnhanceRequest request) =>
        await GrowAsync("Equipment.Enhance", request, request.ItemId, request.Seen, [], (item, _, held) =>
            book.EnhancingClosed ? throw Refused(EquipmentErrorCodes.Closed) : Rules.Enhance(item, request.ToLevel, held));

    public async UnaryResult<ItemReply> LimitBreakItem(LimitBreakItemRequest request) =>
        await GrowAsync("Equipment.LimitBreakItem", request, request.ItemId, request.Seen, request.Copies, (item, copies, held) => (request.Stones, copies.Count) switch
        {
            (0, 0) or (not 0, not 0) => throw RefusedException.BadRequest(),
            (0, _) => Rules.LimitBreak(item, copies),
            _ when book.StonesClosed => throw Refused(EquipmentErrorCodes.Closed),
            _ => Rules.LimitBreakWithStones(item, request.Stones, held),
        });

    public async UnaryResult<CraftReply> Craft(CraftRequest request) => await ChangeAsync("Equipment.Craft", request, async change =>
    {
        if (book.Recipe(request.Recipe, clock.GetUtcNow()) is not { } recipe) throw Refused(EquipmentErrorCodes.UnknownRecipe);
        long times;
        await using (var read = change.Command("SELECT times FROM crafting WHERE player_id = @me AND recipe = @recipe"))
        {
            read.Parameters.AddWithValue("recipe", recipe.Id);
            times = (long?)await read.ExecuteScalarAsync(change.Cancel) ?? 0;
        }
        if (request.Seen != book.Mark(recipe, times)) throw Refused(EquipmentErrorCodes.Changed);
        var won = await chapters.ReadAsync(change.Command, change.Cancel);
        var made = Allowed(Rules.Craft(recipe.Id, request.Count, won, await box.HeldAsync(change)));

        var received = await box.ExchangeAsync(change, request, "Equipment.Craft", Amounts(made.Costs), [Gift.Item(made.Kind, made.Count, made.State)]);
        await using var count = change.Command(
            """
            INSERT INTO crafting (player_id, recipe, times) VALUES (@me, @recipe, 1)
            ON CONFLICT (player_id, recipe) DO UPDATE SET times = crafting.times + 1 RETURNING times
            """);
        count.Parameters.AddWithValue("recipe", recipe.Id);
        times = (long)(await count.ExecuteScalarAsync(change.Cancel))!;
        return new CraftReply { Received = received, Paid = Counts(made.Costs), Now = book.Look(recipe, times, won, await box.HeldAsync(change)) };
    });

    private static T Allowed<T>(EquipAnswer<T> answer)
        where T : class => answer.Change ?? throw Refused(EquipmentBook.CodeOf(answer.Refused!.Value));

    private static RefusedException Refused(string code) => new(StatusCode.FailedPrecondition, code);

    private static Amount[] Amounts(IEnumerable<ItemAmount> costs) => [.. costs.Select(cost => new Amount(cost.Item, cost.Count))];

    private static ItemCount[] Counts(IEnumerable<ItemAmount> costs) => [.. costs.Select(cost => new ItemCount { Item = cost.Item, Count = cost.Count })];

    /// <summary>Read under the player's lock, compare what the player saw, let the rules decide, then save the moves.</summary>
    private async Task<EquipReply> WearAsync(Change change, long unitId, string seen, Func<EquipUnit, IReadOnlyList<OwnedItem>, EquipAnswer<WearChange>> step)
    {
        var unit = book.Unit((await box.UnitsAsync(change, [unitId]))[0]);
        var items = await box.AllItemsAsync(change);
        if (seen != book.Mark(unit, items)) throw Refused(EquipmentErrorCodes.Changed);
        var done = Allowed(step(unit, items));
        await box.WearAsync(change, done);

        var now = await box.AllItemsAsync(change);
        var other = done.Moves.FirstOrDefault(move => move.From is { } from && from.Unit != unitId)?.From!.Unit;
        return new()
        {
            Now = book.Look(unit, now),
            Moved = [.. done.Moves.Select(move => book.Look(now.First(item => item.Id == move.Item)))],
            TakenFrom = other is { } id ? book.Look(book.Unit((await box.UnitsAsync(change, [id]))[0]), now) : null,
        };
    }

    /// <summary>The same for a step that makes an item stronger: use up, take, save.</summary>
    /// <param name="step">Gets the item, the copies, and how much there is of something.</param>
    private Task<ItemReply> GrowAsync<TRequest>(
        string call, TRequest request, long itemId, string seen, SeenItem[]? used, Func<OwnedItem, IReadOnlyList<OwnedItem>, Func<string, long>, EquipAnswer<ItemChange>> step)
        where TRequest : IChangeRequest => ChangeAsync(call, request, async change =>
    {
        if (used is not { Length: <= ItemScreen.MostCopies } || Array.Exists(used, copy => copy is null)) throw RefusedException.BadRequest();
        var item = (await box.ItemsAsync(change, [itemId]))[0];
        // Before the copies are looked for: after a second tap they are gone, and the player should see why.
        if (seen != book.Mark(item)) throw Refused(EquipmentErrorCodes.Changed);
        var copies = await box.ItemsAsync(change, [.. used.Select(copy => copy.ItemId)]);
        if (copies.Zip(used).Any(copy => copy.Second.Seen != book.Mark(copy.First))) throw Refused(EquipmentErrorCodes.Changed);
        var done = Allowed(step(item, copies, await box.HeldAsync(change)));

        if (done.Used.Count > 0) await box.UseUpAsync(change, request, call, [.. done.Used.Select(copy => Thing.Item(copy.Id))]);
        var balances = done.Costs.Count > 0 ? await wallet.TakeAsync(change, request, call, Amounts(done.Costs)) : await wallet.GiveAsync(change, request, call, []);
        await box.SaveAsync(change, request, call, item.Id, done.After);
        return new ItemReply
        {
            Now = book.Screen(item with { State = done.After }, await box.AllItemsAsync(change), await box.HeldAsync(change)),
            Before = EquipmentBook.Show(done.NumbersBefore),
            Paid = Counts(done.Costs),
            Used = [.. done.Used.Select(gone => new UsedCopy { Item = copies.First(copy => copy.Id == gone.Id).ToInfo(), LostBreaks = gone.LostBreaks })],
            Balances = balances,
        };
    });

    /// <summary>One view for all the reads, or an item could be from before a step and the goods from after it.</summary>
    private async Task<T> LookAsync<T>(Func<Func<string, NpgsqlCommand>, Task<T>> look)
    {
        await using var connection = await database.OpenConnectionAsync(Cancel);
        await using var view = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, Cancel);
        return await look(sql => new(sql, connection, view) { Parameters = { new("me", PlayerId) } });
    }

    private async Task<List<OwnedItem>> ReadItemsAsync(Func<string, NpgsqlCommand> command)
    {
        await using var read = command(Rows.Items + " ORDER BY id");
        await using var row = await read.ExecuteReaderAsync(Cancel);
        var items = new List<OwnedItem>();
        while (await row.ReadAsync(Cancel)) items.Add(Rows.Item(row));
        return items;
    }

    /// <summary>As PlayerBox.HeldAsync does it inside a change.</summary>
    private async Task<Func<string, long>> ReadHeldAsync(Func<string, NpgsqlCommand> command)
    {
        await using var goods = command("SELECT item, amount FROM wallet WHERE player_id = @me");
        var held = await PlayerWallet.ReadAsync(goods, Cancel);
        return item => item == WalletItems.Crystals
            ? held.GetValueOrDefault(WalletItems.CrystalsPaid) + held.GetValueOrDefault(WalletItems.CrystalsFree)
            : held.GetValueOrDefault(item);
    }
}
