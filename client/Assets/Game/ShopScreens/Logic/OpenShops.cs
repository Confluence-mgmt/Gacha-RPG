using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.Net;
using Grpc.Core;

namespace Game.ShopScreens
{
    /// <summary>
    /// The shops that are open, with all their lines, as the server last said it. It also knows when something in them ends or is new
    /// again, so that a page which stands there does not go on offering what is over.
    /// </summary>
    public sealed class OpenShops
    {
        /// <summary>Many phones look at the same offer when it ends. Each asks some time within this one, and until then does not show it.</summary>
        public const int Spread = 30_000;

        private readonly int _late = 500 + new Random(Guid.NewGuid().GetHashCode()).Next(Spread - 500);
        private readonly List<ShopPageInfo> _shops = new List<ShopPageInfo>();
        private long _next = long.MaxValue, _over = long.MaxValue;

        /// <summary>Another number each time something in it is new.</summary>
        public int Version { get; private set; }

        /// <summary>Until then nobody knows whether there is any.</summary>
        public bool Loaded { get; private set; }

        /// <summary>Those that sell something at this moment. The ones that end come first, as an event does.</summary>
        public IReadOnlyList<ShopPageInfo> At(DateTimeOffset now) => _shops
            .Where(s => s.Lines.Length > 0 && (s.Shop.ClosesAtMs == 0 || s.Shop.ClosesAtMs > now.ToUnixTimeMilliseconds()))
            .OrderBy(s => s.Shop.ClosesAtMs == 0 ? long.MaxValue : s.Shop.ClosesAtMs).ToArray();

        /// <summary>Those of the town, where things are taken for others: nothing in them costs crystals, and none sells only room in the box. ends: those of the shrine, not of the alchemist.</summary>
        public IReadOnlyList<ShopPageInfo> Exchanges(DateTimeOffset now, bool ends) =>
            At(now).Where(s => s.Shop.ClosesAtMs > 0 == ends && !s.Lines.All(ShopWords.OnlyPlaces) && !s.Lines.Any(l => l.Price.Any(p => p.Item == "crystals"))).ToArray();

        public async Task LoadAsync(MenuDesk desk)
        {
            var server = desk.Server.Service<IShopsService>();
            var open = await server.GetShops();
            var shops = await Task.WhenAll(open.Shops.Select(s => LoadAsync(server, s.Id)));
            _shops.Clear();
            _shops.AddRange(shops.Where(s => s != null).Select(s => s!));
            Loaded = true;
            Version++;
            Look(desk.Now);
        }

        /// <summary>One shop is another one now, after a purchase.</summary>
        public void Take(ShopPageInfo shop, DateTimeOffset now)
        {
            var at = _shops.FindIndex(s => s.Shop.Id == shop.Shop.Id);
            if (at < 0) return;
            _shops[at] = shop;
            Version++;
            Look(now);
        }

        /// <summary>One line is another one now, after a refusal. Null: it is gone.</summary>
        public void Take(string shop, string line, ShopLineInfo? now)
        {
            Version++;
            foreach (var s in _shops)
                if (s.Shop.Id == shop) s.Lines = s.Lines.Select(l => l.Id == line ? now : l).Where(l => l != null).Select(l => l!).ToArray();
        }

        /// <summary>The line as it is now, or null: it is gone, or its shop is.</summary>
        public ShopLineInfo? Line(string shop, string line, DateTimeOffset now) => At(now).FirstOrDefault(s => s.Shop.Id == shop)?.Lines.FirstOrDefault(l => l.Id == line);

        /// <summary>True once when a shop closes: it is not to be seen any more.</summary>
        public bool Closed(DateTimeOffset now)
        {
            if (now.ToUnixTimeMilliseconds() < _over) return false;
            _over = long.MaxValue;
            return true;
        }

        /// <summary>True once for each end: ask again. An answer that still has the old end is not asked for a second time.</summary>
        public bool Due(DateTimeOffset now)
        {
            if (now.ToUnixTimeMilliseconds() < _next) return false;
            _next = long.MaxValue;
            return true;
        }

        private void Look(DateTimeOffset at)
        {
            var now = at.ToUnixTimeMilliseconds();
            _over = _shops.Select(s => s.Shop.ClosesAtMs).Where(t => t > now).DefaultIfEmpty(long.MaxValue).Min();
            var ends = _shops.SelectMany(s => s.Lines.Where(l => l.Stock > 0).Select(l => l.NewStockAtMs)).Where(t => t > now).DefaultIfEmpty(long.MaxValue).Min();
            ends = Math.Min(ends, _over);
            _next = ends == long.MaxValue ? ends : ends + _late;
        }

        /// <summary>One that closed between the two questions is no trouble: it is not there.</summary>
        private static async Task<ShopPageInfo?> LoadAsync(IShopsService server, string shop)
        {
            try { return await server.GetShop(new GetShopRequest { Shop = shop }); }
            catch (RpcException e) when (ServerFaults.CodeOf(e) == ShopsErrorCodes.Closed || ServerFaults.CodeOf(e) == ErrorCodes.NotFound) { return null; }
        }
    }
}
