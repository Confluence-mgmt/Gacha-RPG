using Game.Contracts;
using Game.Server.Box;
using Game.Server.Data;
using Game.Server.Equipment;
using Game.Server.Hosting;
using Game.Server.Privacy;
using Game.Server.Wallet;
using Grpc.Core;
using MagicOnion;
using MessagePack;
using Npgsql;

namespace Game.Server.Selling;

[AsksNobody("a player alone with their own things, and nothing here costs money", nameof(GetSelling), nameof(GetSellPreview), nameof(Sell), nameof(ChooseAutoSell))]
public sealed class SellingService(NpgsqlDataSource database, ChangeHandler changes, SellingTerms terms, SellingBook book, PlayerBox box, PlayerWallet wallet)
    : PlayerServiceBase<ISellingService>(changes), ISellingService
{
    /// <summary>Also the reason in the ledger and the history of the box. Stored: never rename it.</summary>
    private const string Sold = "Selling.Sell";

    public async UnaryResult<GetSellingReply> GetSelling()
    {
        var me = PlayerId;
        return new()
        {
            Auto = await AutoSeller.ChoiceAsync(new(sql => Command(sql, me), Cancel)),
            Prices = [.. terms.GoldByStars.OrderBy(line => line.Key).Select(line => new SellPrice { Stars = line.Key, Gold = line.Value })],
        };
    }

    public async UnaryResult<SellPreview> GetSellPreview(SellRequest request)
    {
        var me = PlayerId;
        var plan = await PlanAsync(new(sql => Command(sql, me), Cancel), request);
        return new() { Seen = plan.Seen, Refused = plan.Refused, Step = plan.Step, Blocked = plan.Blocked };
    }

    [Switch]
    public async UnaryResult<SellReply> Sell(SellRequest request) => await ChangeAsync(Sold, request, async change =>
    {
        // Under the player's lock: whoever wears, locks or enhances one of these on another phone was before this or comes after it.
        var plan = await PlanAsync(new(change.Command, change.Cancel), request);
        var same = plan.Seen == request.Seen;
        if (!same || plan.Step is not { } step)
        {
            Context.CallContext.ResponseTrailers.Add(SellingRefused.Trailer, MessagePackSerializer.Serialize(new SellingRefused { Blocked = plan.Blocked, Items = plan.Items }, Wire.Options, change.Cancel));
            throw new RefusedException(StatusCode.FailedPrecondition, same ? plan.Refused! : SellingErrorCodes.Changed);
        }
        await box.UseUpAsync(change, request, Sold, [.. request.Items.Select(Thing.Item)]);
        return new SellReply { Step = step, Balances = await wallet.GiveAsync(change, request, Sold, new Amount(WalletItems.Gold, step.Gold)) };
    });

    [Switch]
    public async UnaryResult<AutoSell> ChooseAutoSell(ChooseAutoSellRequest request) => await ChangeAsync("Selling.ChooseAutoSell", request, async change =>
    {
        if (request.Auto is not { } wanted) throw RefusedException.BadRequest();
        await using var save = change.Command(
            """
            INSERT INTO selling_choices (player_id, three_stars, four_stars) VALUES (@me, @three, @four)
            ON CONFLICT (player_id) DO UPDATE SET three_stars = @three, four_stars = @four
            """);
        save.Parameters.AddWithValue("three", wanted.ThreeStars);
        save.Parameters.AddWithValue("four", wanted.FourStars);
        await save.ExecuteNonQueryAsync(change.Cancel);
        return wanted;
    });

    private async Task<SalePlan> PlanAsync(Source source, SellRequest request) =>
        request?.Items is { Length: > 0 and <= SellRequest.Most } ids ? book.Plan(ids, await EquipmentReader.ItemsAsync(source)) : throw RefusedException.BadRequest();

    private NpgsqlCommand Command(string sql, Guid me)
    {
        var command = database.CreateCommand(sql);
        command.Parameters.AddWithValue("me", me);
        return command;
    }
}
