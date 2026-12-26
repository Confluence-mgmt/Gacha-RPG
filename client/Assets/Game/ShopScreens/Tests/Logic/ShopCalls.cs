using System;
using System.Collections.Generic;
using System.Linq;
using Game.Contracts;
using Game.Net.Tests;

namespace Game.ShopScreens.Tests
{
    /// <summary>The shops of the real server in small: stock, prices, what a player saw, and refusals with the line as it is now.</summary>
    public sealed class ShopCalls
    {
        private readonly FakePlayer _player;
        private int _seen;

        public ShopCalls(FakePlayer player)
        {
            _player = player;
            Shops = new List<ShopPageInfo>
            {
                Shop("sh_tokens", 0,
                    Line("tokens_break", 0, StockEvery.Ever, new[] { ("break_stone", 1L) }, ("dupe_token", 2)),
                    Line("tokens_unit", 1, StockEvery.Month, new[] { ("u06", 1L) }, ("dupe_token", 900))),
                Shop("sh_market", player.Server.TimeMs + 2 * 86_400_000 + 600_000,
                    Line("market_pack", 5, StockEvery.Event, new[] { ("soul", 5L), ("gold", 20_000L), ("xp_big", 3L), ("break_stone", 1L), ("enhance_small", 50L) }, ("market_bell", 40)),
                    Line("market_gold", 0, StockEvery.Ever, new[] { ("gold", 1_000L) }, ("market_bell", 1)),
                    Line("market_daily", 2, StockEvery.Day, new[] { ("boost_atk", 2L) }, ("gold", 500), ("market_bell", 1))),
                Shop("sh_supplies", 0,
                    Line("places_unit", 10, StockEvery.Ever, new[] { (ShopsItems.UnitPlaces, 5L) }, ("crystals", 50)),
                    Line("places_item", 10, StockEvery.Ever, new[] { (ShopsItems.ItemPlaces, 5L) }, ("crystals", 50))),
            };
            player.Wallet["market_bell"] = 130;
            player.Server
                .Read("IShopsService/GetShops", () => new GetShopsReply { NowMs = _player.Server.TimeMs, Shops = Shops.Select(s => s.Shop).ToArray() })
                .Read<GetShopRequest, ShopPageInfo>("IShopsService/GetShop", r => Fresh(Shops.FirstOrDefault(s => s.Shop.Id == r.Shop) ?? throw FakeServer.Refused(ShopsErrorCodes.Closed)))
                .Change<BuyRequest, BuyReply>("IShopsService/Buy", Buy);
        }

        public List<ShopPageInfo> Shops { get; }
        public int UnitPlaces { get; set; } = 1000;
        public int ItemPlaces { get; set; } = 1000;
        public bool BoxIsFull { get; set; }

        public ShopLineInfo Line(string id) => Shops.SelectMany(s => s.Lines).Single(l => l.Id == id);

        /// <summary>Something about it is new: what a player saw before does not count any more.</summary>
        public void Change(string id, Action<ShopLineInfo> change)
        {
            var line = Line(id);
            change(line);
            line.Seen = "seen-" + ++_seen;
        }

        private ShopPageInfo Shop(string id, long closes, params ShopLineInfo[] lines) =>
            new ShopPageInfo { Shop = new ShopInfo { Id = id, ClosesAtMs = closes }, Lines = lines, MostAtOnce = 100 };

        private ShopLineInfo Line(string id, int stock, StockEvery every, (string, long)[] gives, params (string, long)[] price) => new ShopLineInfo
        {
            Id = id,
            Seen = "seen-" + ++_seen,
            Gives = FakePlayer.Goods(gives),
            Price = FakePlayer.Goods(price),
            Stock = stock,
            StockEvery = every,
            Left = stock,
            NewStockAtMs = every == StockEvery.Day ? _player.Server.TimeMs + 20_000_000 : 0,
        };

        private ShopPageInfo Fresh(ShopPageInfo shop)
        {
            foreach (var line in shop.Lines)
            {
                line.Missing = line.Price.Select(p => new ItemCount { Item = p.Item, Count = p.Count - _player.Wallet.GetValueOrDefault(p.Item) }).Where(m => m.Count > 0).ToArray();
                line.Refused = line.Stock > 0 && line.Left == 0 ? ShopsErrorCodes.SoldOut : line.Missing.Length > 0 ? WalletErrorCodes.NotEnough : null;
            }
            shop.NowMs = _player.Server.TimeMs;
            return shop;
        }

        private BuyReply Buy(BuyRequest r)
        {
            var shop = Shops.FirstOrDefault(s => s.Shop.Id == r.Shop) ?? throw No(ShopsErrorCodes.Closed, null);
            var line = Fresh(shop).Lines.FirstOrDefault(l => l.Id == r.Line) ?? throw No(ShopsErrorCodes.LineGone, null);
            if (r.Seen != line.Seen) throw No(ShopsErrorCodes.Changed, line);
            if (line.Refused != null) throw No(line.Refused, line);
            if (r.Count < 1) throw No(ShopsErrorCodes.BadCount, line);
            if (line.Stock > 0 && line.Left < r.Count) throw No(ShopsErrorCodes.NotEnoughLeft, line);
            var price = line.Price.Select(p => new ItemCount { Item = p.Item, Count = p.Count * r.Count }).ToArray();
            var missing = price.Select(p => new ItemCount { Item = p.Item, Count = p.Count - _player.Wallet.GetValueOrDefault(p.Item) }).Where(m => m.Count > 0).ToArray();
            if (missing.Length > 0) throw FakeServer.Refused(WalletErrorCodes.NotEnough, ShopsRefused.Trailer, new ShopsRefused { NowMs = _player.Server.TimeMs, Line = line, Missing = missing });
            _player.Pay(price);
            line.Left -= line.Stock > 0 ? r.Count : 0;
            line.Seen = "seen-" + ++_seen;
            foreach (var g in line.Gives)
            {
                if (g.Item == ShopsItems.UnitPlaces) UnitPlaces += (int)g.Count * r.Count;
                if (g.Item == ShopsItems.ItemPlaces) ItemPlaces += (int)g.Count * r.Count;
            }
            var got = _player.Got(line.Gives.Where(g => !g.Item.EndsWith("_places", StringComparison.Ordinal)).Select(g => new ItemCount { Item = g.Item, Count = g.Count * r.Count }).ToArray());
            got.Balances = _player.Now(line.Gives.Concat(price).Select(g => g.Item));
            foreach (var l in got.Lines.Where(l => BoxIsFull && l.As == ReceivedAs.Unit)) (l.As, l.Unit, l.MailId) = (ReceivedAs.UnitInMail, null, 5);
            return new BuyReply { Received = got, Shop = Fresh(shop), UnitPlaces = UnitPlaces, ItemPlaces = ItemPlaces };
        }

        private Grpc.Core.RpcException No(string code, ShopLineInfo? line) => FakeServer.Refused(code, ShopsRefused.Trailer, new ShopsRefused { NowMs = _player.Server.TimeMs, Line = line });
    }

    public static class ShopPlayer
    {
        public static ShopCalls WithShops(this FakePlayer player) => new ShopCalls(player);
    }
}
