using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Config;
using Game.Contracts;
using Game.Menu;
using Game.MoneyPages;
using Game.Purchases;

namespace Game.MoneyShop
{
    /// <summary>
    /// What the app knows about buying for the player who is signed in: what the server lets him buy, what the store asks, and what is left of the
    /// card and the ticket. One for the frame, the shop and the banners, so that all of them say the same. Nothing in it is worked out.
    /// </summary>
    public sealed class MoneyBook
    {
        private static readonly IReadOnlyDictionary<string, StorePrice> None = new Dictionary<string, StorePrice>();
        private static readonly HashSet<string> Shut = new HashSet<string>(StringComparer.Ordinal)
        {
            PrivacyErrorCodes.Closed, PrivacyErrorCodes.NotForThisAccount, PrivacyErrorCodes.CountryClosed, PrivacyErrorCodes.AccountLeaves,
            PurchasesErrorCodes.StoreOff, PurchasesErrorCodes.NotForSale, PurchasesErrorCodes.OnlyOnce,
        };

        private GameConfig? _config;
        private PlayerStore? _player;

        public static MoneyBook Now { get; private set; } = new MoneyBook();

        /// <summary>Somebody else is signed in, or the app starts.</summary>
        public static void Forget() => Now = new MoneyBook();

        public static PurchaseFlow? Flow => MoneyPlaces.Flow();

        /// <summary>By the ids of money.json, in the words of the store. One that is not here has no price, and cannot be bought. Null: not asked yet.</summary>
        public IReadOnlyDictionary<string, StorePrice>? Prices { get; private set; }

        public PacksInfo? Packs { get; set; }

        /// <summary>Null: not known.</summary>
        public SpendingInfo? Spending { get; private set; }

        /// <summary>From the tap on Buy until it is said here or there how it ended.</summary>
        public bool IsBuying { get; private set; }

        public StorePrice? PriceOf(string offer) => Prices != null && Prices.TryGetValue(offer, out var price) ? price : null;

        /// <summary>
        /// What this player can have, the cheapest first. What age, country or config closes is not in it, and in the first session nothing is. What
        /// waits, or is above the own limit, is: that is said when he taps it.
        /// </summary>
        public IReadOnlyList<(MoneyOffer Offer, PurchaseOfferInfo Info)> OnSale(PlayerStore player)
        {
            if (_config == null || !player.Loaded || player.Progress.Session.Step != SessionStep.Finished || !(Flow?.Offers is { } now)) return Array.Empty<(MoneyOffer, PurchaseOfferInfo)>();
            return now.Offers.Where(o => o.Refused == null || !Shut.Contains(o.Refused))
                .Select(o => (Offer: _config.Tables.MoneyOfferTable.TryFindById(o.Id, out var offer) ? offer : null, Info: o))
                .Where(o => o.Offer != null) // newer than this app: it could not say what is in it
                .Select(o => (o.Offer!, o.Info)).OrderBy(o => o.Item1.UsCents).ThenBy(o => o.Item1.Id, StringComparer.Ordinal).ToArray();
        }

        public (MoneyOffer Offer, PurchaseOfferInfo Info)? Find(PlayerStore player, string offer) =>
            OnSale(player).Where(o => o.Offer.Id == offer).Select(o => ((MoneyOffer, PurchaseOfferInfo)?)o).FirstOrDefault();

        /// <summary>Is there a shop for money for this player? Whoever still has a ticket finds the way to it all the same.</summary>
        public bool IsThere => _player is { } player && (Packs?.Ticket.State == TicketState.Ready || OnSale(player).Any(o => o.Offer.Kind != OfferKind.DirectPull));

        /// <summary>The player and the config of these menus. Before that nothing is offered.</summary>
        public void Know(MenuDesk desk) => (_config, _player) = (desk.Config, desk.Player);

        /// <summary>Everything anew. What the server does not answer stays as it was, and is thrown when all of it was asked.</summary>
        public async Task LoadAsync(MenuDesk desk)
        {
            Know(desk);
            var spending = SpendingAsync(desk);
            var packs = PacksAsync(desk);
            // Before the first session is over nothing is offered, so nobody is asked: neither the store nor where the player lives.
            if (desk.Player.Loaded && desk.Player.Progress.Session.Step == SessionStep.Finished && Flow is { } flow)
            {
                var prices = flow.PricesAsync();
                await flow.RefreshAsync();
                Prices = await prices;
            }
            else Prices = None;
            await Task.WhenAll(spending, packs);
        }

        /// <summary>A tap on Buy. What the own limit stops is told already.</summary>
        public async Task<PurchaseNews> BuyAsync(MenuDesk desk, string offer, BannerInfo? seen = null)
        {
            if (IsBuying || Flow is not { } flow) return new PurchaseNews(PurchaseEnd.Busy, offer);
            IsBuying = true;
            try { return await LimitStop.BuyAsync(desk, flow, offer, seen); }
            finally { IsBuying = false; }
        }

        private async Task SpendingAsync(MenuDesk desk) => Spending = (await desk.Server.Service<IPrivacyService>().GetPrivacy()).Spending;

        private async Task PacksAsync(MenuDesk desk) => Packs = await desk.Server.Service<IPacksService>().GetPacks();
    }
}
