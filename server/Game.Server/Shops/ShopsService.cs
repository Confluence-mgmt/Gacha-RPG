using Game.Contracts;
using Game.Server.Box;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Privacy;
using Game.Server.Progress;
using Game.Server.Wallet;
using Grpc.Core;
using MagicOnion;
using MessagePack;
using Npgsql;

namespace Game.Server.Shops;

[AsksNobody("everybody may use what they earned, no money is paid here, and every offer says exactly what it gives", nameof(GetShops), nameof(GetShop), nameof(Buy), nameof(GetEvents), nameof(GetLeftovers))]
public sealed class ShopsService(NpgsqlDataSource database, ChangeHandler changes, ShopsOfConfig live, ShopTimes times, PlayerBox box, BoxRules boxRules, IPlayerUnlocks unlocks)
    : PlayerServiceBase<IShopsService>(changes), IShopsService
{
    private const string BuyCall = "Shops.Buy"; // also the reason in the ledger, the box and the mail
    private const int LeftoversShown = 50;

    public UnaryResult<GetShopsReply> GetShops()
    {
        var now = times.Now().Now;
        return UnaryResult.FromResult(new GetShopsReply
        {
            NowMs = now.ToUnixTimeMilliseconds(),
            Shops = [.. live.Shops.Open(now).Select(shop => ShopReplies.Info(shop.Id, shop.Closes))],
        });
    }

    public async UnaryResult<ShopPageInfo> GetShop(GetShopRequest request)
    {
        if (request?.Shop is not { } shop) throw RefusedException.BadRequest();
        var page = Page(shop, await ShopStore.LookAsync(database, PlayerId, Cancel), times.Now());
        if (await unlocks.WhyClosedAsync(Command, Progress.Feature.Shop, Cancel) is { } locked)
            foreach (var line in page.Lines) (line.Refused, line.Missing) = (locked, []);
        return page;

        NpgsqlCommand Command(string sql)
        {
            var command = database.CreateCommand(sql);
            command.Parameters.AddWithValue("me", PlayerId);
            return command;
        }
    }

    [Switch(Shop = nameof(BuyRequest.Shop))]
    public async UnaryResult<BuyReply> Buy(BuyRequest request) => await ChangeAsync(BuyCall, request ?? throw RefusedException.BadRequest(), async change =>
    {
        await unlocks.NeedAsync(change, Progress.Feature.Shop);
        // Both are read only now: the call may have waited for the player's lock while another phone bought, or the shop closed.
        var time = times.Now();
        var has = await ShopStore.LoadAsync(change);
        var order = new ShopOrder(request.Shop, request.Line, request.Count, request.Seen);
        var answer = live.Shops.Buy(order, has.Bought, has.Held, time, Full(has));
        if (answer.Change is not { } done) throw Refused(order, answer, has, time);

        var received = await box.ExchangeAsync(change, request, BuyCall, [.. done.Costs.Select(cost => new Amount(cost.Item, cost.Count))], live.Gifts(done.Gives));
        await ShopStore.SaveAsync(change, request, order, done, ShopBook.EverBought(done.Bought.Line, has.Bought));
        var after = await ShopStore.LoadAsync(change);
        return new BuyReply
        {
            Received = received,
            Shop = Page(order.Shop, after, time),
            UnitPlaces = checked((int)(boxRules.UnitPlaces + after.Held(ShopsItems.UnitPlaces))),
            ItemPlaces = checked((int)(boxRules.ItemPlaces + after.Held(ShopsItems.ItemPlaces))),
        };
    });

    public async UnaryResult<GetEventsReply> GetEvents()
    {
        var has = await ShopStore.LookAsync(database, PlayerId, Cancel);
        var now = times.Now().Now;
        return new() { NowMs = now.ToUnixTimeMilliseconds(), Events = [.. live.Events.Pages(now).Select(page => ShopReplies.Event(page, has.Held(page.Event.Currency)))] };
    }

    public async UnaryResult<GetLeftoversReply> GetLeftovers() => new() { Leftovers = await ShopStore.LeftoversAsync(database, PlayerId, LeftoversShown, Cancel) };

    private ShopPageInfo Page(string shop, ShopState has, ShopTime time)
    {
        if (live.Shops.Show(shop, has.Bought, has.Held, time, Full(has)) is not { } page) throw RefusedException.NotFound();
        return page.Refused is { } reason ? throw Refused(reason) : ShopReplies.Page(page, live.Shops.Rules.MostAtOnce, time.Now);
    }

    private Func<string, bool> Full(ShopState has) => unit => has.Grown.TryGetValue(unit, out var best) && live.IsFull(unit, best);

    /// <summary>With the line as it is now, so that the app needs no second call to draw it again.</summary>
    private RefusedException Refused(ShopOrder order, ShopAnswer answer, ShopState has, ShopTime time)
    {
        var refusal = Refused(answer.Refused!.Value);
        if (refusal.Status == StatusCode.NotFound) return refusal;
        var now = live.Shops.Show(order.Shop, has.Bought, has.Held, time, Full(has))!.Lines.FirstOrDefault(line => line.Id == order.Line);
        var more = new ShopsRefused
        {
            NowMs = time.Now.ToUnixTimeMilliseconds(),
            Line = now is null ? null : ShopReplies.Line(now),
            Missing = ShopReplies.Counts(answer.Missing),
            Full = answer.Full,
        };
        Context.CallContext.ResponseTrailers.Add(ShopsRefused.Trailer, MessagePackSerializer.Serialize(more, Wire.Options));
        return refusal;
    }

    private static RefusedException Refused(ShopRefusal reason) => ShopReplies.CodeOf(reason) is var code && code == ErrorCodes.NotFound
        ? RefusedException.NotFound()
        : new(StatusCode.FailedPrecondition, code);
}
